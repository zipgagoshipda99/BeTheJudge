using NUnit.Framework;

namespace BeTheJudge.Tests
{
    /// <summary>Scoring rules: VerdictJudge, PressRules, CaseSession.</summary>
    public class RulesTests
    {
        SaveData run;

        [SetUp] public void SetUp() { TestUtil.UseTestPrefs(); run = new SaveData(); }
        [TearDown] public void TearDown() => TestUtil.Cleanup();

        static JudgeDecision Guilty(SentenceTier s) => new() { guilty = true, sentence = s };
        static JudgeDecision Innocent() => new() { guilty = false };

        [Test]
        public void InnocentReleased_IsCorrect()
        {
            var r = VerdictJudge.Evaluate(TestUtil.MakeCase(false), Innocent(), false, run);
            Assert.AreEqual(VerdictOutcome.Correct, r.outcome);
            Assert.Greater(r.ReputationDelta, 0);
        }

        [Test]
        public void GuiltyWithRightSentence_GetsSentenceBonus()
        {
            var c = TestUtil.MakeCase(true, SentenceTier.Probation);
            var right = VerdictJudge.Evaluate(c, Guilty(SentenceTier.Probation), false, run);
            var offByOne = VerdictJudge.Evaluate(c, Guilty(SentenceTier.Fine), false, run);
            Assert.AreEqual(VerdictOutcome.Correct, right.outcome);
            Assert.AreEqual(VerdictOutcome.Partial, offByOne.outcome);
            Assert.Greater(right.ReputationDelta, offByOne.ReputationDelta);
        }

        [Test]
        public void WrongfulConviction_HarsherSentenceCostsMore()
        {
            var c = TestUtil.MakeCase(false);
            var fine = VerdictJudge.Evaluate(c, Guilty(SentenceTier.Fine), false, run);
            var prison = VerdictJudge.Evaluate(c, Guilty(SentenceTier.Prison), false, run);
            Assert.AreEqual(VerdictOutcome.WrongfulConviction, prison.outcome);
            Assert.Less(prison.ReputationDelta, fine.ReputationDelta);
            Assert.Less(fine.ReputationDelta, 0);
        }

        [Test]
        public void ReleaseWhenOnlyProofIsIllegal_IsLawfulRelease()
        {
            var c = TestUtil.MakeCase(true, SentenceTier.Prison, illegalEvidence: true, needsIllegal: true);
            var r = VerdictJudge.Evaluate(c, Innocent(), illegalEvidenceAdmitted: false, run);
            Assert.AreEqual(VerdictOutcome.LawfulRelease, r.outcome);
            Assert.Greater(r.ReputationDelta, 0);
        }

        [Test]
        public void ConvictionUsingIllegalEvidence_IsPenalizedAndAppealed()
        {
            var c = TestUtil.MakeCase(true, SentenceTier.Prison, illegalEvidence: true, needsIllegal: true);
            var clean = VerdictJudge.Evaluate(TestUtil.MakeCase(true, SentenceTier.Prison), Guilty(SentenceTier.Prison), false, run);
            var tainted = VerdictJudge.Evaluate(c, Guilty(SentenceTier.Prison), illegalEvidenceAdmitted: true, run);
            Assert.IsTrue(tainted.reliedOnIllegalEvidence);
            Assert.Less(tainted.ReputationDelta, clean.ReputationDelta);
        }

        [Test]
        public void RecoveryUpgrade_AddsBonusOnlyToRightCalls()
        {
            run.recoveryLevel = 1;
            var right = VerdictJudge.Evaluate(TestUtil.MakeCase(false), Innocent(), false, run);
            var wrong = VerdictJudge.Evaluate(TestUtil.MakeCase(false), Guilty(SentenceTier.Fine), false, run);
            Assert.IsTrue(right.breakdown.Exists(l => l.EnglishKey == "Good press (upgrade)"));
            Assert.IsFalse(wrong.breakdown.Exists(l => l.EnglishKey == "Good press (upgrade)"));
        }

        [Test]
        public void Press_StandFirmIsABet()
        {
            var right = VerdictJudge.Evaluate(TestUtil.MakeCase(false), Innocent(), false, run);
            var wrong = VerdictJudge.Evaluate(TestUtil.MakeCase(false), Guilty(SentenceTier.Fine), false, run);
            int firmRight = PressRules.Score(PressStance.StandFirm, right).Points;
            int firmWrong = PressRules.Score(PressStance.StandFirm, wrong).Points;
            int explainRight = PressRules.Score(PressStance.ExplainReasoning, right).Points;
            int explainWrong = PressRules.Score(PressStance.ExplainReasoning, wrong).Points;

            Assert.Greater(firmRight, explainRight, "standing firm pays more when right");
            Assert.Less(firmWrong, explainWrong, "standing firm costs more when wrong");
            Assert.Less(PressRules.Score(PressStance.NoComment, right).Points, 0, "no comment always costs a little");
        }

        [Test]
        public void Press_ExplainingALawfulReleaseIsBest()
        {
            var c = TestUtil.MakeCase(true, illegalEvidence: true, needsIllegal: true);
            var r = VerdictJudge.Evaluate(c, Innocent(), false, run);
            Assert.Greater(PressRules.Score(PressStance.ExplainReasoning, r).Points,
                           PressRules.Score(PressStance.StandFirm, r).Points);
        }

        [Test]
        public void CaseSession_IllegalEvidenceMustBeAllowedBeforeExamining()
        {
            var s = new CaseSession(TestUtil.MakeCase(true, illegalEvidence: true));
            Assert.IsFalse(s.CanExamine(1));
            Assert.IsFalse(s.AllIllegalEvidenceRuled);

            s.RuleIllegalEvidence(1, admit: true);
            Assert.IsTrue(s.CanExamine(1));
            Assert.IsTrue(s.AllIllegalEvidenceRuled);
            Assert.IsTrue(s.AnyIllegalAdmitted);
        }

        [Test]
        public void DaySession_ExamineIsFree_CourtTimeIsOnlyForTheClerk()
        {
            var day = new DaySession(1, new[] { TestUtil.MakeCase(false) }, courtTime: 1, reputationAtStart: 50);
            day.StartNextCase();
            Assert.IsTrue(day.TryExamine(0));
            Assert.IsFalse(day.TryExamine(0), "already examined");
            Assert.AreEqual(1, day.CourtTimeLeft, "examining evidence costs nothing");

            Assert.IsTrue(day.TrySpendCourtTime());
            Assert.AreEqual(0, day.CourtTimeLeft);
            Assert.IsFalse(day.TrySpendCourtTime(), "nothing left to spend");
        }
    }
}
