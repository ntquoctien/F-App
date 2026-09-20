using FarmDoku.Generator.Documents;
using Meowdoku.Generation;

namespace FarmDoku.Generator.Application;

public sealed class GeneratorSettings
{
    public int StartLevelIndex { get; set; } = 1;
    public int LevelCount { get; set; } = 1;
    public int BaseSeed { get; set; } = 20260907;
    public ProductionDistributionMode SizeMode { get; set; }
    public int FixedBoardSize { get; set; } = 6;
    public ProductionDistributionMode DifficultyMode { get; set; }
    public DifficultyRank FixedDifficulty { get; set; } = DifficultyRank.R1;
    public int[] SizeWeights { get; set; } = [0, 0, 30, 40, 20, 10, 0];
    public int[] DifficultyWeights { get; set; } = [30, 40, 20, 10];
    public bool Overwrite { get; set; }
    public PortablePlanSettings ToCore()
    {
        if (StartLevelIndex < 1 || LevelCount is < 1 or > 10000 || (long)StartLevelIndex + LevelCount - 1 > int.MaxValue)
            throw new ArgumentException("Index must be positive; count must be 1–10,000 without index overflow.");
        if (SizeWeights?.Length != 7 || DifficultyWeights?.Length != 4 || !Enum.IsDefined(SizeMode) || !Enum.IsDefined(DifficultyMode))
            throw new ArgumentException("Invalid distribution settings.");
        var core = new PortablePlanSettings { StartLevelIndex = StartLevelIndex, LevelCount = LevelCount,
            BaseSeed = BaseSeed, SizeMode = SizeMode, FixedBoardSize = FixedBoardSize,
            DifficultyMode = DifficultyMode, FixedDifficulty = FixedDifficulty };
        core.SizeWeights.Clear(); core.DifficultyWeights.Clear();
        for (var i = 0; i < 7; i++) core.SizeWeights.Add(new(i + 6, SizeWeights[i]));
        for (var i = 0; i < 4; i++) core.DifficultyWeights.Add(new(i + 1, DifficultyWeights[i]));
        var errors = PortableProductionPlanner.ValidateDistribution(core);
        if (errors.Count > 0) throw new ArgumentException(string.Join("\n", errors));
        return core;
    }
    public string Fingerprint() => System.Text.Json.JsonSerializer.Serialize(this);
}

public enum RowStatus { Ready, Running, Generated, GenerationFailed, SaveFailed, Conflict, Cancelled }
public enum BatchState { Idle, Running, Paused, Cancelling, Completed, Failed }
public sealed record RowUpdate(int Ordinal, RowStatus Status, string Detail, LevelDocument? Document,
    LogicFirstGenerationResultSnapshot? Result = null);
public sealed record BatchProgress(BatchState State, int Processed, int Success, int Failure, int Conflicts,
    int Total, int CurrentOrdinal, string Stage, RowUpdate? Update = null);

public sealed class ProductionPlan
{
    public string SettingsFingerprint { get; }
    public int BaseSeed { get; }
    public bool Overwrite { get; }
    private readonly List<PlannedRequest> rows;
    public IReadOnlyList<PlannedRequest> Rows => rows.AsReadOnly();
    public HashSet<int> Conflicts { get; }
    public ProductionPlan(GeneratorSettings settings, IReadOnlyList<LevelDocument> repository)
    {
        SettingsFingerprint = settings.Fingerprint(); BaseSeed = settings.BaseSeed; Overwrite = settings.Overwrite;
        rows = PortableProductionPlanner.Build(settings.ToCore())
            .Select(p => new PlannedRequest(p.Ordinal, p.LevelIndex, p.BoardSize, p.TargetDifficulty, p.Seed)).ToList();
        var occupied = repository.Select(d => d.LevelIndex).ToHashSet();
        Conflicts = rows.Where(r => !Overwrite && occupied.Contains(r.LevelIndex)).Select(r => r.Ordinal).ToHashSet();
    }
    public void Override(int ordinal, int size, DifficultyRank tier)
    {
        if (size is < 6 or > 12 || tier is < DifficultyRank.R1 or > DifficultyRank.R4) throw new ArgumentOutOfRangeException(nameof(size));
        rows[ordinal] = rows[ordinal] with { BoardSize = size, TargetDifficulty = tier };
    }
}
