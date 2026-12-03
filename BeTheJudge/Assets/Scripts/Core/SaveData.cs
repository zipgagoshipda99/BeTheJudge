using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeTheJudge
{
    public enum UpgradeType
    {
        EvidenceAnalysis,      // +1 court time per day (one more clerk hint)
        SentencingDiscretion,  // see defendant background, softer "a bit off" sentence
        ReputationRecovery     // bonus on right calls and each morning (see UpgradeEffects)
    }

    /// <summary>One delivered verdict. Stored as data so headlines and logs can be shown in any language.</summary>
    [Serializable]
    public class VerdictLogEntry
    {
        public int day;
        public string caseId;      // CaseModel asset name
        public bool guilty;
        public SentenceTier sentence;
        public VerdictOutcome outcome;
        public bool appeal;        // guilty verdict that relied on illegal evidence
    }

    /// <summary>Run progress. Saved to PlayerPrefs at the start of each day.</summary>
    [Serializable]
    public class SaveData
    {
        public const int StartingReputation = 50;
        public const int MaxReputation = 100;
        public const int BaseCourtTime = 5;
        /// <summary>PlayerPrefs key. Tests switch it so they never touch a real save.</summary>
        internal static string Key { get; set; } = "BeTheJudge.Save.v2";

        public int day = 1;
        public int reputation = StartingReputation;
        public int analysisLevel;
        public int sentencingLevel;
        public int recoveryLevel;
        public int morningBonus;                          // reputation gained this morning (upgrade)
        public List<VerdictLogEntry> verdictLog = new();  // one entry per case (texts are built in the current language)

        public int Level(UpgradeType t) => t switch
        {
            UpgradeType.EvidenceAnalysis => analysisLevel,
            UpgradeType.SentencingDiscretion => sentencingLevel,
            UpgradeType.ReputationRecovery => recoveryLevel,
            _ => 0
        };

        public void AddLevel(UpgradeType t)
        {
            switch (t)
            {
                case UpgradeType.EvidenceAnalysis: analysisLevel++; break;
                case UpgradeType.SentencingDiscretion: sentencingLevel++; break;
                case UpgradeType.ReputationRecovery: recoveryLevel++; break;
            }
        }

        public void AddReputation(int delta) =>
            reputation = Mathf.Clamp(reputation + delta, 0, MaxReputation);

        public static bool HasSave => PlayerPrefs.HasKey(Key);

        public static SaveData Load()
        {
            if (!HasSave) return new SaveData();
            try { return JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(Key)) ?? new SaveData(); }
            catch (Exception) { return new SaveData(); }
        }

        public void Save()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }

        public static void Clear()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }
    }
}
