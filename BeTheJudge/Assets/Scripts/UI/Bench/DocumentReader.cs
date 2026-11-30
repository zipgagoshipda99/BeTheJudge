using UnityEngine.UIElements;

namespace BeTheJudge.UI
{
    /// <summary>
    /// The case file opened on the desk: document tabs on the left, one big paper in the middle.
    /// Clicking a line picks it up as a fact (highlighter); clicking again puts it back.
    /// Photos, videos and body charts open on the court screen (MediaViewer).
    /// </summary>
    public class DocumentReader
    {
        readonly GameManager game;
        readonly MediaViewer screen;
        readonly VisualElement overlay, tabs, lines, screenBox;
        readonly Label title, header, screenLabel;
        readonly ScrollView paper;

        int docIndex;

        public bool IsOpen => !overlay.ClassListContains("hidden");

        public DocumentReader(VisualElement root, GameManager game, MediaViewer screen)
        {
            this.game = game;
            this.screen = screen;
            overlay = root.Q("doc-overlay");
            tabs = root.Q("doc-tabs");
            lines = root.Q("doc-lines");
            screenBox = root.Q("doc-screen");
            title = root.Q<Label>("doc-title");
            header = root.Q<Label>("doc-header");
            screenLabel = root.Q<Label>("doc-screen-label");
            paper = root.Q<ScrollView>("doc-paper");

            root.Q<Button>("doc-close").clicked += Close;
            screenBox.RegisterCallback<ClickEvent>(_ => ShowOnCourtScreen());
        }

        CaseModel Case => game.CurrentCase;

        public void Open(int index = 0)
        {
            if (Case == null || !Case.UsesJudgment) return;
            overlay.RemoveFromClassList("hidden");
            overlay.BringToFront();
            Select(index);
        }

        public void Close() => overlay.AddToClassList("hidden");

        /// <summary>Opens the case file on a specific document (e.g. "Open the source document" from the judgment).</summary>
        public void OpenDocument(string documentId)
        {
            if (Case == null) return;
            Open(System.Math.Max(0, Case.documents.FindIndex(d => d.id == documentId)));
        }

        public void Select(int index)
        {
            docIndex = UnityEngine.Mathf.Clamp(index, 0, Case.documents.Count - 1);
            paper.scrollOffset = UnityEngine.Vector2.zero;
            Refresh();
        }

        /// <summary>Puts the current photo / video / body chart on the court screen (first look costs court time).</summary>
        public void ShowOnCourtScreen()
        {
            var doc = Case?.documents[docIndex];
            if (doc == null || !doc.OnCourtScreen) return;
            if (!game.ReviewDocument(doc.id)) return; // no court time left
            var session = game.CurrentSession;
            screen.Open(doc.Title, doc.media, doc.kind == DocumentKind.InjuryChart,
                (f, o) => session.IsCollected(doc.ObjectId(f, o)),
                (f, o) => { if (!session.IsCollected(doc.ObjectId(f, o))) game.ToggleFact(doc.ObjectId(f, o)); });
        }

        public void Refresh()
        {
            if (!IsOpen || Case == null) return;
            var session = game.CurrentSession;

            tabs.Clear();
            for (int i = 0; i < Case.documents.Count; i++)
            {
                int index = i;
                var d = Case.documents[i];
                var tab = new Label(d.Title);
                tab.AddToClassList("doc-tab");
                tab.AddToClassList(d.submittedBy == Side.Prosecution ? "doc-tab--pros" : "doc-tab--def");
                tab.EnableInClassList("doc-tab--active", i == docIndex);
                tab.RegisterCallback<ClickEvent>(_ => Select(index));
                tabs.Add(tab);
            }

            var doc = Case.documents[docIndex];
            title.text = doc.Title;
            header.text = doc.Header;

            lines.Clear();
            for (int i = 0; i < doc.lines.Count; i++)
            {
                string id = doc.LineId(i);
                // Lines already used in the judgment carry a tag, so the link shows from this side too.
                string usedIn = CitationLabels.CitedIn(game.LawBook, session.Draft, id);
                string tag = usedIn.Length > 0 ? $"  <size=75%><color=#7A4B1E>[{Loc.F("Cited in {0}", usedIn)}]</color></size>" : "";
                var line = new Label(doc.lines[i].Text + tag);
                line.AddToClassList("doc-line");
                line.EnableInClassList("doc-line--picked", session.IsCollected(id));
                line.RegisterCallback<ClickEvent>(_ => game.ToggleFact(id));
                lines.Add(line);
            }

            screenBox.EnableInClassList("hidden", !doc.OnCourtScreen);
            if (doc.OnCourtScreen)
            {
                bool reviewed = session.IsReviewed(doc.id);
                screenLabel.text = Loc.T(reviewed ? "Show on the court screen"
                    : game.Day.CourtTimeLeft > 0 ? "Show on the court screen (1 court time)"
                    : "No court time left today");
            }
        }
    }
}
