using UnityEngine;

namespace BeTheJudge
{
    public enum TutorialStep
    {
        OpenCaseFile,   // pick up a fact from the case file
        FillJudgment,   // back every element (or mark one not proven) until the judgment is complete
        StrikeGavel,    // deliver it
        Done
    }

    /// <summary>
    /// The first-case tutorial: which step the judge is on, decided only from game state
    /// (what has been picked up, applied, written), and whether it has been finished before.
    /// </summary>
    public static class TutorialProgress
    {
        /// <summary>PlayerPrefs key. Tests switch it so they never touch the player's own progress.</summary>
        internal static string Key { get; set; } = "BeTheJudge.TutorialDone";

        public static bool IsDone => PlayerPrefs.GetInt(Key, 0) == 1;

        public static void MarkDone()
        {
            PlayerPrefs.SetInt(Key, 1);
            PlayerPrefs.Save();
        }

        public static void Reset()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }

        public static TutorialStep StepFor(GameManager game)
        {
            var session = game.CurrentSession;
            if (session == null) return TutorialStep.Done;
            if (!session.CollectedFacts.GetEnumerator().MoveNext()) return TutorialStep.OpenCaseFile;
            if (game.DraftVerdict == DraftVerdict.Incomplete) return TutorialStep.FillJudgment;
            return TutorialStep.StrikeGavel;
        }
    }
}
