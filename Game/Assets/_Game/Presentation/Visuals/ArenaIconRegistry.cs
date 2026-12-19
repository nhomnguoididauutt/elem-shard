using System.Collections.Generic;
using UnityEngine;

namespace Arena.Presentation
{
    // Caches PNG icons loaded from Resources/ArenaIcons/<id> with graceful null fallback.
    public static class ArenaIconRegistry
    {
        public const string ResourcesFolder = "ArenaIcons";
        public const string IconK2 = "K2";
        public const string IconHeart = "HEART";
        public const string IconExp = "EXP";
        public const string IconBoss = "BOSS";

        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>(64);

        public static string GetK1IconId(string characterId)
            => string.IsNullOrEmpty(characterId) ? "K1_NV01" : $"K1_{characterId}";

        public static Texture2D Get(string iconId)
        {
            if (string.IsNullOrWhiteSpace(iconId))
            {
                return null;
            }

            if (Cache.TryGetValue(iconId, out Texture2D cached))
            {
                return cached;
            }

            Texture2D loaded = Resources.Load<Texture2D>($"{ResourcesFolder}/{iconId}");
            Cache[iconId] = loaded;
            return loaded;
        }

        public static GUIContent BuildContent(string iconId, string text)
        {
            Texture2D tex = Get(iconId);
            return tex != null ? new GUIContent(text, tex) : new GUIContent(text);
        }

        public static void ClearCache()
        {
            Cache.Clear();
        }
    }
}
