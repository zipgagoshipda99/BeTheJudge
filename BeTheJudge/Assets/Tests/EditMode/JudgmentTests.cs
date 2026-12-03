using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace BeTheJudge.Tests
{
    /// <summary>Law book, judgment draft rules, the answer-key checker, and the slice's case data.</summary>
    public class JudgmentTests
    {
        GameObject go;
        GameManager gm;
        LawBook book;

        [SetUp]
        public void SetUp()
        {
            TestUtil.UseTestPrefs();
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
                Assert.IsTrue(gm.Day.HasNextCase, "case not found today: " + name);
                gm.OpenNextCase();
                gm.FinishHearing();
            }
            return gm.CurrentCase;
        }

        // ---------------- Draft rules ----------------

        [Test]
        public void Draft_IsIncomplete_UntilEveryElementIsCitedAndASentenceChosen()
        {
            var theft = book.Find("c12");
            var d = new JudgmentDraft();
            Assert.AreEqual(DraftVerdict.Incomplete, d.Evaluate(book), "no charge yet");

            d.Begin(theft);
            foreach (var e in theft.elements) d.Cite(e.id, "x");
            Assert.AreEqual(DraftVerdict.Incomplete, d.Evaluate(book), "no sentence yet");

            d.SetSentence(SentenceTier.Fine);
            Assert.AreEqual(DraftVerdict.Guilty, d.Evaluate(book));

            d.SetUnproven(theft.elements[1].id, true);
            Assert.AreEqual(DraftVerdict.NotGuiltyNoProof, d.Evaluate(book), "one unproven element means acquittal");
        }

        [Test]
        public void Draft_TwoAnswers_ReplaceEachOther()
        {
            var theft = book.Find("c12");
            var took = theft.elements[1].id;
            var d = new JudgmentDraft();
            d.Begin(theft);

            d.AnswerProven(took, "f1");
            Assert.AreEqual("f1", d.CitedFact(took));
            Assert.IsFalse(d.IsUnproven(took));

            d.AnswerUnproven(took);
            Assert.IsTrue(d.IsUnproven(took));
            Assert.IsNull(d.CitedFact(took), "the supporting fact can't stay as if it contradicted the charge");

            d.Cite(took, "f2");   // contradicting evidence, cited under "not proven"
            Assert.IsTrue(d.IsUnproven(took));
            Assert.AreEqual("f2", d.CitedFact(took));

            d.AnswerProven(took, "f1");
            Assert.IsFalse(d.IsUnproven(took), "choosing a supporting fact switches the answer to proven");
            Assert.AreEqual("f1", d.CitedFact(took));
        }

        [Test]
        public void Draft_JustificationWithAllElementsCited_Acquits()
        {
            var d = new JudgmentDraft();
            d.Begin(book.Find("c21"));
            var selfDefence = book.Find("d5");
            d.ApplyStatute(selfDefence);
            foreach (var e in selfDefence.elements) d.Cite(e.id, "x");
            Assert.AreEqual(DraftVerdict.NotGuiltyJustified, d.Evaluate(book));

            d.RemoveJustification();
            Assert.AreEqual(DraftVerdict.Incomplete, d.Evaluate(book));
        }

        [Test]
        public void RaisedDefence_IsOnTheJudgmentFromTheStart_AndMustBeRuledOn()
        {
            var d = new JudgmentDraft();
            var injury = book.Find("c21");
            d.Begin(injury, book.Find("d5"));
            Assert.AreEqual("d5", d.JustificationId, "the defence's claim is on the paper from the start");
            foreach (var e in injury.elements) d.Cite(e.id, "x");
            d.SetSentence(SentenceTier.Probation);
            Assert.AreEqual(DraftVerdict.Incomplete, d.Evaluate(book), "the claim can't be ignored");

            d.RemoveJustification();
            Assert.AreEqual("d5", d.JustificationId, "a raised defence can't be taken off the paper");

            d.AnswerUnproven("d5.attack");
            Assert.AreEqual(DraftVerdict.Guilty, d.Evaluate(book), "rejecting the defence lets the conviction stand");
        }

        [Test]
        public void RaisedDefence_AllConditionsShown_Acquits_AndAnUnprovenChargeWinsAnyway()
        {
            var d = new JudgmentDraft();
            d.Begin(book.Find("c21"), book.Find("d5"));
            foreach (var e in book.Find("d5").elements) d.AnswerProven(e.id, "x");
            Assert.AreEqual(DraftVerdict.NotGuiltyJustified, d.Evaluate(book));

            var e2 = new JudgmentDraft();
            e2.Begin(book.Find("c21"), book.Find("d5"));
            e2.AnswerUnproven("c21.injured");
            Assert.AreEqual(DraftVerdict.NotGuiltyNoProof, e2.Evaluate(book), "if the charge isn't proven the defence doesn't matter");
        }

        [Test]
        public void OpeningDerek_PutsSelfDefenceOnThePaper_AndRefutingItScores()
        {
            OpenCase("Day2_Case1");
            Assert.AreEqual("d5", gm.CurrentSession.Draft.JustificationId);
            BenchPlayer.Judge(gm, perfect: true);
            var r = gm.LastRecord.Result;
            Assert.AreEqual(VerdictOutcome.Correct, r.outcome);
            Assert.IsTrue(r.breakdown.Any(l => l.EnglishKey == "Cited the evidence against the defence" && l.Points > 0));
        }

        [Test]
        public void SentenceOutsideTheArticlesRange_CantBeChosen()
        {
            var robbery = book.Find("c13");
            Assert.IsFalse(robbery.Allows(SentenceTier.Fine), "robbery: 3 years or more in prison");
            Assert.IsTrue(robbery.Allows(SentenceTier.Prison));
            Assert.IsTrue(book.Find("c12").Allows(SentenceTier.Fine));

            var d = new JudgmentDraft();
            d.Begin(robbery);
            d.SetSentence(SentenceTier.Fine);
            Assert.IsNull(d.Sentence);
            d.SetSentence(SentenceTier.Prison);
            Assert.AreEqual(SentenceTier.Prison, d.Sentence);
            d.ReduceTo(book.Find("c12"));
            Assert.AreEqual(SentenceTier.Prison, d.Sentence, "still allowed for theft");
        }

        [Test]
        public void BackingEveryRealFactor_RecommendsTheRightSentence_InEveryCase()
        {
            foreach (var c in TestUtil.RealCases().Where(c => c.UsesJudgment && c.truthIsGuilt))
            {
                Assert.IsNotEmpty(c.factorProofs, c.name + " needs sentencing factors in its file");
                foreach (var p in c.factorProofs)
                    foreach (var id in p.factIds) Assert.IsTrue(c.FindFact(id).HasValue, $"{c.name}: unknown factor fact {id}");
                var rec = SentencingFactors.Recommend(book.Find(c.CorrectStatuteId), c.factorProofs.Select(p => p.factor));
                Assert.AreEqual(c.correctSentence, rec, c.name);
            }
        }

        [Test]
        public void SentencingFactors_RealOnesScore_InventedOnesCost()
        {
            OpenCase("Day1_Case3");
            BenchPlayer.Collect(gm, "rec.none");
            gm.EditDraft(d =>
            {
                d.CiteFactor(SentencingFactor.FirstOffense, "rec.none");
                d.CiteFactor(SentencingFactor.Weapon, "rec.none");
            });
            BenchPlayer.Judge(gm, perfect: true);
            var r = gm.LastRecord.Result;
            Assert.IsTrue(r.breakdown.Any(l => l.EnglishKey == "Backed a sentencing factor: {0}" && l.Points > 0));
            Assert.IsTrue(r.breakdown.Any(l => l.EnglishKey == "Unsupported sentencing factor: {0}" && l.Points < 0));
        }

        [Test]
        public void ProcedureRules_CannotBeApplied()
        {
            var d = new JudgmentDraft();
            d.Begin(book.Find("c12"));
            d.ApplyStatute(book.Find("r30"));
            Assert.AreEqual("c12", d.OffenseId);
            Assert.IsNull(d.JustificationId);
        }

        // ---------------- Lesser-included offenses ----------------

        [Test]
        public void Draft_Begin_AppliesTheCharge()
        {
            var d = new JudgmentDraft();
            d.Begin(book.Find("c13"));
            Assert.AreEqual("c13", d.OffenseId);
            Assert.AreEqual("c13", d.ChargeId);
            Assert.IsFalse(d.IsReduced);
        }

        [Test]
        public void CanReduceTo_OnlyLesserIncluded()
        {
            var d = new JudgmentDraft();
            d.Begin(book.Find("c13"));
            Assert.IsTrue(d.CanReduceTo(book.Find("c12")), "robbery -> theft");
            Assert.IsTrue(d.CanReduceTo(book.Find("c13")), "back to the charge");
            Assert.IsFalse(d.CanReduceTo(book.Find("c20")), "unrelated crime");
            Assert.IsFalse(d.CanReduceTo(book.Find("d5")), "a defence is not an offense");

            d.Begin(book.Find("c12"));
            Assert.IsFalse(d.CanReduceTo(book.Find("c13")), "never heavier than the charge");
        }

        [Test]
        public void ReduceTo_KeepsCitationsOnSharedConcepts()
        {
            var d = new JudgmentDraft();
            d.Begin(book.Find("c13"));
            d.Cite("c13.owned", "f1");
            d.Cite("c13.violence", "f2");
            Assert.IsTrue(d.ReduceTo(book.Find("c12")));
            Assert.AreEqual("c12", d.OffenseId);
            Assert.IsTrue(d.IsReduced);
            Assert.AreEqual("f1", d.CitedFact("c12.owned"));
            Assert.IsNull(d.CitedFact("c13.violence"));
            Assert.IsNull(d.CitedFact("c12.took"));
        }

        [Test]
        public void ReduceTo_KeepsUnprovenOnSharedConcepts()
        {
            var d = new JudgmentDraft();
            d.Begin(book.Find("c13"));
            d.SetUnproven("c13.took", true);
            d.ReduceTo(book.Find("c12"));
            Assert.IsTrue(d.IsUnproven("c12.took"));
            Assert.AreEqual(DraftVerdict.NotGuiltyNoProof, d.Evaluate(book));
        }

        [Test]
        public void ReduceTo_ChargeAgain_IsAllowed()
        {
            var d = new JudgmentDraft();
            d.Begin(book.Find("c13"));
            d.ReduceTo(book.Find("c12"));
            Assert.IsTrue(d.ReduceTo(book.Find("c13")));
            Assert.AreEqual("c13", d.OffenseId);
            Assert.IsFalse(d.IsReduced);
        }

        [Test]
        public void ReduceTo_Unrelated_IsRefused()
        {
            var d = new JudgmentDraft();
            d.Begin(book.Find("c13"));
            Assert.IsFalse(d.ReduceTo(book.Find("c20")));
            Assert.AreEqual("c13", d.OffenseId);
        }

        [Test]
        public void ApplyStatute_IgnoresOffenses()
        {
            var d = new JudgmentDraft();
            d.Begin(book.Find("c12"));
            d.ApplyStatute(book.Find("c14"));
            Assert.AreEqual("c12", d.OffenseId);
        }

        [Test]
        public void LawBook_LesserIncludedPointToRealOffenses()
        {
            Assert.IsTrue(book.Find("c13").lesserIncludedIds.Contains("c12"));
            Assert.IsTrue(book.Find("c21").lesserIncludedIds.Contains("c20"));
            foreach (var s in book.statutes)
                foreach (var id in s.lesserIncludedIds)
                {
                    var lesser = book.Find(id);
                    Assert.IsNotNull(lesser, $"{s.id} lists unknown lesser crime {id}");
                    Assert.AreEqual(StatuteKind.Offense, lesser.kind);
                }
        }

        // ---------------- Facts and court screen ----------------

        [Test]
        public void CourtScreenFacts_NeedReview_WhichIsFree()
        {
            OpenCase("Day1_Case1");
            int time = gm.Day.CourtTimeLeft;
            gm.ToggleFact("cam.logo");
            Assert.IsFalse(gm.CurrentSession.IsCollected("cam.logo"), "photo must be on the court screen first");

            Assert.IsTrue(gm.ReviewDocument("cam"));
            Assert.AreEqual(time, gm.Day.CourtTimeLeft, "court time is only for asking the clerk");

            gm.ToggleFact("cam.logo");
            Assert.IsTrue(gm.CurrentSession.IsCollected("cam.logo"));
        }

        [Test]
        public void PuttingAFactBack_RemovesItFromTheJudgment()
        {
            OpenCase("Day1_Case1");
            gm.ToggleFact("own.mine");
            gm.EditDraft(d => d.Cite("c12.owned", "own.mine"));
            gm.ToggleFact("own.mine");
            Assert.IsNull(gm.CurrentSession.Draft.CitedFact("c12.owned"));
        }

        // ---------------- Charge applied on opening ----------------

        [Test]
        public void OpeningACase_AppliesTheCharge()
        {
            OpenCase("Day1_Case1");
            Assert.AreEqual("c12", gm.CurrentSession.Draft.OffenseId);
            Assert.AreEqual("c12", gm.CurrentSession.Draft.ChargeId);
        }

        [Test]
        public void OldFormatCase_HasNoChargeApplied()
        {
            // Day 2 starts with old-format cases (evidence cards, Trial state).
            int guard = 0;
            while (!(gm.Run.day == 2 && gm.State == GameState.Trial) && guard++ < 100)
            {
                switch (gm.State)
                {
                    case GameState.Docket: gm.OpenNextCase(); break;
                    case GameState.Hearing: gm.FinishHearing(); break;
                    case GameState.Bench: BenchPlayer.Judge(gm, perfect: true); break;
                    case GameState.CaseSummary: gm.ContinueAfterCaseSummary(); break;
                    case GameState.Press: gm.AnswerPress(PressStance.ExplainReasoning); break;
                    case GameState.DaySummary: gm.ContinueAfterDaySummary(); break;
                    case GameState.Upgrade: gm.ChooseUpgrade(gm.UpgradeChoices[0]); break;
                }
            }
            Assert.AreEqual(GameState.Trial, gm.State);
            Assert.IsFalse(gm.CurrentCase.UsesJudgment);
            Assert.IsNull(gm.CurrentSession.Draft.OffenseId);
        }

        [Test]
        public void OldFormatSession_NeverGetsADraftOffense()
        {
            var c = TestUtil.MakeCase(true);           // a case with evidence cards only (no documents)
            var session = new CaseSession(c);
            Assert.IsFalse(c.UsesJudgment);
            Assert.IsNull(session.Draft.OffenseId);
        }

        static CaseModel RobberyThatWasTheft()
        {
            var c = ScriptableObject.CreateInstance<CaseModel>();
            c.name = "TestRobbery";
            c.defendantName = "Test";
            c.truthIsGuilt = true;
            c.correctSentence = SentenceTier.Fine;
            c.severity = 2;
            c.chargeStatuteId = "c13";
            c.correctStatuteId = "c12";
            c.proofs.Add(new ElementProof { elementId = "c12.owned", factIds = { "f1" } });
            c.proofs.Add(new ElementProof { elementId = "c12.took", factIds = { "f2" } });
            c.proofs.Add(new ElementProof { elementId = "c12.intent", factIds = { "f3" } });
            return c;
        }

        [Test]
        public void Checker_HeavierThanProven_IsWrongCharge()
        {
            var c = RobberyThatWasTheft();
            var d = new JudgmentDraft();
            d.Begin(book.Find("c13"));
            d.Cite("c13.owned", "f1"); d.Cite("c13.violence", "x"); d.Cite("c13.took", "f2");
            d.SetSentence(SentenceTier.Prison);
            var r = JudgmentChecker.Evaluate(c, d, book, new SaveData());
            Assert.AreEqual(VerdictOutcome.WrongCharge, r.outcome);
            Assert.IsTrue(r.breakdown.Any(l => l.EnglishKey == "Convicted of a heavier crime than proven" && l.Points == -20));
            Assert.IsFalse(r.TruthMatched);
        }

        [Test]
        public void Checker_CorrectedCharge_GetsBonus()
        {
            var c = RobberyThatWasTheft();
            var d = new JudgmentDraft();
            d.Begin(book.Find("c13"));
            d.ReduceTo(book.Find("c12"));
            d.Cite("c12.owned", "f1"); d.Cite("c12.took", "f2"); d.Cite("c12.intent", "f3");
            d.SetSentence(SentenceTier.Fine);
            var r = JudgmentChecker.Evaluate(c, d, book, new SaveData());
            Assert.AreEqual(VerdictOutcome.Correct, r.outcome);
            Assert.IsTrue(r.breakdown.Any(l => l.EnglishKey == "Corrected the charge" && l.Points == 5));
        }

        // ---------------- Checker ----------------

        [Test]
        public void Tom_PinpointedAcquittal_EarnsReasoningPoints()
        {
            var c = OpenCase("Day1_Case1");
            BenchPlayer.Judge(gm, perfect: true);
            var result = gm.LastRecord.Result;
            Assert.AreEqual(VerdictOutcome.Correct, result.outcome);
            Assert.IsTrue(result.breakdown.Any(l => l.EnglishKey == "Pinpointed what could not be proven"));
            Assert.IsTrue(result.breakdown.Any(l => l.EnglishKey == "Cited the evidence that contradicts the charge"));
        }

        [Test]
        public void Tom_ConvictionOnTheGarageAlone_IsWrongful()
        {
            OpenCase("Day1_Case1");
            foreach (var id in new[] { "own.mine", "pol.garage", "ind.fact" }) gm.ToggleFact(id);
            gm.EditDraft(d =>
            {
                d.Cite("c12.owned", "own.mine");
                d.Cite("c12.took", "pol.garage");
                d.Cite("c12.intent", "ind.fact");
                d.SetSentence(SentenceTier.Fine);
            });
            gm.DeliverJudgment();
            Assert.AreEqual(VerdictOutcome.WrongfulConviction, gm.LastRecord.Result.outcome);
        }

        [Test]
        public void Derek_ReducedToAssault_IsALighterCrimeThanProven()
        {
            OpenCase("Day2_Case1");
            foreach (var id in new[] { "derek.first", "paul.argue" }) gm.ToggleFact(id);
            gm.EditDraft(d =>
            {
                d.AnswerUnproven("d5.attack");
                d.ReduceTo(book.Find("c20"));
                d.Cite("c20.force", "derek.first");
                d.Cite("c20.intent", "paul.argue");
                d.SetSentence(SentenceTier.Probation);
            });
            gm.DeliverJudgment();
            var r = gm.LastRecord.Result;
            Assert.AreEqual(VerdictOutcome.WrongCharge, r.outcome);
            Assert.IsTrue(r.breakdown.Any(l => l.EnglishKey == "Convicted of a lighter crime than proven" && l.Points == -8));
        }

        [Test]
        public void WrongCharge_EarnsNoRightVerdictPoints_AndLosesReputation()
        {
            // Heavier: robbery as charged, though only theft was proven.
            OpenCase("Day1_Case3");
            foreach (var id in new[] { "clerk.money", "clerk.knife" }) gm.ToggleFact(id);
            gm.ReviewDocument("cctv");
            gm.ToggleFact("cctv.grab");
            gm.EditDraft(d => { d.Cite("c13.owned", "clerk.money"); d.Cite("c13.violence", "clerk.knife"); d.Cite("c13.took", "cctv.grab"); d.SetSentence(SentenceTier.Prison); });
            gm.DeliverJudgment();
            var r = gm.LastRecord.Result;
            Assert.AreEqual(VerdictOutcome.WrongCharge, r.outcome);
            Assert.IsFalse(r.breakdown.Any(l => l.Points > 0 && l.EnglishKey != "Probation: half the penalty"),
                "no positive lines for a wrong charge: " + string.Join(", ", r.breakdown.Select(l => l.EnglishKey)));
            Assert.IsTrue(r.breakdown.Any(l => l.EnglishKey == "Convicted of a heavier crime than proven" && l.Points == -20));
            Assert.Less(r.ReputationDelta, 0, "still a loss, even on the probation day");
        }

        [Test]
        public void LighterWrongCharge_StillLosesReputation()
        {
            OpenCase("Day2_Case1");
            foreach (var id in new[] { "derek.first", "paul.argue" }) gm.ToggleFact(id);
            gm.EditDraft(d => { d.AnswerUnproven("d5.attack"); d.ReduceTo(book.Find("c20")); d.Cite("c20.force", "derek.first"); d.Cite("c20.intent", "paul.argue"); d.SetSentence(SentenceTier.Probation); });
            gm.DeliverJudgment();
            Assert.Less(gm.LastRecord.Result.ReputationDelta, 0);
        }

        [Test]
        public void Derek_WeakProofOnTheRightArticle_IsPenalized()
        {
            OpenCase("Day2_Case1");
            foreach (var id in new[] { "derek.first", "paul.argue", "med.note" }) gm.ToggleFact(id);
            gm.EditDraft(d =>
            {
                d.AnswerUnproven("d5.attack");
                d.Cite("c21.force", "derek.first");
                d.Cite("c21.injured", "med.note");
                d.Cite("c21.intent", "paul.argue");
                d.SetSentence(SentenceTier.Probation);
            });
            gm.DeliverJudgment();
            Assert.IsTrue(gm.LastRecord.Result.breakdown.Count(l => l.EnglishKey == "Weak proof for: {0}") >= 1);
        }

        [Test]
        public void Derek_AcceptingSelfDefence_IsAWrongfulAcquittal()
        {
            OpenCase("Day2_Case1");
            var selfDefence = book.Find("d5");
            foreach (var id in new[] { "derek.first", "mark.saw", "derek.sorry" }) gm.ToggleFact(id);
            gm.EditDraft(d =>
            {
                d.ApplyStatute(selfDefence);
                d.Cite("d5.attack", "derek.first");
                d.Cite("d5.defend", "mark.saw");
                d.Cite("d5.reasonable", "derek.sorry");
            });
            Assert.AreEqual(DraftVerdict.NotGuiltyJustified, gm.DraftVerdict);
            gm.DeliverJudgment();
            Assert.AreEqual(VerdictOutcome.WrongfulAcquittal, gm.LastRecord.Result.outcome);
        }

        // ---------------- The robbery that was a theft (Day1_Case3) ----------------

        [Test]
        public void Robbery_CorrectedToTheft_IsTheBestJudgment()
        {
            var c = OpenCase("Day1_Case3");
            Assert.AreEqual("c13", c.chargeStatuteId);
            Assert.AreEqual("c12", c.CorrectStatuteId);
            BenchPlayer.Judge(gm, perfect: true);
            var r = gm.LastRecord.Result;
            Assert.AreEqual(VerdictOutcome.Correct, r.outcome);
            Assert.IsTrue(r.breakdown.Any(l => l.EnglishKey == "Corrected the charge"));
        }

        [Test]
        public void Robbery_ConvictedAsCharged_IsWrongCharge()
        {
            OpenCase("Day1_Case3");
            foreach (var id in new[] { "clerk.money", "clerk.knife" }) gm.ToggleFact(id);
            gm.ReviewDocument("cctv");
            gm.ToggleFact("cctv.grab");
            gm.EditDraft(d =>
            {
                d.Cite("c13.owned", "clerk.money");
                d.Cite("c13.violence", "clerk.knife");
                d.Cite("c13.took", "cctv.grab");
                d.SetSentence(SentenceTier.Prison);
            });
            gm.DeliverJudgment();
            Assert.AreEqual(VerdictOutcome.WrongCharge, gm.LastRecord.Result.outcome);
        }

        // ---------------- Data integrity ----------------

        [Test]
        public void AnswerKeys_PointAtRealFactsAndElements()
        {
            foreach (var c in TestUtil.RealCases().Where(c => c.UsesJudgment))
            {
                var charge = book.Find(c.chargeStatuteId);
                Assert.IsNotNull(charge, $"{c.name}: unknown charge {c.chargeStatuteId}");
                Assert.AreEqual(StatuteKind.Offense, charge.kind);
                var correct = book.Find(c.CorrectStatuteId);
                Assert.IsNotNull(correct, $"{c.name}: unknown correct article {c.CorrectStatuteId}");
                Assert.IsTrue(correct.id == charge.id || charge.lesserIncludedIds.Contains(correct.id),
                    $"{c.name}: the proven crime must be the charge or a lesser crime it includes");
                if (!string.IsNullOrEmpty(c.defenseStatuteId)) Assert.IsNotNull(book.Find(c.defenseStatuteId));

                var factIds = c.AllFacts().Select(f => f.Id).ToList();
                CollectionAssert.AllItemsAreUnique(factIds, $"{c.name}: duplicate fact ids");
                foreach (var p in c.proofs)
                {
                    Assert.IsTrue(correct.elements.Any(e => e.id == p.elementId), $"{c.name}: {p.elementId} is not an element of {correct.id}");
                    foreach (var f in p.factIds) CollectionAssert.Contains(factIds, f, $"{c.name}: proof fact {f} missing");
                }
                foreach (var f in c.refutingFactIds) CollectionAssert.Contains(factIds, f, $"{c.name}: refuting fact {f} missing");

                if (c.truthIsGuilt)
                    foreach (var e in correct.elements)
                        Assert.IsTrue(c.proofs.Any(p => p.elementId == e.id && p.factIds.Count > 0), $"{c.name}: guilty but {e.id} has no proof");
                else
                    Assert.IsTrue(charge.elements.Any(e => e.id == c.unprovenElementId), $"{c.name}: innocent case needs an unproven element");
            }
        }

        [Test]
        public void LawBook_HasKoreanForEveryArticle()
        {
            foreach (var s in book.statutes)
            {
                Assert.IsNotEmpty(s.titleKr, s.id);
                Assert.IsNotEmpty(s.bodyKr, s.id);
                foreach (var e in s.elements) Assert.IsNotEmpty(e.textKr, e.id);
            }
        }
    }
}
