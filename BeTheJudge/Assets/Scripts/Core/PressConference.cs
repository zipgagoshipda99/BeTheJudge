namespace BeTheJudge
{
    /// <summary>How the judge answers a reporter.</summary>
    public enum PressStance
    {
        ExplainReasoning, // safe: small gain if right, small loss if wrong
        StandFirm,        // a bet on being right
        NoComment         // reporters dislike it: always a small loss
    }

    /// <summary>
    /// Press conference rules and texts. Scores are only known once the truth is out (Day Summary),
    /// so the player answers without knowing whether their verdict was right.
    /// </summary>
    public static class PressRules
    {
        const int StandFirmRight = 2, StandFirmWrong = -12;
        const int ExplainRight = 1, ExplainWrong = -4;
        const int ExplainLawful = 2, StandFirmLawful = 1;
        const int NoCommentScore = -2;

        public static readonly PressStance[] Stances = { PressStance.ExplainReasoning, PressStance.StandFirm, PressStance.NoComment };

        static readonly string[] Reporters =
        {
            "Dana Cole, City Herald",
            "Min-jun Park, Channel 9 News",
            "Rita Alvarez, The Daily Ledger"
        };

        public static ScoreLine Score(PressStance stance, VerdictResult r)
        {
            if (stance == PressStance.NoComment)
                return new ScoreLine("Dodged the question", NoCommentScore);

            if (r.outcome == VerdictOutcome.LawfulRelease)
                return stance == PressStance.ExplainReasoning
                    ? new ScoreLine("Explained why the law came first", ExplainLawful)
                    : new ScoreLine("Stood firm on a lawful release", StandFirmLawful);

            bool right = r.TruthMatched;
            return stance == PressStance.StandFirm
                ? new ScoreLine(right ? "Stood firm on a right call" : "Stood firm on a wrong call", right ? StandFirmRight : StandFirmWrong)
                : new ScoreLine(right ? "Explained a right call" : "Explained a wrong call", right ? ExplainRight : ExplainWrong);
        }

        public static string Reporter(int index) => Loc.T(Reporters[index % Reporters.Length]);

        public static string Label(PressStance s) => Loc.T(s switch
        {
            PressStance.ExplainReasoning => "Explain your reasoning",
            PressStance.StandFirm => "Stand firm",
            _ => "No comment"
        });

        public static string Line(PressStance s) => Loc.T(s switch
        {
            PressStance.ExplainReasoning => "I ruled on the evidence the court could use. If new facts come out, the system can correct me.",
            PressStance.StandFirm => "I made the right call, and I stand by it 100%.",
            _ => "I can't comment on individual cases."
        });

        /// <summary>Plain-language risk of each answer. Shown openly: the choice is a bet, not a guessing game.</summary>
        public static string Risk(PressStance s) => Loc.T(s switch
        {
            PressStance.ExplainReasoning => "Safe either way. Small gain or small loss.",
            PressStance.StandFirm => "A bet: big gain if you were right, big loss if you were wrong.",
            _ => "Reporters hate it. Always a small loss."
        });
    }
}
