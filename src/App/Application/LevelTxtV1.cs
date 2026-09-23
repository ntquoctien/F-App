using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FarmDoku.Generator.Documents;

namespace FarmDoku.Generator.Application;

public sealed class LevelTxtV1Document
{
    [JsonPropertyName("formatVersion")] public int FormatVersion { get; init; } = 1;
    [JsonPropertyName("levelId")] public string LevelId { get; init; } = "";
    [JsonPropertyName("displayName")] public string DisplayName { get; init; } = "";
    [JsonPropertyName("difficulty")] public int Difficulty { get; init; }
    [JsonPropertyName("boardSize")] public LevelTxtV1BoardSize BoardSize { get; init; } = new();
    [JsonPropertyName("regionIds")] public int[] RegionIds { get; init; } = [];
    [JsonPropertyName("regionDisplayColors")] public string[] RegionDisplayColors { get; init; } = [];
    [JsonPropertyName("solutionCats")] public LevelTxtV1CellPosition[] SolutionCats { get; init; } = [];
    [JsonPropertyName("initialCats")] public LevelTxtV1CellPosition[] InitialCats { get; init; } = [];
}

public sealed class LevelTxtV1BoardSize
{
    [JsonPropertyName("x")] public int X { get; init; }
    [JsonPropertyName("y")] public int Y { get; init; }
}

public sealed class LevelTxtV1CellPosition
{
    [JsonPropertyName("Row")] public int Row { get; init; }
    [JsonPropertyName("Col")] public int Col { get; init; }
}

public static class LevelTxtV1Mapper
{
    public static LevelTxtV1Document Map(LevelDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.AuthoringSource == AuthoringSource.Manual &&
            (document.ManualCompletionStatus != ManualCompletionStatus.Complete || document.ManualEvidence == null))
            throw new InvalidOperationException("Only finalized ManualEvidence levels can be exported.");
        document.Validate();
        var data = document.GetData();
        var difficulty = (int)data.ActualDifficulty;
        if (difficulty is < 1 or > 4) throw new InvalidDataException("TXT V1 writer supports production difficulties 1..4.");
        var result = new LevelTxtV1Document
        {
            LevelId = document.LevelId,
            DisplayName = document.DisplayName,
            Difficulty = difficulty,
            BoardSize = new() { X = data.BoardSize.x, Y = data.BoardSize.y },
            RegionIds = data.RegionIds.ToArray(),
            RegionDisplayColors = document.GetRegionDisplayColors().ToArray(),
            SolutionCats = data.SolutionCats.Select(cell => new LevelTxtV1CellPosition { Row = cell.Row, Col = cell.Col }).ToArray(),
            InitialCats = data.InitialCats.Select(cell => new LevelTxtV1CellPosition { Row = cell.Row, Col = cell.Col }).ToArray()
        };
        LevelTxtV1Validator.Validate(result);
        return result;
    }
}

public static class LevelTxtV1Serializer
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    public static string Serialize(LevelTxtV1Document document)
    {
        ArgumentNullException.ThrowIfNull(document);
        LevelTxtV1Validator.Validate(document);
        return JsonSerializer.Serialize(document, Options);
    }
}

public static class LevelTxtV1Exporter
{
    public static void Write(string path, LevelDocument document)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.GetExtension(path).Equals(".txt", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("TXT V1 export path must end in .txt.", nameof(path));
        var text = LevelTxtV1Serializer.Serialize(LevelTxtV1Mapper.Map(document));
        var fullPath = Path.GetFullPath(path); var directory = Path.GetDirectoryName(fullPath)!;
        var temp = Path.Combine(directory, "." + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(temp, text, new UTF8Encoding(false));
            File.Move(temp, fullPath, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}

public static class LevelTxtV1Validator
{
    public static void Validate(LevelTxtV1Document document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.FormatVersion != 1 || string.IsNullOrEmpty(document.LevelId) || document.DisplayName == null ||
            document.Difficulty is < 1 or > 5 || document.BoardSize == null || document.BoardSize.X <= 0 ||
            document.BoardSize.X != document.BoardSize.Y || document.RegionIds == null || document.RegionDisplayColors == null ||
            document.SolutionCats == null || document.InitialCats == null)
            throw new InvalidDataException("Invalid TXT V1 required field.");
        var n = document.BoardSize.X;
        if (document.RegionIds.Length != n * n || document.RegionIds.Any(id => (uint)id >= (uint)n) ||
            Enumerable.Range(0, n).Any(id => !document.RegionIds.Contains(id)))
            throw new InvalidDataException("TXT V1 Region IDs must use the contiguous board range.");
        if (document.RegionDisplayColors.Length != n || document.RegionDisplayColors.Any(color => !CanonicalColor(color)))
            throw new InvalidDataException("TXT V1 RegionDisplayColors must contain N canonical #RRGGBBAA values.");
        if (document.SolutionCats.Length != n || !ValidPositions(document.SolutionCats, n) ||
            document.SolutionCats.Select(cell => (cell.Row, cell.Col)).Distinct().Count() != n ||
            document.SolutionCats.Select(cell => cell.Row).Distinct().Count() != n ||
            document.SolutionCats.Select(cell => cell.Col).Distinct().Count() != n ||
            document.SolutionCats.Select(cell => document.RegionIds[cell.Row * n + cell.Col]).Distinct().Count() != n ||
            document.SolutionCats.Any(left => document.SolutionCats.Any(right => !ReferenceEquals(left, right) && Math.Abs(left.Row - right.Row) <= 1 && Math.Abs(left.Col - right.Col) <= 1)))
            throw new InvalidDataException("TXT V1 solutionCats are invalid.");
        if (!ValidPositions(document.InitialCats, n) || document.InitialCats.Select(cell => (cell.Row, cell.Col)).Distinct().Count() != document.InitialCats.Length ||
            document.InitialCats.Any(cell => !document.SolutionCats.Any(answer => answer.Row == cell.Row && answer.Col == cell.Col)))
            throw new InvalidDataException("TXT V1 initialCats must be a unique solutionCats subset.");
    }

    private static bool ValidPositions(IEnumerable<LevelTxtV1CellPosition> cells, int n) =>
        cells.All(cell => cell != null && (uint)cell.Row < (uint)n && (uint)cell.Col < (uint)n);
    private static bool CanonicalColor(string value) => value != null && value.Length == 9 && value[0] == '#' &&
        value.AsSpan(1).IndexOfAnyExcept("0123456789ABCDEF") < 0;
}
