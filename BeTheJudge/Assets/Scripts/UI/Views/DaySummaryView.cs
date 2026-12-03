using UnityEngine.UIElements;

namespace BeTheJudge.UI
{
    /// <summary>
    /// The truth comes out: for each case today, what really happened, how the verdict scored,
    /// and how the press answer scored. Reputation was applied just before this screen.
    /// </summary>
    public class DaySummaryView : ScreenView
    {
        readonly Label title, rep;
        readonly VisualElement list;
        readonly Button next;

        public DaySummaryView(VisualElement root, GameManager game) : base(root, game)
        {
            title = Q<Label>("ds-title");
            rep = Q<Label>("ds-rep");
            list = Q<VisualElement>("ds-cases");
            next = Q<Button>("ds-continue");
            next.clicked += () => Game.ContinueAfterDaySummary();
        }

        public override void OnShow() => Refresh();

        public override void Refresh()
        {
            var day = Game.Day;
            if (day == null) return;

            title.text = Loc.F("Day {0} - The truth comes out", day.Day);
            rep.text = Loc.F("Reputation: {0} -> {1}", day.ReputationAtStart, Game.Run.reputation);

            list.Clear();
            foreach (var rec in day.Records)
            {
                var block = new VisualElement();
                block.AddToClassList("day-case");
                AddLabel(block, rec.Case.Title, "day-case__title");
                AddLabel(block, $"{rec.Case.DefendantName}: {rec.Decision.RulingText()}");

                var outcome = AddLabel(block, rec.Result.Title, "result-title");
                outcome.EnableInClassList("good", rec.Result.outcome == VerdictOutcome.Correct);
                outcome.EnableInClassList("bad", rec.Result.IsWrong);
                outcome.EnableInClassList("mixed", rec.Result.outcome is VerdictOutcome.Partial or VerdictOutcome.LawfulRelease);

                AddLabel(block, rec.Result.TruthReveal);
                foreach (var line in rec.Result.breakdown) AddLabel(block, line.Text, "breakdown-line");
                if (rec.Draft != null)
                {
                    var memoBox = new VisualElement();
                    memoBox.AddToClassList("memo");
                    AddLabel(memoBox, Loc.T("Review memo"), "memo__head");
                    foreach (var line in Game.MemoFor(rec)) AddLabel(memoBox, line, "memo-line");
                    block.Add(memoBox);
                }
                if (rec.PressScore.HasValue)
                    AddLabel(block, Loc.F("Press: {0}", rec.PressScore.Value.Text), "breakdown-line");

                int total = rec.TotalDelta;
                AddLabel(block, Loc.F("Total: {0}", (total >= 0 ? "+" : "") + total), "day-case__total");
                list.Add(block);
            }

            next.text = Loc.T(Game.IsFired ? "Reputation 0 - you're fired"
                : Game.IsLastDay ? "See how it ended"
                : "Choose an upgrade");
        }
    }
}
