using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BeTheJudge.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace BeTheJudge.Tests
{
    /// <summary>
    /// UXML / view binding and localization. Views are built on a detached copy of main.uxml
    /// (no scene needed) and driven through a full game in English and Korean.
    /// </summary>
    public class UiTests
    {
        GameObject go;
        GameManager gm;
        VisualElement root;
        readonly List<string> missingKorean = new();

        void OnLog(string msg, string stack, LogType type)
        {
            if (msg.StartsWith("[Loc] Missing")) missingKorean.Add(msg);
        }

        [SetUp]
        public void SetUp()
        {
            TestUtil.UseTestPrefs();
            missingKorean.Clear();
            Application.logMessageReceived += OnLog;
            root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/main.uxml").Instantiate();
            go = new GameObject("TestGame");
            gm = go.AddComponent<GameManager>();
        }

        [TearDown]
        public void TearDown()
        {
            Application.logMessageReceived -= OnLog;
            Object.DestroyImmediate(go);
            TestUtil.Cleanup();
        }

        [Test]
        public void EveryElementNameUsedInCode_ExistsInUxml()
        {
            var names = new HashSet<string>();
            foreach (var f in Directory.GetFiles("Assets/Scripts/UI", "*.cs", SearchOption.AllDirectories))
                foreach (Match m in Regex.Matches(File.ReadAllText(f), @"Q(?:<\w+>)?\(""([a-z0-9-]+)""\)"))
                    names.Add(m.Groups[1].Value);
            names.UnionWith(new[] { "sentence-0", "sentence-1", "sentence-2" });

            var missing = names.Where(n => root.Q(n) == null).ToList();
            CollectionAssert.IsEmpty(missing, "UXML is missing: " + string.Join(", ", missing));
        }

        [Test]
        public void EveryFixedUxmlText_HasKoreanTranslation()
        {
            var untranslated = new List<string>();
            root.Query<TextElement>(className: "t").ForEach(e =>
            {
                if (!KoreanStrings.Table.ContainsKey(e.text)) untranslated.Add(e.text);
            });
            CollectionAssert.IsEmpty(untranslated);
        }

        [Test]
        public void EveryCase_HasAllKoreanText()
        {
            foreach (var c in TestUtil.RealCases())
            {
                var k = c.korean;
                foreach (var (field, en, kr) in new[]
                         {
                             ("title", c.title, k.title), ("summary", c.summary, k.summary),
                             ("background", c.background, k.background),
                             ("reactionConvicted", c.reactionConvicted, k.reactionConvicted),
                             ("reactionReleased", c.reactionReleased, k.reactionReleased),
                             ("pressQuestionConvicted", c.pressQuestionConvicted, k.pressQuestionConvicted),
                             ("pressQuestionReleased", c.pressQuestionReleased, k.pressQuestionReleased),
                             ("truthReveal", c.truthReveal, k.truthReveal),
                         })
                    if (!string.IsNullOrEmpty(en)) Assert.IsNotEmpty(kr, $"{c.name}: Korean {field} is empty");
                foreach (var e in c.evidence)
                    Assert.IsNotEmpty(e.korean.title, $"{c.name}: evidence '{e.title}' has no Korean title");
            }
        }

        [Test]
        public void Gavel_NeedsThreeStrikes_AndCannotBeCancelledAfterTheFirst()
        {
            var gavel = new GavelOverlay(root);
            int delivered = 0;
            gavel.Open("Guilty - Fine", () => delivered++);
            gavel.Strike();
            gavel.Close();                       // too late to go back
            Assert.IsTrue(gavel.IsOpen);
            gavel.Strike();
            Assert.AreEqual(0, delivered);
            gavel.Strike();
            Assert.AreEqual(1, delivered);
            Assert.IsFalse(gavel.IsOpen);
            gavel.Strike();                      // extra clicks do nothing
            Assert.AreEqual(1, delivered);
        }

        [Test]
        public void Gavel_CanGoBackBeforeFirstStrike()
        {
            var gavel = new GavelOverlay(root);
            int delivered = 0;
            gavel.Open("Innocent - Released", () => delivered++);
            gavel.Close();
            Assert.IsFalse(gavel.IsOpen);
            Assert.AreEqual(0, delivered);
        }

        [Test]
        public void MediaViewer_SmallCluesNeedZoom_AndAreRecorded()
        {
            gm.InitForTests(TestUtil.RealCases(), TestUtil.RealLawBook());
            gm.OpenNextCase();                                     // Day 1 case 1: doorbell photo is evidence 0
            var viewer = new MediaViewer(root, gm);
            var c = gm.CurrentCase;
            int photo = c.evidence.FindIndex(e => e.HasMedia);
            Assert.GreaterOrEqual(photo, 0, "Day 1 case 1 should have a photo");

            viewer.OpenEvidence(photo);
            Assert.IsFalse(viewer.IsOpen, "viewer must stay closed until the evidence is examined");

            gm.Examine(photo);
            viewer.OpenEvidence(photo);
            Assert.IsTrue(viewer.IsOpen);

            var objects = c.evidence[photo].media.frames[0].objects;
            int logo = objects.FindIndex(o => o.isClue && o.needsZoom);
            viewer.Inspect(logo);
            Assert.IsEmpty(gm.CurrentSession.FoundCluesFor(photo), "tiny clue can't be clicked without zoom");

            viewer.ToggleZoom(new UnityEngine.Vector2(0.47f, 0.43f));
            viewer.Inspect(logo);
            Assert.AreEqual(1, gm.CurrentSession.FoundCluesFor(photo).Count());

            int decoy = objects.FindIndex(o => !o.isClue);
            viewer.Inspect(decoy);
            Assert.AreEqual(1, gm.CurrentSession.FoundCluesFor(photo).Count(), "decoys are not clues");
        }

        [Test]
        public void EveryMediaClip_HasAtLeastOneClue_InsideTheFrame()
        {
            foreach (var c in TestUtil.RealCases())
                foreach (var e in c.evidence.Where(e => e.HasMedia))
                {
                    var all = e.media.frames.SelectMany(f => f.objects).ToList();
                    Assert.IsTrue(all.Any(o => o.isClue), $"{c.name}/{e.title} has no clue");
                    foreach (var o in all)
                    {
                        Assert.IsTrue(o.area.xMin >= 0 && o.area.yMin >= 0 && o.area.xMax <= 1 && o.area.yMax <= 1,
                            $"{c.name}/{e.title}/{o.label} is outside the frame");
                        Assert.IsNotEmpty(o.labelKr, $"{o.label} has no Korean label");
                        Assert.IsNotEmpty(o.noteKr, $"{o.label} has no Korean note");
                    }
                }
        }

        BenchView MakeBench(CourtroomStage stage)
        {
            var screen = new MediaViewer(root, gm);
            return new BenchView(root.Q("bench-screen"), gm, new DocumentReader(root, gm, screen),
                new LawBookView(root, gm), new JudgmentView(root, gm), new GavelOverlay(root),
                new TutorialGuide(root, gm, stage));
        }

        [TestCase(Language.EN)]
        [TestCase(Language.KR)]
        public void Hearing_TurnsToEachSpeaker_ThenGoesToTheBench(Language lang)
        {
            Loc.Set(lang);
            var stage = new CourtroomStage(root.Q("stage"), null);
            var hearing = new HearingView(root.Q("hearing-screen"), gm, root) { Stage = stage };
            gm.StateChanged += s => { if (s == GameState.Hearing) hearing.OnShow(); };
            gm.InitForTests(TestUtil.RealCases(), TestUtil.RealLawBook());
            gm.OpenNextCase();

            Assert.AreEqual(GameState.Hearing, gm.State);
            Assert.IsTrue(stage.IsCinematic, "hearing hides the desk and fills the screen");
            var lines = HearingScript.For(gm.CurrentCase);
            Assert.IsTrue(lines.Any(l => l.Focus == HearingFocus.Defendant), "summary looks at the defendant");
            Assert.IsTrue(lines.Any(l => l.Focus == HearingFocus.Prosecutor));
            Assert.IsTrue(lines.Any(l => l.Focus == HearingFocus.Defense));
            Assert.IsTrue(lines.All(l => !string.IsNullOrEmpty(l.Text)), "every hearing line has text");

            int guard = 0;
            while (gm.State == GameState.Hearing && guard++ < 200) hearing.Advance(); // 1st click finishes typing, 2nd moves on
            Assert.AreEqual(GameState.Bench, gm.State);
            CollectionAssert.IsEmpty(missingKorean, "Korean text missing: " + string.Join(" | ", missingKorean));
        }

        [Test]
        public void Tutorial_FollowsWhatTheJudgeDoes_AndRunsOnce()
        {
            var stage = new CourtroomStage(root.Q("stage"), null);
            gm.InitForTests(TestUtil.RealCases(), TestUtil.RealLawBook());
            gm.OpenNextCase();
            gm.FinishHearing();
            var guide = new TutorialGuide(root, gm, stage);
            gm.StatsChanged += guide.Refresh;
            guide.Refresh();
            Assert.AreEqual(TutorialStep.OpenCaseFile, guide.ShownStep);
            Assert.IsTrue(root.Q("desk-casefile").ClassListContains("tutorial-glow"));

            gm.ToggleFact("own.mine");
            Assert.AreEqual(TutorialStep.FillJudgment, guide.ShownStep, "the charge is already applied: no article step");
            Assert.IsTrue(root.Q("desk-judgment").ClassListContains("tutorial-glow"));

            gm.EditDraft(d => d.SetUnproven("c12.took", true));
            Assert.AreEqual(TutorialStep.StrikeGavel, guide.ShownStep);
            Assert.IsTrue(root.Q("desk-gavel").ClassListContains("tutorial-glow"));

            guide.Complete();
            Assert.IsTrue(TutorialProgress.IsDone);
            Assert.IsFalse(gm.ShowTutorial, "the tutorial is only shown once");
            Assert.IsFalse(root.Q("desk-gavel").ClassListContains("tutorial-glow"));
        }

        [TestCase(Language.EN)]
        [TestCase(Language.KR)]
        public void LawBookButtons_ReflectReduction_InBothLanguages(Language lang)
        {
            Loc.Set(lang);
            gm.InitForTests(TestUtil.RealCases(), TestUtil.RealLawBook());
            while (gm.CurrentCase == null || gm.CurrentCase.name != "Day1_Case3")
            {
                if (gm.State == GameState.Docket || gm.State == GameState.CaseSummary) gm.OpenNextCase();
                if (gm.State == GameState.Hearing) gm.FinishHearing();
                if (gm.CurrentCase.name != "Day1_Case3") BenchPlayer.Judge(gm, perfect: true);
            }
            gm.FinishHearing();
            var book = new LawBookView(root, gm);
            var paper = new JudgmentView(root, gm);
            gm.StatsChanged += () => { book.Refresh(); paper.Refresh(); };
            var lb = gm.LawBook;
            var apply = root.Q<Button>("law-apply");
            var note = root.Q<Label>("law-note");

            book.Open();
            book.Turn(lb.statutes.FindIndex(s => s.id == "c13"));
            Assert.AreEqual(Loc.T("Applied to the judgment"), apply.text);
            StringAssert.Contains(lb.Find("c12").NumberAndTitle, note.text, "charge page lists the lesser crime");

            book.Turn(lb.statutes.FindIndex(s => s.id == "c12"));
            Assert.AreEqual(Loc.T("Correct the charge to this crime"), apply.text);
            book.ApplyCurrent();
            Assert.AreEqual("c12", gm.CurrentSession.Draft.OffenseId);
            Assert.AreEqual(Loc.T("Applied to the judgment"), apply.text);

            book.Turn(lb.statutes.FindIndex(s => s.id == "c13"));
            Assert.AreEqual(Loc.T("Return to the charged crime"), apply.text);

            book.Turn(lb.statutes.FindIndex(s => s.id == "c20"));
            Assert.IsTrue(apply.ClassListContains("hidden"), "an unrelated crime can't replace the charge");
            Assert.AreEqual(Loc.T("A different crime from the charged facts. It can't replace the charge."), note.text);

            paper.Open();
            Assert.AreEqual(Loc.F("Charged: {0}  →  Found: {1}", lb.Find("c13").NumberAndTitle, lb.Find("c12").NumberAndTitle),
                root.Q<Label>("jd-article").text);
            CollectionAssert.IsEmpty(missingKorean, "Korean text missing: " + string.Join(" | ", missingKorean));
        }

        [TestCase(Language.EN)]
        [TestCase(Language.KR)]
        public void BenchOverlays_OpenAndRefresh_WithoutErrors(Language lang)
        {
            Loc.Set(lang);
            gm.InitForTests(TestUtil.RealCases(), TestUtil.RealLawBook());
            gm.OpenNextCase();
            gm.FinishHearing();
            var screen = new MediaViewer(root, gm);
            var file = new DocumentReader(root, gm, screen);
            var book = new LawBookView(root, gm);
            var paper = new JudgmentView(root, gm);

            file.Open();
            for (int i = 0; i < gm.CurrentCase.documents.Count; i++) { file.Select(i); file.ShowOnCourtScreen(); }
            book.Open();
            for (int i = 0; i < gm.LawBook.statutes.Count; i++) book.Turn(i);
            book.Turn(gm.LawBook.statutes.FindIndex(s => s.id == gm.CurrentCase.chargeStatuteId));
            book.ApplyCurrent();
            paper.Open();
            var element = gm.LawBook.Find(gm.CurrentCase.chargeStatuteId).elements[0];
            paper.OpenPicker(element.id);
            Assert.IsNotNull(root.Q("jd-picker-empty"), "empty picker should say how to get facts");
            gm.ToggleFact(gm.CurrentCase.documents[0].LineId(0));
            paper.OpenPicker(element.id);
            paper.Cite(element.id, gm.CurrentCase.documents[0].LineId(0));
            Assert.AreEqual(gm.CurrentCase.documents[0].LineId(0), gm.CurrentSession.Draft.CitedFact(element.id));
            CollectionAssert.IsEmpty(missingKorean, "Korean text missing: " + string.Join(" | ", missingKorean));
        }

        [TestCase(Language.EN, true)]
        [TestCase(Language.KR, true)]
        [TestCase(Language.KR, false)]
        public void FullGame_ThroughRealViews(Language lang, bool perfect)
        {
            Loc.Set(lang);
            var stage = new CourtroomStage(root.Q("stage"), null);
            var views = new Dictionary<GameState, ScreenView>
            {
                [GameState.Docket] = new DocketView(root.Q("docket-screen"), gm),
                [GameState.Trial] = new TrialView(root.Q("trial-screen"), gm, new MediaViewer(root, gm)),
                [GameState.Verdict] = new VerdictView(root.Q("verdict-screen"), gm, new GavelOverlay(root)),
                [GameState.Bench] = MakeBench(stage),
                [GameState.Hearing] = new HearingView(root.Q("hearing-screen"), gm, root),
                [GameState.CaseSummary] = new CaseSummaryView(root.Q("case-summary-screen"), gm),
                [GameState.Press] = new PressView(root.Q("press-screen"), gm),
                [GameState.DaySummary] = new DaySummaryView(root.Q("day-summary-screen"), gm),
                [GameState.Upgrade] = new UpgradeView(root.Q("upgrade-screen"), gm),
                [GameState.End] = new EndView(root.Q("end-screen"), gm),
            };
            foreach (var v in views.Values) v.Stage = stage;
            gm.StateChanged += s => views[s].OnShow();
            gm.StatsChanged += () => { if (gm.Run != null) views[gm.State].Refresh(); };

            gm.InitForTests(TestUtil.RealCases(), TestUtil.RealLawBook());
            Driver.Play(gm, perfect, () =>
            {
                views[gm.State].OnLanguageChanged();
                stage.OnLanguageChanged();
            });

            Assert.AreEqual(perfect ? EndReason.Completed : EndReason.Fired, gm.EndReason);
            Assert.IsNotEmpty(root.Q<Label>("end-title").text);
            CollectionAssert.IsEmpty(missingKorean, "Korean text missing:\n" + string.Join("\n", missingKorean));
        }
    }
}
