using System;
using System.Buffers.Binary;
using System.Collections;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

namespace Vodovorot.RoundExperience
{
    // The shared bundle and at most one map bundle stay mounted across a replay.
    internal sealed class RoundMapLoader
    {
        private const string RepairPreference = "Vodovorot.RoundBundleRepair.";
        private RoundBundleCatalog catalog;
        private AssetBundle sharedBundle, mapBundle;
        private int mountedMap = -1;
        private AssetBundle musicBundle;
        private AudioClip musicClip;
        private int musicMap = -1;
        private int musicRequestVersion;
        private UnityWebRequest musicTransfer;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern string RoundMap_ReadCatalog();
#endif

        public static bool NeedsDownload(int id) => SceneUtility.GetBuildIndexByScenePath(RoundMaps.ScenePath(id)) < 0;

        public IEnumerator Fetch(int id, Action<float> report, Action<bool> complete)
        {
            if (!NeedsDownload(id) || (mountedMap == id && mapBundle != null))
            {
                report(1f);
                complete(true);
                yield break;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            if (catalog == null) catalog = ParseCatalog(RoundMap_ReadCatalog());
#endif
            if (catalog == null)
            {
                using var request = UnityWebRequest.Get(BundleUrl("catalog.json"));
                request.SetRequestHeader("Cache-Control", "no-cache");
                request.timeout = 20;
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success)
                    catalog = ParseCatalog(request.downloadHandler.text);
                if (catalog == null)
                {
                    complete(false);
                    yield break;
                }
            }

            if (sharedBundle == null && !string.IsNullOrEmpty(catalog.shared.name))
            {
                yield return Download(catalog.shared, 0f, .38f, report, value => sharedBundle = value);
                if (sharedBundle == null)
                {
                    complete(false);
                    yield break;
                }
            }

            // Unity requires the previous bundle to be unmounted before mounting another
            // scene bundle that can contain the same scene object types.
            if (mapBundle != null)
            {
                mapBundle.Unload(false);
                mapBundle = null;
                mountedMap = -1;
            }
            yield return Download(catalog.maps[id], .38f, 1f, report, value => mapBundle = value);
            if (mapBundle == null || !Array.Exists(mapBundle.GetAllScenePaths(), MatchesScene))
            {
                if (mapBundle != null)
                {
                    mapBundle.Unload(false);
                    RenewCacheAddress(catalog.maps[id]);
                }
                mapBundle = null;
                complete(false);
                yield break;
            }

            mountedMap = id;
            report(1f);
            complete(true);

            bool MatchesScene(string path) => string.Equals(path, RoundMaps.ScenePath(id), StringComparison.OrdinalIgnoreCase);
        }

        private static RoundBundleCatalog ParseCatalog(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                var parsed = JsonUtility.FromJson<RoundBundleCatalog>(json);
                return parsed?.maps?.Length == RoundMaps.Count ? parsed : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        public void CancelMusicLoad()
        {
            musicRequestVersion++;
            musicTransfer?.Abort();
            musicTransfer = null;
        }

        public IEnumerator FetchMusic(int id, Action<AudioClip> complete)
        {
            if (id == musicMap && musicClip != null)
            {
                complete(musicClip);
                yield break;
            }
            if (catalog?.music == null || catalog.music.Length != RoundMaps.Count || !HasVersion(catalog.music[id]))
            {
                complete(null);
                yield break;
            }

            int version = musicRequestVersion;
            using var request = CreateBundleRequest(catalog.music[id]);
            musicTransfer = request;
            yield return request.SendWebRequest();
            if (musicTransfer == request) musicTransfer = null;
            if (version != musicRequestVersion)
            {
                if (request.result == UnityWebRequest.Result.Success)
                    DownloadHandlerAssetBundle.GetContent(request)?.Unload(true);
                yield break;
            }

            if (request.result != UnityWebRequest.Result.Success)
            {
                if (request.responseCode == 200) RenewCacheAddress(catalog.music[id]);
                Debug.LogWarning($"Map music {catalog.music[id].name}: {request.error}");
                complete(null);
                yield break;
            }
            AssetBundle bundle = DownloadHandlerAssetBundle.GetContent(request);
            if (bundle == null)
            {
                RenewCacheAddress(catalog.music[id]);
                complete(null);
                yield break;
            }

            var asset = bundle.LoadAllAssetsAsync<AudioClip>();
            yield return asset;
            var clips = asset.allAssets;
            var clip = clips.Length == 1 ? clips[0] as AudioClip : null;
            if (version != musicRequestVersion || clip == null)
            {
                bundle.Unload(true);
                if (version == musicRequestVersion)
                {
                    RenewCacheAddress(catalog.music[id]);
                    complete(null);
                }
                yield break;
            }

            // The previous voice can still reference its clip until the normal crossfade finishes.
            if (musicBundle != null) musicBundle.Unload(false);
            musicBundle = bundle;
            musicClip = clip;
            musicMap = id;
            complete(clip);
        }

        private static IEnumerator Download(RoundBundleCatalog.Bundle bundle, float start, float end,
            Action<float> report, Action<AssetBundle> complete)
        {
            if (!HasVersion(bundle))
            {
                complete(null);
                yield break;
            }
            bool gzip = bundle.gzipExpandedBytes > 0;
            using var request = gzip ? UnityWebRequest.Get(VersionedUrl(bundle)) : CreateBundleRequest(bundle);
            request.timeout = 90;
            var download = request.SendWebRequest();
            while (!download.isDone)
            {
                report(Mathf.Lerp(start, end, Mathf.Clamp01(request.downloadProgress)));
                yield return null;
            }
            if (request.result != UnityWebRequest.Result.Success)
            {
                if (request.responseCode == 200) RenewCacheAddress(bundle);
                Debug.LogWarning($"Map bundle {bundle.name}: {request.error}");
                complete(null);
                yield break;
            }
            AssetBundle loaded;
            if (gzip)
            {
                byte[] expanded = ExpandGeometry(request.downloadHandler.data, bundle.gzipExpandedBytes);
                if (expanded == null)
                {
                    RenewCacheAddress(bundle);
                    Debug.LogWarning($"Invalid compressed map bundle {bundle.name}");
                    complete(null);
                    yield break;
                }
                var mount = AssetBundle.LoadFromMemoryAsync(expanded);
                yield return mount;
                loaded = mount.assetBundle;
            }
            else
                loaded = DownloadHandlerAssetBundle.GetContent(request);

            if (loaded == null) RenewCacheAddress(bundle);
            complete(loaded);
        }

        private static byte[] ExpandGeometry(byte[] packed, int expectedBytes)
        {
            if (packed == null || packed.Length < 18 || expectedBytes <= 0 || expectedBytes > RoundBundleCatalog.MaximumGzipExpandedBytes)
                return null;
            uint trailerSize = BinaryPrimitives.ReadUInt32LittleEndian(packed.AsSpan(packed.Length - sizeof(uint)));
            if (trailerSize != (uint)expectedBytes) return null;
            try
            {
                // The package describes one exact UnityFS payload, independent of HTTP encoding.
                var expanded = new byte[expectedBytes];
                using var input = new MemoryStream(packed, writable: false);
                using var gzip = new GZipStream(input, CompressionMode.Decompress);
                int offset = 0;
                while (offset < expanded.Length)
                {
                    int read = gzip.Read(expanded, offset, expanded.Length - offset);
                    if (read == 0) return null;
                    offset += read;
                }
                return gzip.ReadByte() == -1 ? expanded : null;
            }
            catch (Exception error) when (error is IOException || error is InvalidDataException)
            {
                return null;
            }
        }

        private static bool HasVersion(RoundBundleCatalog.Bundle bundle) =>
            !string.IsNullOrEmpty(bundle.name) && !string.IsNullOrEmpty(bundle.hash);

        private static UnityWebRequest CreateBundleRequest(RoundBundleCatalog.Bundle bundle)
        {
            var key = Hash128.Parse(bundle.hash);
            var request = UnityWebRequestAssetBundle.GetAssetBundle(VersionedUrl(bundle), key);
            request.timeout = 90;
            return request;
        }

        private static string VersionedUrl(RoundBundleCatalog.Bundle bundle)
        {
            if (string.IsNullOrEmpty(bundle.file)) return BundleUrl(bundle.name) + "?v=" + bundle.hash;
            string file = BundleUrl(bundle.file);
            string marker = PlayerPrefs.GetString(RepairPreference + bundle.name, string.Empty);
            string version = bundle.file + ":";
            return marker.StartsWith(version, StringComparison.Ordinal) ? file + "?retry=" + marker.Substring(version.Length) : file;
        }

        private static void RenewCacheAddress(RoundBundleCatalog.Bundle bundle)
        {
            // A successful HTTP response could have cached an unreadable body before the Unity mount failed.
            if (string.IsNullOrEmpty(bundle.file)) return;
            PlayerPrefs.SetString(RepairPreference + bundle.name, bundle.file + ":" + Guid.NewGuid().ToString("N"));
            PlayerPrefs.Save();
        }

        private static string BundleUrl(string name) => Application.streamingAssetsPath + "/maps/" + name;
    }
}
