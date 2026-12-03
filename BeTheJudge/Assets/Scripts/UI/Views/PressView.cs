using UnityEngine.UIElements;

namespace BeTheJudge.UI
{
    /// <summary>
    /// End-of-day press conference: one reporter question per case judged today, three answers.
    /// The player answers without knowing whether the verdict was right; scores appear in the Day Summary.
    /// </summary>
    public class PressView : ScreenView
    {
        readonly Label progress, reporter, question, about;
        readonly VisualElement answers;

        public PressView(VisualElement root, GameManager game) : base(root, game)
        {
            progress = Q<Label>("press-progress");
            reporter = Q<Label>("press-reporter");
            question = Q<Label>("press-question");
            about = Q<Label>("press-about");
            answers = Q<VisualElement>("press-answers");
        }

        public override void OnShow() => Refresh();

        public override void Refresh()
        {
            var day = Game.Day;
            var rec = day?.CurrentPressRecord;
            if (rec == null) return;

            progress.text = Loc.F("Question {0} of {1}", day.PressIndex + 1, day.Records.Count);
            reporter.text = PressRules.Reporter(day.PressIndex + day.Day);
            question.text = $"\"{rec.Case.PressQuestion(rec.Decision.guilty)}\"";
            about.text = Loc.F("About: {0}  |  Your ruling: {1}", rec.Case.Title, rec.Decision.RulingText())
                + (rec.Draft != null && rec.Draft.IsReduced ? "  |  " + rec.Draft.ArticleLine : "");

            answers.Clear();
            foreach (var stance in PressRules.Stances)
            {
                var s = stance;
                var card = new Button(() => Game.AnswerPress(s)) { text = "" };
                card.AddToClassList("press__answer");
                AddLabel(card, PressRules.Label(s), "press__answer-title");
                AddLabel(card, $"\"{PressRules.Line(s)}\"", "press__answer-line");
                AddLabel(card, PressRules.Risk(s), "press__answer-risk");
                answers.Add(card);
            }
        }
    }
}
