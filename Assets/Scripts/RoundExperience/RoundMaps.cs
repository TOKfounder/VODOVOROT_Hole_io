using System;
using UnityEngine.SceneManagement;

namespace Vodovorot.RoundExperience
{
    public static class RoundMaps
    {
        public const string Menu = "Assets/Scenes/MainMenu.unity";
        public const string SharedBundle = "round-shared.bundle";
        public static int Count => Scenes.Length;

        private static readonly string[] Scenes =
        {
            "Assets/Scenes/Low Poly City.unity", "Assets/Scenes/Garden.unity", "Assets/Scenes/MedievalCastle.unity"
        };

        private static readonly string[] Names = { "Low Poly City", "Garden", "MedievalCastle" };
        private static readonly string[] Bundles = { "city.bundle", "garden.bundle", "castle.bundle" };
        private static readonly string[] MusicBundles = { "city-music.bundle", "garden-music.bundle", "castle-music.bundle" };

        public static int Normalize(int id) => id >= 0 && id < Count ? id : 0;
        public static string ScenePath(int id) => Scenes[Normalize(id)];
        public static string BundleName(int id) => Bundles[Normalize(id)];
        public static string MusicBundleName(int id) => MusicBundles[Normalize(id)];

        public static int SceneId(Scene scene)
        {
            int id = Array.IndexOf(Scenes, scene.path);
            return id >= 0 ? id : Array.IndexOf(Names, scene.name);
        }
    }

    [Serializable]
    public sealed class RoundBundleCatalog
    {
        public const int MaximumGzipExpandedBytes = 16 * 1024 * 1024;

        [Serializable]
        public struct Bundle
        {
            public string name, hash;
            public string file;
            public int gzipExpandedBytes;
        }

        public Bundle shared;
        public Bundle[] maps;
        public Bundle[] music;
    }
}
