using System.Linq;
using UnityEngine.UIElements;

namespace BeTheJudge.UI
{
    /// <summary>
    /// The judgment paper. For each element of the applied article the judge cites a collected fact,
    /// or marks the element "not proven". A defence (e.g. self-defence) can be backed the same way.
    /// Then a sentence. The status line shows what the paper currently says.
    /// </summary>
    public class JudgmentView
    {
        readonly GameManager game;
        readonly VisualElement overlay, elements, defenseBox, defenseElements, sentences, picker, factorChips;
        readonly Label caseLine, article, question, defense, defenseQuestion, penalty, guide, background, status, pickerTitle, reviewResult;
        readonly Button reviewAsk;
        readonly ScrollView pickerList;

        string pickingElementId;
        CaseModel openedFor;   // the case the paper was last opened for: a new case starts at the top
        bool pickingCounter;   // picking a contradicting fact under "not proven"
        SentencingFactor? pickingFactor;   // picking the fact that shows a sentencing factor

        /// <summary>The judge wants to see the document a cited fact came from (BenchView opens the case file).</summary>
        public event System.Action<string> OpenSourceRequested;

        public bool IsOpen => !overlay.ClassListContains("hidden");

        public JudgmentView(VisualElement root, GameManager game)
        {
            this.game = game;
            overlay = root.Q("judgment-overlay");
            elements = root.Q("jd-elements");
            defenseBox = root.Q("jd-defense-box");
            defenseElements = root.Q("jd-defense-elements");
            sentences = root.Q("jd-sentences");
            factorChips = root.Q("jd-factors");
            picker = root.Q("jd-picker");
            caseLine = root.Q<Label>("jd-case");
            article = root.Q<Label>("jd-article");
            question = root.Q<Label>("jd-question");
            defense = root.Q<Label>("jd-defense");
            defenseQuestion = root.Q<Label>("jd-defense-question");
            penalty = root.Q<Label>("jd-penalty");
            guide = root.Q<Label>("jd-guide");
            background = root.Q<Label>("jd-background");
            status = root.Q<Label>("jd-status");
            pickerTitle = root.Q<Label>("jd-picker-title");
            reviewAsk = root.Q<Button>("jd-review-ask");
            reviewResult = root.Q<Label>("jd-review-result");
            reviewAsk.clicked += () => game.AskReview();
            pickerList = root.Q<ScrollView>("jd-picker-list");

            // Plain labels on the paper; the real legal term and its meaning on hover.
            root.Q("jd-sec-article").AddManipulator(TermTooltip.For("article"));
            root.Q("jd-sec-defence").AddManipulator(TermTooltip.For("defences"));
            root.Q("jd-sec-sentence").AddManipulator(TermTooltip.For("sentence"));
            question.AddManipulator(TermTooltip.For("burden"));
            guide.AddManipulator(TermTooltip.For("guide"));
            article.AddManipulator(new TermTooltip(() => Draft is { IsReduced: true } ? Glossary.Get("lesser") : default, marked: false));
            status.AddManipulator(new TermTooltip(() => game.DraftVerdict == DraftVerdict.NotGuiltyNoProof ? Glossary.Get("charge") : default, marked: false));
            caseLine.AddManipulator(new TermTooltip(() => game.CurrentCase is { } c && !string.IsNullOrEmpty(c.ChargeExplained)
                ? new Glossary.Entry(c.Charge, c.ChargeExplained) : default, marked: false));

            root.Q<Button>("judgment-close").clicked += Close;
            root.Q<Button>("jd-picker-cancel").clicked += ClosePicker;
        }

        LawBook Book => game.LawBook;
        JudgmentDraft Draft => game.CurrentSession?.Draft;

        public void Open()
        {
            if (Draft == null) return;
            overlay.RemoveFromClassList("hidden");
            overlay.BringToFront();
            if (openedFor != game.CurrentCase)
            {
                openedFor = game.CurrentCase;
                overlay.Q<ScrollView>("judgment-paper").scrollOffset = UnityEngine.Vector2.zero;
            }
            ClosePicker();
        }

        public void Close()
        {
            overlay.AddToClassList("hidden");
            ClosePicker();
        }

        // ---- Answering an element's question ----

        /// <summary>"Proven": the judge picks the fact that backs it.</summary>
        public void AnswerProven(string elementId) => OpenPicker(elementId, counter: false);

        /// <summary>"Not proven": the answer is set at once; a contradicting fact can be picked afterwards.</summary>
        public void AnswerUnproven(string elementId) => game.EditDraft(d => d.AnswerUnproven(elementId));

        /// <summary>Under "not proven", picks the fact that contradicts the element.</summary>
        public void PickCounterEvidence(string elementId) => OpenPicker(elementId, counter: true);

        public void OpenPicker(string elementId) => OpenPicker(elementId, counter: false);

        /// <summary>A sentencing factor: pick the fact that shows it (or clear it in the picker).</summary>
        public void PickFactor(SentencingFactor f)
        {
            pickingElementId = null;
            pickingFactor = f;
            picker.RemoveFromClassList("hidden");
            Refresh();
        }

        public void CiteFactor(SentencingFactor f, string factId)
        {
            game.EditDraft(d => d.CiteFactor(f, factId));
            ClosePicker();
        }

        void OpenPicker(string elementId, bool counter)
        {
            pickingFactor = null;
            pickingElementId = elementId;
            pickingCounter = counter;
            picker.RemoveFromClassList("hidden");
            Refresh();
        }

        public void ClosePicker()
        {
            pickingElementId = null;
            pickingFactor = null;
            picker.AddToClassList("hidden");
            Refresh();
        }

        public void Cite(string elementId, string factId)
        {
            bool counter = pickingCounter && pickingElementId == elementId;
            game.EditDraft(d => { if (counter) d.Cite(elementId, factId); else d.AnswerProven(elementId, factId); });
            ClosePicker();
        }

        public void Refresh()
        {
            if (!IsOpen || Draft == null || Book == null) return;
            var c = game.CurrentCase;
            var draft = Draft;

            caseLine.text = draft.IsReduced && Book.Find(draft.OffenseId) is { } found
                ? Loc.F("{0} - charged with {1}  \u2192  found: {2}", c.DefendantName, c.Charge, found.Title)
                : Loc.F("{0} - charged with {1}", c.DefendantName, c.Charge);

            var offense = Book.Find(draft.OffenseId);
            article.text = draft.ArticleLine;
            question.text = Loc.T("Did the prosecution prove it?");
            defenseQuestion.text = Loc.T("Did the defence prove it?");
            elements.Clear();
            if (offense != null)
                foreach (var e in offense.elements) elements.Add(MakeRow(e, allowUnproven: true));

            var just = Book.Find(draft.JustificationId);
            defenseBox.EnableInClassList("hidden", just == null);
            defenseElements.Clear();
            if (just != null)
            {
                defense.text = just.NumberAndTitle;
                foreach (var e in just.elements) defenseElements.Add(MakeRow(e, allowUnproven: true));
            }

            // Sentence: the article's range, the guideline, and (with the upgrade) the defendant's background.
            penalty.text = offense != null ? offense.Penalty : "";
            // Sentencing factors the judge backs with facts move the recommended sentence (no written answer).
            factorChips.Clear();
            foreach (var f in SentencingFactors.All)
            {
                var factor = f;
                bool on = draft.FactorFact(f) != null;
                var chip = new Button(() => PickFactor(factor)) { text = (on ? "\u2713 " : "") + SentencingFactors.Label(f) };
                chip.AddToClassList("jd-factor");
                chip.AddToClassList(SentencingFactors.IsMitigating(f) ? "jd-factor--mit" : "jd-factor--agg");
                chip.EnableInClassList("jd-factor--on", on);
                factorChips.Add(chip);
            }
            guide.text = offense == null ? ""
                : Loc.F("Recommended sentence: {0}", CaseModel.SentenceLabel(draft.RecommendedSentence));
            bool showBackground = UpgradeEffects.ShowsBackground(game.Run) && !string.IsNullOrEmpty(c.Background);
            background.text = showBackground ? Loc.F("Background: {0}", c.Background) : "";
            background.EnableInClassList("hidden", !showBackground);

            sentences.Clear();
            for (int i = 0; i < 3; i++)
            {
                var tier = (SentenceTier)i;
                var b = new Button(() => game.EditDraft(d => d.SetSentence(d.Sentence == tier ? null : tier)))
                    { text = $"{CaseModel.SentenceLabel(tier)}\n<size=18>{CaseModel.SentenceExplained(tier)}</size>" };
                b.AddToClassList("jd-sentence");
                b.EnableInClassList("jd-sentence--on", draft.Sentence == tier);
                b.SetEnabled(offense == null || offense.Allows(tier));   // outside the article's range
                sentences.Add(b);
            }

            status.text = StatusText(game.DraftVerdict, draft, just);
            RefreshReview();

            pickerList.Clear();
            if (pickingFactor.HasValue) FillFactorPicker(pickingFactor.Value, draft);
            if (pickingElementId != null)
            {
                var element = offense?.elements.FirstOrDefault(e => e.id == pickingElementId)
                              ?? just?.elements.FirstOrDefault(e => e.id == pickingElementId);
                string purpose = Loc.T(pickingCounter ? "Contrary evidence" : "Grounds");
                pickerTitle.text = $"{purpose} · {CitationLabels.ElementTag(Book, draft, pickingElementId)}. {element?.Text}";
                var facts = game.CurrentSession.CollectedFacts.ToList();
                if (facts.Count == 0)
                    pickerList.Add(new Label(Loc.T("Pick up lines from the case file first.")) { name = "jd-picker-empty" });

                // Grouped by the document they came from, so the judge sees where each fact lives.
                foreach (var group in CitationLabels.ByDocument(facts))
                {
                    var head = new Label($"{group.Key.Title} · {EvidenceModel.SideLabel(group.Key.submittedBy)}");
                    head.AddToClassList("jd-fact-group");
                    head.AddToClassList(group.Key.submittedBy == Side.Prosecution ? "jd-fact-group--pros" : "jd-fact-group--def");
                    pickerList.Add(head);
                    foreach (var f in group)
                    {
                        var fact = f;
                        string usedIn = CitationLabels.CitedIn(Book, draft, fact.Id);
                        string tag = usedIn.Length > 0 ? $"\n<size=80%><color=#D4A24C>→ {usedIn}</color></size>" : "";
                        var b = new Button(() => Cite(pickingElementId, fact.Id)) { text = fact.Text + tag };
                        b.AddToClassList("jd-fact");
                        b.EnableInClassList("jd-fact--current", draft.CitedFact(pickingElementId) == fact.Id);
                        pickerList.Add(b);
                    }
                }

                string citedId = draft.CitedFact(pickingElementId);
                if (citedId != null)
                {
                    string id = pickingElementId;
                    var cited = game.CurrentCase.FindFact(citedId);
                    if (cited.HasValue)
                    {
                        string docId = cited.Value.Document.id;
                        var open = new Button(() => OpenSourceRequested?.Invoke(docId)) { text = Loc.T("Open the source document") };
                        open.AddToClassList("btn");
                        open.AddToClassList("btn--small");
                        pickerList.Add(open);
                    }
                    var clear = new Button(() => { game.EditDraft(d => d.Uncite(id)); ClosePicker(); }) { text = Loc.T("Remove citation") };
                    clear.AddToClassList("btn");
                    clear.AddToClassList("btn--small");
                    pickerList.Add(clear);
                }
            }
        }

        void FillFactorPicker(SentencingFactor f, JudgmentDraft draft)
        {
            pickerTitle.text = $"{Loc.T("Grounds")} \u00b7 {SentencingFactors.Label(f)}";
            var facts = game.CurrentSession.CollectedFacts.ToList();
            if (facts.Count == 0)
                pickerList.Add(new Label(Loc.T("Pick up lines from the case file first.")) { name = "jd-picker-empty" });
            foreach (var fact in facts)
            {
                var id = fact.Id;
                var b = new Button(() => CiteFactor(f, id)) { text = fact.Text };
                b.AddToClassList("jd-fact");
                b.EnableInClassList("jd-fact--current", draft.FactorFact(f) == id);
                pickerList.Add(b);
            }
            if (draft.FactorFact(f) != null)
            {
                var clear = new Button(() => { game.EditDraft(d => d.UnciteFactor(f)); ClosePicker(); }) { text = Loc.T("Remove citation") };
                clear.AddToClassList("btn");
                clear.AddToClassList("btn--small");
                pickerList.Add(clear);
            }
        }

        /// <summary>The clerk's once-per-case check: how many citations look weak, never which.</summary>
        void RefreshReview()
        {
            int? weak = game.CurrentSession?.ReviewResult;
            reviewAsk.EnableInClassList("hidden", weak.HasValue);
            reviewAsk.text = Loc.F("Ask the clerk to check ({0} court time)", ClerkAdvisor.ReviewCost);
            reviewAsk.SetEnabled(game.CanAskReview);
            reviewResult.text = !weak.HasValue ? ""
                : weak.Value == 0 ? Loc.T("Clerk: I see no weak citations, Your Honor.")
                : Loc.F("Clerk: {0} citation(s) look weak, Your Honor.", weak.Value);
        }

        /// <summary>
        /// One question per element: "Did the prosecution prove it?" with two answers.
        /// "Proven" carries the supporting fact; "Not proven" may carry a contradicting fact.
        /// </summary>
        VisualElement MakeRow(StatuteElement e, bool allowUnproven)
        {
            var draft = Draft;
            string elementId = e.id;
            var row = new VisualElement();
            row.AddToClassList("jd-row");

            var label = new VisualElement();
            label.AddToClassList("jd-row__element");
            string colour = CitationLabels.ColorClass(CitationLabels.ElementIndex(Book, draft, e.id));
            var tag = new Label($"<b>{CitationLabels.ElementTag(Book, draft, e.id)}</b>");
            tag.AddToClassList("jd-row__tag");
            if (colour.Length > 0) { tag.AddToClassList(colour); row.AddToClassList(colour); }
            tag.AddManipulator(TermTooltip.For("element"));
            label.Add(tag);
            label.Add(new Label(e.Text));
            row.Add(label);

            string factId = draft.CitedFact(e.id);
            var fact = factId != null ? game.CurrentCase.FindFact(factId) : null;
            bool unproven = draft.IsUnproven(e.id);
            bool proven = fact.HasValue && !unproven;

            var answers = new VisualElement();
            answers.AddToClassList("jd-answers");
            row.Add(answers);

            answers.Add(MakeAnswer("jd-answer--proven", Loc.T("Proven"), Loc.T("Grounds"),
                proven ? fact : null, chosen: proven, faded: unproven, () => AnswerProven(elementId)));
            if (allowUnproven)
                answers.Add(MakeAnswer("jd-answer--unproven", Loc.T("Not proven"), Loc.T("Contrary evidence"),
                    unproven ? fact : null, chosen: unproven, faded: proven,
                    () => { if (Draft.IsUnproven(elementId)) PickCounterEvidence(elementId); else AnswerUnproven(elementId); }));
            return row;
        }

        static Label MakeAnswer(string kind, string answer, string groundsLabel, Fact? fact, bool chosen, bool faded, System.Action onClick)
        {
            // The grounds line appears once the answer is chosen ("proven" always shows it, since it needs one).
            string grounds = fact.HasValue
                ? $"\"{fact.Value.Text}\"\n{CitationLabels.SourceLine(fact.Value)}"
                : $"{groundsLabel}: —";
            bool showGrounds = chosen || kind == "jd-answer--proven";
            var card = new Label(showGrounds ? $"<b>{answer}</b>\n{grounds}" : $"<b>{answer}</b>");
            card.AddToClassList("jd-answer");
            card.AddToClassList(kind);
            card.EnableInClassList("jd-answer--chosen", chosen);
            card.EnableInClassList("jd-answer--faded", faded);
            card.RegisterCallback<ClickEvent>(_ => onClick());
            return card;
        }

        public static string StatusText(DraftVerdict v, JudgmentDraft draft, Statute justification) => v switch
        {
            DraftVerdict.Guilty => Loc.F("Guilty - {0}", CaseModel.SentenceLabel(draft.Sentence ?? SentenceTier.Fine)),
            DraftVerdict.NotGuiltyNoProof => Loc.T("Not guilty: the charge is not proven"),
            DraftVerdict.NotGuiltyJustified => Loc.F("Not guilty: {0}", justification?.Title ?? ""),
            _ => Loc.T("Unfinished")
        };
    }
}
