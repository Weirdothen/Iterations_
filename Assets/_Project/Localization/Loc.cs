using System;
using System.Collections.Generic;
using UnityEngine;

namespace Iterations.Localization
{
    public enum Language { English, Arabic }

    public static class Loc
    {
        private const string PrefKey = "language";
        private static Dictionary<string, string[]> table;

        public static event Action Changed;

        public static Language Current => (Language)PlayerPrefs.GetInt(PrefKey, (int)Language.English);

        public static void SetLanguage(Language language)
        {
            if (language == Current) return;
            PlayerPrefs.SetInt(PrefKey, (int)language);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static string Get(string key)
        {
            table ??= Load();
            if (table.TryGetValue(key, out var values)) return values[(int)Current];
            Debug.LogWarning($"[Loc] Missing key: {key}");
            return key;
        }

        private static Dictionary<string, string[]> Load()
        {
            var result = new Dictionary<string, string[]>();
            var file = Resources.Load<TextAsset>("localization");
            if (file == null) { Debug.LogError("[Loc] Resources/localization.txt not found"); return result; }

            foreach (var line in file.text.Split('\n'))
            {
                var p = line.Trim().Split('|');
                if (p.Length == 3) result[p[0]] = new[] { p[1], p[2] }; // same order as Language
            }
            return result;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { table = null; Changed = null; }
    }
}
