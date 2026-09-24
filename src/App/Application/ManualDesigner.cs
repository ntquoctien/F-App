using FarmDoku.Generator.Documents;
using Meowdoku.Generation;

namespace FarmDoku.Generator.Application;

public enum ManualLayer { Regions, XAnswers, ClueX }
public enum ManualIssueSeverity { Error, Warning }

public sealed record ManualValidationIssue(
    ManualIssueSeverity Severity, string Code, string Message,
    int? CellIndex = null, int? RegionId = null, int[]? AffectedCells = null);

public sealed record ManualLevelDraftSnapshot(
    string DisplayName,
    int BoardSize,
    int[] RegionIds,
    int[] XAnswers,
    int[] ClueX,
    string[] RegionDisplayColors,
    long Version,
    ManualSelectedDifficulty SelectedDifficulty = ManualSelectedDifficulty.Unassigned);

public sealed record ManualResizeImpact(
    int CurrentSize,
    int TargetSize,
    int CellsRemoved,
    int AssignedCellsRemoved,
    int[] AffectedRegions,
    int[] RemovedRegions,
    int XAnswersRemoved,
    int ClueXRemoved);

internal sealed record ManualStateImage(
    string DisplayName, int BoardSize, int[] RegionIds, int[] XAnswers, int[] ClueX,
    string[] RegionDisplayColors, ManualSelectedDifficulty SelectedDifficulty);

internal sealed record ManualEditCommand(
    string Description, ManualStateImage Before, ManualStateImage After);

public sealed class ManualLevelDraft
{
    public const int MinimumSize = 5;
    public const int MaximumSize = 10;
    private const int HistoryLimit = 200;
    private readonly List<ManualEditCommand> undo = [];
    private readonly List<ManualEditCommand> redo = [];
    private ManualStateImage saved;
    private int[] regions;
    private HashSet<int> xAnswers;
    private HashSet<int> clueX;
    private string[] colors;

    public int BoardSize { get; private set; }
    public string DisplayName { get; private set; }
    public int? EditingLevelIndex { get; }
    public string? OriginLevelId { get; }
    public long Version { get; private set; }
    public ManualSelectedDifficulty SelectedDifficulty { get; private set; }
    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;
    public bool IsDirty => !Same(Capture(), saved);
    public int RegionCount => regions.Where(value => value >= 0).Distinct().Count();
    public int XAnswerCount => xAnswers.Count;
    public int ClueXCount => clueX.Count;

    public ManualLevelDraft(int boardSize, string displayName)
        : this(boardSize, displayName, Enumerable.Repeat(-1, CheckedCells(boardSize)).ToArray(),
            [], [], Enumerable.Range(0, boardSize).Select(LevelDocument.DefaultRegionColor).ToArray(), null, null,
            ManualSelectedDifficulty.Unassigned) { }

    private ManualLevelDraft(int boardSize, string displayName, int[] regionIds, IEnumerable<int> answers,
        IEnumerable<int> clues, string[] regionColors, int? editingLevelIndex, string? originLevelId,
        ManualSelectedDifficulty selectedDifficulty)
    {
        _ = CheckedCells(boardSize);
        if (regionIds.Length != boardSize * boardSize) throw new ArgumentException("Region array does not match board size.");
        if (regionColors.Length != boardSize) throw new ArgumentException("Region color count must equal board size.");
        BoardSize = boardSize; DisplayName = displayName ?? ""; regions = (int[])regionIds.Clone();
        xAnswers = answers.ToHashSet(); clueX = clues.ToHashSet();
        colors = regionColors.Select(RegionColor.Normalize).ToArray();
        EditingLevelIndex = editingLevelIndex; OriginLevelId = originLevelId;
        if (!Enum.IsDefined(selectedDifficulty)) throw new ArgumentOutOfRangeException(nameof(selectedDifficulty));
        SelectedDifficulty = selectedDifficulty;
        EnsureCellSet(xAnswers); EnsureCellSet(clueX);
        if (!clueX.IsSubsetOf(xAnswers)) throw new ArgumentException("Clue X must be a subset of X Answers.");
        saved = Capture();
    }

    public static ManualLevelDraft FromDocument(LevelDocument document, bool asCopy = false)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.IsIncompleteManual)
        {
            var raw = document.ManualDraft!; var rawSize = raw.BoardSize;
            return new(rawSize, asCopy ? document.DisplayName + " Copy" : document.DisplayName,
                raw.RegionIds, raw.XAnswers.Select(cell => cell.Row * rawSize + cell.Col),
                raw.ClueX.Select(cell => cell.Row * rawSize + cell.Col), raw.RegionDisplayColors.ToArray(),
                asCopy ? null : document.LevelIndex, asCopy ? document.LevelId : raw.OriginLevelId, raw.SelectedDifficulty);
        }
        var data = document.GetData(); var size = data.BoardSize.x;
        var colors = document.ManualEvidence?.RegionDisplayColors?.ToArray() ??
            Enumerable.Range(0, size).Select(LevelDocument.DefaultRegionColor).ToArray();
        return new(size, asCopy ? document.DisplayName + " Copy" : document.DisplayName,
            data.RegionIds.ToArray(), data.SolutionCats.Select(c => c.Row * size + c.Col),
            data.InitialCats.Select(c => c.Row * size + c.Col), colors,
            asCopy ? null : document.LevelIndex, asCopy ? document.LevelId : document.ManualEvidence?.OriginLevelId,
            (ManualSelectedDifficulty)data.ActualDifficulty);
    }

    public int RegionAt(int cellIndex) { CheckCell(cellIndex); return regions[cellIndex]; }
    public bool HasXAnswer(int cellIndex) { CheckCell(cellIndex); return xAnswers.Contains(cellIndex); }
    public bool HasClueX(int cellIndex) { CheckCell(cellIndex); return clueX.Contains(cellIndex); }
    public string GetRegionColor(int regionId)
    {
        if (regionId < 0 || regionId >= BoardSize) throw new ArgumentOutOfRangeException(nameof(regionId));
        return colors[regionId];
    }

    public void SetDisplayName(string value) => Execute("Rename level", () => DisplayName = value ?? "");
    public void SetSelectedDifficulty(ManualSelectedDifficulty value)
    {
        if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
        Execute("Set level difficulty", () => SelectedDifficulty = value);
    }
    public void SetRegionColor(int regionId, string color)
    {
        if (regionId < 0 || regionId >= BoardSize) throw new ArgumentOutOfRangeException(nameof(regionId));
        Execute("Change region color", () => colors[regionId] = RegionColor.Normalize(color));
    }
    public void PaintCell(int cellIndex, int regionId) => PaintStroke([cellIndex], regionId);
    public void PaintStroke(IEnumerable<int> cellIndices, int regionId)
    {
        CheckRegion(regionId); var cells = DistinctCells(cellIndices);
        Execute("Paint region stroke", () => { foreach (var cell in cells) regions[cell] = regionId; });
    }
    public void RectanglePaint(int firstCell, int lastCell, int regionId)
    {
        CheckCell(firstCell); CheckCell(lastCell); CheckRegion(regionId);
        var r0 = Math.Min(firstCell / BoardSize, lastCell / BoardSize);
        var r1 = Math.Max(firstCell / BoardSize, lastCell / BoardSize);
        var c0 = Math.Min(firstCell % BoardSize, lastCell % BoardSize);
        var c1 = Math.Max(firstCell % BoardSize, lastCell % BoardSize);
        var cells = from row in Enumerable.Range(r0, r1 - r0 + 1)
                    from col in Enumerable.Range(c0, c1 - c0 + 1)
                    select row * BoardSize + col;
        PaintStroke(cells, regionId);
    }
    public void Fill(int startCell, int regionId)
    {
        CheckCell(startCell); CheckRegion(regionId); var source = regions[startCell];
        if (source == regionId) return;
        var reached = new HashSet<int> { startCell }; var queue = new Queue<int>(); queue.Enqueue(startCell);
        while (queue.Count > 0)
        {
            var cell = queue.Dequeue(); var row = cell / BoardSize; var col = cell % BoardSize;
            Add(row - 1, col); Add(row + 1, col); Add(row, col - 1); Add(row, col + 1);
        }
        PaintStroke(reached, regionId);
        void Add(int row, int col)
        {
            if (row < 0 || row >= BoardSize || col < 0 || col >= BoardSize) return;
            var cell = row * BoardSize + col;
            if (regions[cell] == source && reached.Add(cell)) queue.Enqueue(cell);
        }
    }
    public void EraseRegions(IEnumerable<int> cellIndices)
    {
        var cells = DistinctCells(cellIndices);
        Execute("Erase regions", () => { foreach (var cell in cells) regions[cell] = -1; });
    }
    public void ReplaceRegion(int sourceRegionId, int targetRegionId)
    {
        CheckRegion(sourceRegionId); CheckRegion(targetRegionId);
        Execute("Replace region", () =>
        {
            for (var i = 0; i < regions.Length; i++) if (regions[i] == sourceRegionId) regions[i] = targetRegionId;
        });
    }
    public void ToggleXAnswer(int cellIndex)
    {
        CheckCell(cellIndex);
        Execute("Toggle X Answer", () =>
        {
            if (!xAnswers.Add(cellIndex)) { xAnswers.Remove(cellIndex); clueX.Remove(cellIndex); }
        });
    }
    public void ToggleClueX(int cellIndex)
    {
        CheckCell(cellIndex);
        if (!xAnswers.Contains(cellIndex))
            throw new InvalidOperationException("Clue X can only be placed on an existing X Answer.");
        Execute("Toggle Clue X", () =>
        {
            if (!clueX.Add(cellIndex)) clueX.Remove(cellIndex);
        });
    }
    public void ClearLayer(ManualLayer layer) => Execute("Clear " + layer, () =>
    {
        switch (layer)
        {
            case ManualLayer.Regions: Array.Fill(regions, -1); break;
            case ManualLayer.XAnswers: xAnswers.Clear(); clueX.Clear(); break;
            case ManualLayer.ClueX: clueX.Clear(); break;
            default: throw new ArgumentOutOfRangeException(nameof(layer));
        }
    });
    public ManualResizeImpact PreviewResize(int targetSize)
    {
        _ = CheckedCells(targetSize);
        if (targetSize >= BoardSize) return new(BoardSize, targetSize, 0, 0, [], [], 0, 0);
        var retained = new HashSet<int>();
        var removed = new List<int>();
        for (var row = 0; row < BoardSize; row++) for (var col = 0; col < BoardSize; col++)
        {
            var cell = row * BoardSize + col;
            if (row < targetSize && col < targetSize) retained.Add(cell); else removed.Add(cell);
        }
        var affected = removed.Select(cell => regions[cell]).Where(region => region >= 0).Distinct().Order().ToArray();
        var retainedRegions = retained.Select(cell => regions[cell]).Where(region => region >= 0).ToHashSet();
        return new(BoardSize, targetSize, removed.Count, removed.Count(cell => regions[cell] >= 0), affected,
            affected.Where(region => !retainedRegions.Contains(region)).ToArray(),
            removed.Count(xAnswers.Contains), removed.Count(clueX.Contains));
    }
    public void Resize(int targetSize)
    {
        _ = CheckedCells(targetSize);
        if (targetSize == BoardSize) return;
        Execute("Resize board", () =>
        {
            var oldSize = BoardSize;
            var oldRegions = regions;
            var oldAnswers = xAnswers;
            var oldClues = clueX;
            var oldColors = colors;
            var retainedRegionIds = new List<int>();
            for (var row = 0; row < Math.Min(oldSize, targetSize); row++)
                for (var col = 0; col < Math.Min(oldSize, targetSize); col++)
                {
                    var region = oldRegions[row * oldSize + col];
                    if (region >= 0 && !retainedRegionIds.Contains(region)) retainedRegionIds.Add(region);
                }
            retainedRegionIds.Sort();
            var regionMap = retainedRegionIds.Select((region, index) => (region, index)).ToDictionary(pair => pair.region, pair => pair.index);
            regions = Enumerable.Repeat(-1, targetSize * targetSize).ToArray();
            xAnswers = [];
            clueX = [];
            for (var row = 0; row < Math.Min(oldSize, targetSize); row++)
                for (var col = 0; col < Math.Min(oldSize, targetSize); col++)
                {
                    var oldCell = row * oldSize + col;
                    var newCell = row * targetSize + col;
                    var region = oldRegions[oldCell];
                    regions[newCell] = region >= 0 ? regionMap[region] : -1;
                    if (oldAnswers.Contains(oldCell)) xAnswers.Add(newCell);
                    if (oldClues.Contains(oldCell)) clueX.Add(newCell);
                }
            colors = Enumerable.Range(0, targetSize)
                .Select(index => index < retainedRegionIds.Count && retainedRegionIds[index] < oldColors.Length
                    ? oldColors[retainedRegionIds[index]] : LevelDocument.DefaultRegionColor(index))
                .ToArray();
            BoardSize = targetSize;
        });
    }
    public bool Undo()
    {
        if (undo.Count == 0) return false;
        var command = undo[^1]; undo.RemoveAt(undo.Count - 1); Restore(command.Before); redo.Add(command); Version++; return true;
    }
    public bool Redo()
    {
        if (redo.Count == 0) return false;
        var command = redo[^1]; redo.RemoveAt(redo.Count - 1); Restore(command.After); undo.Add(command); Version++; return true;
    }
    public void MarkSaved() { saved = Capture(); }
    public ManualLevelDraftSnapshot Snapshot() => new(DisplayName, BoardSize, (int[])regions.Clone(),
        xAnswers.Order().ToArray(), clueX.Order().ToArray(), (string[])colors.Clone(), Version, SelectedDifficulty);

    private void Execute(string description, Action edit)
    {
        var before = Capture(); edit(); var after = Capture();
        if (Same(before, after)) return;
        undo.Add(new(description, before, after));
        if (undo.Count > HistoryLimit) undo.RemoveAt(0);
        redo.Clear(); Version++;
    }
    private ManualStateImage Capture() => new(DisplayName, BoardSize, (int[])regions.Clone(), xAnswers.Order().ToArray(),
        clueX.Order().ToArray(), (string[])colors.Clone(), SelectedDifficulty);
    private void Restore(ManualStateImage image)
    {
        DisplayName = image.DisplayName; BoardSize = image.BoardSize; regions = (int[])image.RegionIds.Clone();
        xAnswers = image.XAnswers.ToHashSet(); clueX = image.ClueX.ToHashSet(); colors = (string[])image.RegionDisplayColors.Clone();
        SelectedDifficulty = image.SelectedDifficulty;
    }
    private static bool Same(ManualStateImage a, ManualStateImage b) => a.DisplayName == b.DisplayName && a.BoardSize == b.BoardSize &&
        a.RegionIds.SequenceEqual(b.RegionIds) && a.XAnswers.SequenceEqual(b.XAnswers) &&
        a.ClueX.SequenceEqual(b.ClueX) && a.RegionDisplayColors.SequenceEqual(b.RegionDisplayColors) &&
        a.SelectedDifficulty == b.SelectedDifficulty;
    private static int CheckedCells(int size)
    {
        if (size is < MinimumSize or > MaximumSize) throw new ArgumentOutOfRangeException(nameof(size), "Manual board size must be 5–10.");
        return checked(size * size);
    }
    private void CheckCell(int cell)
    {
        if (cell < 0 || cell >= regions.Length) throw new ArgumentOutOfRangeException(nameof(cell));
    }
    private void CheckRegion(int region)
    {
        if (region < 0 || region >= BoardSize) throw new ArgumentOutOfRangeException(nameof(region));
    }
    private int[] DistinctCells(IEnumerable<int> cells)
    {
        var result = (cells ?? throw new ArgumentNullException(nameof(cells))).Distinct().ToArray();
        foreach (var cell in result) CheckCell(cell);
        return result;
    }
    private void EnsureCellSet(IEnumerable<int> cells) { foreach (var cell in cells) CheckCell(cell); }
}

public static class RegionColor
{
    public static string Normalize(string value)
    {
        var text = (value ?? "").Trim().ToUpperInvariant();
        if (text.Length == 7) text += "FF";
        if (text.Length != 9 || text[0] != '#' || text.AsSpan(1).IndexOfAnyExcept("0123456789ABCDEF") >= 0)
            throw new ArgumentException("Color must be #RRGGBB or #RRGGBBAA.", nameof(value));
        return text;
    }
}

public static class LevelNamePolicy
{
    public static string Normalize(string value) => DocumentRepository.NormalizeLevelName(value);
    public static ManualValidationIssue? FindConflict(string value, IEnumerable<LevelDocument> documents, int? exceptIndex = null)
    {
        string name;
        try { name = Normalize(value); }
        catch (ArgumentException ex) { return new(ManualIssueSeverity.Error, "Name.Invalid", ex.Message); }
        return documents.Any(document => document.LevelIndex != exceptIndex &&
            document.DisplayName.Trim().Equals(name, StringComparison.OrdinalIgnoreCase))
            ? new(ManualIssueSeverity.Error, "Name.Duplicate", "A level with this display name already exists.") : null;
    }
}

public static class ManualLevelValidator
{
    public static IReadOnlyList<ManualValidationIssue> ValidateLive(ManualLevelDraftSnapshot draft,
        IEnumerable<LevelDocument>? repositoryDocuments = null, int? exceptIndex = null)
    {
        ArgumentNullException.ThrowIfNull(draft); var issues = new List<ManualValidationIssue>(); var n = draft.BoardSize;
        var name = LevelNamePolicy.FindConflict(draft.DisplayName, repositoryDocuments ?? [], exceptIndex);
        if (name != null) issues.Add(name);
        if (n is < ManualLevelDraft.MinimumSize or > ManualLevelDraft.MaximumSize || draft.RegionIds.Length != n * n)
        {
            issues.Add(new(ManualIssueSeverity.Error, "Board.Invalid", "Board must be a square size from 5 to 10."));
            return issues;
        }
        var unassigned = draft.RegionIds.Select((value, cell) => (value, cell)).Where(entry => entry.value < 0).Select(entry => entry.cell).ToArray();
        if (unassigned.Length > 0) issues.Add(new(ManualIssueSeverity.Error, "Region.Unassigned", "Every cell must belong to a Region.", unassigned[0], AffectedCells: unassigned));
        var count = draft.RegionIds.Where(value => value >= 0).Distinct().Count();
        if (count != n) issues.Add(new(ManualIssueSeverity.Error, "Region.Count", count < n
            ? $"Missing {n - count} Region{(n - count == 1 ? "" : "s")}."
            : $"{count - n} Region{(count - n == 1 ? "" : "s")} exceeds required count."));
        if (unassigned.Length == 0 && count == n)
            foreach (var region in draft.RegionIds.Distinct().Order())
            {
                var cells = draft.RegionIds.Select((value, cell) => (value, cell)).Where(entry => entry.value == region).Select(entry => entry.cell).ToArray();
                if (!Connected(n, cells)) issues.Add(new(ManualIssueSeverity.Error, "Region.Disconnected", $"Region {region + 1} is disconnected.", cells[0], region, cells));
            }
        var distinctAnswers = draft.XAnswers.Distinct().ToArray();
        if (distinctAnswers.Length != n)
            issues.Add(new(ManualIssueSeverity.Error, "X.Count", distinctAnswers.Length < n
                ? $"Missing {n - distinctAnswers.Length} X."
                : $"{distinctAnswers.Length - n} X exceeds required count."));
        foreach (var group in distinctAnswers.GroupBy(cell => cell / n).Where(group => group.Count() > 1))
        {
            var cells = group.Order().ToArray();
            issues.Add(new(ManualIssueSeverity.Error, "X.RowDuplicate", $"Row {group.Key + 1} contains {cells.Length} X Answers.", cells[0], AffectedCells: cells));
        }
        foreach (var group in distinctAnswers.GroupBy(cell => cell % n).Where(group => group.Count() > 1))
        {
            var cells = group.Order().ToArray();
            issues.Add(new(ManualIssueSeverity.Error, "X.ColumnDuplicate", $"Column {(char)('A' + group.Key)} contains {cells.Length} X Answers.", cells[0], AffectedCells: cells));
        }
        foreach (var group in distinctAnswers.Where(cell => (uint)cell < (uint)draft.RegionIds.Length && draft.RegionIds[cell] >= 0)
                     .GroupBy(cell => draft.RegionIds[cell]).Where(group => group.Count() > 1))
        {
            var cells = group.Order().ToArray();
            issues.Add(new(ManualIssueSeverity.Error, "X.RegionDuplicate", $"Region {group.Key + 1} contains {cells.Length} X Answers.", cells[0], group.Key, cells));
        }
        var answers = draft.XAnswers.ToHashSet();
        var invalidClues = draft.ClueX.Where(cell => !answers.Contains(cell)).Distinct().Order().ToArray();
        if (invalidClues.Length > 0) issues.Add(new(ManualIssueSeverity.Error, "Clue.NotSubset", "Clue X requires an X Answer in the same cell.", invalidClues[0], AffectedCells: invalidClues));
        if (draft.ClueX.Length == 0) issues.Add(new(ManualIssueSeverity.Warning, "Clue.None", "This level has no Clue X."));
        for (var region = 0; region < draft.RegionDisplayColors.Length; region++)
            if (RgbaColor.Parse(draft.RegionDisplayColors[region]).A < 32)
                issues.Add(new(ManualIssueSeverity.Warning, "Color.LowAlpha", $"Region {region + 1} has very low opacity.", RegionId: region));
        return issues;

        static bool Connected(int size, int[] cells)
        {
            if (cells.Length == 0) return false;
            var remaining = cells.ToHashSet(); var queue = new Queue<int>(); queue.Enqueue(cells[0]); remaining.Remove(cells[0]);
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue(); var row = cell / size; var column = cell % size;
                foreach (var neighbor in new[] { row > 0 ? cell - size : -1, row + 1 < size ? cell + size : -1,
                             column > 0 ? cell - 1 : -1, column + 1 < size ? cell + 1 : -1 })
                    if (neighbor >= 0 && remaining.Remove(neighbor)) queue.Enqueue(neighbor);
            }
            return remaining.Count == 0;
        }
    }
}

public sealed class ManualCheckResult
{
    public required ManualLevelDraftSnapshot Draft { get; init; }
    public required IReadOnlyList<ManualValidationIssue> Issues { get; init; }
    public GeneratedLevelData? Data { get; init; }
    public SolutionCountResult? Exact { get; init; }
    public HumanSolveResult? Human { get; init; }
    public LevelEvaluation? Evaluation { get; init; }
    public string Signature { get; init; } = "";
    public DateTimeOffset CheckedUtc { get; init; }
    public bool CanSave => Data != null && Exact?.Status == SolutionCountStatus.Unique &&
        !Issues.Any(issue => issue.Severity == ManualIssueSeverity.Error);
}

public static class ManualLevelChecker
{
    public static Task<ManualCheckResult> CheckAsync(ManualLevelDraftSnapshot draft,
        IReadOnlyList<LevelDocument> repositoryDocuments, int? exceptIndex = null, CancellationToken cancellationToken = default) =>
        Task.Run(() => Check(draft, repositoryDocuments, exceptIndex, cancellationToken), cancellationToken);

    public static ManualCheckResult Check(ManualLevelDraftSnapshot draft,
        IReadOnlyList<LevelDocument> repositoryDocuments, int? exceptIndex = null, CancellationToken cancellationToken = default)
    {
        var issues = ManualLevelValidator.ValidateLive(draft, repositoryDocuments, exceptIndex).ToList();
        if (issues.Any(issue => issue.Severity == ManualIssueSeverity.Error && issue.Code is "Board.Invalid" or "Region.Unassigned" or "Region.Count" or "Region.Disconnected")) return Failed();
        cancellationToken.ThrowIfCancellationRequested(); var n = draft.BoardSize;
        var answers = draft.XAnswers.Select(cell => new CellPosition(cell / n, cell % n)).ToArray();
        var clues = draft.ClueX.Select(cell => new CellPosition(cell / n, cell % n)).ToArray();
        var limits = new SolverLimits(4_000_000, n);
        var exact = IndependentSolutionCounter.Count(n, draft.RegionIds, limits);
        if (exact.Status != SolutionCountStatus.Unique)
        {
            issues.Add(new(ManualIssueSeverity.Error, "Exact." + exact.Status,
                exact.Status == SolutionCountStatus.Multiple ? "Level has multiple valid solutions." :
                exact.Status == SolutionCountStatus.NoSolution ? "Level has no valid solution." : "Exact solution check did not complete: " + exact.Status + "."));
            return Failed(exact);
        }
        if (!SameCells(answers, exact.UniqueSolution))
        {
            var solutionCells = exact.UniqueSolution.Select(cell => cell.Row * n + cell.Col).ToHashSet();
            var affected = draft.XAnswers.ToHashSet(); affected.SymmetricExceptWith(solutionCells);
            issues.Add(new(ManualIssueSeverity.Error, "X.NotUniqueSolution", "Authored X Answers do not match the valid solution.",
                affected.Count == 0 ? null : affected.Min(), AffectedCells: affected.Order().ToArray()));
            return Failed(exact);
        }
        if (issues.Any(issue => issue.Severity == ManualIssueSeverity.Error)) return Failed(exact);
        var structuralData = new GeneratedLevelData(new(n, n), draft.RegionIds, answers, DifficultyRank.R1,
            LevelDifficultyScale.ToSdkCompatibility(DifficultyRank.R1), 0, initialCats: clues);
        var structural = GeneratedLevelValidator.Validate(structuralData);
        issues.AddRange(structural.Errors.Select(error => new ManualValidationIssue(ManualIssueSeverity.Error, "Core.Structure", error)));
        if (!structural.IsValid) return Failed();
        cancellationToken.ThrowIfCancellationRequested();
        var human = HumanLogicSolver.Solve(n, draft.RegionIds, DifficultyRank.R4, limits);
        LevelEvaluation? evaluation = null;
        var suggested = DifficultyRank.R1;
        if (human.Status == HumanSolveStatus.Solved)
        {
            suggested = human.ActualDifficulty; evaluation = LevelQualityEvaluator.Evaluate(n, draft.RegionIds, human, true);
            if (evaluation.QualityScore < .6f) issues.Add(new(ManualIssueSeverity.Warning, "Quality.Low", "Quality score is below 0.60."));
            if (evaluation.RegionShapeScore < .4f) issues.Add(new(ManualIssueSeverity.Warning, "Shape.Low", "Region shape score is below 0.40."));
            if (evaluation.DiversityScore < .25f) issues.Add(new(ManualIssueSeverity.Warning, "Diversity.Low", "Diversity score is below 0.25."));
        }
        else issues.Add(new(ManualIssueSeverity.Warning, "Difficulty.Unavailable", "Suggested Difficulty is unavailable."));
        var data = new GeneratedLevelData(new(n, n), draft.RegionIds, answers, suggested,
            LevelDifficultyScale.ToSdkCompatibility(suggested), 0, suggested,
            initialCats: clues);
        var signature = ExactDuplicateDetector.BuildCanonicalSignature(n, draft.RegionIds, answers);
        if (repositoryDocuments.Any(document => !document.IsIncompleteManual && document.LevelIndex != exceptIndex && document.GetDuplicateSignature() == signature))
            issues.Add(new(ManualIssueSeverity.Error, "Duplicate.Exact", "Duplicate content already exists in the standalone repository."));
        return new() { Draft = draft, Issues = issues, Data = data, Exact = exact, Human = human,
            Evaluation = evaluation, Signature = signature, CheckedUtc = DateTimeOffset.UtcNow };

        ManualCheckResult Failed(SolutionCountResult? exact = null, HumanSolveResult? human = null) =>
            new() { Draft = draft, Issues = issues, Exact = exact, Human = human, CheckedUtc = DateTimeOffset.UtcNow };
    }
    private static bool SameCells(IEnumerable<CellPosition> first, IEnumerable<CellPosition> second) =>
        first.Select(cell => (cell.Row, cell.Col)).Order().SequenceEqual(second.Select(cell => (cell.Row, cell.Col)).Order());
}

public static class ManualLevelDocumentMapper
{
    public static LevelDocument CreateSaveCandidate(ManualCheckResult check, string? originLevelId = null)
    {
        ArgumentNullException.ThrowIfNull(check);
        return CreateIncompleteCandidate(check.Draft, originLevelId);
    }

    public static LevelDocument CreateIncompleteCandidate(ManualLevelDraftSnapshot draft, string? originLevelId = null)
    {
        ArgumentNullException.ThrowIfNull(draft);
        var now = DateTimeOffset.UtcNow; var size = draft.BoardSize;
        return new()
        {
            LevelIndex = 0, LevelId = "", DisplayName = LevelNamePolicy.Normalize(draft.DisplayName),
            Revision = 1, CreatedUtc = now, ModifiedUtc = now, BaseSeed = 0, Plan = [],
            Input = null!, Result = null!, StateAfterSearch = null!, AuthoringSource = AuthoringSource.Manual,
            ManualCompletionStatus = ManualCompletionStatus.Incomplete, ReviewStatus = ReviewStatus.Unreviewed, Tags = [],
            ManualEvidence = null, ManualDraft = new()
            {
                BoardSize = size, RegionIds = draft.RegionIds.ToArray(),
                XAnswers = draft.XAnswers.Select(cell => new CellPositionSnapshot { Row = cell / size, Col = cell % size }).ToList(),
                ClueX = draft.ClueX.Select(cell => new CellPositionSnapshot { Row = cell / size, Col = cell % size }).ToList(),
                RegionDisplayColors = draft.RegionDisplayColors.Select(RegionColor.Normalize).ToList(),
                SelectedDifficulty = draft.SelectedDifficulty, OriginLevelId = originLevelId
            }
        };
    }

    public static LevelDocument CreateCandidate(ManualCheckResult check, string? originLevelId = null)
    {
        ArgumentNullException.ThrowIfNull(check);
        if (!check.CanSave) throw new InvalidOperationException("Manual level must pass Full Check before mapping.");
        if (check.Draft.SelectedDifficulty is < ManualSelectedDifficulty.R1 or > ManualSelectedDifficulty.R4)
            throw new InvalidOperationException("Select Difficulty R1–R4 before finalizing this level.");
        var selected = (DifficultyRank)check.Draft.SelectedDifficulty;
        var data = DocumentCodec.Project<GeneratedLevelDataSnapshot>(check.Data!);
        data.ActualDifficulty = data.TargetDifficulty = data.DifficultyRank = selected;
        var now = DateTimeOffset.UtcNow;
        return new()
        {
            LevelIndex = 0, LevelId = "", DisplayName = LevelNamePolicy.Normalize(check.Draft.DisplayName),
            Revision = 1, CreatedUtc = now, ModifiedUtc = now, BaseSeed = 0, Plan = [],
            Input = null!, Result = null!, StateAfterSearch = null!, AuthoringSource = AuthoringSource.Manual,
            ManualCompletionStatus = ManualCompletionStatus.Complete, ManualDraft = null, ReviewStatus = ReviewStatus.Unreviewed, Tags = [],
            ManualEvidence = new()
            {
                Data = data,
                Exact = new()
                {
                    Status = check.Exact!.Status, SolutionCount = check.Exact.SolutionCount,
                    NodesVisited = check.Exact.NodesVisited, ReachedSolutionCap = check.Exact.ReachedSolutionCap,
                    UniqueSolution = check.Exact.UniqueSolution.Select(cell => new CellPositionSnapshot { Row = cell.Row, Col = cell.Col }).ToList()
                },
                HumanSolve = check.Human?.Status == HumanSolveStatus.Solved ? DocumentCodec.Project<HumanSolveResultSnapshot>(check.Human) : null,
                Evaluation = check.Human?.Status == HumanSolveStatus.Solved && check.Evaluation != null ? DocumentCodec.Project<LevelEvaluationSnapshot>(check.Evaluation) : null,
                Signature = check.Signature, RegionDisplayColors = check.Draft.RegionDisplayColors.Select(RegionColor.Normalize).ToList(),
                CheckedUtc = check.CheckedUtc, OriginLevelId = originLevelId!
            }
        };
    }
}
