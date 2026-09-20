using FarmDoku.Generator.Documents;

namespace FarmDoku.Generator.Application;

public sealed record AnalyticsCount(string Label, int Count, double Percentage);
public sealed record SignatureFrequency(string Signature, int Count, double Percentage);
public sealed record ScoreSummary(string Name, int Count, double Minimum, double Maximum, double Average,
    IReadOnlyList<AnalyticsCount> Buckets);

public sealed class LibraryAnalyticsReport
{
    public int TotalLevels { get; init; }
    public IReadOnlyList<AnalyticsCount> Sizes { get; init; } = [];
    public IReadOnlyList<AnalyticsCount> TargetDifficulties { get; init; } = [];
    public IReadOnlyList<AnalyticsCount> ActualDifficulties { get; init; } = [];
    public IReadOnlyList<AnalyticsCount> Families { get; init; } = [];
    public IReadOnlyList<AnalyticsCount> ReviewStatuses { get; init; } = [];
    public IReadOnlyList<AnalyticsCount> AuthoringSources { get; init; } = [];
    public ScoreSummary Quality { get; init; } = EmptyScore("Quality");
    public ScoreSummary RegionShape { get; init; } = EmptyScore("Region shape");
    public ScoreSummary Diversity { get; init; } = EmptyScore("Diversity");
    public IReadOnlyList<SignatureFrequency> DuplicateSignatures { get; init; } = [];
    public IReadOnlyList<SignatureFrequency> LogicSignatures { get; init; } = [];
    public IReadOnlyList<SignatureFrequency> TopologySignatures { get; init; } = [];
    public IReadOnlyList<SignatureFrequency> CatSignatures { get; init; } = [];
    public IReadOnlyList<SignatureFrequency> BreakthroughPatterns { get; init; } = [];
    public int ExactDuplicateGroups { get; init; }
    public int ExactDuplicateFiles { get; init; }
    internal static ScoreSummary EmptyScore(string name) => new(name, 0, 0, 0, 0, []);
}

public static class LibraryAnalytics
{
    public static LibraryAnalyticsReport Analyze(LibraryIndexSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var entries = (snapshot.Entries ?? throw new InvalidDataException("Library index entries are missing."))
            .Where(entry => entry.ManualCompletionStatus == ManualCompletionStatus.Complete).ToArray();
        return new()
        {
            TotalLevels = entries.Length,
            Sizes = Counts(entries, entry => $"{entry.Width} × {entry.Height}"),
            TargetDifficulties = Counts(entries, entry => entry.TargetDifficulty.ToString()),
            ActualDifficulties = Counts(entries, entry => entry.ActualDifficulty.ToString()),
            Families = Counts(entries, entry => entry.BlueprintFamily),
            ReviewStatuses = Counts(entries, entry => entry.ReviewStatus.ToString()),
            AuthoringSources = Counts(entries, entry => entry.AuthoringSource.ToString()),
            Quality = Score("Quality", entries.Select(entry => (double)entry.QualityScore)),
            RegionShape = Score("Region shape", entries.Select(entry => (double)entry.RegionShapeScore)),
            Diversity = Score("Diversity", entries.Select(entry => (double)entry.DiversityScore)),
            DuplicateSignatures = Frequencies(entries.Select(entry => entry.DuplicateSignature)),
            LogicSignatures = Frequencies(entries.Select(entry => entry.LogicSignature)),
            TopologySignatures = Frequencies(entries.Select(entry => entry.TopologySignature)),
            CatSignatures = Frequencies(entries.Select(entry => entry.CatSignature)),
            BreakthroughPatterns = Frequencies(entries.Select(entry => entry.BreakthroughPattern)),
            ExactDuplicateGroups = snapshot.DuplicateGroups.Count,
            ExactDuplicateFiles = snapshot.DuplicateGroups.Sum(group => group.FileNames.Length)
        };
    }

    private static IReadOnlyList<AnalyticsCount> Counts<T>(IReadOnlyCollection<T> entries, Func<T, string> key) => entries
        .GroupBy(key, StringComparer.OrdinalIgnoreCase)
        .Select(group => new AnalyticsCount(string.IsNullOrWhiteSpace(group.Key) ? "(none)" : group.Key,
            group.Count(), Percent(group.Count(), entries.Count)))
        .OrderByDescending(item => item.Count).ThenBy(item => item.Label, StringComparer.OrdinalIgnoreCase).ToArray();

    private static IReadOnlyList<SignatureFrequency> Frequencies(IEnumerable<string> source)
    {
        var values = source.Where(value => !string.IsNullOrWhiteSpace(value)).ToArray();
        return values.GroupBy(value => value, StringComparer.Ordinal)
            .Select(group => new SignatureFrequency(group.Key, group.Count(), Percent(group.Count(), values.Length)))
            .OrderByDescending(item => item.Count).ThenBy(item => item.Signature, StringComparer.Ordinal).ToArray();
    }

    private static ScoreSummary Score(string name, IEnumerable<double> source)
    {
        var values = source.ToArray(); if (values.Length == 0) return LibraryAnalyticsReport.EmptyScore(name);
        var buckets = new (string Label, double Minimum, double Maximum)[]
        {
            ("< 0.0", double.NegativeInfinity, 0), ("0.0–0.2", 0, .2), ("0.2–0.4", .2, .4),
            ("0.4–0.6", .4, .6), ("0.6–0.8", .6, .8), ("0.8–1.0", .8, 1.0000001),
            ("> 1.0", 1.0000001, double.PositiveInfinity)
        };
        return new(name, values.Length, values.Min(), values.Max(), values.Average(), buckets
            .Select(bucket =>
            {
                var count = values.Count(value => value >= bucket.Minimum && value < bucket.Maximum);
                return new AnalyticsCount(bucket.Label, count, Percent(count, values.Length));
            }).ToArray());
    }

    private static double Percent(int count, int total) => total == 0 ? 0 : count * 100d / total;
}
