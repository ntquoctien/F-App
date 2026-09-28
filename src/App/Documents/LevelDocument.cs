using Meowdoku.Generation;
using System.Text.Json.Serialization;

namespace FarmDoku.Generator.Documents;

public sealed record PlannedRequest(int Ordinal, int LevelIndex, int BoardSize, DifficultyRank TargetDifficulty, int Seed);

public enum AuthoringSource { Auto, Manual }
public enum ReviewStatus { Unreviewed, Approved, Rejected }
public enum ManualCompletionStatus { Incomplete, Complete }

public sealed class LevelDocument
{
    public const int CurrentSchemaVersion = 6;
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    // Repository slot used to allocate the ID and JSON filename; not gameplay progression order.
    public int LevelIndex { get; set; }
    // Stable repository/export identity. Its numeric suffix is not a gameplay level number.
    public string LevelId { get; set; } = "";
    // Editable designer-facing level name.
    public string DisplayName { get; set; } = "";
    public int Revision { get; set; } = 1;
    public DateTimeOffset CreatedUtc { get; set; }
    public DateTimeOffset ModifiedUtc { get; set; }
    public int BaseSeed { get; set; }
    public PlannedRequest[] Plan { get; set; } = [];
    // These legacy Auto fields serialize as null for a v3 Manual document.
    // They remain non-null annotated so existing Auto consumers retain their established contract.
    public ProductionGenerationInputSnapshot Input { get; set; } = null!;
    public LogicFirstGenerationResultSnapshot Result { get; set; } = null!;
    public List<string>? AutoRegionDisplayColors { get; set; }
    public LogicBlueprintFamilyUsageStateSnapshot StateAfterSearch { get; set; } = null!;
    public ManualLevelEvidenceSnapshot? ManualEvidence { get; set; }
    public ManualCompletionStatus ManualCompletionStatus { get; set; } = ManualCompletionStatus.Complete;
    public ManualDraftSnapshot? ManualDraft { get; set; }
    public int R4QualityPolicyVersion { get; set; } = R4ProductionQualityPolicy.Version;
    public AuthoringSource AuthoringSource { get; set; } = AuthoringSource.Auto;
    public ReviewStatus ReviewStatus { get; set; } = ReviewStatus.Unreviewed;
    public string[] Tags { get; set; } = [];

    [JsonIgnore]
    public bool IsIncompleteManual => AuthoringSource == AuthoringSource.Manual &&
        ManualCompletionStatus == ManualCompletionStatus.Incomplete;

    public GeneratedLevelDataSnapshot GetData() { RequireComplete(); return AuthoringSource == AuthoringSource.Manual ? ManualEvidence!.Data : Result!.Data; }
    public IReadOnlyList<string> GetRegionDisplayColors() { RequireComplete(); return AuthoringSource == AuthoringSource.Manual ? ManualEvidence!.RegionDisplayColors : AutoRegionDisplayColors!; }
    public LevelEvaluationSnapshot? GetEvaluation() { RequireComplete(); return AuthoringSource == AuthoringSource.Manual ? ManualEvidence!.Evaluation : Result!.Evaluation; }
    public HumanSolveResultSnapshot? GetHumanSolve() { RequireComplete(); return AuthoringSource == AuthoringSource.Manual ? ManualEvidence!.HumanSolve : Result!.HumanSolve; }
    public string GetDuplicateSignature() { RequireComplete(); return AuthoringSource == AuthoringSource.Manual ? ManualEvidence!.Signature : Result!.Signature; }
    public string GetBlueprintId() { RequireComplete(); return AuthoringSource == AuthoringSource.Manual ? "Manual" : Result!.BlueprintId; }
    public string GetBlueprintFamily() { RequireComplete(); return AuthoringSource == AuthoringSource.Manual ? "Manual" : Result!.FamilyId; }

    public static LevelDocument Create(int baseSeed, PlannedRequest[] plan, ProductionGenerationInput input,
        LogicFirstGenerationResult result, LogicBlueprintFamilyUsageState state)
    {
        var now = DateTimeOffset.UtcNow;
        return new()
        {
            LevelIndex = input.LevelIndex, LevelId = Id(input.LevelIndex), DisplayName = DefaultName(input.LevelIndex),
            BaseSeed = baseSeed, Plan = plan.ToArray(), CreatedUtc = now, ModifiedUtc = now,
            Input = DocumentCodec.Project<ProductionGenerationInputSnapshot>(input), ManualEvidence = null,
            Result = DocumentCodec.Project<LogicFirstGenerationResultSnapshot>(result),
            AutoRegionDisplayColors = Enumerable.Range(0, result.Data.BoardSize.x).Select(DefaultRegionColor).ToList(),
            StateAfterSearch = DocumentCodec.Project<LogicBlueprintFamilyUsageStateSnapshot>(state)
        };
    }

    public static string Id(int index) => LevelExportIdentityFactory.BuildLevelId(index);
    public static string DefaultName(int index) => LevelExportIdentityFactory.BuildDefaultDisplayName(index);
    public static string FileName(int index) => LevelExportIdentityFactory.BuildObjectName(index) + ".json";

    public GeneratedLevelData ToCoreData()
    {
        var d = GetData();
        // Core's guided repair currently leaves Data.LevelIndex at its default 0.
        // Keep that evidence verbatim; Input and document identity own the requested index.
        return new(new BoardDimensions(d.BoardSize.x, d.BoardSize.y), d.RegionIds,
            d.SolutionCats.Select(c => new CellPosition(c.Row, c.Col)), d.DifficultyRank, d.SdkDifficultyTarget,
            d.Seed, d.TargetDifficulty, d.DifficultyMatchMode, d.MinimumDifficulty, d.MaximumDifficulty,
            d.LevelIndex, d.EvaluationProfileVersion, d.InitialCats.Select(c => new CellPosition(c.Row, c.Col)));
    }

    public void Validate()
    {
        if (SchemaVersion != CurrentSchemaVersion) throw new InvalidDataException($"Unsupported schema version: {SchemaVersion}.");
        if (!Enum.IsDefined(AuthoringSource) || !Enum.IsDefined(ReviewStatus) || !Enum.IsDefined(ManualCompletionStatus) || Tags == null ||
            Tags.Any(tag => NormalizeTag(tag) != tag) || Tags.Distinct(StringComparer.OrdinalIgnoreCase).Count() != Tags.Length)
            throw new InvalidDataException("Invalid authoring source, review status or tags.");
        if (LevelIndex < 1 || LevelId != Id(LevelIndex) || string.IsNullOrWhiteSpace(DisplayName) || Revision < 1 ||
            CreatedUtc == default || ModifiedUtc < CreatedUtc) throw new InvalidDataException("Invalid document identity/timestamps.");
        if (Plan == null) throw new InvalidDataException("Missing ordered plan.");
        if (AuthoringSource == AuthoringSource.Manual) ValidateManual(); else ValidateAuto();
        if (IsIncompleteManual) return;
        var data = ToCoreData();
        var structural = GeneratedLevelValidator.Validate(data);
        if (!structural.IsValid) throw new InvalidDataException(string.Join("; ", structural.Errors));
        var signature = ExactDuplicateDetector.BuildCanonicalSignature(data.BoardSize.x, data.RegionIds, data.SolutionCats);
        if (string.IsNullOrWhiteSpace(signature) || signature != GetDuplicateSignature())
            throw new InvalidDataException("Content signature does not match board data.");
    }
    private void ValidateAuto()
    {
        if (ManualCompletionStatus != ManualCompletionStatus.Complete || ManualDraft != null)
            throw new InvalidDataException("Auto document cannot be incomplete or contain a manual draft.");
        if (Input == null || Result?.Data == null || AutoRegionDisplayColors == null || StateAfterSearch == null ||
            Result.Evaluation == null || Result.HumanSolve == null || Result.Statistics == null || Result.R4Analysis == null ||
            !Result.Success || Result.Failure != LogicFirstFailureCode.None)
            throw new InvalidDataException("Missing accepted generation result/evidence.");
        if (Input.ExistingSignatures == null || Input.SearchBudget == null || Input.SolverBudgets == null ||
            Result.HumanSolve.Trace == null || Result.HumanSolve.Metrics == null || Result.HumanSolve.Observability == null ||
            Plan.Length is < 1 or > 10000 || Plan.Where((p, i) => p == null || p.Ordinal != i || p.LevelIndex < 1 ||
                p.BoardSize is < 6 or > 12 || p.TargetDifficulty is < DifficultyRank.R1 or > DifficultyRank.R4).Any() ||
            Plan.Select(p => p.LevelIndex).Distinct().Count() != Plan.Length)
            throw new InvalidDataException("Missing input/trace or invalid ordered plan.");
        ValidateState(Input.FamilyState); ValidateState(StateAfterSearch);
        var d = Result.Data;
        if (d.BoardSize == null || d.RegionIds == null || d.SolutionCats == null || d.InitialCats == null ||
            d.BoardSize.x is < 6 or > 12 || d.BoardSize.y != d.BoardSize.x || (d.LevelIndex != 0 && d.LevelIndex != LevelIndex) ||
            Input.LevelIndex != LevelIndex || Input.BoardSize != d.BoardSize.x || Input.Seed != d.Seed ||
            Input.TargetDifficulty != d.TargetDifficulty || d.ActualDifficulty != d.DifficultyRank ||
            d.TargetDifficulty is < DifficultyRank.R1 or > DifficultyRank.R4 || d.TargetDifficulty != d.ActualDifficulty ||
            Result.HumanSolve.ActualDifficulty != d.ActualDifficulty || Result.HumanSolve.Status != HumanSolveStatus.Solved ||
            !Plan.Any(p => p.Ordinal == Input.RequestOrder && p.LevelIndex == LevelIndex && p.BoardSize == Input.BoardSize &&
                p.Seed == Input.Seed && p.TargetDifficulty == Input.TargetDifficulty))
            throw new InvalidDataException("Inconsistent board/input/plan/evidence.");
        ValidateRegionIds(d.RegionIds, d.BoardSize.x);
        ValidateRegionDisplayColors(AutoRegionDisplayColors, d.BoardSize.x);
        if (ManualEvidence != null) throw new InvalidDataException("Auto document cannot contain manual evidence.");
    }
    private void ValidateManual()
    {
        if (ManualCompletionStatus == ManualCompletionStatus.Incomplete) { ValidateIncompleteManual(); return; }
        if (ManualDraft != null) throw new InvalidDataException("Complete manual document cannot contain a manual draft.");
        var evidence = ManualEvidence ?? throw new InvalidDataException("Manual document is missing manual evidence.");
        var d = evidence.Data;
        if (d?.BoardSize == null || d.RegionIds == null || d.SolutionCats == null || d.InitialCats == null ||
            d.BoardSize.x is < 5 or > 10 || d.BoardSize.y != d.BoardSize.x ||
            (d.LevelIndex != 0 && d.LevelIndex != LevelIndex) || d.TargetDifficulty != d.ActualDifficulty ||
            d.ActualDifficulty is < DifficultyRank.R1 or > DifficultyRank.R4)
            throw new InvalidDataException("Invalid manual board data.");
        if (Plan.Length != 0 || Input != null || Result != null || StateAfterSearch != null || AutoRegionDisplayColors != null)
            throw new InvalidDataException("Manual document cannot contain Auto generation evidence.");
        if (evidence.Exact == null ||
            evidence.RegionDisplayColors == null || evidence.CheckedUtc == default ||
            evidence.Exact.Status != SolutionCountStatus.Unique || evidence.Exact.SolutionCount != 1 ||
            evidence.Exact.UniqueSolution == null || evidence.Exact.UniqueSolution.Count != d.BoardSize.x ||
            (evidence.OriginLevelId != null && string.IsNullOrWhiteSpace(evidence.OriginLevelId)))
            throw new InvalidDataException("Missing or inconsistent manual validation evidence.");
        if (evidence.HumanSolve != null && (evidence.HumanSolve.Status != HumanSolveStatus.Solved ||
            evidence.HumanSolve.Trace == null || evidence.HumanSolve.Metrics == null || evidence.HumanSolve.Observability == null))
            throw new InvalidDataException("Invalid manual difficulty suggestion evidence.");
        if (evidence.Evaluation != null && (!evidence.Evaluation.HasUniqueSolution || !evidence.Evaluation.SolvableByHumanRules))
            throw new InvalidDataException("Invalid manual difficulty suggestion evidence.");
        ValidateRegionIds(d.RegionIds, d.BoardSize.x);
        ValidateRegionDisplayColors(evidence.RegionDisplayColors, d.BoardSize.x);
        var authored = d.SolutionCats.Select(CellKey).Order().ToArray();
        var exact = evidence.Exact.UniqueSolution.Select(CellKey).Order().ToArray();
        if (!authored.SequenceEqual(exact)) throw new InvalidDataException("Authored X Answers differ from the unique solution.");
    }
    private void ValidateIncompleteManual()
    {
        if (ManualEvidence != null || AutoRegionDisplayColors != null) throw new InvalidDataException("Incomplete manual document cannot contain Auto data or manual evidence.");
        var draft = ManualDraft ?? throw new InvalidDataException("Incomplete manual document is missing manual draft.");
        if (Plan.Length != 0 || Input != null || Result != null || StateAfterSearch != null ||
            draft.BoardSize is < 5 or > 10 || draft.RegionIds == null || draft.RegionIds.Length != draft.BoardSize * draft.BoardSize ||
            draft.XAnswers == null || draft.ClueX == null || draft.RegionDisplayColors == null ||
            !Enum.IsDefined(draft.SelectedDifficulty) ||
            (draft.OriginLevelId != null && string.IsNullOrWhiteSpace(draft.OriginLevelId)))
            throw new InvalidDataException("Invalid incomplete manual draft.");
        ValidateDraftRegionIds(draft.RegionIds, draft.BoardSize);
        ValidateRegionDisplayColors(draft.RegionDisplayColors, draft.BoardSize);
        if (draft.XAnswers.Any(cell => cell.Row < 0 || cell.Row >= draft.BoardSize || cell.Col < 0 || cell.Col >= draft.BoardSize) ||
            draft.ClueX.Any(cell => cell.Row < 0 || cell.Row >= draft.BoardSize || cell.Col < 0 || cell.Col >= draft.BoardSize))
            throw new InvalidDataException("Invalid incomplete manual draft.");
        var answers = draft.XAnswers.Select(CellKey).ToArray(); var clues = draft.ClueX.Select(CellKey).ToArray();
        if (answers.Distinct().Count() != answers.Length || clues.Distinct().Count() != clues.Length ||
            !clues.All(answers.Contains))
            throw new InvalidDataException("Invalid incomplete manual draft.");
    }
    private void RequireComplete()
    {
        if (IsIncompleteManual) throw new InvalidOperationException("Incomplete Manual draft has no production data.");
    }
    private static int CellKey(CellPositionSnapshot cell) => checked(cell.Row * 1000 + cell.Col);
    private static bool IsCanonicalColor(string value) => value != null && value.Length == 9 && value[0] == '#' &&
        value.AsSpan(1).IndexOfAnyExcept("0123456789ABCDEF") < 0;
    private static void ValidateRegionIds(IReadOnlyList<int> regionIds, int size)
    {
        if (regionIds.Count != size * size || regionIds.Any(id => (uint)id >= (uint)size) ||
            Enumerable.Range(0, size).Any(id => !regionIds.Contains(id)))
            throw new InvalidDataException($"Region IDs must use the contiguous range 0..{size - 1} for a {size}×{size} level.");
    }
    private static void ValidateRegionDisplayColors(IReadOnlyList<string> colors, int size)
    {
        if (colors.Count != size || colors.Any(color => !IsCanonicalColor(color)))
            throw new InvalidDataException($"Region display colors must contain exactly {size} canonical #RRGGBBAA entries.");
    }
    private static void ValidateDraftRegionIds(IReadOnlyList<int> regionIds, int size)
    {
        if (regionIds.Count != size * size || regionIds.Any(id => id < -1 || id >= size))
            throw new InvalidDataException($"Region IDs must use only -1 or the range 0..{size - 1} for a {size}×{size} draft.");
    }

    internal void MigrateLegacyManual()
    {
        if (AuthoringSource != AuthoringSource.Manual || ManualEvidence != null || Result?.Data == null) return;
        var result = Result;
        ManualEvidence = new()
        {
            Data = result.Data, HumanSolve = result.HumanSolve, Evaluation = result.Evaluation,
            Signature = result.Signature, CheckedUtc = ModifiedUtc,
            OriginLevelId = null!, RegionDisplayColors = Enumerable.Range(0, result.Data.BoardSize.x)
                .Select(DefaultRegionColor).ToList(),
            Exact = new()
            {
                Status = SolutionCountStatus.Unique, SolutionCount = 1, NodesVisited = 0,
                ReachedSolutionCap = false,
                UniqueSolution = result.Data.SolutionCats.Select(c => new CellPositionSnapshot { Row = c.Row, Col = c.Col }).ToList()
            }
        };
        Input = null!; Result = null!; StateAfterSearch = null!; Plan = [];
    }
    public static string DefaultRegionColor(int region) => new[]
    {
        "#E57373FF", "#64B5F6FF", "#81C784FF", "#FFD54FFF", "#BA68C8FF",
        "#4DB6ACFF", "#FF8A65FF", "#7986CBFF", "#A1887FFF", "#90A4AEFF"
    }[Math.Abs(region % 10)];
    public static string NormalizeTag(string value)
    {
        var tag = (value ?? "").Trim().ToLowerInvariant();
        if (tag.Length is < 1 or > 40 || !char.IsLetterOrDigit(tag[0]) ||
            tag.Any(c => !(char.IsLetterOrDigit(c) || c is '-' or '_' or '.')))
            throw new ArgumentException("Tag must be 1–40 letters/digits and may contain '-', '_' or '.'.", nameof(value));
        return tag;
    }
    private static void ValidateState(LogicBlueprintFamilyUsageStateSnapshot s)
    {
        if (s == null || new[] { s.BreakthroughPatternUsage, s.CatSignatureUsage, s.DuplicatePressure, s.FamilyUsage,
            s.LogicSignatureUsage, s.OpeningUsage, s.TopologySignatureUsage, s.VariantUsage }.Any(t =>
                t == null || t.Any(p => string.IsNullOrWhiteSpace(p.Key) || p.Value < 0)))
            throw new InvalidDataException("Missing or invalid family/diversity state table.");
    }
}
