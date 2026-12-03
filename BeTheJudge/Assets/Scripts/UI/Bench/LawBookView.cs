using UnityEngine.UIElements;

namespace BeTheJudge.UI
{
    /// <summary>
    /// The criminal code on the desk: contents on the left page, the open article on the right.
    /// An offense or a defence can be applied to the judgment from its page.
    /// </summary>
    public class LawBookView
    {
        readonly GameManager game;
        readonly VisualElement overlay, elements;
        readonly ScrollView toc;
        readonly Label number, title, body, penalty, note;
        readonly Button apply;

        int pageIndex;

        public bool IsOpen => !overlay.ClassListContains("hidden");

        public LawBookView(VisualElement root, GameManager game)
        {
            this.game = game;
            overlay = root.Q("law-overlay");
            toc = root.Q<ScrollView>("law-toc");
            elements = root.Q("law-elements");
            number = root.Q<Label>("law-number");
            title = root.Q<Label>("law-title");
            body = root.Q<Label>("law-body");
            penalty = root.Q<Label>("law-penalty");
            note = root.Q<Label>("law-note");
            // On the charged article's page, the title explains the charge in plain words (as on the docket).
            title.AddManipulator(new TermTooltip(() =>
                game.CurrentCase is { } c && Current != null && Current.id == c.chargeStatuteId && !string.IsNullOrEmpty(c.ChargeExplained)
                    ? new Glossary.Entry(c.Charge, c.ChargeExplained) : default, marked: false));
            apply = root.Q<Button>("law-apply");

            root.Q<Button>("law-close").clicked += Close;
            apply.clicked += ApplyCurrent;
        }

        LawBook Book => game.LawBook;
        Statute Current => Book != null && pageIndex < Book.statutes.Count ? Book.statutes[pageIndex] : null;

        public void Open()
        {
            if (Book == null) return;
            overlay.RemoveFromClassList("hidden");
            overlay.BringToFront();
            Refresh();
        }

        public void Close() => overlay.AddToClassList("hidden");

        public void Turn(int index)
        {
            if (Book != null && index >= 0 && index < Book.statutes.Count && !Book.statutes[index].InForce(game.Run.day)) return;
            pageIndex = index;
            Refresh();
        }

        /// <summary>The judge corrected the charge to a lesser crime (a dramatic moment the bench stages).</summary>
        public event System.Action<Statute> ChargeCorrected;

        public void ApplyCurrent()
        {
            var s = Current;
            if (s == null || !s.CanApply) return;
            var draft = game.CurrentSession?.Draft;
            bool correcting = s.kind == StatuteKind.Offense && draft != null && s.id != draft.OffenseId && s.id != draft.ChargeId && draft.CanReduceTo(s);
            game.EditDraft(d =>
            {
                if (s.kind == StatuteKind.Offense) d.ReduceTo(s);   // only the charge or a lesser crime it includes
                else if (d.JustificationId == s.id) d.RemoveJustification();
                else d.ApplyStatute(s);
            });
            if (correcting) ChargeCorrected?.Invoke(s);
        }

        public void Refresh()
        {
            if (!IsOpen || Book == null) return;
            var draft = game.CurrentSession?.Draft;

            toc.Clear();
            StatuteKind? chapter = null;
            for (int i = 0; i < Book.statutes.Count; i++)
            {
                int index = i;
                var s = Book.statutes[i];
                if (!s.InForce(game.Run.day)) continue;   // not in the code yet: it arrives with a court notice
                if (chapter != s.kind)
                {
                    chapter = s.kind;
                    var head = new Label(ChapterName(s.kind));
                    head.AddToClassList("law-toc-chapter");
                    if (s.kind == StatuteKind.Justification) head.AddManipulator(TermTooltip.For("defences"));
                    toc.Add(head);
                }
                var item = new Label(s.NumberAndTitle);
                item.AddToClassList("law-toc-item");
                item.EnableInClassList("law-toc-item--active", i == pageIndex);
                item.EnableInClassList("law-toc-item--applied", draft != null && (draft.OffenseId == s.id || draft.JustificationId == s.id));
                item.RegisterCallback<ClickEvent>(_ => Turn(index));
                toc.Add(item);
            }

            var cur = Current;
            if (cur == null) return;
            number.text = cur.number;
            title.text = cur.Title;
            body.text = cur.Body;
            penalty.text = cur.Penalty;
            penalty.EnableInClassList("hidden", string.IsNullOrEmpty(cur.Penalty));

            elements.Clear();
            for (int i = 0; i < cur.elements.Count; i++)
            {
                var l = new Label($"{i + 1}. {cur.elements[i].Text}");
                l.AddToClassList("law-element");
                elements.Add(l);
            }

            RefreshButton(cur, draft);
        }

        /// <summary>
        /// Offense pages: the current offense is "applied"; the charge (when reduced) can be returned to; a lesser crime
        /// the charge includes can be corrected to; any other crime can't replace the charge. Defence pages toggle.
        /// </summary>
        void RefreshButton(Statute cur, JudgmentDraft draft)
        {
            note.text = "";
            if (draft == null || !cur.CanApply)
            {
                apply.AddToClassList("hidden");
                return;
            }

            if (cur.kind == StatuteKind.Justification && draft.RaisedDefenceId == cur.id)
            {
                apply.AddToClassList("hidden");
                note.text = Loc.T("Raised by the defence. Rule on it in the judgment.");
                return;
            }

            if (cur.kind == StatuteKind.Justification)
            {
                apply.RemoveFromClassList("hidden");
                apply.SetEnabled(draft.RaisedDefenceId == null);
                apply.SetEnabled(true);
                apply.text = Loc.T(draft.JustificationId == cur.id ? "Remove this defence" : "Accept this defence");
                return;
            }

            if (cur.id == draft.ChargeId && cur.lesserIncludedIds.Count > 0)
                note.text = Loc.F("Can be corrected to: {0}",
                    string.Join(", ", cur.lesserIncludedIds.ConvertAll(id => Book.Find(id)?.NumberAndTitle)));

            if (!draft.CanReduceTo(cur))
            {
                apply.AddToClassList("hidden");
                note.text = Loc.T("A different crime from the charged facts. It can't replace the charge.");
                return;
            }

            apply.RemoveFromClassList("hidden");
            bool isCurrent = draft.OffenseId == cur.id;
            apply.SetEnabled(!isCurrent);
            apply.text = Loc.T(isCurrent ? "Applied to the judgment"
                : cur.id == draft.ChargeId ? "Return to the charged crime"
                : "Correct the charge to this crime");
        }

        static string ChapterName(StatuteKind k) => Loc.T(k switch
        {
            StatuteKind.Offense => "Crimes",
            StatuteKind.Justification => "Defences",
            _ => "Court rules"
        });
    }
}
