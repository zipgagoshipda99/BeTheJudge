using System.Collections.Generic;

namespace BeTheJudge
{
    /// <summary>
    /// The player's finished judgment written out in court style (order + reasons), shown after the gavel.
    /// The plain questions the player answered come back here as the formal judgment: realism as a reward.
    /// It restates only what the player decided; it never reveals the truth.
    /// </summary>
    public class FormalJudgment
    {
        public string Order;
        public readonly List<string> Reasons = new();

        public static FormalJudgment Write(CaseModel c, JudgmentDraft draft, LawBook book)
        {
            var j = new FormalJudgment();
            var verdict = draft.Evaluate(book);
            j.Order = verdict == DraftVerdict.Guilty
                ? Loc.F("The defendant is sentenced to: {0}.", CaseModel.SentenceLabel(draft.Sentence ?? SentenceTier.Fine))
                : Loc.T("The defendant is not guilty.");

            j.Reasons.Add(Loc.F("Article applied: {0}", draft.ArticleLine));

            var offense = book.Find(draft.OffenseId);
            if (offense != null)
                for (int i = 0; i < offense.elements.Count; i++)
                    j.Reasons.Add(ElementLine(c, draft, offense.elements[i], i));

            var defence = book.Find(draft.JustificationId);
            if (defence != null)
            {
                bool rejected = draft.DefenceRejected(book);
                j.Reasons.Add(Loc.F(rejected ? "Defence raised - {0}: rejected." : "Defence raised - {0}: accepted.", defence.Title));
                for (int i = 0; i < defence.elements.Count; i++)
                    j.Reasons.Add(ElementLine(c, draft, defence.elements[i], i));
            }

            j.Reasons.Add(verdict switch
            {
                DraftVerdict.Guilty => Loc.T("Every condition of the crime was proven."),
                DraftVerdict.NotGuiltyJustified => Loc.F("{0} applies, so the act is not punished.", defence?.Title ?? ""),
                _ => Loc.T("Not every condition of the crime was proven, so the defendant is acquitted.")
            });
            return j;
        }

        static string ElementLine(CaseModel c, JudgmentDraft draft, StatuteElement e, int index)
        {
            string tag = Loc.F("Element {0}", index + 1);
            var fact = draft.CitedFact(e.id) is string id ? c.FindFact(id) : null;
            string quote = fact.HasValue ? $"\"{fact.Value.Text}\"" : "";
            if (draft.IsUnproven(e.id))
                return fact.HasValue
                    ? Loc.F("{0} {1} - not proven. Contrary evidence: {2}", tag, e.Text, quote)
                    : Loc.F("{0} {1} - not proven.", tag, e.Text);
            return fact.HasValue
                ? Loc.F("{0} {1} - proven: {2}", tag, e.Text, quote)
                : Loc.F("{0} {1} - not answered.", tag, e.Text);
        }
    }
}
