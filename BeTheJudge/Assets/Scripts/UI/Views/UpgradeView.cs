using UnityEngine.UIElements;

namespace BeTheJudge.UI
{
    /// <summary>End of day: pick 1 of 3 upgrades, then the next day starts.</summary>
    public class UpgradeView : ScreenView
    {
        readonly Label title;
        readonly VisualElement list;

        public UpgradeView(VisualElement root, GameManager game) : base(root, game)
        {
            title = Q<Label>("upgrade-title");
            list = Q<VisualElement>("upgrade-list");
        }

        public override void OnShow() => Refresh();

        public override void Refresh()
        {
            title.text = Loc.F("Day {0} complete", Game.Run.day);
            list.Clear();
            foreach (var type in Game.UpgradeChoices)
            {
                var t = type;
                var card = new Button(() => Game.ChooseUpgrade(t)) { text = "" };
                card.AddToClassList("upgrade-card");
                AddLabel(card, UpgradeEffects.Title(t), "upgrade-card__title");
                AddLabel(card, UpgradeEffects.Description(t));
                AddLabel(card, Loc.F("Current level: {0}", Game.Run.Level(t)), "upgrade-card__level");
                list.Add(card);
            }
        }
    }
}
