using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace BeTheJudge.Tests
{
    /// <summary>Shared helpers: isolated PlayerPrefs keys, the real case assets, and hand-made test cases.</summary>
    public static class TestUtil
    {
        const string SaveKey = "BeTheJudge.Tests.Save";
        const string LangKey = "BeTheJudge.Tests.Language";

        /// <summary>Point SaveData and Loc at test-only keys so tests never touch the player's real save.</summary>
        public static void UseTestPrefs()
        {
            SaveData.Key = SaveKey;
            TutorialProgress.Key = "BeTheJudge.Tests.Tutorial";
            TutorialProgress.Reset();
            Loc.PrefKey = LangKey;
            Loc.ResetCache();
            SaveData.Clear();
            Loc.Set(Language.EN);
        }

        public static void Cleanup()
        {
            SaveData.Clear();
            TutorialProgress.Reset();
            PlayerPrefs.DeleteKey(LangKey);
            Loc.ResetCache();
        }

        public static List<CaseModel> RealCases() =>
            AssetDatabase.FindAssets("t:CaseModel", new[] { "Assets/Data/Cases" })
                .Select(g => AssetDatabase.LoadAssetAtPath<CaseModel>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(c => c != null)
                .OrderBy(c => c.day).ThenBy(c => c.order)
                .ToList();

        public static LawBook RealLawBook() => AssetDatabase.LoadAssetAtPath<LawBook>("Assets/Data/LawBook.asset");

        public static CaseModel MakeCase(bool guilty, SentenceTier sentence = SentenceTier.Fine, int severity = 1,
            bool illegalEvidence = false, bool needsIllegal = false)
        {
            var c = ScriptableObject.CreateInstance<CaseModel>();
            c.name = "TestCase";
            c.defendantName = "Test Person";
            c.truthIsGuilt = guilty;
            c.correctSentence = sentence;
            c.severity = severity;
            c.guiltNeedsIllegalEvidence = needsIllegal;
            c.evidence.Add(new EvidenceModel { title = "A" });
            c.evidence.Add(new EvidenceModel { title = "B", collectedIllegally = illegalEvidence });
            return c;
        }
    }
}
