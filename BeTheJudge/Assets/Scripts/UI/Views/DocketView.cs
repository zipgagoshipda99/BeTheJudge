using UnityEngine.UIElements;

namespace BeTheJudge.UI
{
    /// <summary>Day start: morning paper + list of today's cases.</summary>
    public class DocketView : ScreenView
    {
        readonly Label title, bonus, count;
        readonly VisualElement paperBox, paperList, docketList;

        public DocketView(VisualElement root, GameManager game) : base(root, game)
        {
            title = Q<Label>("docket-title");
            bonus = Q<Label>("docket-bonus");
            count = Q<Label>("docket-count");
            paperBox = Q<VisualElement>("paper-box");
            paperList = Q<VisualElement>("paper-list");
            docketList = Q<VisualElement>("docket-list");
            Q<Button>("docket-next").clicked += () => Game.OpenNextCase();
        }

        public override void OnShow() => Refresh();

        public override void Refresh()
        {
            var run = Game.Run;
            title.text = Loc.F("Docket - Day {0}", run.day);

            // Yesterday's verdicts, as headlines.
            paperList.Clear();
            var headlines = run.day > 1 ? Game.Chronicle.HeadlinesForDay(run.day - 1) : new System.Collections.Generic.List<string>();
            SetVisible(paperBox, headlines.Count > 0);
            foreach (var h in headlines) AddLabel(paperList, h, "");

            bonus.text = run.day > 1 && run.morningBonus > 0 ? Loc.F("Good press this morning: +{0} reputation", run.morningBonus) : "";
            SetVisible(bonus, bonus.text.Length > 0);

            count.text = Loc.F("Cases today: {0}", Game.Day.Cases.Count);
            docketList.Clear();
            foreach (var c in Game.Day.Cases)
            {
                var card = new VisualElement();
                card.AddToClassList("docket-card");
                AddLabel(card, c.Title, "h3");
                AddLabel(card, Loc.F("Defendant: {0}   |   Charge: {1}", c.DefendantName, c.Charge));
                AddLabel(card, c.ChargeExplained, "muted");
                docketList.Add(card);
            }
        }
    }
}
