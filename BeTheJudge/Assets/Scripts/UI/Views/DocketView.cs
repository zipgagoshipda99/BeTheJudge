using UnityEngine.UIElements;

namespace BeTheJudge.UI
{
    /// <summary>Day start: morning paper + list of today's cases.</summary>
    public class DocketView : ScreenView
    {
        readonly Label title, bonus, count;
        readonly VisualElement paperBox, paperList, docketList, mailBox, mailList, noticeBox, noticeList;
        readonly Label noticeIntro;

        public DocketView(VisualElement root, GameManager game) : base(root, game)
        {
            title = Q<Label>("docket-title");
            bonus = Q<Label>("docket-bonus");
            count = Q<Label>("docket-count");
            paperBox = Q<VisualElement>("paper-box");
            paperList = Q<VisualElement>("paper-list");
            docketList = Q<VisualElement>("docket-list");
            mailBox = Q<VisualElement>("mail-box");
            mailList = Q<VisualElement>("mail-list");
            noticeBox = Q<VisualElement>("notice-box");
            noticeList = Q<VisualElement>("notice-list");
            noticeIntro = Q<Label>("notice-intro");
            Q<Button>("docket-next").clicked += () => Game.OpenNextCase();
        }

        public override void OnShow()
        {
            Q<ScrollView>("docket-scroll").scrollOffset = UnityEngine.Vector2.zero;   // each morning starts at the top
            Refresh();
        }

        public override void Refresh()
        {
            var run = Game.Run;
            title.text = Loc.F("Docket - Day {0}", run.day);

            // Yesterday's verdicts, as headlines.
            paperList.Clear();
            var headlines = run.day > 1 ? Game.Chronicle.HeadlinesForDay(run.day - 1) : new System.Collections.Generic.List<string>();
            foreach (var h in headlines) AddLabel(paperList, h, "");

            // Rulings from two days ago come back as letters and notices.
            mailList.Clear();
            var mail = Game.Chronicle.FollowUpsForDay(run.day);
            foreach (var m in mail) AddLabel(mailList, m, "mail-item");
            SetVisible(mailBox, mail.Count > 0);
            SetVisible(paperBox, headlines.Count > 0 || mail.Count > 0);

            bonus.text = run.day > 1 && run.morningBonus > 0 ? Loc.F("Good press this morning: +{0} reputation", run.morningBonus) : "";
            SetVisible(bonus, bonus.text.Length > 0);

            // The court notice: the articles that enter the criminal code today (one new idea per day).
            noticeList.Clear();
            var fresh = Game.LawBook != null ? Game.LawBook.NewOn(run.day) : new System.Collections.Generic.List<Statute>();
            noticeIntro.text = Loc.T(run.day == 1 ? "Your criminal code starts with these articles:" : "From today, the criminal code also includes:");
            foreach (var s in fresh)
                AddLabel(noticeList, $"<b>{s.NumberAndTitle}</b>  {s.Body}", "notice__line");
            SetVisible(noticeBox, fresh.Count > 0);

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
