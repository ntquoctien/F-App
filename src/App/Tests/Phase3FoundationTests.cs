using System.Text.Json.Nodes;
using FarmDoku.Generator.Application;
using FarmDoku.Generator.Documents;
using Meowdoku.Generation;
using Xunit;

namespace FarmDoku.Generator.Tests;

public sealed class Phase3FoundationTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "FarmDokuPhase3-" + Guid.NewGuid().ToString("N"));
    private DocumentRepository Repo() => new(folder);
    public void Dispose() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    private static LevelDocument Generate(int index, int size, DifficultyRank tier, int seed)
    {
        var input = new ProductionGenerationInput(size, tier, seed, index, 0);
        var search = input.CreateSearch(out var state);
        while (!search.IsFinished) search.Step(2);
        Assert.True(search.Result.Success, search.Result.FailureDetail);
        return LevelDocument.Create(seed, [new(0, index, size, tier, seed)], input, search.Result, state);
    }

    [Fact]
    public void SchemaOneMigratesInMemoryAndWritesSchemaTwoOnNextEdit()
    {
        var document = Generate(1, 6, DifficultyRank.R1, 20260907);
        var node = JsonNode.Parse(DocumentCodec.Encode(document))!.AsObject();
        node[nameof(LevelDocument.SchemaVersion)] = 1;
        node.Remove(nameof(LevelDocument.AuthoringSource));
        node.Remove(nameof(LevelDocument.ReviewStatus));
        node.Remove(nameof(LevelDocument.Tags));
        var migrated = DocumentCodec.Decode(node.ToJsonString());
        Assert.Equal(LevelDocument.CurrentSchemaVersion, migrated.SchemaVersion);
        Assert.Equal(AuthoringSource.Auto, migrated.AuthoringSource);
        Assert.Equal(ReviewStatus.Unreviewed, migrated.ReviewStatus);
        Assert.Empty(migrated.Tags);

        Directory.CreateDirectory(Path.Combine(folder, "Levels"));
        var path = Path.Combine(folder, "Levels", LevelDocument.FileName(1));
        File.WriteAllText(path, node.ToJsonString());
        _ = new LibraryRepositoryIndex(folder).Rebuild();
        Assert.Equal(1, JsonNode.Parse(File.ReadAllText(path))![nameof(LevelDocument.SchemaVersion)]!.GetValue<int>());
        Repo().SetReviewStatus([1], ReviewStatus.Approved);
        Assert.Equal(LevelDocument.CurrentSchemaVersion,
            JsonNode.Parse(File.ReadAllText(path))![nameof(LevelDocument.SchemaVersion)]!.GetValue<int>());
    }

    [Fact]
    public void BatchOrganizationValidatesEveryIdentityBeforeWriting()
    {
        var repo = Repo(); repo.Commit(Generate(1, 6, DifficultyRank.R1, 20260907), false);
        repo.Commit(Generate(2, 7, DifficultyRank.R2, 7788), false);
        Assert.Throws<IOException>(() => repo.SetReviewStatus([1, 999], ReviewStatus.Approved));
        Assert.All(repo.ReadAll(), document => Assert.Equal(ReviewStatus.Unreviewed, document.ReviewStatus));
        Assert.Equal(2, repo.SetReviewStatus([1, 2], ReviewStatus.Approved).Count);
        Assert.Equal(2, repo.AddTag([1, 2], "release").Count);
        var saved = Repo().ReadAll();
        Assert.All(saved, document =>
        {
            Assert.Equal(ReviewStatus.Approved, document.ReviewStatus);
            Assert.Equal(["release"], document.Tags);
            Assert.Equal(3, document.Revision);
        });
    }

    [Fact]
    public void ManualAuthoringSourcePersistsAndIsQueryableWithoutManualEditor()
    {
        var original = Generate(1, 6, DifficultyRank.R1, 20260907);
        var node = JsonNode.Parse(DocumentCodec.Encode(original))!.AsObject();
        node[nameof(LevelDocument.SchemaVersion)] = 2;
        node.Remove(nameof(LevelDocument.ManualEvidence));
        node[nameof(LevelDocument.AuthoringSource)] = (int)AuthoringSource.Manual;
        var document = DocumentCodec.Decode(node.ToJsonString());
        Repo().Commit(document, false);
        var snapshot = new LibraryRepositoryIndex(folder).Load();
        var entry = Assert.Single(LibraryRepositoryIndex.Query(snapshot,
            new() { AuthoringSource = AuthoringSource.Manual }));
        Assert.Equal(AuthoringSource.Manual, entry.AuthoringSource);
        Assert.Empty(LibraryRepositoryIndex.Query(snapshot,
            new() { AuthoringSource = AuthoringSource.Auto }));
    }

    [Fact]
    public void StatusAndTagsPersistWithOneRevisionPerActualChange()
    {
        var repo = Repo(); repo.Commit(Generate(1, 6, DifficultyRank.R1, 20260907), false);
        Assert.Single(repo.SetReviewStatus([1], ReviewStatus.Approved));
        Assert.Empty(repo.SetReviewStatus([1], ReviewStatus.Approved));
        Assert.Single(repo.AddTag([1], " Early-Game "));
        Assert.Empty(repo.AddTag([1], "early-game"));
        Assert.Single(repo.AddTag([1], "tutorial_candidate"));
        Assert.Single(repo.RemoveTag([1], "EARLY-GAME"));
        Assert.Empty(repo.RemoveTag([1], "absent"));
        var saved = Assert.Single(Repo().ReadAll());
        Assert.Equal(ReviewStatus.Approved, saved.ReviewStatus);
        Assert.Equal(["tutorial_candidate"], saved.Tags);
        Assert.Equal(5, saved.Revision);
        var unchanged = Repo().Rename(1, saved.DisplayName);
        Assert.Equal(5, unchanged.Revision);
    }

    [Fact]
    public void InvalidOrganizationValuesAreRejectedBeforeWrite()
    {
        var document = Generate(1, 6, DifficultyRank.R1, 20260907);
        document.ReviewStatus = (ReviewStatus)99;
        Assert.Throws<InvalidDataException>(() => DocumentCodec.Encode(document));
        Assert.Throws<ArgumentException>(() => LevelDocument.NormalizeTag("bad tag"));
        Assert.Throws<ArgumentException>(() => LevelDocument.NormalizeTag(""));
        Assert.Throws<ArgumentOutOfRangeException>(() => Repo().SetReviewStatus([1], (ReviewStatus)99));
    }

    [Fact]
    public void IndexBuildCacheCorruptionAndAddedModifiedRemovedFilesAreHandled()
    {
        var repo = Repo(); repo.Commit(Generate(1, 6, DifficultyRank.R1, 20260907), false);
        repo.Commit(Generate(2, 7, DifficultyRank.R2, 7788), false);
        var index = new LibraryRepositoryIndex(folder);
        var first = index.Load(); Assert.True(first.Rebuilt); Assert.Equal(2, first.Entries.Count);
        Assert.Equal(2, index.ReadDocument(2).LevelIndex);
        var cached = index.Load(); Assert.False(cached.Rebuilt);

        var corrupt = JsonNode.Parse(File.ReadAllText(index.IndexPath))!;
        corrupt[nameof(LibraryIndexSnapshot.Entries)]![0]![nameof(LibraryIndexEntry.QualityScore)] = 999;
        File.WriteAllText(index.IndexPath, corrupt.ToJsonString());
        var repaired = index.Load(); Assert.True(repaired.Rebuilt); Assert.Contains("failure", repaired.PersistenceWarning);
        repo.Commit(Generate(3, 8, DifficultyRank.R3, 12345), false);
        var added = index.Load(); Assert.True(added.Rebuilt); Assert.Equal(3, added.Entries.Count);
        repo.Rename(2, "Changed name");
        var modified = index.Load(); Assert.True(modified.Rebuilt);
        Assert.Equal("Changed name", modified.Entries.Single(e => e.LevelIndex == 2).DisplayName);
        repo.Delete([1]);
        var removed = index.Load(); Assert.True(removed.Rebuilt); Assert.Equal([2, 3], removed.Entries.Select(e => e.LevelIndex));
        File.Delete(index.IndexPath);
        Assert.Equal(2, index.Load().Entries.Count); Assert.Equal(2, Repo().ReadAll().Count);
    }

    [Fact]
    public void CombinedQuerySearchRangesDatesTagsAndAllSortsWorkFromIndexMetadata()
    {
        var now = DateTimeOffset.UtcNow;
        var entries = new List<LibraryIndexEntry>
        {
            Entry(1, 6, DifficultyRank.R1, .40f, .30f, "A", now.AddDays(-3), ReviewStatus.Unreviewed, ["early"]),
            Entry(2, 9, DifficultyRank.R4, .80f, .70f, "X", now.AddDays(-2), ReviewStatus.Approved, ["hard", "release"]),
            Entry(3, 10, DifficultyRank.R3, .90f, .60f, "Y", now.AddDays(-1), ReviewStatus.Approved, ["hard"])
        };
        entries[1].DisplayName = "Needle"; entries[1].Blueprint = "Blueprint-Z"; entries[1].Seed = 7788;
        var snapshot = new LibraryIndexSnapshot { Entries = entries };
        var result = LibraryRepositoryIndex.Query(snapshot, new()
        {
            Search = "blueprint-z", Size = 9, TargetDifficulty = DifficultyRank.R4,
            ActualDifficulty = DifficultyRank.R4, BlueprintFamily = "x", MinimumQuality = .75f,
            MaximumQuality = .85f, MinimumDiversity = .65f, MaximumDiversity = .75f,
            CreatedFrom = now.AddDays(-2.5), CreatedTo = now.AddDays(-1.5),
            ModifiedFrom = now.AddDays(-2.5), ModifiedTo = now.AddDays(-1.5),
            AuthoringSource = AuthoringSource.Auto, ReviewStatus = ReviewStatus.Approved,
            RequiredTags = ["HARD", "release"]
        });
        Assert.Equal(2, Assert.Single(result).LevelIndex);
        Assert.Equal(2, Assert.Single(LibraryRepositoryIndex.Query(snapshot, new() { Search = "7788" })).LevelIndex);
        foreach (var sort in Enum.GetValues<LibrarySortField>())
        {
            var ascending = LibraryRepositoryIndex.Query(snapshot, new() { SortBy = sort });
            var descending = LibraryRepositoryIndex.Query(snapshot, new() { SortBy = sort, Descending = true });
            Assert.Equal(ascending.Select(e => e.LevelIndex).Reverse(), descending.Select(e => e.LevelIndex));
        }
    }

    [Fact]
    public void LibraryIdentityUsesNameThenLabeledIdRegardlessOfSortOrFilter()
    {
        var now = DateTimeOffset.UtcNow;
        var first = Entry(1, 6, DifficultyRank.R1, .4f, .3f, "A", now, ReviewStatus.Unreviewed, []);
        var second = Entry(2, 6, DifficultyRank.R1, .5f, .4f, "B", now, ReviewStatus.Unreviewed, []);
        second.DisplayName = "111";
        var snapshot = new LibraryIndexSnapshot { Entries = [first, second] };

        var reversed = LibraryRepositoryIndex.Query(snapshot, new() { SortBy = LibrarySortField.LevelIndex, Descending = true });
        var filtered = LibraryRepositoryIndex.Query(snapshot, new() { Search = "111" });

        Assert.Same(second, reversed[0]);
        Assert.Same(second, Assert.Single(filtered));
        Assert.Equal("111", second.PrimaryName);
        Assert.Equal("ID: level_002", second.SecondaryIdentity);
        Assert.Equal(LevelDocument.Id(2), second.LevelId);
    }

    [Fact]
    public void RenameChangesOnlyDisplayNameAndTxtIdentityKeepsBothValues()
    {
        var repo = Repo(); var saved = repo.Commit(Generate(2, 6, DifficultyRank.R1, 20260907), false);
        var renamed = repo.RenameFile(LevelDocument.FileName(2), "111");
        var reopened = Assert.Single(repo.ReadAll());
        var exported = LevelTxtV1Mapper.Map(reopened);

        Assert.Equal("level_002", saved.LevelId);
        Assert.Equal(saved.LevelId, renamed.LevelId);
        Assert.Equal(saved.LevelId, reopened.LevelId);
        Assert.Equal("111", reopened.DisplayName);
        Assert.Equal(reopened.LevelId, exported.LevelId);
        Assert.Equal(reopened.DisplayName, exported.DisplayName);
    }

    [Fact]
    public void ManualDuplicateAndCorruptJsonRemainVisibleAsIndexConsistencyResults()
    {
        var repo = Repo(); var first = repo.Commit(Generate(1, 6, DifficultyRank.R1, 20260907), false);
        var duplicate = DocumentCodec.Decode(DocumentCodec.Encode(first));
        duplicate.LevelIndex = 2; duplicate.LevelId = LevelDocument.Id(2); duplicate.DisplayName = LevelDocument.DefaultName(2);
        duplicate.Input.LevelIndex = 2; duplicate.Plan = [duplicate.Plan[0] with { LevelIndex = 2 }];
        duplicate.Result.Data.LevelIndex = 2;
        File.WriteAllText(Path.Combine(repo.LevelsFolder, LevelDocument.FileName(2)), DocumentCodec.Encode(duplicate));
        File.Copy(Path.Combine(repo.LevelsFolder, LevelDocument.FileName(1)), Path.Combine(repo.LevelsFolder, "Level_001 - Copy.json"));
        File.WriteAllText(Path.Combine(repo.LevelsFolder, "Level_003.json"), "not-json");
        var snapshot = new LibraryRepositoryIndex(folder).Rebuild();
        Assert.Equal(3, snapshot.Entries.Count);
        var group = Assert.Single(snapshot.DuplicateGroups);
        Assert.Equal([LevelDocument.Id(1), LevelDocument.Id(1), LevelDocument.Id(2)], group.LevelIds);
        Assert.Contains("Level_001 - Copy.json", group.FileNames);
        Assert.Equal(1, new LibraryRepositoryIndex(folder).ReadDocument(
            snapshot.Entries.Single(entry => entry.FileName == "Level_001 - Copy.json")).LevelIndex);
        Assert.Contains(snapshot.Issues, issue => issue.FileName == "Level_001 - Copy.json");
        Assert.Contains(snapshot.Issues, issue => issue.FileName == "Level_003.json");
        Assert.Throws<InvalidDataException>(() => Repo().ReadAll());
        Assert.True(File.Exists(Path.Combine(repo.LevelsFolder, "Level_003.json")));
    }

    [Fact]
    public void QueryModelHandlesTenThousandMetadataRowsWithoutFullDocuments()
    {
        var snapshot = new LibraryIndexSnapshot
        {
            Entries = Enumerable.Range(1, 10_000).Select(index => Entry(index, 6 + index % 7,
                (DifficultyRank)(1 + index % 4), (index % 100) / 100f, (index % 50) / 50f,
                "family-" + index % 10, DateTimeOffset.UnixEpoch.AddMinutes(index),
                (ReviewStatus)(index % 3), index % 2 == 0 ? ["even"] : [])).ToList()
        };
        var result = LibraryRepositoryIndex.Query(snapshot, new()
        {
            Size = 9, ActualDifficulty = DifficultyRank.R4, MinimumQuality = .50f,
            ReviewStatus = ReviewStatus.Approved, RequiredTags = ["even"],
            SortBy = LibrarySortField.Quality, Descending = true
        });
        Assert.All(result, entry =>
        {
            Assert.Equal(9, entry.Width); Assert.Equal(DifficultyRank.R4, entry.ActualDifficulty);
            Assert.True(entry.QualityScore >= .50f); Assert.Equal(ReviewStatus.Approved, entry.ReviewStatus);
            Assert.Contains("even", entry.Tags);
        });
    }

    [Fact]
    public void LibrarySelectionSurvivesFilteringAndDropsRemovedFiles()
    {
        var entries = Enumerable.Range(1, 4).Select(index => Entry(index, 6, DifficultyRank.R1, .5f, .5f,
            "family", DateTimeOffset.UtcNow, ReviewStatus.Unreviewed, [])).ToArray();
        var selection = new LibrarySelection(); selection.AddRange([entries[0], entries[2]]);
        Assert.True(selection.Contains(entries[0])); Assert.True(selection.Contains(entries[2]));
        Assert.Equal(2, selection.Count);
        selection.Retain([entries[1], entries[2], entries[3]]);
        Assert.Equal([entries[2].FileName], selection.FileNames);
        selection.Clear(); Assert.Equal(0, selection.Count);
    }

    [Fact]
    public void FileScopedLibraryActionsCanResolveDuplicateCopies()
    {
        var repo = Repo(); repo.Commit(Generate(1, 6, DifficultyRank.R1, 20260907), false);
        const string copy = "Level_001 - Copy.json";
        File.Copy(Path.Combine(repo.LevelsFolder, LevelDocument.FileName(1)), Path.Combine(repo.LevelsFolder, copy));
        Assert.Throws<InvalidDataException>(() => repo.ReadAll());

        Assert.Single(repo.SetReviewStatusByFiles([copy], ReviewStatus.Approved));
        Assert.Single(repo.AddTagByFiles([copy], "candidate"));
        Assert.Equal("Copied level", repo.RenameFile(copy, "Copied level").DisplayName);
        var indexedCopy = new LibraryRepositoryIndex(folder).Load().Entries.Single(entry => entry.FileName == copy);
        Assert.Equal(ReviewStatus.Approved, indexedCopy.ReviewStatus);
        Assert.Equal(["candidate"], indexedCopy.Tags);
        Assert.Equal("Copied level", indexedCopy.DisplayName);

        repo.DeleteFiles([copy]);
        Assert.Single(repo.ReadAll());
        Assert.False(File.Exists(Path.Combine(repo.LevelsFolder, copy)));
    }

    [Fact]
    public void FileScopedLibraryActionsValidateAllNamesBeforeMutation()
    {
        var repo = Repo(); repo.Commit(Generate(1, 6, DifficultyRank.R1, 20260907), false);
        var file = LevelDocument.FileName(1);
        Assert.Throws<InvalidDataException>(() => repo.DeleteFiles([file, "../outside.json"]));
        Assert.Throws<FileNotFoundException>(() => repo.SetReviewStatusByFiles([file, "missing.json"], ReviewStatus.Approved));
        Assert.Equal(ReviewStatus.Unreviewed, Assert.Single(repo.ReadAll()).ReviewStatus);
        Assert.True(File.Exists(Path.Combine(repo.LevelsFolder, file)));
    }

    [Fact]
    public void AnalyticsReportsCountsScoresDiversityAndDuplicatesFromIndexOnly()
    {
        var date = DateTimeOffset.UtcNow;
        var first = Entry(1, 6, DifficultyRank.R1, .2f, .4f, "family-a", date, ReviewStatus.Unreviewed, []);
        var second = Entry(2, 9, DifficultyRank.R4, .8f, .6f, "family-b", date, ReviewStatus.Approved, ["release"]);
        var third = Entry(3, 9, DifficultyRank.R4, 1f, .8f, "family-b", date, ReviewStatus.Rejected, []);
        first.RegionShapeScore = .3f; second.RegionShapeScore = .5f; third.RegionShapeScore = .7f;
        second.LogicSignature = third.LogicSignature = "logic-r4";
        second.TopologySignature = third.TopologySignature = "1,2,3";
        second.CatSignature = "0,1,2"; third.CatSignature = "2,1,0";
        second.BreakthroughPattern = third.BreakthroughPattern = "B2:C4";
        first.DuplicateSignature = second.DuplicateSignature = "duplicate";
        var snapshot = new LibraryIndexSnapshot
        {
            Entries = [first, second, third],
            DuplicateGroups = [new("duplicate", [first.LevelId, second.LevelId], [first.FileName, second.FileName])]
        };

        var report = LibraryAnalytics.Analyze(snapshot);
        Assert.Equal(3, report.TotalLevels);
        Assert.Equal(2, report.Sizes.Single(value => value.Label == "9 × 9").Count);
        Assert.Equal(2, report.ActualDifficulties.Single(value => value.Label == "R4").Count);
        Assert.Equal(2, report.Families.Single(value => value.Label == "family-b").Count);
        Assert.Equal(.2, report.Quality.Minimum, 3); Assert.Equal(1, report.Quality.Maximum, 3);
        Assert.Equal(2d / 3d, report.Quality.Average, 3);
        Assert.Equal(2, report.LogicSignatures.Single().Count);
        Assert.Equal(2, report.TopologySignatures.Single().Count);
        Assert.Equal(2, report.CatSignatures.Count);
        Assert.Equal(1, report.ExactDuplicateGroups); Assert.Equal(2, report.ExactDuplicateFiles);
    }

    [Fact]
    public void IndexStoresPerLevelDiversitySignaturesWithoutReadingEvidenceDuringAnalytics()
    {
        var document = Generate(1, 6, DifficultyRank.R1, 20260907);
        Repo().Commit(document, false);
        var snapshot = new LibraryRepositoryIndex(folder).Load();
        var entry = Assert.Single(snapshot.Entries);
        Assert.Equal(LibraryRepositoryIndex.CurrentSchemaVersion, snapshot.SchemaVersion);
        Assert.NotNull(entry.LogicSignature); Assert.NotNull(entry.TopologySignature);
        Assert.NotNull(entry.CatSignature); Assert.NotNull(entry.BreakthroughPattern);
        _ = LibraryAnalytics.Analyze(snapshot);
    }

    private static LibraryIndexEntry Entry(int index, int size, DifficultyRank tier, float quality,
        float diversity, string family, DateTimeOffset date, ReviewStatus status, string[] tags) => new()
    {
        FileName = LevelDocument.FileName(index), FileLength = 1, LastWriteUtcTicks = index,
        LevelIndex = index, LevelId = LevelDocument.Id(index), DisplayName = "Level " + index,
        Width = size, Height = size, TargetDifficulty = tier, ActualDifficulty = tier, Seed = index * 10,
        Blueprint = "blueprint-" + index, BlueprintFamily = family, QualityScore = quality,
        RegionShapeScore = quality / 2, DiversityScore = diversity, DuplicateSignature = "sig-" + index,
        CreatedUtc = date, ModifiedUtc = date, Revision = 1, AuthoringSource = AuthoringSource.Auto,
        ReviewStatus = status, Tags = tags
    };
}
