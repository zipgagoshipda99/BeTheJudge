using System.Collections;
using System.Reflection;
using BeTheJudge;
using BeTheJudge.UI;
using UnityEngine;
using UnityEngine.UIElements;

// Agent-only playtest driver (outside Assets/): walks through Day 1 like a player so each step can be screenshotted.
public static class Playtest
{
    static GameManager Game => Object.FindFirstObjectByType<GameManager>();
    static UIController Ui => Object.FindFirstObjectByType<UIController>();
    static VisualElement Root => Object.FindFirstObjectByType<UIDocument>().rootVisualElement;

    static T Field<T>(string name) =>
        (T)typeof(UIController).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(Ui);

    static ScreenView View(GameState s)
    {
        var dict = (IDictionary)typeof(UIController).GetField("screens", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(Ui);
        var t = dict[s];
        return (ScreenView)t.GetType().GetField("Item2").GetValue(t);
    }

    static void Click(string name)
    {
        var e = Root.Q(name);
        using var evt = ClickEvent.GetPooled();
        evt.target = e;
        e.SendEvent(evt);
    }

    public static string Start()
    {
        TutorialProgress.Reset();
        Loc.Set(Language.KR);
        Game.NewGame();
        return Game.State.ToString();
    }

    public static string NextCase() { Game.OpenNextCase(); return Game.State.ToString(); }
    public static string SkipHearing() { Game.FinishHearing(); return Game.State.ToString(); }

    public static string OpenCaseFile(int doc) { Field<DocumentReader>("caseFile").Open(doc); return "file " + doc; }
    public static string Pick(string fact) { Game.ToggleFact(fact); return fact; }
    public static string CloseAll()
    {
        Field<DocumentReader>("caseFile").Close();
        Field<LawBookView>("lawBookView").Close();
        Field<JudgmentView>("judgmentView").Close();
        Field<MediaViewer>("mediaViewer").Close();
        return "closed";
    }

    public static string CourtScreen(int doc)
    {
        var r = Field<DocumentReader>("caseFile");
        r.Open(doc);
        r.ShowOnCourtScreen();
        return "screen " + doc;
    }

    public static string Zoom(float x, float y) { Field<MediaViewer>("mediaViewer").ToggleZoom(new Vector2(x, y)); return "zoom"; }
    public static string InspectObject(int i) { Field<MediaViewer>("mediaViewer").Inspect(i); return "inspect " + i; }

    public static string LawBook(int page) { var b = Field<LawBookView>("lawBookView"); b.Open(); b.Turn(page); return "page " + page; }
    public static string LawPage(string id) => LawBook(Game.LawBook.statutes.FindIndex(x => x.id == id));
    public static string Sentence(int tier) { Game.EditDraft(d => d.SetSentence((SentenceTier)tier)); return "sentence " + tier; }
    // Skip a case quickly (judgment unimportant): deliver whatever is drafted and move past the summary screens.
    public static string QuickJudge()
    {
        if (Game.State == GameState.Hearing) Game.FinishHearing();
        Game.EditDraft(d => d.SetSentence(SentenceTier.Fine));
        Game.DeliverJudgment();
        return Game.State.ToString();
    }
    public static string ApplyPage() { Field<LawBookView>("lawBookView").ApplyCurrent(); return "applied"; }

    public static string Judgment() { Field<JudgmentView>("judgmentView").Open(); return "judgment"; }
    public static string Picker(string element) { Field<JudgmentView>("judgmentView").OpenPicker(element); return "picker"; }
    public static string Cite(string element, string fact) { Field<JudgmentView>("judgmentView").Cite(element, fact); return "cited"; }
    public static string Unproven(string element) { Field<JudgmentView>("judgmentView").AnswerUnproven(element); return "unproven"; }
    /// <summary>Moves the pointer over an element (by name, or "row-tag" for the first element tag), like a real hover.</summary>
    public static string Hover(string name)
    {
        var e = name == "row-tag" ? Root.Q(className: "jd-row__tag") : Root.Q(name);
        var pos = e.worldBound.center;
        foreach (var p in new[] { pos + new Vector2(0, -400), pos })
        {
            using var evt = PointerMoveEvent.GetPooled(new Event { type = EventType.MouseMove, mousePosition = p });
            e.panel.visualTree.SendEvent(evt);
        }
        var tip = Root.panel.visualTree.Q<Label>("term-tooltip");
        return tip == null ? "no tip" : (tip.ClassListContains("hidden") ? "hidden: " : "shown: ") + tip.text;
    }

    /// <summary>Presses a button with a real mouse down/up at its centre (Button.clicked fires).</summary>
    public static string Press(string name)
    {
        var e = Root.Q(name);
        var pos = e.worldBound.center;
        foreach (var type in new[] { EventType.MouseDown, EventType.MouseUp })
        {
            using var evt = type == EventType.MouseDown
                ? (EventBase)PointerDownEvent.GetPooled(new Event { type = type, mousePosition = pos, button = 0 })
                : PointerUpEvent.GetPooled(new Event { type = type, mousePosition = pos, button = 0 });
            e.panel.visualTree.SendEvent(evt);
        }
        return (e as TextElement)?.text ?? name;
    }

    public static string Counter(string element) { Field<JudgmentView>("judgmentView").PickCounterEvidence(element); return "counter picker"; }

    public static string Gavel() { Click("desk-gavel"); return Field<GavelOverlay>("gavel").IsOpen ? "gavel open" : "gavel closed"; }
    public static string Strike() { Field<GavelOverlay>("gavel").Strike(); return "strike " + Field<GavelOverlay>("gavel").Strikes; }

    public static string Continue()
    {
        switch (Game.State)
        {
            case GameState.CaseSummary: Game.ContinueAfterCaseSummary(); break;
            case GameState.DaySummary: Game.ContinueAfterDaySummary(); break;
        }
        return Game.State.ToString();
    }

    public static string Answer(int stance) { Game.AnswerPress((PressStance)stance); return Game.State.ToString(); }

    public static string Finish() { CloseAll(); Loc.Set(Language.EN); return "done"; }
}
