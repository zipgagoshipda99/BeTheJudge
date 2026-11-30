using System.Runtime.CompilerServices;

// Lets the EditMode tests reach internal test hooks (e.g. GameManager.InitForTests).
[assembly: InternalsVisibleTo("BeTheJudge.Tests")]
