using System;
using System.Collections.Generic;

namespace BeTheJudge
{
    public enum VerdictOutcome
    {
        Correct,            // right verdict, right sentence (or innocent and released)
        Partial,            // right verdict, wrong sentence
        WrongfulConviction, // punished an innocent person
        WrongfulAcquittal,  // released a guilty person
        LawfulRelease,      // released a guilty person because the only proof was illegal
        WrongCharge         // guilty, but convicted under a different article than the crime actually proven
    }

    /// <summary>One labelled reputation change ("Right verdict  +11"). Text is built in the current language.</summary>
    public readonly struct ScoreLine
    {
        public readonly string EnglishKey;   // UI string key, may contain {0}
        public readonly Func<string> Arg;    // optional {0}, resolved in the current language
        public readonly int Points;

        public ScoreLine(string englishKey, int points, Func<string> arg = null)
        {
            EnglishKey = englishKey;
            Points = points;
            Arg = arg;
        }

        public string Text
        {
            get
            {
                string label = Arg != null ? Loc.F(EnglishKey, Arg()) : Loc.T(EnglishKey);
                return $"{label}   {(Points >= 0 ? "+" : "")}{Points}";
            }
        }
    }

    /// <summary>
    /// What VerdictJudge decided about one ruling. Holds data only; every text is built on demand,
    /// so switching language on any screen updates it.
    /// </summary>
    public class VerdictResult
    {
        public CaseModel caseModel;
        public VerdictOutcome outcome;
        public bool reliedOnIllegalEvidence;
        public readonly List<ScoreLine> breakdown = new();

        public int ReputationDelta
        {
            get
            {
                int sum = 0;
                foreach (var l in breakdown) sum += l.Points;
                return sum;
            }
        }

        /// <summary>Guilty/innocent matched the truth (sentence may still be off).</summary>
        public bool TruthMatched => outcome is VerdictOutcome.Correct or VerdictOutcome.Partial;

        public bool IsWrong => outcome is VerdictOutcome.WrongfulConviction or VerdictOutcome.WrongfulAcquittal;

        public string Title => TitleFor(outcome);

        public string Headline => HeadlineFor(caseModel, outcome, reliedOnIllegalEvidence);

        public string TruthReveal => caseModel.TruthReveal;

        public static string TitleFor(VerdictOutcome o) => Loc.T(o switch
        {
            VerdictOutcome.Correct => "Justice served",
            VerdictOutcome.Partial => "Right verdict, wrong sentence",
            VerdictOutcome.WrongfulConviction => "Wrong call: you punished an innocent person",
            VerdictOutcome.WrongfulAcquittal => "Wrong call: you let a guilty person go",
            VerdictOutcome.LawfulRelease => "By the book, but they did it",
            VerdictOutcome.WrongCharge => "Guilty, but of the wrong crime",
            _ => ""
        });

        public static string HeadlineFor(CaseModel c, VerdictOutcome o, bool appeal) =>
            appeal ? Loc.F("Appeal filed: {0}'s conviction used illegal evidence", c.DefendantName) : c.Headline(o);
    }
}
