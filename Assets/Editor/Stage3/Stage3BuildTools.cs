#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vodovorot.RoundExperience;

public static class Stage3BuildTools
{
    [Serializable] private sealed class PackedAsset { public string path; public ulong bytes; }
    [Serializable] private sealed class Result
    {
        public string buildId, unityVersion, finishedUtc, result;
        public ulong totalBytes, musicPackedBytes;
        public double seconds;
        public int errors, warnings;
        public bool noEditorDemos, musicWithinBudget;
        public PackedAsset[] music, largestPlayerAssets, bundles;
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
        string[] mapFiles = BuildMaps(bundles);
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
        var music = packed.Where(asset => asset.path.Contains("/Stage3Music/") && asset.path.EndsWith(".wav")).ToArray();
        ulong musicBytes = (ulong)music.Sum(asset => (decimal)asset.bytes);
        var result = new Result
        {
            buildId = report.summary.guid.ToString(), unityVersion = Application.unityVersion, finishedUtc = DateTime.UtcNow.ToString("o"),
            result = report.summary.result.ToString(), totalBytes = report.summary.totalSize, seconds = report.summary.totalTime.TotalSeconds,
            errors = report.summary.totalErrors, warnings = report.summary.totalWarnings,
            music = music, musicPackedBytes = musicBytes, largestPlayerAssets = packed.Take(25).ToArray(),
            noEditorDemos = music.Length == 4 && music.All(asset => Path.GetFileName(asset.path).StartsWith("Full", StringComparison.Ordinal)),
            musicWithinBudget = musicBytes <= 6000000,
            bundles = mapFiles.Select(path => new PackedAsset { path = Path.GetFileName(path), bytes = (ulong)new FileInfo(path).Length }).ToArray()
        };
        File.WriteAllText(reportPath, JsonUtility.ToJson(result, true));
        if (report.summary.result != BuildResult.Succeeded || !result.noEditorDemos || !result.musicWithinBudget)
            throw new InvalidOperationException("WebGL build or music budget failed. See " + reportPath);
    }

    private static string[] BuildMaps(string outputPath)
    {
        string[] scenes = Enumerable.Range(0, RoundMaps.Count).Select(RoundMaps.ScenePath).ToArray();
        var shared = scenes.SelectMany(scene => AssetDatabase.GetDependencies(scene, true))
            .Where(IsSharedAsset).GroupBy(path => path).Where(group => group.Count() > 1)
            .Select(group => group.Key).OrderBy(path => path, StringComparer.Ordinal).ToArray();
        var definitions = new List<AssetBundleBuild>();
        if (shared.Length > 0)
            definitions.Add(new AssetBundleBuild { assetBundleName = RoundMaps.SharedBundle, assetNames = shared });
        for (int id = 0; id < scenes.Length; id++)
            definitions.Add(new AssetBundleBuild { assetBundleName = RoundMaps.BundleName(id), assetNames = new[] { scenes[id] } });

        var manifest = BuildPipeline.BuildAssetBundles(outputPath, definitions.ToArray(),
            BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, BuildTarget.WebGL);
        if (manifest == null) throw new InvalidOperationException("Unable to build the WebGL map bundles.");
        var catalog = new RoundBundleCatalog
        {
            shared = shared.Length > 0 ? Entry(RoundMaps.SharedBundle) : default,
            maps = Enumerable.Range(0, scenes.Length).Select(id => Entry(RoundMaps.BundleName(id))).ToArray()
        };
        string json = Path.Combine(outputPath, "catalog.json");
        File.WriteAllText(json, JsonUtility.ToJson(catalog));
        return definitions.Select(definition => Path.Combine(outputPath, definition.assetBundleName)).Append(json).ToArray();

        RoundBundleCatalog.Bundle Entry(string name) => new RoundBundleCatalog.Bundle
        {
            name = name, hash = manifest.GetAssetBundleHash(name).ToString()
        };
    }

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
#endif
