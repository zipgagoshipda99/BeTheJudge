using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace BeTheJudge.Tests
{
    /// <summary>The law clerk's three-step hints, paid for with court time.</summary>
    public class ClerkTests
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

        CaseModel OpenCase(string name)
        {
            while (gm.CurrentCase == null || gm.CurrentCase.name != name)
            {
                if (gm.State == GameState.CaseSummary || gm.State == GameState.Docket) gm.OpenNextCase();
                if (gm.State == GameState.Hearing) gm.FinishHearing();
                if (gm.CurrentCase.name != name) BenchPlayer.Judge(gm, perfect: true);
            }
            if (gm.State == GameState.Hearing) gm.FinishHearing();
            return gm.CurrentCase;
        }

        string FactText(CaseModel c, string id) => c.FindFact(id).Value.Text;
        string DocTitle(CaseModel c, string factId) => c.FindFact(factId).Value.Document.Title;

        [Test]
        public void Hints_GoFromTheIssue_ToWhereToLook_ToTheAnswer_InnocentCase()
        {
            var c = OpenCase("Day1_Case1");
            var took = book.Find("c12").elements.First(e => e.id == "c12.took");
            StringAssert.Contains(took.Text, ClerkAdvisor.Hint(c, book, 1), "step 1 names the element in dispute");
            StringAssert.DoesNotContain(FactText(c, "cam.logo"), ClerkAdvisor.Hint(c, book, 1), "step 1 doesn't give the answer");
            StringAssert.Contains(DocTitle(c, "cam.logo"), ClerkAdvisor.Hint(c, book, 2), "step 2 points to the document");
            StringAssert.Contains(FactText(c, "cam.logo"), ClerkAdvisor.Hint(c, book, 3), "step 3 shows the deciding fact");
        }

        [Test]
        public void Hints_ForAnOverCharge_PointAtTheMissingElement_ThenTheLesserCrime()
        {
            var c = OpenCase("Day1_Case3");
            var violence = book.Find("c13").elements.First(e => e.concept == "violence");
            StringAssert.Contains(violence.Text, ClerkAdvisor.Hint(c, book, 1));
            string answer = ClerkAdvisor.Hint(c, book, 3);
            StringAssert.Contains(book.Find("c12").Title, answer);
            StringAssert.Contains(FactText(c, c.refutingFactIds[0]), answer);
        }

        [Test]
        public void Hints_ForAFalseDefence_NameTheDefence_ThenTheFactAgainstIt()
        {
            var c = OpenCase("Day2_Case1");
            StringAssert.Contains(book.Find("d5").Title, ClerkAdvisor.Hint(c, book, 1));
            Assert.IsNotEmpty(c.refutingFactIds, "the false self-defence claim needs facts that refute it");
            StringAssert.Contains(FactText(c, c.refutingFactIds[0]), ClerkAdvisor.Hint(c, book, 3));
        }

        [Test]
        public void EveryJudgedCase_HasAllThreeHints_InBothLanguages()
        {
            foreach (var c in TestUtil.RealCases().Where(c => c.UsesJudgment))
                foreach (var lang in new[] { Language.EN, Language.KR })
                {
                    Loc.Set(lang);
                    for (int step = 1; step <= ClerkAdvisor.MaxSteps; step++)
                    {
                        string hint = ClerkAdvisor.Hint(c, book, step);
                        Assert.IsFalse(string.IsNullOrEmpty(hint), $"{c.name} step {step} ({lang})");
                        if (lang == Language.KR)
                            Assert.IsTrue(Regex.IsMatch(hint, "[가-힣]"), $"{c.name} step {step} has no Korean: {hint}");
                    }
                }
        }

        [Test]
        public void AskingTheClerk_FirstStepIsFree_TheNextTwoCostCourtTime()
        {
            OpenCase("Day1_Case1");
            int time = gm.Day.CourtTimeLeft;

            Assert.AreEqual(1, gm.NextClerkStep);
            Assert.IsTrue(gm.AskClerk());
            Assert.AreEqual(time, gm.Day.CourtTimeLeft, "step 1 is free");
            Assert.IsTrue(gm.AskClerk());
            Assert.AreEqual(time - 1, gm.Day.CourtTimeLeft);
            Assert.IsTrue(gm.AskClerk());
            Assert.AreEqual(time - 2, gm.Day.CourtTimeLeft);

            Assert.IsFalse(gm.CanAskClerk, "three steps per case");
            Assert.IsFalse(gm.AskClerk());
            Assert.AreEqual(time - 2, gm.Day.CourtTimeLeft);
        }

        [Test]
        public void WithoutCourtTime_OnlyTheFreeStepIsAvailable()
        {
            OpenCase("Day1_Case1");
            while (gm.Day.TrySpendCourtTime()) { }
            Assert.IsTrue(gm.AskClerk(), "step 1 needs no court time");
            Assert.IsFalse(gm.CanAskClerk);
            Assert.IsFalse(gm.AskClerk());
            Assert.AreEqual(2, gm.NextClerkStep);
        }

        [Test]
        public void ClerkCheck_CountsWeakCitationsOnly_OncePerCase_ForOneCourtTime()
        {
            var c = OpenCase("Day1_Case1");
            BenchPlayer.Collect(gm, "own.mine");
            string line = c.documents[0].LineId(0);
            BenchPlayer.Collect(gm, line);
            gm.EditDraft(d => { d.AnswerProven("c12.owned", "own.mine"); d.AnswerProven("c12.took", line); });
            int time = gm.Day.CourtTimeLeft;

            Assert.IsTrue(gm.CanAskReview);
            Assert.AreEqual(1, gm.AskReview(), "own.mine proves ownership; the other citation proves nothing");
            Assert.AreEqual(time - ClerkAdvisor.ReviewCost, gm.Day.CourtTimeLeft);
            Assert.IsFalse(gm.CanAskReview, "once per case");
            Assert.IsNull(gm.AskReview());
            Assert.AreEqual(1, gm.CurrentSession.ReviewResult);
        }

        [Test]
        public void ClerkCheck_OnTheOverCharge_FlagsOnlyTheUnprovableCondition()
        {
            var c = OpenCase("Day1_Case3");
            var d = gm.CurrentSession.Draft;
            d.Cite("c13.owned", "clerk.money");
            d.Cite("c13.violence", "clerk.knife");
            d.Cite("c13.took", "cctv.grab");
            Assert.AreEqual(1, ClerkAdvisor.WeakCitations(c, d, book), "only 'violence or threats' has no real proof");
        }

        [Test]
        public void TheAnswerStep_CostsReputation_InTheDaySummary()
        {
            OpenCase("Day1_Case1");
            for (int i = 0; i < 3; i++) gm.AskClerk();
            BenchPlayer.Judge(gm, perfect: true);
            Assert.IsTrue(gm.LastRecord.Result.breakdown.Any(l =>
                l.EnglishKey == "Asked the clerk for the answer" && l.Points == -ClerkAdvisor.AnswerReputationCost));

            gm.OpenNextCase();
            gm.FinishHearing();
            gm.AskClerk();
            gm.AskClerk();
            BenchPlayer.Judge(gm, perfect: true);
            Assert.IsFalse(gm.LastRecord.Result.breakdown.Any(l => l.EnglishKey == "Asked the clerk for the answer"),
                "only the answer step costs reputation");
        }
    }
}
