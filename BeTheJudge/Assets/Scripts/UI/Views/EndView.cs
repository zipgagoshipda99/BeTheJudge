using UnityEngine.UIElements;

namespace BeTheJudge.UI
{
    /// <summary>Game over (fired) or campaign complete.</summary>
    public class EndView : ScreenView
    {
        readonly Label title, text;
        readonly VisualElement paperBox, paper, log;

        public EndView(VisualElement root, GameManager game) : base(root, game)
        {
            title = Q<Label>("end-title");
            text = Q<Label>("end-text");
            paperBox = Q<VisualElement>("end-paper-box");
            paper = Q<VisualElement>("end-paper");
            log = Q<VisualElement>("end-log");
            Q<Button>("end-restart").clicked += () => Game.NewGame();
        }

        public override void OnShow() => Refresh();

        public override void Refresh()
        {
            var run = Game.Run;
            if (Game.EndReason == EndReason.Fired)
            {
                title.text = Loc.T("You're fired");
                text.text = Loc.T("Your reputation hit 0. Too many wrong calls. The court has replaced you.");
            }
            else
            {
                title.text = Loc.F("You survived {0} days on the bench", Game.LastDay);
                string grade = Loc.T(run.reputation >= 80 ? "The public trusts you."
                    : run.reputation >= 50 ? "People have mixed feelings about you."
                    : "You kept your job, barely.");
                text.text = Loc.F("Final reputation: {0}. {1}", run.reputation, grade);
            }

            // Headlines about the last day's verdicts.
            paper.Clear();
            var headlines = Game.Chronicle.HeadlinesForDay(run.day);
            foreach (var h in headlines) AddLabel(paper, h, "");
            // What the last rulings brought back, which the run ended before the judge could read.
            var mail = Game.Chronicle.FollowUpsAfter(run.day);
            foreach (var m in mail) AddLabel(paper, m, "mail-item");
            SetVisible(paperBox, headlines.Count > 0 || mail.Count > 0);

            log.Clear();
            foreach (var line in Game.Chronicle.LogLines()) AddLabel(log, line);
        }
    }
}
