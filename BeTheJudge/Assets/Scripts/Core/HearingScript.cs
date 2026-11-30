using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BeTheJudge
{
    /// <summary>Who the judge looks at while a hearing line is spoken.</summary>
    public enum HearingFocus
    {
        Wide,        // the whole courtroom
        Defendant,
        Prosecutor,
        Defense
    }

    public enum HearingSpeaker
    {
        Clerk,
        Prosecutor,
        Defense
    }

    /// <summary>One line of the opening hearing. Text is a function so it follows KR / EN switches.</summary>
    public readonly struct HearingLine
    {
        public readonly HearingSpeaker Speaker;
        public readonly HearingFocus Focus;
        readonly Func<string> text;

        public HearingLine(HearingSpeaker speaker, HearingFocus focus, Func<string> text)
        {
            Speaker = speaker;
            Focus = focus;
            this.text = text;
        }

        public string Text => text();
    }

    /// <summary>
    /// Builds the opening hearing of a case: the clerk opens court, reads the summary (looking at the defendant),
    /// then the prosecutor and the defense lawyer speak, one sentence per line, like a visual novel.
    /// </summary>
    public static class HearingScript
    {
        static readonly Regex SentenceEnd = new(@"(?<=[.!?])\s+");

        public static List<HearingLine> For(CaseModel c)
        {
            var lines = new List<HearingLine>
            {
                new(HearingSpeaker.Clerk, HearingFocus.Wide,
                    () => Loc.F("All rise. Court is now in session: State v. {0}. Charge: {1}.", c.DefendantName, c.Charge))
            };
            AddSentences(lines, HearingSpeaker.Clerk, HearingFocus.Defendant, () => c.Summary);
            AddSentences(lines, HearingSpeaker.Prosecutor, HearingFocus.Prosecutor, () => c.ProsecutionStatement);
            AddSentences(lines, HearingSpeaker.Defense, HearingFocus.Defense, () => c.DefenseStatement);
            lines.Add(new(HearingSpeaker.Clerk, HearingFocus.Wide, () => Loc.T("The court will now review the case file.")));
            return lines;
        }

        /// <summary>One line per sentence. The split is redone in the current language every time the text is read.</summary>
        static void AddSentences(List<HearingLine> lines, HearingSpeaker who, HearingFocus focus, Func<string> source)
        {
            int count = Split(source()).Length;
            for (int i = 0; i < count; i++)
            {
                int index = i;
                lines.Add(new HearingLine(who, focus, () =>
                {
                    var parts = Split(source());
                    // A translation can have a different sentence count: the last line takes whatever is left.
                    if (index >= parts.Length) return "";
                    return index == count - 1 ? string.Join(" ", parts, index, parts.Length - index) : parts[index];
                }));
            }
        }

        static string[] Split(string text) =>
            string.IsNullOrWhiteSpace(text) ? Array.Empty<string>() : SentenceEnd.Split(text.Trim());
    }
}
