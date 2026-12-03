using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BeTheJudge.UI
{
    /// <summary>Base for one screen inside main.uxml. Views are plain classes owned by UIController.</summary>
    public abstract class ScreenView
    {
        protected readonly VisualElement Root;
        protected readonly GameManager Game;

        /// <summary>Shared courtroom stage (set by UIController).</summary>
        public CourtroomStage Stage { get; set; }

        protected ScreenView(VisualElement root, GameManager game)
        {
            Root = root;
            Game = game;
        }

        /// <summary>Called when this screen becomes active (one-time effects: animations, resets).</summary>
        public virtual void OnShow() { }

        /// <summary>Sets every text and state on the screen. Safe to call any time.</summary>
        public virtual void Refresh() { }

        /// <summary>Called when the player switches KR / EN while this screen is active.</summary>
        public virtual void OnLanguageChanged() => Refresh();

        protected T Q<T>(string name) where T : VisualElement => Root.Q<T>(name);

        protected static void SetVisible(VisualElement e, bool visible) => e.EnableInClassList("hidden", !visible);

        protected static Label AddLabel(VisualElement parent, string text, string cls = "body")
        {
            var l = new Label(text);
            if (!string.IsNullOrEmpty(cls)) foreach (var c in cls.Split(' ')) l.AddToClassList(c);
            parent.Add(l);
            return l;
        }
    }

    /// <summary>Main UI Toolkit controller: switches screens by GameState, keeps the header up to date, handles KR / EN.</summary>
    [RequireComponent(typeof(UIDocument))]
    public class UIController : MonoBehaviour
    {
        [SerializeField] GameManager game;
        [Tooltip("Optional art. Empty slots keep the placeholder shapes.")]
        [SerializeField] CourtArt courtArt = new();

        /// <summary>USS class for UXML text that is fixed and should be translated (its English text is the key).</summary>
        const string TranslateClass = "t";

        readonly Dictionary<GameState, (VisualElement screen, ScreenView view)> screens = new();
        ScreenView active;
        CourtroomStage stage;
        ScreenFader fader;
        MediaViewer mediaViewer;
        GavelOverlay gavel;
        DocumentReader caseFile;
        LawBookView lawBookView;
        JudgmentView judgmentView;
        VisualElement root;

        Label hdrDay, hdrRep, hdrTime;
        VisualElement hdrRepFill;
        Button hdrLang;

        // Start (not OnEnable) so UIDocument has already cloned main.uxml into its root.
        void Start()
        {
            if (game == null) game = FindFirstObjectByType<GameManager>();
            root = GetComponent<UIDocument>().rootVisualElement;

            hdrDay = root.Q<Label>("hdr-day");
            hdrRep = root.Q<Label>("hdr-rep");
            hdrTime = root.Q<Label>("hdr-time");
            hdrTime.AddManipulator(new TermTooltip(() => new Glossary.Entry(Loc.T("Court time"),
                Loc.T("Asking the law clerk for advice uses court time. It resets every morning.")), marked: false));
            hdrRepFill = root.Q("hdr-rep-fill");
            hdrLang = root.Q<Button>("hdr-lang");
            hdrLang.clicked += Loc.Toggle;
            root.Q<Button>("hdr-newgame").clicked += () => game.NewGame();
            stage = new CourtroomStage(root.Q("stage"), courtArt);
            fader = new ScreenFader(root.Q("fader"));
            mediaViewer = new MediaViewer(root, game);
            gavel = new GavelOverlay(root);
            caseFile = new DocumentReader(root, game, mediaViewer);
            lawBookView = new LawBookView(root, game);
            judgmentView = new JudgmentView(root, game);
            // The court screen in the stage opens the case file on its first photo / video / chart.
            root.Q("court-screen").RegisterCallback<ClickEvent>(_ =>
            {
                var c = game.CurrentCase;
                if (game.State != GameState.Bench || c == null) return;
                caseFile.Open(System.Math.Max(0, c.documents.FindIndex(d => d.OnCourtScreen)));
            });

            Register(GameState.Docket, "docket-screen", r => new DocketView(r, game));
            Register(GameState.Trial, "trial-screen", r => new TrialView(r, game, mediaViewer));
            Register(GameState.Hearing, "hearing-screen", r => new HearingView(r, game, root));
            Register(GameState.Bench, "bench-screen", r => new BenchView(r, game, caseFile, lawBookView, judgmentView, gavel,
                new TutorialGuide(root, game, stage), new ClerkBell(root, game, stage)));
            Register(GameState.Verdict, "verdict-screen", r => new VerdictView(r, game, gavel));
            Register(GameState.CaseSummary, "case-summary-screen", r => new CaseSummaryView(r, game));
            Register(GameState.Press, "press-screen", r => new PressView(r, game));
            Register(GameState.DaySummary, "day-summary-screen", r => new DaySummaryView(r, game));
            Register(GameState.Upgrade, "upgrade-screen", r => new UpgradeView(r, game));
            Register(GameState.End, "end-screen", r => new EndView(r, game));

            foreach (var s in screens.Values)
            {
                s.screen.AddToClassList("hidden");
                s.view.Stage = stage;
            }

            ApplyStaticTexts();

            game.StateChanged += OnStateChanged;
            game.StatsChanged += OnStatsChanged;
            Loc.Changed += OnLanguageChanged;

            // GameManager.Start may already have run before we subscribed.
            if (game.Run != null) OnStateChanged(game.State);
        }

        void OnDestroy()
        {
            Loc.Changed -= OnLanguageChanged; // static event: must unsubscribe
            if (game == null) return;
            game.StateChanged -= OnStateChanged;
            game.StatsChanged -= OnStatsChanged;
        }

        void Register(GameState state, string name, System.Func<VisualElement, ScreenView> make)
        {
            var screen = root.Q(name);
            screens[state] = (screen, make(screen));
        }

        /// <summary>Translates every UXML element tagged with class "t". The original English is kept in userData.</summary>
        void ApplyStaticTexts()
        {
            root.Query<TextElement>(className: TranslateClass).ForEach(e =>
            {
                if (e.userData is not string english)
                {
                    english = e.text;
                    e.userData = english;
                }
                e.text = Loc.T(english);
            });
            hdrLang.text = Loc.Code;
            hdrLang.tooltip = Loc.T("Switch language (English / Korean)");
        }

        void OnLanguageChanged()
        {
            ApplyStaticTexts();
            stage.OnLanguageChanged();
            mediaViewer.OnLanguageChanged();
            UpdateHeader();
            active?.OnLanguageChanged();
        }

        void OnStateChanged(GameState state)
        {
            // First screen appears instantly; every later change fades through black.
            if (active == null) ShowScreen(state);
            else fader.Run(() => ShowScreen(state));
        }

        void ShowScreen(GameState state)
        {
            if (state != GameState.Trial && state != GameState.Bench) mediaViewer.Close();
            if (state != GameState.Bench)
            {
                caseFile.Close();
                lawBookView.Close();
                judgmentView.Close();
            }
            foreach (var kv in screens)
                kv.Value.screen.EnableInClassList("hidden", kv.Key != state);

            // The courtroom is on screen while a case is being heard, judged and resolved.
            stage.SetVisible(state is GameState.Hearing or GameState.Trial or GameState.Bench or GameState.Verdict or GameState.CaseSummary);
            // Hearing = cutscene: the courtroom fills the screen and the desk is hidden.
            root.Q("app").EnableInClassList("app--hearing", state == GameState.Hearing);
            stage.SetCinematic(state == GameState.Hearing);

            active = screens[state].view;
            active.OnShow();
            UpdateHeader();
        }

        void OnStatsChanged()
        {
            UpdateHeader();
            active?.Refresh();
        }

        void UpdateHeader()
        {
            var run = game.Run;
            if (run == null) return;

            hdrDay.text = Loc.F("Day {0} of {1}", run.day, game.LastDay);
            hdrRep.text = Loc.F("Reputation: {0}", run.reputation);
            hdrTime.text = Loc.F("Court time: {0} / {1}", game.Day.CourtTimeLeft, game.Day.CourtTimeMax);

            float pct = run.reputation / (float)SaveData.MaxReputation;
            hdrRepFill.style.width = Length.Percent(pct * 100f);
            hdrRepFill.EnableInClassList("low", run.reputation <= 25);
            hdrRepFill.EnableInClassList("mid", run.reputation > 25 && run.reputation <= 45);
        }
    }
}
