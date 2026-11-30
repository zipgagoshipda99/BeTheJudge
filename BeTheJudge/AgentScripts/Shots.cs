using System.Reflection;
using BeTheJudge;
using BeTheJudge.UI;
using UnityEngine;

// Agent-only helper (outside Assets/, not part of the game): puts the running game into
// specific states so screenshots can be taken. Run with `unity command script run`.
public static class Shots
{
    static GameManager Game => Object.FindFirstObjectByType<GameManager>();
    static UIController Ui => Object.FindFirstObjectByType<UIController>();

    static T Field<T>(string name) =>
        (T)typeof(UIController).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(Ui);

    public static string Bench()
    {
        Loc.Set(Language.KR);
        Game.NewGame();
        Game.OpenNextCase();
        return Game.State.ToString();
    }

    public static string CaseFile()
    {
        Field<DocumentReader>("caseFile").Open(1);   // Ellen Park's statement
        Game.ToggleFact("own.mine");
        return "case file";
    }

    public static string Judgment()
    {
        Field<DocumentReader>("caseFile").Close();
        Game.EditDraft(d => { d.ApplyStatute(Game.LawBook.Find("c12")); d.Cite("c12.owned", "own.mine"); });
        Game.ToggleFact("pol.shared");
        Game.ToggleFact("seize.hoodie");
        var j = Field<JudgmentView>("judgmentView");
        j.Open();
        j.OpenPicker("c12.took");
        return "judgment";
    }

    public static string CaseFileCited()
    {
        Field<JudgmentView>("judgmentView").Close();
        Field<DocumentReader>("caseFile").Open(1);
        return "case file with cited tag";
    }

    public static string LawBook()
    {
        Field<DocumentReader>("caseFile").Close();
        var b = Field<LawBookView>("lawBookView");
        b.Open();
        b.Turn(0);
        return "law book";
    }

    static HearingView Hearing()
    {
        var dict = (System.Collections.IDictionary)typeof(UIController)
            .GetField("screens", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(Ui);
        var tuple = dict[GameState.Hearing];
        return (HearingView)tuple.GetType().GetField("Item2").GetValue(tuple);
    }

    public static string HearingStart()
    {
        TutorialProgress.Reset();
        Loc.Set(Language.KR);
        Game.NewGame();
        Game.OpenNextCase();
        return Game.State.ToString();
    }

    /// <summary>Moves the hearing forward n lines (each line: finish typing, then next).</summary>
    public static string HearingAdvance(int lines)
    {
        var h = Hearing();
        for (int i = 0; i < lines * 2; i++) h.Advance();
        h.Advance(); // finish typing the line we stopped on
        return $"line {h.LineIndex + 1} / {h.LineCount}";
    }

    public static string ToBench()
    {
        Game.FinishHearing();
        return Game.State.ToString();
    }

    public static string Close()
    {
        Field<LawBookView>("lawBookView").Close();
        Loc.Set(Language.EN);
        return "closed";
    }
}
