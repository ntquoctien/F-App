using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Security.Cryptography;
using FarmDoku.Generator.Documents;
using Meowdoku.Generation;

namespace FarmDoku.Generator.Application;

public enum LibrarySortField
{
    LevelIndex, CreatedUtc, ModifiedUtc, Size, ActualDifficulty, Quality, Diversity, BlueprintFamily
}

public sealed class LibraryQuery
{
    public string Search { get; init; } = "";
    public int? Size { get; init; }
    public DifficultyRank? TargetDifficulty { get; init; }
    public DifficultyRank? ActualDifficulty { get; init; }
    public string? BlueprintFamily { get; init; }
    public float? MinimumQuality { get; init; }
    public float? MaximumQuality { get; init; }
    public float? MinimumDiversity { get; init; }
    public float? MaximumDiversity { get; init; }
    public DateTimeOffset? CreatedFrom { get; init; }
    public DateTimeOffset? CreatedTo { get; init; }
    public DateTimeOffset? ModifiedFrom { get; init; }
    public DateTimeOffset? ModifiedTo { get; init; }
    public AuthoringSource? AuthoringSource { get; init; }
    public ReviewStatus? ReviewStatus { get; init; }
    public string[] RequiredTags { get; init; } = [];
    public LibrarySortField SortBy { get; init; } = LibrarySortField.LevelIndex;
    public bool Descending { get; init; }
}

public sealed class LibraryIndexEntry
{
    public string FileName { get; set; } = "";
    public long FileLength { get; set; }
    public long LastWriteUtcTicks { get; set; }
    public int LevelIndex { get; set; }
    public string LevelId { get; set; } = "";
    public string DisplayName { get; set; } = "";
    [JsonIgnore] public string PrimaryName => DisplayName;
    [JsonIgnore] public string SecondaryIdentity => "ID: " + LevelId;
    public int Width { get; set; }
    public int Height { get; set; }
    public DifficultyRank TargetDifficulty { get; set; }
    public DifficultyRank ActualDifficulty { get; set; }
    public int Seed { get; set; }
    public string Blueprint { get; set; } = "";
    public string BlueprintFamily { get; set; } = "";
    public float QualityScore { get; set; }
    public float RegionShapeScore { get; set; }
    public float DiversityScore { get; set; }
    public string DuplicateSignature { get; set; } = "";
    public string LogicSignature { get; set; } = "";
    public string TopologySignature { get; set; } = "";
    public string CatSignature { get; set; } = "";
    public string BreakthroughPattern { get; set; } = "";
    public DateTimeOffset CreatedUtc { get; set; }
    public DateTimeOffset ModifiedUtc { get; set; }
    public int Revision { get; set; }
    public AuthoringSource AuthoringSource { get; set; }
    public ManualCompletionStatus ManualCompletionStatus { get; set; } = ManualCompletionStatus.Complete;
    public ReviewStatus ReviewStatus { get; set; }
    public string[] Tags { get; set; } = [];

    internal static LibraryIndexEntry From(string path, LevelDocument document)
    {
        var file = new FileInfo(path);
        if (document.IsIncompleteManual)
        {
            var draft = document.ManualDraft!;
            return new()
            {
                FileName = file.Name, FileLength = file.Length, LastWriteUtcTicks = file.LastWriteTimeUtc.Ticks,
                LevelIndex = document.LevelIndex, LevelId = document.LevelId, DisplayName = document.DisplayName,
                Width = draft.BoardSize, Height = draft.BoardSize, CreatedUtc = document.CreatedUtc, ModifiedUtc = document.ModifiedUtc,
                Revision = document.Revision, AuthoringSource = document.AuthoringSource,
                ManualCompletionStatus = ManualCompletionStatus.Incomplete, ReviewStatus = document.ReviewStatus, Tags = document.Tags.ToArray()
            };
        }
        var data = document.GetData(); var evaluation = document.GetEvaluation();
        return new()
        {
            FileName = file.Name, FileLength = file.Length, LastWriteUtcTicks = file.LastWriteTimeUtc.Ticks,
            LevelIndex = document.LevelIndex, LevelId = document.LevelId, DisplayName = document.DisplayName,
            Width = data.BoardSize.x, Height = data.BoardSize.y, TargetDifficulty = data.TargetDifficulty,
            ActualDifficulty = data.ActualDifficulty, Seed = data.Seed, Blueprint = document.GetBlueprintId(),
            BlueprintFamily = document.GetBlueprintFamily(), QualityScore = evaluation.QualityScore,
            RegionShapeScore = evaluation.RegionShapeScore, DiversityScore = evaluation.DiversityScore,
            DuplicateSignature = document.GetDuplicateSignature(), CreatedUtc = document.CreatedUtc,
            ModifiedUtc = document.ModifiedUtc, Revision = document.Revision,
            AuthoringSource = document.AuthoringSource, ManualCompletionStatus = ManualCompletionStatus.Complete, ReviewStatus = document.ReviewStatus,
            Tags = document.Tags.ToArray(), LogicSignature = DiversitySignature.Logic(document),
            TopologySignature = DiversitySignature.Topology(document), CatSignature = DiversitySignature.Cats(document),
            BreakthroughPattern = DiversitySignature.Breakthrough(document)
        };
    }
}

internal static class DiversitySignature
{
    private static bool Evaluated(LevelDocument document) => document.AuthoringSource == AuthoringSource.Auto &&
        document.Result!.R4Analysis.Status != R4ProductionQualityStatus.NotEvaluated;
    public static string Logic(LevelDocument document) => Evaluated(document)
        ? document.Result!.R4Analysis.NormalizedLogicSignature ?? "" : "";
    public static string Topology(LevelDocument document) => document.AuthoringSource == AuthoringSource.Auto && !Evaluated(document) ? "" : string.Join(",",
        Enumerable.Range(0, document.GetData().BoardSize.x)
            .Select(region => document.GetData().RegionIds.Count(value => value == region)).Order());
    public static string Cats(LevelDocument document) => document.AuthoringSource == AuthoringSource.Auto && !Evaluated(document) ? "" : string.Join(",",
        document.GetData().SolutionCats.OrderBy(value => value.Row).Select(value => value.Col));
    public static string Breakthrough(LevelDocument document) => !Evaluated(document) ? "" :
        $"B{document.Result!.R4Analysis.AdvancedBreakthroughCount}:C{document.Result.R4Analysis.PostBreakthroughForcedCascadeMax}";
}

public sealed record LibraryIndexIssue(string FileName, string Message);
public sealed record DuplicateGroup(string Signature, string[] LevelIds, string[] FileNames);

public sealed class LibraryIndexSnapshot
{
    public int SchemaVersion { get; set; } = LibraryRepositoryIndex.CurrentSchemaVersion;
    public DateTimeOffset BuiltUtc { get; set; }
    public List<LibraryIndexEntry> Entries { get; set; } = [];
    public List<LibraryIndexIssue> Issues { get; set; } = [];
    public List<DuplicateGroup> DuplicateGroups { get; set; } = [];
    public string ContentChecksum { get; set; } = "";
    public bool Rebuilt { get; set; }
    public string PersistenceWarning { get; set; } = "";
}

public sealed class LibraryRepositoryIndex
{
    public const int CurrentSchemaVersion = 3;
    public const string IndexFileName = ".farmdoku-library-index.json";
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly object gate = new();
    public string Workspace { get; }
    public string LevelsFolder { get; }
    public string IndexPath { get; }

    public LibraryRepositoryIndex(string workspace)
    {
        var repository = new DocumentRepository(workspace ?? throw new ArgumentNullException(nameof(workspace)));
        Workspace = repository.Workspace;
        LevelsFolder = repository.LevelsFolder;
        IndexPath = Path.Combine(Workspace, IndexFileName);
    }

    private FileStream Lease() => new(Path.Combine(Workspace, ".generator.lock"), FileMode.OpenOrCreate,
        FileAccess.ReadWrite, FileShare.None);

    public LibraryIndexSnapshot Load()
    {
        lock (gate)
        {
            using var lease = Lease();
            if (File.Exists(IndexPath))
            {
                try
                {
                    var cached = JsonSerializer.Deserialize<LibraryIndexSnapshot>(File.ReadAllText(IndexPath, Encoding.UTF8), Json)
                        ?? throw new InvalidDataException("Empty library index.");
                    Validate(cached);
                    if (IsFresh(cached)) { cached.Rebuilt = false; return cached; }
                }
                catch (Exception ex)
                {
                    return RebuildInternal("Index was rebuilt after read/validation failure: " + ex.Message);
                }
            }
            return RebuildInternal("");
        }
    }

    public LibraryIndexSnapshot Rebuild()
    {
        lock (gate) { using var lease = Lease(); return RebuildInternal(""); }
    }

    public LevelDocument ReadDocument(int levelIndex)
    {
        if (levelIndex < 1) throw new ArgumentOutOfRangeException(nameof(levelIndex));
        lock (gate)
        {
            using var lease = Lease();
            return ReadDocumentCore(LevelDocument.FileName(levelIndex), levelIndex);
        }
    }
    public LevelDocument ReadDocument(LibraryIndexEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        lock (gate)
        {
            using var lease = Lease();
            return ReadDocumentCore(entry.FileName, entry.LevelIndex);
        }
    }
    private LevelDocument ReadDocumentCore(string fileName, int levelIndex)
    {
            if (Path.GetFileName(fileName) != fileName) throw new InvalidDataException("Invalid indexed file name.");
            var path = Path.Combine(LevelsFolder, fileName);
            if (!File.Exists(path)) throw new FileNotFoundException("Level no longer exists.", path);
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Redirected file is not supported: " + path);
            var document = DocumentCodec.Decode(File.ReadAllText(path, Encoding.UTF8));
            if (document.LevelIndex != levelIndex) throw new InvalidDataException("Identity/path collision: " + path);
            return document;
    }

    private LibraryIndexSnapshot RebuildInternal(string warning)
    {
        var snapshot = new LibraryIndexSnapshot { BuiltUtc = DateTimeOffset.UtcNow, Rebuilt = true, PersistenceWarning = warning };
        foreach (var path in JsonFiles())
        {
            try
            {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Redirected file is not supported.");
                var document = DocumentCodec.Decode(File.ReadAllText(path, Encoding.UTF8));
                if (!Path.GetFileName(path).Equals(LevelDocument.FileName(document.LevelIndex), StringComparison.Ordinal))
                    snapshot.Issues.Add(new(Path.GetFileName(path), "Identity/path collision."));
                snapshot.Entries.Add(LibraryIndexEntry.From(path, document));
            }
            catch (Exception ex) { snapshot.Issues.Add(new(Path.GetFileName(path), ex.Message)); }
        }
        foreach (var group in snapshot.Entries.GroupBy(e => e.LevelId, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            snapshot.Issues.Add(new("", "Duplicate LevelId: " + group.Key));
        foreach (var group in snapshot.Entries.GroupBy(e => e.DisplayName.Trim(), StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            snapshot.Issues.Add(new("", "Duplicate display name: " + group.Key));
        snapshot.DuplicateGroups = snapshot.Entries.GroupBy(e => e.DuplicateSignature, StringComparer.Ordinal)
            .Where(g => !string.IsNullOrWhiteSpace(g.Key) && g.Count() > 1)
            .Select(g => new DuplicateGroup(g.Key,
                g.OrderBy(e => e.LevelIndex).ThenBy(e => e.FileName, StringComparer.Ordinal).Select(e => e.LevelId).ToArray(),
                g.OrderBy(e => e.LevelIndex).ThenBy(e => e.FileName, StringComparer.Ordinal).Select(e => e.FileName).ToArray())).ToList();
        snapshot.Entries = snapshot.Entries.OrderBy(e => e.LevelIndex).ThenBy(e => e.FileName, StringComparer.Ordinal).ToList();
        snapshot.ContentChecksum = Checksum(snapshot);
        try { Persist(snapshot); }
        catch (Exception ex) { snapshot.PersistenceWarning = JoinWarnings(snapshot.PersistenceWarning, "Index could not be persisted: " + ex.Message); }
        return snapshot;
    }

    public static IReadOnlyList<LibraryIndexEntry> Query(LibraryIndexSnapshot snapshot, LibraryQuery query)
    {
        ArgumentNullException.ThrowIfNull(snapshot); ArgumentNullException.ThrowIfNull(query);
        var tags = (query.RequiredTags ?? []).Select(LevelDocument.NormalizeTag).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var search = (query.Search ?? "").Trim();
        IEnumerable<LibraryIndexEntry> rows = snapshot.Entries.Where(e =>
            (search.Length == 0 || SearchText(e).Contains(search, StringComparison.OrdinalIgnoreCase)) &&
            (query.Size == null || e.Width == query.Size) &&
            (query.TargetDifficulty == null || e.TargetDifficulty == query.TargetDifficulty) &&
            (query.ActualDifficulty == null || e.ActualDifficulty == query.ActualDifficulty) &&
            (string.IsNullOrWhiteSpace(query.BlueprintFamily) || e.BlueprintFamily.Equals(query.BlueprintFamily.Trim(), StringComparison.OrdinalIgnoreCase)) &&
            (query.MinimumQuality == null || e.QualityScore >= query.MinimumQuality) &&
            (query.MaximumQuality == null || e.QualityScore <= query.MaximumQuality) &&
            (query.MinimumDiversity == null || e.DiversityScore >= query.MinimumDiversity) &&
            (query.MaximumDiversity == null || e.DiversityScore <= query.MaximumDiversity) &&
            (query.CreatedFrom == null || e.CreatedUtc >= query.CreatedFrom) &&
            (query.CreatedTo == null || e.CreatedUtc <= query.CreatedTo) &&
            (query.ModifiedFrom == null || e.ModifiedUtc >= query.ModifiedFrom) &&
            (query.ModifiedTo == null || e.ModifiedUtc <= query.ModifiedTo) &&
            (query.AuthoringSource == null || e.AuthoringSource == query.AuthoringSource) &&
            (query.ReviewStatus == null || e.ReviewStatus == query.ReviewStatus) &&
            tags.All(tag => e.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase)));
        var ordered = query.SortBy switch
        {
            LibrarySortField.CreatedUtc => Order(rows, e => e.CreatedUtc, query.Descending),
            LibrarySortField.ModifiedUtc => Order(rows, e => e.ModifiedUtc, query.Descending),
            LibrarySortField.Size => Order(rows, e => e.Width, query.Descending),
            LibrarySortField.ActualDifficulty => Order(rows, e => e.ActualDifficulty, query.Descending),
            LibrarySortField.Quality => Order(rows, e => e.QualityScore, query.Descending),
            LibrarySortField.Diversity => Order(rows, e => e.DiversityScore, query.Descending),
            LibrarySortField.BlueprintFamily => Order(rows, e => e.BlueprintFamily, query.Descending, StringComparer.OrdinalIgnoreCase),
            _ => Order(rows, e => e.LevelIndex, query.Descending)
        };
        return ordered.ThenBy(e => e.LevelIndex).ThenBy(e => e.FileName, StringComparer.Ordinal).ToList();
    }

    private static string SearchText(LibraryIndexEntry e) =>
        $"{e.LevelId}\n{e.DisplayName}\n{e.Seed}\n{e.Blueprint}\n{e.BlueprintFamily}";
    private static IOrderedEnumerable<LibraryIndexEntry> Order<TKey>(IEnumerable<LibraryIndexEntry> rows,
        Func<LibraryIndexEntry, TKey> key, bool descending, IComparer<TKey>? comparer = null) => descending
        ? rows.OrderByDescending(key, comparer ?? Comparer<TKey>.Default) : rows.OrderBy(key, comparer ?? Comparer<TKey>.Default);

    private IEnumerable<string> JsonFiles() => Directory.EnumerateFiles(LevelsFolder, "*", SearchOption.TopDirectoryOnly)
        .Where(path => Path.GetExtension(path).Equals(".json", StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal);
    private bool IsFresh(LibraryIndexSnapshot snapshot)
    {
        // An unreadable source has no trustworthy stamp in the index. Rebuild on
        // every refresh so a repaired JSON is discovered immediately.
        if (snapshot.Issues.Count > 0) return false;
        var files = JsonFiles().Select(path => new FileInfo(path)).ToList();
        if (files.Count != snapshot.Entries.Count) return false;
        var stamps = snapshot.Entries.ToDictionary(e => e.FileName, StringComparer.OrdinalIgnoreCase);
        return files.All(file => stamps.TryGetValue(file.Name, out var entry) && entry.FileLength == file.Length &&
            entry.LastWriteUtcTicks == file.LastWriteTimeUtc.Ticks);
    }
    private static void Validate(LibraryIndexSnapshot snapshot)
    {
        if (snapshot.SchemaVersion != CurrentSchemaVersion || snapshot.Entries == null || snapshot.Issues == null || snapshot.DuplicateGroups == null ||
            snapshot.Entries.Any(e => string.IsNullOrWhiteSpace(e.FileName) || e.LevelIndex < 1 || !Enum.IsDefined(e.ManualCompletionStatus) || e.Tags == null ||
                e.LogicSignature == null || e.TopologySignature == null || e.CatSignature == null || e.BreakthroughPattern == null) ||
            snapshot.Entries.Select(e => e.FileName).Distinct(StringComparer.OrdinalIgnoreCase).Count() != snapshot.Entries.Count ||
            !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(snapshot.ContentChecksum ?? ""), Encoding.ASCII.GetBytes(Checksum(snapshot))))
            throw new InvalidDataException("Invalid library index schema or contents.");
    }
    private static string Checksum(LibraryIndexSnapshot snapshot)
    {
        var payload = JsonSerializer.Serialize(new { snapshot.SchemaVersion, snapshot.Entries, snapshot.Issues, snapshot.DuplicateGroups }, Json);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
    }
    private void Persist(LibraryIndexSnapshot snapshot)
    {
        var text = JsonSerializer.Serialize(snapshot, Json); var temp = IndexPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            { var bytes = Encoding.UTF8.GetBytes(text); stream.Write(bytes); stream.Flush(true); }
            _ = JsonSerializer.Deserialize<LibraryIndexSnapshot>(File.ReadAllText(temp, Encoding.UTF8), Json)
                ?? throw new InvalidDataException("Index readback failed.");
            if (File.Exists(IndexPath)) File.Replace(temp, IndexPath, null); else File.Move(temp, IndexPath, false);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    private static string JoinWarnings(string first, string second) => string.IsNullOrWhiteSpace(first) ? second : first + " " + second;
}
