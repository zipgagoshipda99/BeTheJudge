using System;
using NUnit.Framework;
using UnityEngine;

namespace BeTheJudge.Tests
{
    /// <summary>Plays the real 6 cases through GameManager, start to finish.</summary>
    public class PlaythroughTests
    {
        GameObject go;
        GameManager gm;

        [SetUp]
        public void SetUp()
        {
            TestUtil.UseTestPrefs();
            go = new GameObject("TestGame");
            gm = go.AddComponent<GameManager>();
            gm.InitForTests(TestUtil.RealCases(), TestUtil.RealLawBook());
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(go);
            TestUtil.Cleanup();
        }

        [Test]
        public void PerfectJudge_FinishesAllThreeDays()
        {
            Driver.Play(gm, perfect: true);
            Assert.AreEqual(GameState.End, gm.State);
            Assert.AreEqual(EndReason.Completed, gm.EndReason);
            Assert.AreEqual(7, gm.Chronicle.LogLines().Count);
        }

        [Test]
        public void PerfectJudge_ReputationIsNotFull_OnAnyMorning()
        {
            int lastDay = 0;
            Driver.Play(gm, perfect: true, () =>
            {
                if (gm.State == GameState.Docket && gm.Run.day != lastDay)
                {
                    lastDay = gm.Run.day;
                    Assert.Less(gm.Run.reputation, SaveData.MaxReputation, "already full on the morning of day " + lastDay);
                }
            });
            Assert.AreEqual(3, lastDay);
        }

        [Test]
        public void AlwaysWrongJudge_SurvivesProbation_ThenIsFired()
        {
            Driver.Play(gm, perfect: false);
            Assert.AreEqual(EndReason.Fired, gm.EndReason);
            Assert.AreEqual(0, gm.Run.reputation);
            Assert.Greater(gm.Run.day, Probation.Day, "nobody is fired on the probation day");
        }

        [Test]
        public void TruthStaysHiddenUntilDaySummary()
        {
            gm.OpenNextCase();
            Assert.AreEqual(GameState.Hearing, gm.State, "Day 1 cases open with the hearing");
            gm.FinishHearing();
            Assert.AreEqual(GameState.Bench, gm.State);
            int before = gm.Run.reputation;
            BenchPlayer.Judge(gm, perfect: false);
            Assert.AreEqual(GameState.CaseSummary, gm.State);
            Assert.AreEqual(before, gm.Run.reputation, "reputation must not move before the Day Summary");
        }
    }

    /// <summary>Drives GameManager like a player. "perfect" knows the truth; otherwise always wrong and overconfident.</summary>
    public static class Driver
    {
        public static void Play(GameManager gm, bool perfect, Action afterEachStep = null)
        {
            int guard = 0;
            while (gm.State != GameState.End && guard++ < 200)
            {
                Step(gm, perfect);
                afterEachStep?.Invoke();
            }
            Assert.Less(guard, 200, "game got stuck in state " + gm.State);
        }

        /// <summary>Plays perfectly (across days if needed) until the named case is open at the bench.</summary>
        public static CaseModel OpenCase(GameManager gm, string name)
        {
            for (int guard = 0; guard < 300; guard++)
            {
                if (gm.CurrentCase != null && gm.CurrentCase.name == name && gm.State is GameState.Hearing or GameState.Bench)
                {
                    gm.FinishHearing();
                    return gm.CurrentCase;
                }
                Assert.AreNotEqual(GameState.End, gm.State, "case never came up: " + name);
                Step(gm, perfect: true);
            }
            Assert.Fail("case never came up: " + name);
            return null;
        }

        static void Step(GameManager gm, bool perfect)
        {
                switch (gm.State)
                {
                    case GameState.Docket: gm.OpenNextCase(); break;
                    case GameState.Trial:
                        var c = gm.CurrentCase;
                        for (int i = 0; i < c.evidence.Count; i++)
                        {
                            if (c.evidence[i].collectedIllegally) gm.RuleIllegalEvidence(i, admit: false);
                            gm.Examine(i);
                        }
                        gm.GoToVerdict();
                        break;
                    case GameState.Hearing: gm.FinishHearing(); break;
                    case GameState.Bench: BenchPlayer.Judge(gm, perfect); break;
                    case GameState.Verdict:
                        var cc = gm.CurrentCase;
                        bool guilty = perfect ? cc.truthIsGuilt && !cc.guiltNeedsIllegalEvidence : !cc.truthIsGuilt;
                        gm.DeliverVerdict(new JudgeDecision { guilty = guilty, sentence = perfect ? cc.correctSentence : SentenceTier.Prison });
                        break;
                    case GameState.CaseSummary: gm.ContinueAfterCaseSummary(); break;
                    case GameState.Press:
                        var rec = gm.Day.CurrentPressRecord;
                        var stance = !perfect ? PressStance.StandFirm
                            : rec.Result.outcome == VerdictOutcome.LawfulRelease ? PressStance.ExplainReasoning
                            : PressStance.StandFirm;
                        gm.AnswerPress(stance);
                        break;
                    case GameState.DaySummary: gm.ContinueAfterDaySummary(); break;
                    case GameState.Upgrade: gm.ChooseUpgrade(gm.UpgradeChoices[0]); break;
                }
        }
    }
}

namespace BeTheJudge.Tests
{
    /// <summary>Writes a judgment at the bench like a player would: pick up facts, apply an article, cite, sentence, gavel.</summary>
    public static class BenchPlayer
    {
        public static void Collect(GameManager gm, string factId)
        {
            var fact = gm.CurrentCase.FindFact(factId);
            NUnit.Framework.Assert.IsTrue(fact.HasValue, "unknown fact " + factId);
            if (fact.Value.Document.OnCourtScreen) gm.ReviewDocument(fact.Value.Document.id);
            if (!gm.CurrentSession.IsCollected(factId)) gm.ToggleFact(factId);
        }

        public static void Judge(GameManager gm, bool perfect)
        {
            var c = gm.CurrentCase;
            // The charge is already in the judgment; a perfect judge corrects it when the truth is a lesser crime.
            var offense = gm.LawBook.Find(perfect ? c.CorrectStatuteId : c.chargeStatuteId);
            if (offense.id != gm.CurrentSession.Draft.OffenseId) gm.EditDraft(d => d.ReduceTo(offense));

            // The right call convicts only when guilt can be proven lawfully (Art. 31).
            bool lawfullyGuilty = c.truthIsGuilt && !c.guiltNeedsIllegalEvidence;
            bool convict = perfect ? lawfullyGuilty : !lawfullyGuilty;
            // A defence raised by the defendant is on the paper and must be ruled on.
            var defence = gm.LawBook.Find(gm.CurrentSession.Draft.RaisedDefenceId);
            if (defence != null && convict)
            {
                var against = defence.elements[0].id;
                gm.EditDraft(d => d.AnswerUnproven(against));
                if (perfect && c.refutingFactIds.Count > 0)
                {
                    Collect(gm, c.refutingFactIds[0]);
                    gm.EditDraft(d => d.Cite(against, c.refutingFactIds[0]));
                }
            }
            if (convict)
            {
                foreach (var e in offense.elements)
                {
                    var proof = c.proofs.Find(p => p.elementId == e.id);
                    string factId = proof != null && proof.factIds.Count > 0 ? proof.factIds[0] : c.documents[0].LineId(0);
                    Collect(gm, factId);
                    gm.EditDraft(d => d.Cite(e.id, factId));
                }
                var sentence = perfect ? c.correctSentence : SentenceTier.Prison;
                if (!offense.Allows(sentence)) sentence = offense.minSentence;
                gm.EditDraft(d => d.SetSentence(sentence));
            }
            else
            {
                string element = perfect ? c.unprovenElementId : offense.elements[0].id;
                gm.EditDraft(d => d.SetUnproven(element, true));
                if (perfect && c.refutingFactIds.Count > 0)
                {
                    Collect(gm, c.refutingFactIds[0]);
                    gm.EditDraft(d => d.Cite(element, c.refutingFactIds[0]));
                }
            }
            NUnit.Framework.Assert.AreNotEqual(DraftVerdict.Incomplete, gm.DraftVerdict, c.name + ": judgment should be complete");
            gm.DeliverJudgment();
        }
    }
}
