#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vodovorot.RoundExperience;
using Vodovorot.Stage3;

public static class Stage3BuildTools
{
    private const string MusicDirectory = "Assets/Audio/Stage3/";
    private const string RoundMusicDirectory = MusicDirectory + "RoundThemes/";
    private const string MenuMusicPath = MusicDirectory + "Resources/" + BackgroundMusicPlayer.MenuMusicResource + ".wav";

    [Serializable] private sealed class PackedAsset { public string path; public ulong bytes; }
    [Serializable] private sealed class DeferredMusic { public string path, bundle; }
    [Serializable] private sealed class Result
    {
        public string buildId, unityVersion, finishedUtc, result;
        public ulong totalBytes, musicPackedBytes;
        public double seconds;
        public int errors, warnings;
        public bool noEditorDemos, musicWithinBudget;
        public PackedAsset[] music, largestPlayerAssets, bundles;
        public DeferredMusic[] deferredMusic;
    }

    [MenuItem("Tools/Vodovorot/Stage 3/Build WebGL review")]
    public static void Build() => BuildWebGL("Builds/Stage3-20261025/Yandex", "Builds/Stage3BuildQA/build-report.json");

    public static void BuildWebGL(string outputPath, string reportPath)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            throw new InvalidOperationException("Build from idle Edit Mode.");
        if (Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
            throw new InvalidOperationException("Save the open scenes before building.");
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            throw new InvalidOperationException("Switch to WebGL before building the map assets.");

        outputPath = Path.GetFullPath(outputPath);
        reportPath = Path.GetFullPath(reportPath);
        Directory.CreateDirectory(outputPath);
        Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
        string staging = Path.Combine(Path.GetTempPath(), "VodovorotMaps-" + Guid.NewGuid().ToString("N"));
        string bundles = Path.Combine(staging, "maps");
        Directory.CreateDirectory(bundles);
        try
        {
            BuildWithMaps(outputPath, reportPath, bundles);
        }
        finally
        {
            RoundMapBuildContent.Files = null;
            Directory.Delete(staging, recursive: true);
        }
    }

    private static void BuildWithMaps(string outputPath, string reportPath, string bundles)
    {
        string[] mapFiles = BuildMaps(bundles, out DeferredMusic[] deferredMusic);
        RoundMapBuildContent.Files = mapFiles;
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { RoundMaps.Menu }, locationPathName = outputPath, target = BuildTarget.WebGL,
            assetBundleManifestPath = Path.Combine(bundles, "maps.manifest"),
            options = BuildOptions.DetailedBuildReport
        });

        var packed = report.packedAssets.SelectMany(pack => pack.contents)
            .GroupBy(asset => asset.sourceAssetPath)
            .Select(group => new PackedAsset { path = group.Key, bytes = (ulong)group.Sum(asset => (decimal)asset.packedSize) })
            .OrderByDescending(asset => asset.bytes).ToArray();
        var music = packed.Where(asset => IsStage3Music(asset.path)).ToArray();
        ulong musicBytes = (ulong)music.Sum(asset => (decimal)asset.bytes);
        var result = new Result
        {
            buildId = report.summary.guid.ToString(), unityVersion = Application.unityVersion, finishedUtc = DateTime.UtcNow.ToString("o"),
            result = report.summary.result.ToString(), totalBytes = report.summary.totalSize, seconds = report.summary.totalTime.TotalSeconds,
            errors = report.summary.totalErrors, warnings = report.summary.totalWarnings,
            music = music, musicPackedBytes = musicBytes, largestPlayerAssets = packed.Take(25).ToArray(),
            noEditorDemos = music.All(asset => !Path.GetFileName(asset.path).StartsWith("Demo", StringComparison.Ordinal)),
            musicWithinBudget = musicBytes <= 6000000,
            deferredMusic = deferredMusic,
            bundles = mapFiles.Select(path => new PackedAsset { path = Path.GetFileName(path), bytes = (ulong)new FileInfo(path).Length }).ToArray()
        };
        File.WriteAllText(reportPath, JsonUtility.ToJson(result, true));
        bool musicDeferred = music.Length == 1 && music[0].path == MenuMusicPath;
        if (report.summary.result != BuildResult.Succeeded || !result.noEditorDemos || !musicDeferred || !result.musicWithinBudget)
            throw new InvalidOperationException("WebGL build or music budget failed. See " + reportPath);
    }

    private static string[] BuildMaps(string outputPath, out DeferredMusic[] deferredMusic)
    {
        string[] scenes = Enumerable.Range(0, RoundMaps.Count).Select(RoundMaps.ScenePath).ToArray();
        var directLinks = new Dictionary<string, string[]>(StringComparer.Ordinal);
        string[][] dependencies = scenes.Select(scene => GetMapDependencies(scene, directLinks)).ToArray();
        deferredMusic = VerifyMapMusic(scenes, dependencies);
        var shared = dependencies.SelectMany(paths => paths)
            .Where(IsSharedAsset).GroupBy(path => path).Where(group => group.Count() > 1)
            .Select(group => group.Key).OrderBy(path => path, StringComparer.Ordinal).ToArray();
        var definitions = new List<AssetBundleBuild>();
        if (shared.Length > 0)
            definitions.Add(new AssetBundleBuild { assetBundleName = RoundMaps.SharedBundle, assetNames = shared });
        for (int id = 0; id < scenes.Length; id++)
            definitions.Add(new AssetBundleBuild { assetBundleName = RoundMaps.BundleName(id), assetNames = new[] { scenes[id] } });
        foreach (DeferredMusic track in deferredMusic)
            definitions.Add(new AssetBundleBuild { assetBundleName = track.bundle, assetNames = new[] { track.path } });

        var manifest = BuildPipeline.BuildAssetBundles(outputPath, definitions.ToArray(),
            BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, BuildTarget.WebGL);
        if (manifest == null) throw new InvalidOperationException("Unable to build the WebGL map bundles.");
        var delivered = new List<string>();
        string deliveryPath = Path.Combine(outputPath, "delivery");
        Directory.CreateDirectory(deliveryPath);
        var catalog = new RoundBundleCatalog
        {
            shared = shared.Length > 0 ? Entry(RoundMaps.SharedBundle) : default,
            maps = Enumerable.Range(0, scenes.Length).Select(id => Entry(RoundMaps.BundleName(id))).ToArray(),
            music = Enumerable.Range(0, scenes.Length).Select(id => Entry(RoundMaps.MusicBundleName(id))).ToArray()
        };
        string json = Path.Combine(deliveryPath, "catalog.json");
        File.WriteAllText(json, JsonUtility.ToJson(catalog));
        delivered.Add(json);
        return delivered.ToArray();

        RoundBundleCatalog.Bundle Entry(string name)
        {
            string source = Path.Combine(outputPath, name);
            string wire = source;
            int gzipExpandedBytes = 0;
            // City geometry contains enough repeated data for a second, lossless transport layer.
            if (name == RoundMaps.BundleName(0) && new FileInfo(source).Length <= RoundBundleCatalog.MaximumGzipExpandedBytes)
            {
                wire = Path.Combine(deliveryPath, "city.transport");
                using var original = File.OpenRead(source);
                using var packed = File.Create(wire);
                using var gzip = new GZipStream(packed, System.IO.Compression.CompressionLevel.Optimal);
                original.CopyTo(gzip);
                gzipExpandedBytes = checked((int)original.Length);
            }

            using var sha256 = SHA256.Create();
            byte[] digest;
            using (var content = File.OpenRead(wire)) digest = sha256.ComputeHash(content);
            string fingerprint = BitConverter.ToString(digest).Replace("-", string.Empty).ToLowerInvariant();
            string extension = gzipExpandedBytes == 0 ? ".bundle" : ".bundle.pack";
            string file = Path.GetFileNameWithoutExtension(name) + "." + fingerprint + extension;
            string destination = Path.Combine(deliveryPath, file);
            if (gzipExpandedBytes == 0) File.Copy(source, destination);
            else File.Move(wire, destination);
            delivered.Add(destination);
            return new RoundBundleCatalog.Bundle
            {
                name = name, hash = manifest.GetAssetBundleHash(name).ToString(), file = file,
                gzipExpandedBytes = gzipExpandedBytes
            };
        }
    }

    private static string[] GetMapDependencies(string scene, Dictionary<string, string[]> directLinks)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal) { scene };
        var pending = new Stack<string>();
        pending.Push(scene);
        while (pending.Count > 0)
        {
            string parent = pending.Pop();
            if (!directLinks.TryGetValue(parent, out string[] paths))
            {
                paths = AssetDatabase.GetDependencies(parent, recursive: false);
                directLinks.Add(parent, paths);
            }
            foreach (string path in paths)
            {
                // Baked lighting can link back to its authoring scene. Its content is packaged independently.
                if (!path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) && visited.Add(path))
                    pending.Push(path);
            }
        }
        return visited.ToArray();
    }

    private static DeferredMusic[] VerifyMapMusic(string[] scenes, string[][] dependencies)
    {
        var used = new HashSet<string>(StringComparer.Ordinal);
        var tracks = new DeferredMusic[scenes.Length];
        for (int id = 0; id < scenes.Length; id++)
        {
            var music = dependencies[id].Where(IsStage3Music).ToArray();
            if (music.Length != 1 || !music[0].StartsWith(RoundMusicDirectory, StringComparison.Ordinal) || !used.Add(music[0]))
                throw new InvalidOperationException("Assign one unique deferred Stage 3 theme to " + scenes[id]);
            tracks[id] = new DeferredMusic { path = music[0], bundle = RoundMaps.MusicBundleName(id) };
        }
        return tracks;
    }

    private static bool IsStage3Music(string path) =>
        path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) &&
        (path.Contains("/Stage3Music/") || path.StartsWith(RoundMusicDirectory, StringComparison.Ordinal));

    private static bool IsSharedAsset(string path)
    {
        if (!path.StartsWith("Assets/", StringComparison.Ordinal) || path.Contains("/Editor/") || path.EndsWith(".unity"))
            return false;
        Type type = AssetDatabase.GetMainAssetTypeAtPath(path);
        return type != null && type != typeof(MonoScript) && type != typeof(DefaultAsset) &&
            type != typeof(LightingDataAsset) && !path.EndsWith(".asmdef");
    }
}

// Supplying the files before the player build lets the platform SDK archive the
// actual final contents, including the matching scene bundles.
internal sealed class RoundMapBuildContent : BuildPlayerProcessor
{
    internal static string[] Files;
    public override int callbackOrder => 0;

    public override void PrepareForBuild(BuildPlayerContext context)
    {
        if (Files == null) return;
        foreach (string file in Files)
            context.AddAdditionalPathToStreamingAssets(file, "maps/" + Path.GetFileName(file));
    }
}

internal sealed class EmbedRoundMapCatalog : IPostprocessBuildWithReport
{
    private const string CatalogElement = "<script type=\"application/json\" id=\"vodovorot-round-catalog\">";
    // PluginYG processes and archives the same index.html at order -1000.
    public int callbackOrder => -2000;

    public void OnPostprocessBuild(BuildReport report)
    {
        if (RoundMapBuildContent.Files == null || report.summary.platform != BuildTarget.WebGL) return;
        string indexPath = Path.Combine(report.summary.outputPath, "index.html");
        string html = File.ReadAllText(indexPath);
        string placeholder = CatalogElement + "</script>";
        if (!html.Contains(placeholder)) return;

        string catalog = RoundMapBuildContent.Files.Single(path => Path.GetFileName(path) == "catalog.json");
        // Both delivery paths use the same manifest; the HTML copy removes a request after Play.
        File.WriteAllText(indexPath, html.Replace(placeholder, CatalogElement + File.ReadAllText(catalog) + "</script>"));
    }
}
#endif
