using System.Collections.Generic;
using UnityEngine.UIElements;

namespace BeTheJudge.UI
{
    /// <summary>
    /// "Case closed": the gavel stamp and the courtroom's reaction on the stage, and a case file on the desk
    /// with the ruling and which evidence was / wasn't examined. The truth is NOT shown here.
    /// </summary>
    public class CaseSummaryView : ScreenView
    {
        readonly Label title, ruling, examinedHead, unexaminedHead;
        readonly VisualElement examined, unexamined, illegalBox, illegal;
        readonly Button next;

        public CaseSummaryView(VisualElement root, GameManager game) : base(root, game)
        {
            title = Q<Label>("cs-title");
            ruling = Q<Label>("cs-ruling");
            examinedHead = Q<Label>("cs-examined-head");
            unexaminedHead = Q<Label>("cs-unexamined-head");
            examined = Q<VisualElement>("cs-examined");
            unexamined = Q<VisualElement>("cs-unexamined");
            illegalBox = Q<VisualElement>("cs-illegal-box");
            illegal = Q<VisualElement>("cs-illegal");
            next = Q<Button>("cs-continue");
            next.clicked += () => Game.ContinueAfterCaseSummary();
        }

        public override void OnShow()
        {
            var rec = Game.LastRecord;
            if (rec == null) return;

            // Gavel moment (once). The reaction depends only on the ruling, so it can't leak the truth.
            bool convicted = rec.Decision.guilty;
            Stage.SetInteractive(false);
            Stage.Stamp(convicted ? "GUILTY" : "INNOCENT", good: !convicted);
            Stage.Say(Speaker.Courtroom, () => Loc.T("In the courtroom"), () => Game.LastRecord?.Case.Reaction(convicted));
            Refresh();
        }

        public override void Refresh()
        {
            var rec = Game.LastRecord;
            if (rec == null) return;
            var c = rec.Case;

            title.text = c.Title;
            ruling.text = $"{c.DefendantName}: {rec.Decision.RulingText()}";

            if (rec.Draft != null)
            {
                FillJudgment(rec, c);
            }
            else
            {
                examinedHead.text = Loc.T("Evidence you examined");
                unexaminedHead.text = Loc.T("Evidence you never examined");
                FillList(examined, rec.Examined, c, missing: false);
                FillList(unexamined, rec.Unexamined, c, missing: true);
            }

            // Read from the record, not the live session: during the fade the next case may already be open.
            illegal.Clear();
            SetVisible(illegalBox, rec.IllegalRulings.Count > 0);
            foreach (var (i, admitted) in rec.IllegalRulings)
                AddLabel(illegal, Loc.F(admitted ? "{0}: allowed" : "{0}: thrown out", c.evidence[i].Title), "case-file__item");

            next.text = Loc.T(Game.Day.HasNextCase && Game.State == GameState.CaseSummary ? "Next case" : "Face the press");
        }

        /// <summary>New format: the article, what was cited for each element, and facts picked up but never used.</summary>
        void FillJudgment(CaseRecord rec, CaseModel c)
        {
            var book = Game.LawBook;
            var draft = rec.Draft;
            examinedHead.text = Loc.T("Your judgment");
            unexaminedHead.text = Loc.T("Facts you picked up but did not cite");
            examined.Clear();
            unexamined.Clear();

            var offense = book.Find(draft.OffenseId);
            if (offense != null)
            {
                AddLabel(examined, offense.NumberAndTitle, "case-file__item");
                foreach (var e in offense.elements)
                {
                    var fact = draft.CitedFact(e.id) is string id ? c.FindFact(id) : null;
                    string cited = draft.IsUnproven(e.id) ? Loc.T("Not proven") : fact.HasValue ? fact.Value.Text : "—";
                    AddLabel(examined, $"- {e.Text}: {cited}", "case-file__item");
                }
            }
            var just = book.Find(draft.JustificationId);
            if (just != null) AddLabel(examined, just.NumberAndTitle, "case-file__item");

            var citedIds = new System.Collections.Generic.HashSet<string>();
            foreach (var s in new[] { offense, just })
                if (s != null) foreach (var e in s.elements) if (draft.CitedFact(e.id) is string id) citedIds.Add(id);
            bool any = false;
            foreach (var f in Game.CurrentSession != null && Game.CurrentSession.Case == c ? Game.CurrentSession.CollectedFacts : System.Linq.Enumerable.Empty<Fact>())
                if (!citedIds.Contains(f.Id)) { AddLabel(unexamined, "- " + f.Text, "case-file__item case-file__item--missing"); any = true; }
            if (!any) AddLabel(unexamined, Loc.T("None"), "case-file__item");
        }

        void FillList(VisualElement list, List<int> indices, CaseModel c, bool missing)
        {
            list.Clear();
            if (indices.Count == 0)
            {
                AddLabel(list, Loc.T("None"), "case-file__item");
                return;
            }
            foreach (int i in indices)
                AddLabel(list, "- " + c.evidence[i].Title, missing ? "case-file__item case-file__item--missing" : "case-file__item");
        }
    }
}
