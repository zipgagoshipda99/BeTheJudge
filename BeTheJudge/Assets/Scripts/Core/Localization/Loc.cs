using System;
using UnityEngine;

namespace BeTheJudge
{
    public enum Language
    {
        EN,
        KR
    }

    /// <summary>
    /// Tiny two-language localization. The English text itself is the key (like gettext):
    /// Loc.T("Next case") returns the English text in EN and the Korean entry from KoreanStrings in KR.
    /// Missing entries fall back to English, so nothing ever shows blank.
    /// </summary>
    public static class Loc
    {
        /// <summary>PlayerPrefs key. Tests switch it so they never change the player's setting.</summary>
        internal static string PrefKey { get; set; } = "BeTheJudge.Language";

        static Language? current;

        public static event Action Changed;

        public static Language Current
        {
            get
            {
                current ??= PlayerPrefs.GetInt(PrefKey, (int)Language.EN) == (int)Language.KR ? Language.KR : Language.EN;
                return current.Value;
            }
        }

        public static bool IsKorean => Current == Language.KR;

        public static string Code => Current == Language.KR ? "KR" : "EN";

        public static void Set(Language lang)
        {
            if (current == lang) return;
            current = lang;
            PlayerPrefs.SetInt(PrefKey, (int)lang);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// <summary>Forget the cached language so the next read comes from PlayerPrefs (tests).</summary>
        internal static void ResetCache() => current = null;

        public static void Toggle() => Set(IsKorean ? Language.EN : Language.KR);

        /// <summary>Translate a fixed UI string.</summary>
        public static string T(string english)
        {
            if (string.IsNullOrEmpty(english) || !IsKorean) return english;
            if (KoreanStrings.Table.TryGetValue(english, out var kr)) return kr;
#if UNITY_EDITOR
            Debug.LogWarning($"[Loc] Missing Korean text for: \"{english}\"");
#endif
            return english;
        }

        /// <summary>Translate a format string, then fill in the arguments.</summary>
        public static string F(string englishFormat, params object[] args) => string.Format(T(englishFormat), args);

        /// <summary>Pick between authored English and Korean content (case data). Falls back to English.</summary>
        public static string Pick(string english, string korean) =>
            IsKorean && !string.IsNullOrEmpty(korean) ? korean : english;
    }
}
