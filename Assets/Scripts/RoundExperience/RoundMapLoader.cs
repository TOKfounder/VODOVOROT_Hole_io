using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

namespace Vodovorot.RoundExperience
{
    // The shared bundle and at most one map bundle stay mounted across a replay.
    internal sealed class RoundMapLoader
    {
        private RoundBundleCatalog catalog;
        private AssetBundle sharedBundle, mapBundle;
        private int mountedMap = -1;

        public static bool NeedsDownload(int id) => SceneUtility.GetBuildIndexByScenePath(RoundMaps.ScenePath(id)) < 0;

        public IEnumerator Fetch(int id, Action<float> report, Action<bool> complete)
        {
            if (!NeedsDownload(id) || (mountedMap == id && mapBundle != null))
            {
                report(1f);
                complete(true);
                yield break;
            }

            if (catalog == null)
            {
                using var request = UnityWebRequest.Get(BundleUrl("catalog.json"));
                request.SetRequestHeader("Cache-Control", "no-cache");
                request.timeout = 20;
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success)
                {
                    try { catalog = JsonUtility.FromJson<RoundBundleCatalog>(request.downloadHandler.text); }
                    catch (ArgumentException) { catalog = null; }
                }
                if (catalog == null || catalog.maps == null || catalog.maps.Length != RoundMaps.Count)
                {
                    catalog = null;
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
                if (mapBundle != null) mapBundle.Unload(false);
                mapBundle = null;
                complete(false);
                yield break;
            }

            mountedMap = id;
            report(1f);
            complete(true);

            bool MatchesScene(string path) => string.Equals(path, RoundMaps.ScenePath(id), StringComparison.OrdinalIgnoreCase);
        }

        private static IEnumerator Download(RoundBundleCatalog.Bundle bundle, float start, float end,
            Action<float> report, Action<AssetBundle> complete)
        {
            if (string.IsNullOrEmpty(bundle.name) || string.IsNullOrEmpty(bundle.hash))
            {
                complete(null);
                yield break;
            }
            var key = Hash128.Parse(bundle.hash);
            using var request = UnityWebRequestAssetBundle.GetAssetBundle(BundleUrl(bundle.name) + "?v=" + key, key);
            request.timeout = 90;
            var download = request.SendWebRequest();
            while (!download.isDone)
            {
                report(Mathf.Lerp(start, end, Mathf.Clamp01(request.downloadProgress)));
                yield return null;
            }
            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning($"Map bundle {bundle.name}: {request.error}");
                complete(null);
                yield break;
            }
            complete(DownloadHandlerAssetBundle.GetContent(request));
        }

        private static string BundleUrl(string name) => Application.streamingAssetsPath + "/maps/" + name;
    }
}
