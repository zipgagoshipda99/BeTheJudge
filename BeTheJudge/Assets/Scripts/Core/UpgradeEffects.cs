namespace BeTheJudge
{
    /// <summary>
    /// Everything an upgrade does, in one place: numbers, names and descriptions.
    /// Other classes ask this class instead of reading upgrade levels themselves.
    /// </summary>
    public static class UpgradeEffects
    {
        public static readonly UpgradeType[] All =
        {
            UpgradeType.EvidenceAnalysis, UpgradeType.SentencingDiscretion, UpgradeType.ReputationRecovery
        };

        // ---- Evidence analysis ----
        public static int CourtTimeBonus(SaveData run) => run.analysisLevel;

        // ---- Sentencing discretion ----
        public static bool ShowsBackground(SaveData run) => run.sentencingLevel > 0;
        public static int OffByOneSentenceScore(SaveData run) => run.sentencingLevel > 0 ? 1 : 0;

        // ---- Reputation recovery ----
        public static int RightVerdictBonus(SaveData run) => 1 * run.recoveryLevel;
        public static int MorningBonus(SaveData run) => 2 * run.recoveryLevel;

        public static string Title(UpgradeType t) => Loc.T(t switch
        {
            UpgradeType.EvidenceAnalysis => "Evidence analysis up",
            UpgradeType.SentencingDiscretion => "Sentencing discretion up",
            UpgradeType.ReputationRecovery => "Reputation recovery up",
            _ => ""
        });

        public static string Description(UpgradeType t) => Loc.T(t switch
        {
            UpgradeType.EvidenceAnalysis => "+1 court time every day.\nOne more paid hint or check from the clerk.",
            UpgradeType.SentencingDiscretion => "See each defendant's background when sentencing.\nA sentence that is only a bit off now gives +1.",
            UpgradeType.ReputationRecovery => "+1 reputation on every right verdict.\n+2 reputation every morning.",
            _ => ""
        });
    }
}
