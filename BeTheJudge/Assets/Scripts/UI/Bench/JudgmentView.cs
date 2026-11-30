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
        readonly VisualElement overlay, elements, defenseBox, defenseElements, sentences, picker;
        readonly Label caseLine, article, defense, penalty, guide, background, status, pickerTitle;
        readonly ScrollView pickerList;

        string pickingElementId;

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
            picker = root.Q("jd-picker");
            caseLine = root.Q<Label>("jd-case");
            article = root.Q<Label>("jd-article");
            defense = root.Q<Label>("jd-defense");
            penalty = root.Q<Label>("jd-penalty");
            guide = root.Q<Label>("jd-guide");
            background = root.Q<Label>("jd-background");
            status = root.Q<Label>("jd-status");
            pickerTitle = root.Q<Label>("jd-picker-title");
            pickerList = root.Q<ScrollView>("jd-picker-list");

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
            ClosePicker();
        }

        public void Close()
        {
            overlay.AddToClassList("hidden");
            ClosePicker();
        }

        // ---- Picking a fact for an element ----

        public void OpenPicker(string elementId)
        {
            pickingElementId = elementId;
            picker.RemoveFromClassList("hidden");
            Refresh();
        }

        public void ClosePicker()
        {
            pickingElementId = null;
            picker.AddToClassList("hidden");
            Refresh();
        }

        public void Cite(string elementId, string factId)
        {
            game.EditDraft(d => d.Cite(elementId, factId));
            ClosePicker();
        }

        public void Refresh()
        {
            if (!IsOpen || Draft == null || Book == null) return;
            var c = game.CurrentCase;
            var draft = Draft;

            caseLine.text = Loc.F("{0} - charged with {1}", c.DefendantName, c.Charge);

            var offense = Book.Find(draft.OffenseId);
            var charge = Book.Find(draft.ChargeId);
            article.text = offense == null ? ""
                : draft.IsReduced && charge != null ? Loc.F("Charged: {0}  \u2192  Found: {1}", charge.NumberAndTitle, offense.NumberAndTitle)
                : offense.NumberAndTitle;
            elements.Clear();
            if (offense != null)
                foreach (var e in offense.elements) elements.Add(MakeRow(e, allowUnproven: true));

            var just = Book.Find(draft.JustificationId);
            defenseBox.EnableInClassList("hidden", just == null);
            defenseElements.Clear();
            if (just != null)
            {
                defense.text = just.NumberAndTitle;
                foreach (var e in just.elements) defenseElements.Add(MakeRow(e, allowUnproven: false));
            }

            // Sentence: the article's range, the guideline, and (with the upgrade) the defendant's background.
            penalty.text = offense != null ? offense.Penalty : "";
            guide.text = Loc.F("Sentencing guide: {0}", c.SentencingGuide);
            bool showBackground = UpgradeEffects.ShowsBackground(game.Run) && !string.IsNullOrEmpty(c.Background);
            background.text = showBackground ? Loc.F("Background: {0}", c.Background) : "";
            background.EnableInClassList("hidden", !showBackground);

            sentences.Clear();
            for (int i = 0; i < 3; i++)
            {
                var tier = (SentenceTier)i;
                var b = new Button(() => game.EditDraft(d => d.SetSentence(d.Sentence == tier ? null : tier)))
                    { text = $"{CaseModel.SentenceLabel(tier)}\n<size=16>{CaseModel.SentenceExplained(tier)}</size>" };
                b.AddToClassList("jd-sentence");
                b.EnableInClassList("jd-sentence--on", draft.Sentence == tier);
                sentences.Add(b);
            }

            status.text = StatusText(game.DraftVerdict, draft, just);

            pickerList.Clear();
            if (pickingElementId != null)
            {
                var element = offense?.elements.FirstOrDefault(e => e.id == pickingElementId)
                              ?? just?.elements.FirstOrDefault(e => e.id == pickingElementId);
                pickerTitle.text = $"{CitationLabels.ElementTag(Book, draft, pickingElementId)}. {element?.Text}";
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

        VisualElement MakeRow(StatuteElement e, bool allowUnproven)
        {
            var draft = Draft;
            var row = new VisualElement();
            row.AddToClassList("jd-row");

            var label = new Label($"<b>{CitationLabels.ElementTag(Book, draft, e.id)}</b>\n{e.Text}");
            label.AddToClassList("jd-row__element");
            row.Add(label);

            string factId = draft.CitedFact(e.id);
            var fact = factId != null ? game.CurrentCase.FindFact(factId) : null;
            bool unproven = draft.IsUnproven(e.id);
            // The cited fact, with the document it came from underneath.
            string slotText = fact.HasValue ? $"\"{fact.Value.Text}\"\n{CitationLabels.SourceLine(fact.Value)}" : "—";
            if (unproven) slotText = fact.HasValue ? $"{Loc.T("Not proven")}\n{slotText}" : Loc.T("Not proven");
            var slot = new Label(slotText);
            slot.AddToClassList("jd-row__slot");
            slot.EnableInClassList("jd-row__slot--filled", fact.HasValue);
            slot.EnableInClassList("jd-row__slot--unproven", unproven);
            string elementId = e.id;
            slot.RegisterCallback<ClickEvent>(_ => OpenPicker(elementId));
            row.Add(slot);

            if (allowUnproven)
            {
                var toggle = new Button(() => game.EditDraft(d => d.SetUnproven(elementId, !d.IsUnproven(elementId))))
                    { text = Loc.T(unproven ? "Proven?" : "Not proven") };
                toggle.AddToClassList("btn");
                toggle.AddToClassList("btn--small");
                toggle.AddToClassList("jd-toggle");
                row.Add(toggle);
            }
            return row;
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
