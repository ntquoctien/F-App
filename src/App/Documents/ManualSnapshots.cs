using Meowdoku.Generation;

namespace FarmDoku.Generator.Documents;

public enum ManualSelectedDifficulty { Unassigned, R1, R2, R3, R4 }

public sealed class ManualDraftSnapshot
{
    public int BoardSize { get; set; }
    public int[] RegionIds { get; set; } = [];
    public List<CellPositionSnapshot> XAnswers { get; set; } = [];
    public List<CellPositionSnapshot> ClueX { get; set; } = [];
    public List<string> RegionDisplayColors { get; set; } = [];
    public ManualSelectedDifficulty SelectedDifficulty { get; set; } = ManualSelectedDifficulty.Unassigned;
    public string? OriginLevelId { get; set; }
}

public sealed class ManualLevelEvidenceSnapshot
{
    public GeneratedLevelDataSnapshot Data { get; set; } = null!;
    public ExactSolutionEvidenceSnapshot Exact { get; set; } = null!;
    public HumanSolveResultSnapshot? HumanSolve { get; set; }
    public LevelEvaluationSnapshot? Evaluation { get; set; }
    public string Signature { get; set; } = "";
    public List<string> RegionDisplayColors { get; set; } = [];
    public DateTimeOffset CheckedUtc { get; set; }
    public string? OriginLevelId { get; set; }
}

public sealed class ExactSolutionEvidenceSnapshot
{
    public SolutionCountStatus Status { get; set; }
    public int SolutionCount { get; set; }
    public int NodesVisited { get; set; }
    public List<CellPositionSnapshot> UniqueSolution { get; set; } = [];
    public bool ReachedSolutionCap { get; set; }
}
