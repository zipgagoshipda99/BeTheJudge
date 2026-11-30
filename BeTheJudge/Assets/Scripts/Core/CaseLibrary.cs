using System.Collections.Generic;
using System.Linq;

namespace BeTheJudge
{
    /// <summary>All authored cases. Answers "which cases are on day N?" and "which case has this id?".</summary>
    public class CaseLibrary
    {
        readonly List<CaseModel> cases;

        public CaseLibrary(IEnumerable<CaseModel> all) =>
            cases = all.Where(c => c != null).OrderBy(c => c.day).ThenBy(c => c.order).ToList();

        public IReadOnlyList<CaseModel> ForDay(int day) => cases.Where(c => c.day == day).ToList();

        public CaseModel Find(string id) => cases.Find(c => c.name == id);

        public int Count => cases.Count;
    }
}
