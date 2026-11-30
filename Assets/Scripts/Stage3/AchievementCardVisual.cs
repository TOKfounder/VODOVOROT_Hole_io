using System;
using UnityEngine;
using Vodovorot.Stage2;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace Vodovorot.Stage3
{
    /// <summary>One authored layout for the in-game card, exported PNG and browser preview.</summary>
    public static class AchievementCardVisual
    {
        public const int Width = 1080, Height = 1350;
        private const int CaptureLayer = 31;

        public static RectTransform BuildCard(RectTransform parent, AchievementCard.CardData data, Texture2D portrait)
        {
            var artwork = UnityEngine.Object.Instantiate(Vodovorot.Turboefir.TurboAchievementArtwork.Template, parent, false);
            artwork.Bind(data, portrait);
            return (RectTransform)artwork.transform;
        }

        public static Texture2D RenderCard(AchievementCard.CardData data, Texture2D portrait) =>
            RenderUi(Width, Height, root => BuildCard(root, data, portrait));

        /// <summary>The browser reads the same color roles as the authored card.</summary>
        public static void ApplyWebArtwork(AchievementCard.CardData data)
        {
            data.webInk = "#2b1956";
            data.webPaper = "#fff3d3";
            data.webBlue = "#473979";
            data.webGreen = "#62ecd6";
            data.webYellow = "#ffdd3c";
        }

        private static Texture2D RenderUi(int width, int height, Action<RectTransform> build)
        {
            GameObject stage = null; Camera camera = null; RenderTexture target = null; Texture2D image = null;
            RenderTexture previous = RenderTexture.active;
#if UNITY_EDITOR
            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.NewPreviewScene();
#endif
            try
            {
                stage = new GameObject("Achievement capture"); stage.SetActive(false);
                stage.hideFlags = HideFlags.HideAndDontSave;
#if UNITY_EDITOR
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(stage, scene);
#else
                stage.transform.position = Vector3.down * 1100;
#endif
                var root = new GameObject("Artwork canvas", typeof(RectTransform), typeof(Canvas)).GetComponent<RectTransform>();
                root.SetParent(stage.transform, false); root.sizeDelta = new Vector2(width, height);
                root.localScale = Vector3.one * .001f;
                Canvas canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace;
                camera = new GameObject("Artwork camera", typeof(Camera)).GetComponent<Camera>();
                camera.transform.SetParent(stage.transform, false); camera.transform.localPosition = new Vector3(0, 0, -10);
                camera.enabled = false; camera.orthographic = true; camera.orthographicSize = height * .0005f;
                camera.aspect = (float)width / height; camera.cullingMask = 1 << CaptureLayer;
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.clear;
                camera.nearClipPlane = .1f; camera.farClipPlane = 20; camera.allowHDR = false;
                canvas.worldCamera = camera;
#if UNITY_EDITOR
                camera.scene = scene;
#endif
                build(root);
                foreach (Transform item in stage.GetComponentsInChildren<Transform>(true)) item.gameObject.layer = CaptureLayer;
                stage.SetActive(true); Canvas.ForceUpdateCanvases();
                target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
                camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
                image = new Texture2D(width, height, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
                Texture2D result = image; image = null; return result;
            }
            finally
            {
                RenderTexture.active = previous;
                if (camera != null) camera.targetTexture = null;
                if (target != null) RenderTexture.ReleaseTemporary(target);
                if (image != null) Destroy(image);
                if (stage != null) { stage.SetActive(false); Destroy(stage); }
#if UNITY_EDITOR
                EditorSceneManager.ClosePreviewScene(scene);
#endif
            }
        }

        private static void Destroy(UnityEngine.Object item)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(item); else UnityEngine.Object.DestroyImmediate(item);
        }
    }
}
