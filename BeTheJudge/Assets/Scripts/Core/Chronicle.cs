using System.Collections.Generic;

namespace BeTheJudge
{
    /// <summary>
    /// The saved history of verdicts, and the texts made from it (newspaper headlines, ruling log).
    /// Stores data, not sentences, so every text appears in the current language.
    /// </summary>
    public class Chronicle
    {
        readonly List<VerdictLogEntry> log;
        readonly CaseLibrary library;

        public Chronicle(List<VerdictLogEntry> log, CaseLibrary library)
        {
            this.log = log;
            this.library = library;
        }

        public void Record(int day, CaseRecord rec) => log.Add(new VerdictLogEntry
        {
            day = day,
            caseId = rec.Case.name,
            guilty = rec.Decision.guilty,
            sentence = rec.Decision.sentence,
            outcome = rec.Result.outcome,
            appeal = rec.Result.reliedOnIllegalEvidence
        });

        /// <summary>Newspaper headlines about the verdicts delivered on the given day.</summary>
        public List<string> HeadlinesForDay(int day)
        {
            var list = new List<string>();
            foreach (var e in log)
            {
                var c = e.day == day ? library.Find(e.caseId) : null;
                if (c == null) continue;
                string h = VerdictResult.HeadlineFor(c, e.outcome, e.appeal);
                if (!string.IsNullOrEmpty(h)) list.Add(h);
            }
            return list;
        }

        public List<string> LogLines()
        {
            var list = new List<string>();
            foreach (var e in log)
            {
                var c = library.Find(e.caseId);
                if (c == null) continue;
                list.Add(Loc.F("Day {0}  {1}: {2}  ->  {3}", e.day, c.DefendantName,
                    JudgeDecision.RulingText(e.guilty, e.sentence), VerdictResult.TitleFor(e.outcome)));
            }
            return list;
        }
    }
}
