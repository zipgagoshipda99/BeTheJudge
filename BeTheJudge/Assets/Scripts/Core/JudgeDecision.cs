using System;

namespace BeTheJudge
{
    /// <summary>The player's ruling on one case. Data only; VerdictJudge scores it.</summary>
    [Serializable]
    public class JudgeDecision
    {
        public bool guilty;
        public SentenceTier sentence;

        /// <summary>"Guilty - Fine" / "Innocent - Released" in the current language.</summary>
        public static string RulingText(bool guilty, SentenceTier sentence) =>
            guilty ? Loc.F("Guilty - {0}", CaseModel.SentenceLabel(sentence)) : Loc.T("Innocent - Released");

        public string RulingText() => RulingText(guilty, sentence);
    }
}
