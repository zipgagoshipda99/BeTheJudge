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
                new TutorialGuide(root, gm, stage), new ClerkBell(root, gm, stage));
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
            Driver.OpenCase(gm, "Day1_Case3");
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
        public void CorrectedCharge_GuideFollowsTheArticle_AndResultScreensShowIt(Language lang)
        {
            Loc.Set(lang);
            gm.InitForTests(TestUtil.RealCases(), TestUtil.RealLawBook());
            Driver.OpenCase(gm, "Day1_Case3");
            gm.FinishHearing();
            var c = gm.CurrentCase;
            var lb = gm.LawBook;
            var paper = new JudgmentView(root, gm);
            gm.StatsChanged += paper.Refresh;
            var guide = root.Q<Label>("jd-guide");

            // The recommendation follows the applied article and the backed factors; it never names the lesser crime.
            paper.Open();
            Assert.AreEqual(Loc.F("Recommended sentence: {0}", CaseModel.SentenceLabel(SentenceTier.Prison)), guide.text);
            StringAssert.DoesNotContain(lb.Find("c12").Title, guide.text);
            gm.EditDraft(d => d.ReduceTo(lb.Find("c12")));
            Assert.AreEqual(Loc.F("Recommended sentence: {0}", CaseModel.SentenceLabel(lb.Find("c12").baseSentence)), guide.text);
            gm.EditDraft(d => d.CiteFactor(SentencingFactor.FirstOffense, "rec.none"));
            Assert.AreEqual(Loc.F("Recommended sentence: {0}", CaseModel.SentenceLabel(SentenceTier.Fine)), guide.text, "a backed factor moves it");
            Assert.AreEqual(System.Enum.GetValues(typeof(SentencingFactor)).Length, root.Q("jd-factors").childCount);
            paper.Close();

            string line = Loc.F("Charged: {0}  →  Found: {1}", lb.Find("c13").NumberAndTitle, lb.Find("c12").NumberAndTitle);
            BenchPlayer.Judge(gm, perfect: true);
            Assert.AreEqual(GameState.CaseSummary, gm.State);
            var summary = new CaseSummaryView(root.Q("case-summary-screen"), gm) { Stage = new CourtroomStage(root.Q("stage"), null) };
            summary.OnShow();
            Assert.IsTrue(root.Q("cs-examined").Query<Label>().ToList().Any(l => l.text.Contains(line)), "case summary shows charged -> found");

            gm.ContinueAfterCaseSummary();
            var press = new PressView(root.Q("press-screen"), gm);
            while (gm.Day.CurrentPressRecord.Case.name != "Day1_Case3") gm.AnswerPress(PressStance.ExplainReasoning);
            press.OnShow();
            StringAssert.Contains(line, root.Q<Label>("press-about").text);
            CollectionAssert.IsEmpty(missingKorean, "Korean text missing: " + string.Join(" | ", missingKorean));
        }

        [TestCase(Language.EN)]
        [TestCase(Language.KR)]
        public void JudgmentPaper_AsksEachElementAsAQuestion_WithTwoAnswers(Language lang)
        {
            Loc.Set(lang);
            gm.InitForTests(TestUtil.RealCases(), TestUtil.RealLawBook());
            gm.OpenNextCase();
            gm.FinishHearing();
            var paper = new JudgmentView(root, gm);
            gm.StatsChanged += paper.Refresh;
            var offense = gm.LawBook.Find(gm.CurrentSession.Draft.OffenseId);
            var took = offense.elements[1].id;
            var fact = gm.CurrentCase.documents[0].LineId(0);
            gm.ToggleFact(fact);
            paper.Open();

            Assert.AreEqual(Loc.T("Did the prosecution prove it?"), root.Q<Label>("jd-question").text);
            var rows = root.Q("jd-elements").Query(className: "jd-row").ToList();
            Assert.AreEqual(offense.elements.Count, rows.Count);
            foreach (var row in rows)
            {
                Assert.IsNotNull(row.Q(className: "jd-answer--proven"), "each question offers 'proven'");
                Assert.IsNotNull(row.Q(className: "jd-answer--unproven"), "each question offers 'not proven'");
            }

            // The status sits outside the scrolling paper, so the effect of an answer is always visible.
            var status = root.Q<Label>("jd-status");
            Assert.IsNull(root.Q("judgment-paper").Q("jd-status"), "status must not scroll away");
            Assert.AreEqual(Loc.T("Unfinished"), status.text);

            paper.AnswerUnproven(took);
            Assert.IsTrue(gm.CurrentSession.Draft.IsUnproven(took));
            Assert.AreEqual(Loc.T("Not guilty: the charge is not proven"), status.text);
            Assert.IsTrue(rows.Count > 0 && root.Q("jd-elements").Q(className: "jd-answer--chosen") != null, "the chosen answer is marked");

            // Picking under "not proven" cites the contradicting fact and keeps the answer.
            paper.PickCounterEvidence(took);
            paper.Cite(took, fact);
            Assert.IsTrue(gm.CurrentSession.Draft.IsUnproven(took));
            Assert.AreEqual(fact, gm.CurrentSession.Draft.CitedFact(took));

            // Picking under "proven" switches the answer back.
            paper.AnswerProven(took);
            Assert.IsFalse(root.Q("jd-picker").ClassListContains("hidden"), "'proven' asks for the supporting fact");
            paper.Cite(took, fact);
            Assert.IsFalse(gm.CurrentSession.Draft.IsUnproven(took));
            Assert.AreEqual(Loc.T("Unfinished"), status.text);
            CollectionAssert.IsEmpty(missingKorean, "Korean text missing: " + string.Join(" | ", missingKorean));
        }

        [Test]
        public void CitedFact_IsMarkedInItsConditionsColour_OnBothSides()
        {
            gm.InitForTests(TestUtil.RealCases(), TestUtil.RealLawBook());
            gm.OpenNextCase();
            gm.FinishHearing();
            var screen = new MediaViewer(root, gm);
            var file = new DocumentReader(root, gm, screen);
            var paper = new JudgmentView(root, gm);
            gm.StatsChanged += () => { file.Refresh(); paper.Refresh(); };

            var fact = gm.CurrentCase.FindFact("own.mine").Value;
            gm.ToggleFact("own.mine");
            gm.EditDraft(d => d.AnswerProven("c12.owned", "own.mine"));
            string colour = CitationLabels.ColorHex(0);

            file.OpenDocument(fact.Document.id);
            Assert.IsTrue(root.Q("doc-lines").Query<Label>().ToList().Any(l => l.text.StartsWith(fact.Text) && l.text.Contains(colour)),
                "the line carries the first condition's colour");
            paper.Open();
            var row = root.Q("jd-elements").Query(className: "jd-row").First();
            Assert.IsTrue(row.ClassListContains(CitationLabels.ColorClass(0)));
        }

        [TestCase(Language.EN)]
        [TestCase(Language.KR)]
        public void Gallery_SpeaksPublicOpinion_ForCasesThatHaveIt(Language lang)
        {
            Loc.Set(lang);
            var stage = new CourtroomStage(root.Q("stage"), null);
            gm.InitForTests(TestUtil.RealCases(), TestUtil.RealLawBook());
            gm.OpenNextCase();
            stage.SetCase(gm.CurrentCase);
            var tab = root.Q<Button>("talk-gallery");
            Assert.IsFalse(tab.ClassListContains("hidden"));
            stage.ShowGallery();
            stage.FinishTyping();
            Assert.AreEqual(gm.CurrentCase.GalleryOpinion, root.Q<Label>("dialogue-text").text);
            Assert.AreEqual(Loc.T("The gallery"), root.Q<Label>("dialogue-speaker").text);
            CollectionAssert.IsEmpty(missingKorean, "Korean text missing: " + string.Join(" | ", missingKorean));
        }

        [Test]
        public void LawBook_ShowsOnlyArticlesInForce_AndTheDocketAnnouncesNewOnes()
        {
            gm.InitForTests(TestUtil.RealCases(), TestUtil.RealLawBook());
            var lb = gm.LawBook;
            int day = gm.Run.day;
            var locked = lb.statutes.Find(s => !s.InForce(day));
            Assert.IsNotNull(locked, "some articles arrive on later days");
            var docket = new DocketView(root.Q("docket-screen"), gm);
            docket.OnShow();
            Assert.IsFalse(root.Q("notice-box").ClassListContains("hidden"));
            Assert.AreEqual(lb.NewOn(day).Count, root.Q("notice-list").childCount);

            gm.OpenNextCase();
            var book = new LawBookView(root, gm);
            book.Open();
            var toc = root.Q("law-toc").Query<Label>(className: "law-toc-item").ToList().Select(l => l.text).ToList();
            CollectionAssert.DoesNotContain(toc, locked.NumberAndTitle);
            CollectionAssert.Contains(toc, lb.Find(gm.CurrentCase.chargeStatuteId).NumberAndTitle);
        }

        [Test]
        public void CorrectingTheCharge_IsAnnounced_ReturningIsNot()
        {
            gm.InitForTests(TestUtil.RealCases(), TestUtil.RealLawBook());
            Driver.OpenCase(gm, "Day1_Case3");
            gm.FinishHearing();
            var book = new LawBookView(root, gm);
            var announced = new List<string>();
            book.ChargeCorrected += s => announced.Add(s.id);
            var lb = gm.LawBook;
            book.Open();
            book.Turn(lb.statutes.FindIndex(s => s.id == "c12"));
            book.ApplyCurrent();
            book.Turn(lb.statutes.FindIndex(s => s.id == "c13"));
            book.ApplyCurrent();
            CollectionAssert.AreEqual(new[] { "c12" }, announced);
        }

        [Test]
        public void Glossary_HasEveryTerm_InBothLanguages()
        {
            CollectionAssert.IsNotEmpty(Glossary.Keys);
            foreach (var key in Glossary.Keys)
            {
                Loc.Set(Language.EN);
                var en = Glossary.Get(key);
                Loc.Set(Language.KR);
                var kr = Glossary.Get(key);
                Assert.IsFalse(string.IsNullOrEmpty(en.Title) || string.IsNullOrEmpty(en.Body), key + " (EN)");
                Assert.IsFalse(string.IsNullOrEmpty(kr.Title) || string.IsNullOrEmpty(kr.Body), key + " (KR)");
                Assert.IsTrue(Regex.IsMatch(kr.Title + kr.Body, "[가-힣]"), key + " has no Korean");
            }
        }

        [Test]
        public void TermTooltip_ShowsTheTermAndItsMeaning_ThenHides()
        {
            var label = new Label("x");
            root.Add(label);
            var tip = TermTooltip.For("element");
            label.AddManipulator(tip);
            Assert.IsTrue(label.ClassListContains(TermTooltip.TermClass), "a term is marked so the player knows it can be hovered");

            tip.Show(new Vector2(10, 10));
            var box = root.Q<Label>("term-tooltip");
            Assert.IsNotNull(box);
            Assert.IsFalse(box.ClassListContains("hidden"));
            StringAssert.Contains(Glossary.Get("element").Title, box.text);
            StringAssert.Contains(Glossary.Get("element").Body, box.text);

            tip.Hide();
            Assert.IsTrue(box.ClassListContains("hidden"));
        }

        [TestCase(Language.EN)]
        [TestCase(Language.KR)]
        public void ClerkButton_ShowsTheNextStepAndItsCost_AndTheClerkSaysTheHints(Language lang)
        {
            Loc.Set(lang);
            var stage = new CourtroomStage(root.Q("stage"), null);
            gm.InitForTests(TestUtil.RealCases(), TestUtil.RealLawBook());
            gm.OpenNextCase();
            gm.FinishHearing();
            var bell = new ClerkBell(root, gm, stage);
            bell.Refresh();
            var button = root.Q<Button>("ask-clerk");
            var said = root.Q<Label>("dialogue-text");

            Assert.IsFalse(button.ClassListContains("hidden"), "the clerk can be asked at the bench");
            Assert.AreEqual(Loc.T("Ask the clerk"), button.text);

            bell.Ask();
            StringAssert.Contains(gm.ClerkHint(1), said.text);
            Assert.AreEqual(Loc.F("Ask where to look ({0} court time)", 1), button.text, "the next step shows its cost");

            bell.Ask();
            Assert.AreEqual(Loc.F("Ask for the answer ({0} court time, reputation -{1})", 1, ClerkAdvisor.AnswerReputationCost), button.text);
            bell.Ask();
            Assert.AreEqual(Loc.T("Advice so far"), button.text);
            StringAssert.Contains(gm.ClerkHint(1), said.text, "the clerk repeats every hint so far");
            StringAssert.Contains(gm.ClerkHint(3), said.text);
            Assert.IsTrue(button.enabledSelf, "the advice can be read again");
            CollectionAssert.IsEmpty(missingKorean, "Korean text missing: " + string.Join(" | ", missingKorean));
        }

        [TestCase(Language.EN)]
        [TestCase(Language.KR)]
        public void JudgmentPaper_UsesPlainLabels_AndKeepsTheLegalTermsOnHover(Language lang)
        {
            Loc.Set(lang);
            gm.InitForTests(TestUtil.RealCases(), TestUtil.RealLawBook());
            gm.OpenNextCase();
            gm.FinishHearing();
            var paper = new JudgmentView(root, gm);
            paper.Open();

            foreach (var name in new[] { "jd-sec-article", "jd-sec-sentence", "jd-question" })
                Assert.IsTrue(root.Q(name).ClassListContains(TermTooltip.TermClass), name + " should explain its term on hover");
            var tags = root.Q("jd-elements").Query(className: "jd-row__tag").ToList();
            Assert.IsNotEmpty(tags);
            Assert.IsTrue(tags.All(t => t.ClassListContains(TermTooltip.TermClass)));

            if (lang == Language.KR)
            {
                Assert.AreEqual("적용할 조문", Loc.T("Article applied"));
                Assert.AreEqual("형량", Loc.T("Sentence"));
                Assert.AreEqual("처벌하지 않는 사정", Loc.T("Defences"));
                Assert.AreEqual("무죄: 검사가 증명하지 못함", Loc.T("Not guilty: the charge is not proven"));
                StringAssert.DoesNotContain("요건", ((Label)tags[0]).text);
            }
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
