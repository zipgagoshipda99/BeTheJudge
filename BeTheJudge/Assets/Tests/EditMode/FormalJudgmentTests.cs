using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace BeTheJudge.Tests
{
    /// <summary>The judgment written out in court style after the gavel (Case Summary).</summary>
    public class FormalJudgmentTests
    {
        GameObject go;
        GameManager gm;
        LawBook book;

        [SetUp]
        public void SetUp()
        {
            TestUtil.UseTestPrefs();
            Loc.Set(Language.EN);
            book = TestUtil.RealLawBook();
            go = new GameObject("TestGame");
            gm = go.AddComponent<GameManager>();
            gm.InitForTests(TestUtil.RealCases(), book);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(go);
            TestUtil.Cleanup();
        }

        void JudgeUntil(string name)
        {
            Driver.OpenCase(gm, name);
            BenchPlayer.Judge(gm, perfect: true);
        }

        [Test]
        public void Acquittal_ReadsLikeACourtJudgment()
        {
            JudgeUntil("Day1_Case1");
            var rec = gm.LastRecord;
            var j = FormalJudgment.Write(rec.Case, rec.Draft, book);
            Assert.AreEqual(Loc.T("The defendant is not guilty."), j.Order);
            string reasons = string.Join("\n", j.Reasons);
            StringAssert.Contains(rec.Draft.ArticleLine, reasons);
            StringAssert.Contains(book.Find("c12").elements[1].Text, reasons);
            StringAssert.Contains(rec.Case.FindFact(rec.Case.refutingFactIds[0]).Value.Text, reasons, "the contrary evidence is quoted");
            StringAssert.Contains(Loc.T("Not every condition of the crime was proven, so the defendant is acquitted."), reasons);
        }

        [Test]
        public void Conviction_WithARejectedDefence_SaysWhy()
        {
            JudgeUntil("Day2_Case1");
            var rec = gm.LastRecord;
            var j = FormalJudgment.Write(rec.Case, rec.Draft, book);
            Assert.AreEqual(Loc.F("The defendant is sentenced to: {0}.", CaseModel.SentenceLabel(rec.Case.correctSentence)), j.Order);
            string reasons = string.Join("\n", j.Reasons);
            StringAssert.Contains(Loc.F("Defence raised - {0}: rejected.", book.Find("d5").Title), reasons);
            StringAssert.Contains(rec.Case.FindFact(rec.Case.refutingFactIds[0]).Value.Text, reasons);
        }

        [Test]
        public void ReviewMemo_ForAWrongfulConviction_QuotesTheContraryEvidence()
        {
            gm.OpenNextCase();
            gm.FinishHearing();
            var c = gm.CurrentCase;
            BenchPlayer.Judge(gm, perfect: false);   // convicts Tom
            var rec = gm.LastRecord;
            Assert.AreEqual(VerdictOutcome.WrongfulConviction, rec.Result.outcome);
            string memo = string.Join("\n", gm.MemoFor(rec));
            StringAssert.Contains(book.Find("c12").elements[1].Text, memo, "names the condition that was never proven");
            StringAssert.Contains(c.FindFact(c.refutingFactIds[0]).Value.Text, memo, "quotes the fact that should have been cited");
        }

        [Test]
        public void ReviewMemo_ForAnOverCharge_NamesTheMissingCondition()
        {
            JudgeUntil("Day2_Case1");
            gm.OpenNextCase();
            gm.FinishHearing();
            // Keeps the robbery charge and convicts on the clerk's word.
            foreach (var id in new[] { "clerk.money", "clerk.knife", "cctv.grab" }) BenchPlayer.Collect(gm, id);
            gm.EditDraft(d => { d.Cite("c13.owned", "clerk.money"); d.Cite("c13.violence", "clerk.knife"); d.Cite("c13.took", "cctv.grab"); d.SetSentence(SentenceTier.Prison); });
            gm.DeliverJudgment();
            var rec = gm.LastRecord;
            Assert.AreEqual(VerdictOutcome.WrongCharge, rec.Result.outcome);
            string memo = string.Join("\n", gm.MemoFor(rec));
            StringAssert.Contains(book.Find("c12").Title, memo);
            StringAssert.Contains(book.Find("c13").elements.First(e => e.concept == "violence").Text, memo);
        }

        [Test]
        public void ReviewMemo_ForAPerfectJudgment_FindsNothing()
        {
            JudgeUntil("Day1_Case1");
            Assert.AreEqual(Loc.T("No problems found in your reasoning."), gm.MemoFor(gm.LastRecord).Single());
        }

        [Test]
        public void Probation_GivesBackHalfThePenalty_OnDayOneOnly()
        {
            gm.OpenNextCase();
            gm.FinishHearing();
            BenchPlayer.Judge(gm, perfect: false);
            var r = gm.LastRecord.Result;
            int penalty = r.breakdown.Where(l => l.Points < 0).Sum(l => l.Points);
            Assert.IsTrue(r.breakdown.Any(l => l.EnglishKey == "Probation: half the penalty" && l.Points == -penalty / 2));
            Assert.IsTrue(gm.ShowMemoAfterEachCase, "day 1 shows the memo after each case");
        }

        [Test]
        public void Rulings_ComeBackAsFollowUps_TwoDaysLater()
        {
            gm.OpenNextCase();
            gm.FinishHearing();
            var tom = gm.CurrentCase;
            BenchPlayer.Judge(gm, perfect: false);   // convicts innocent Tom
            int day = gm.Run.day;
            CollectionAssert.IsEmpty(gm.Chronicle.FollowUpsForDay(day + 1), "nothing the next morning");
            CollectionAssert.Contains(gm.Chronicle.FollowUpsForDay(day + Chronicle.FollowUpDelay), tom.FollowUp(true));
            CollectionAssert.Contains(gm.Chronicle.FollowUpsAfter(day), tom.FollowUp(true), "shown at the end if the run stops first");
        }

        [Test]
        public void EveryJudgedCase_WritesInBothLanguages()
        {
            JudgeUntil("Day1_Case3");
            foreach (var lang in new[] { Language.EN, Language.KR })
            {
                Loc.Set(lang);
                var rec = gm.LastRecord;
                var j = FormalJudgment.Write(rec.Case, rec.Draft, book);
                Assert.IsNotEmpty(j.Order);
                Assert.IsTrue(j.Reasons.Count >= 3);
            }
        }
    }
}
