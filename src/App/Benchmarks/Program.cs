using System.Diagnostics;
using System.Text;
using System.Text.Json;
using FarmDoku.Generator.Application;
using FarmDoku.Generator.Documents;
using Meowdoku.Generation;

var output = Path.GetFullPath(args.FirstOrDefault() ?? Path.Combine("artifacts", "phase3-performance", "library-performance.json"));
var keep = args.Contains("--keep", StringComparer.OrdinalIgnoreCase);
var root = Path.Combine(Path.GetDirectoryName(output)!, "workspace");
if (Directory.Exists(root)) Directory.Delete(root, true);
Directory.CreateDirectory(Path.GetDirectoryName(output)!);
var repository = new DocumentRepository(root);
var template = CreateTemplate();
var results = new List<ScaleResult>();
var prepared = 0;

foreach (var count in new[] { 1_000, 5_000, 10_000 })
{
    var preparation = Stopwatch.StartNew();
    for (var index = prepared + 1; index <= count; index++)
    {
        var document = DocumentCodec.Decode(template);
        document.LevelIndex = index; document.LevelId = LevelDocument.Id(index); document.DisplayName = LevelDocument.DefaultName(index);
        document.Input.LevelIndex = index; document.Plan = [document.Plan[0] with { LevelIndex = index }];
        if (document.Result.Data.LevelIndex != 0) document.Result.Data.LevelIndex = index;
        document.CreatedUtc = document.ModifiedUtc = document.CreatedUtc.AddTicks(index);
        File.WriteAllText(Path.Combine(repository.LevelsFolder, LevelDocument.FileName(index)), DocumentCodec.Encode(document), Encoding.UTF8);
    }
    prepared = count; preparation.Stop(); ForceGc();
    var indexer = new LibraryRepositoryIndex(root);
    var cold = Measure(() => indexer.Rebuild(), 1, out var snapshot);
    var warm = Measure(() => indexer.Load(), 5, out snapshot);
    var current = snapshot ?? throw new InvalidDataException("Performance corpus index was not returned.");
    if (current.Entries.Count != count || current.Issues.Count != 0) throw new InvalidDataException("Performance corpus index is incomplete.");
    var search = Measure(() => LibraryRepositoryIndex.Query(current, new() { Search = "Level 99", SortBy = LibrarySortField.LevelIndex }), 30, out var searchResult);
    var combined = Measure(() => LibraryRepositoryIndex.Query(current, new()
    {
        Size = 6, TargetDifficulty = DifficultyRank.R1, ActualDifficulty = DifficultyRank.R1,
        MinimumQuality = 0, ReviewStatus = ReviewStatus.Unreviewed, SortBy = LibrarySortField.Quality, Descending = true
    }), 30, out var combinedResult);
    var sort = Measure(() => LibraryRepositoryIndex.Query(current, new() { SortBy = LibrarySortField.ModifiedUtc, Descending = true }), 30, out _);
    var analytics = Measure(() => LibraryAnalytics.Analyze(current), 20, out var report);
    var selection = Measure(() => { var value = new LibrarySelection(); value.AddRange(combinedResult); return value.Count; }, 30, out var selected);
    var previewEntries = Enumerable.Range(0, Math.Min(25, count)).Select(i => current.Entries[i * (count - 1) / Math.Max(1, Math.Min(25, count) - 1)]).ToArray();
    var preview = Measure(() => { foreach (var entry in previewEntries) _ = indexer.ReadDocument(entry); return previewEntries.Length; }, 3, out _);
    var process = Process.GetCurrentProcess(); process.Refresh();
    results.Add(new(count, new FileInfo(indexer.IndexPath).Length,
        Directory.EnumerateFiles(repository.LevelsFolder, "*.json").Sum(path => new FileInfo(path).Length),
        preparation.Elapsed.TotalMilliseconds, cold, warm, search, combined, sort, analytics, selection, preview,
        searchResult.Count, combinedResult.Count, selected, report.LogicSignatures.Count,
        GC.GetTotalMemory(false), process.WorkingSet64));
    Console.WriteLine($"{count:N0}: rebuild {cold:F1} ms; warm {warm:F1} ms; combined query {combined:F2} ms; preview/25 {preview:F1} ms");
}

var evidence = new BenchmarkEvidence(DateTimeOffset.UtcNow, Environment.OSVersion.ToString(), Environment.Version.ToString(),
    Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "unknown", Environment.ProcessorCount,
    System.Runtime.GCSettings.IsServerGC ? "Server" : "Workstation", GC.GetGCMemoryInfo().TotalAvailableMemoryBytes, root, results);
File.WriteAllText(output, JsonSerializer.Serialize(evidence, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
Console.WriteLine("Evidence: " + output);
if (!keep) Directory.Delete(root, true);

static string CreateTemplate()
{
    var input = new ProductionGenerationInput(6, DifficultyRank.R1, 20260907, 1, 0);
    var search = input.CreateSearch(out var state);
    while (!search.IsFinished) search.Step(2);
    if (!search.Result.Success) throw new InvalidOperationException(search.Result.FailureDetail);
    return DocumentCodec.Encode(LevelDocument.Create(20260907, [new(0, 1, 6, DifficultyRank.R1, 20260907)], input, search.Result, state));
}
static double Measure<T>(Func<T> action, int repetitions, out T result)
{
    var samples = new double[repetitions]; result = default!;
    for (var i = 0; i < repetitions; i++) { var watch = Stopwatch.StartNew(); result = action(); watch.Stop(); samples[i] = watch.Elapsed.TotalMilliseconds; }
    Array.Sort(samples); return samples[samples.Length / 2];
}
static void ForceGc() { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); }

public sealed record ScaleResult(int LevelCount, long IndexBytes, long DocumentBytes, double FixturePreparationMs,
    double ColdRebuildMs, double WarmLoadMedianMs, double SearchMedianMs, double CombinedFilterSortMedianMs,
    double SortMedianMs, double AnalyticsMedianMs, double SelectionMedianMs, double Preview25MedianMs,
    int SearchResultCount, int CombinedResultCount, int SelectedCount, int DistinctLogicSignatures,
    long ManagedBytes, long WorkingSetBytes);
public sealed record BenchmarkEvidence(DateTimeOffset MeasuredUtc, string OperatingSystem, string DotNet,
    string Processor, int LogicalProcessors, string GarbageCollector, long AvailableMemoryBytes,
    string DisposableWorkspace, IReadOnlyList<ScaleResult> Results);
