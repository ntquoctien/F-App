using System.Text;
using System.Text.Json;
using FarmDoku.Generator.Application;
using FarmDoku.Generator.Documents;
using Meowdoku.Generation;
using Xunit;

namespace FarmDoku.Generator.Tests;

public sealed class LevelTxtV1Tests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "FarmDokuTxt-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    [Fact]
    public void AutoCompletedMapsAllNineV1FieldsAndSerializesDeterministically()
    {
        var source = Auto();
        var text = LevelTxtV1Serializer.Serialize(LevelTxtV1Mapper.Map(source));
        var repeat = LevelTxtV1Serializer.Serialize(LevelTxtV1Mapper.Map(source));
        using var json = JsonDocument.Parse(text); var root = json.RootElement;

        Assert.Equal(text, repeat);
        Assert.Equal(9, root.EnumerateObject().Count());
        Assert.Equal(1, root.GetProperty("formatVersion").GetInt32());
        Assert.Equal(source.LevelId, root.GetProperty("levelId").GetString());
        Assert.Equal(source.DisplayName, root.GetProperty("displayName").GetString());
        Assert.Equal((int)source.GetData().ActualDifficulty, root.GetProperty("difficulty").GetInt32());
        Assert.Equal(source.GetData().BoardSize.x, root.GetProperty("boardSize").GetProperty("x").GetInt32());
        Assert.Equal(source.GetData().RegionIds, root.GetProperty("regionIds").EnumerateArray().Select(value => value.GetInt32()));
        Assert.Equal(source.GetRegionDisplayColors(), root.GetProperty("regionDisplayColors").EnumerateArray().Select(value => value.GetString()));
        Assert.Equal(source.GetData().SolutionCats.Select(cell => (cell.Row, cell.Col)), Coordinates(root.GetProperty("solutionCats")));
        Assert.Equal(source.GetData().InitialCats.Select(cell => (cell.Row, cell.Col)), Coordinates(root.GetProperty("initialCats")));
    }

    [Fact]
    public void FinalizedManualMapsStoredColorsAndEmptyClues()
    {
        var source = Manual(withClue: false);
        using var json = JsonDocument.Parse(LevelTxtV1Serializer.Serialize(LevelTxtV1Mapper.Map(source)));
        var path = Path.Combine(folder, "Levels", Path.ChangeExtension(LevelDocument.FileName(source.LevelIndex), ".txt"));

        Assert.True(File.Exists(path));
        Assert.Equal(source.GetRegionDisplayColors(), json.RootElement.GetProperty("regionDisplayColors").EnumerateArray().Select(value => value.GetString()));
        Assert.Equal("#01020304", json.RootElement.GetProperty("regionDisplayColors")[0].GetString());
        Assert.Empty(json.RootElement.GetProperty("initialCats").EnumerateArray());
    }

    [Fact]
    public void ExporterWritesUtf8WithoutBomAtomically()
    {
        var path = Path.Combine(folder, "level_001.txt"); var source = Auto();
        LevelTxtV1Exporter.Write(path, source);

        var bytes = File.ReadAllBytes(path);
        Assert.False(bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble));
        Assert.Equal(LevelTxtV1Serializer.Serialize(LevelTxtV1Mapper.Map(source)), File.ReadAllText(path, Encoding.UTF8));
    }

    [Fact]
    public void RepositoryKeepsAutoTxtInSyncWithItsLevel()
    {
        var repository = new DocumentRepository(folder);
        var saved = repository.Commit(Auto(), false);
        var path = Path.ChangeExtension(Path.Combine(repository.LevelsFolder, LevelDocument.FileName(saved.LevelIndex)), ".txt");
        Assert.Equal(LevelTxtV1Serializer.Serialize(LevelTxtV1Mapper.Map(saved)), File.ReadAllText(path, Encoding.UTF8));

        var renamed = repository.Rename(saved.LevelIndex, "Renamed level");
        Assert.Equal(renamed.DisplayName, JsonDocument.Parse(File.ReadAllText(path)).RootElement.GetProperty("displayName").GetString());

        repository.Delete([saved.LevelIndex]);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void ManualDraftIsNeverExportableEvenWhenAllCellsAreAssigned()
    {
        var draft = ValidManualDraft();
        var candidate = ManualLevelDocumentMapper.CreateIncompleteCandidate(draft.Snapshot());

        Assert.Throws<InvalidOperationException>(() => LevelTxtV1Mapper.Map(candidate));
    }

    [Fact]
    public void ManualDraftWithUnassignedCellsIsNeverExportable()
    {
        var candidate = ManualLevelDocumentMapper.CreateIncompleteCandidate(new ManualLevelDraft(5, "Draft").Snapshot());

        Assert.Throws<InvalidOperationException>(() => LevelTxtV1Mapper.Map(candidate));
    }

    [Theory]
    [InlineData("missing-colors")]
    [InlineData("bad-colors")]
    [InlineData("bad-region")]
    [InlineData("bad-difficulty")]
    [InlineData("missing-solution")]
    public void InvalidCompletedDataIsRejected(string fault)
    {
        var source = Auto();
        switch (fault)
        {
            case "missing-colors": source.AutoRegionDisplayColors = null; break;
            case "bad-colors": source.AutoRegionDisplayColors![0] = "#e57373ff"; break;
            case "bad-region": source.Result.Data.RegionIds[0] = source.GetData().BoardSize.x; break;
            case "bad-difficulty": source.Result.Data.ActualDifficulty = DifficultyRank.R5; source.Result.Data.DifficultyRank = DifficultyRank.R5; break;
            case "missing-solution": source.Result.Data.SolutionCats = null!; break;
        }

        Assert.ThrowsAny<Exception>(() => LevelTxtV1Mapper.Map(source));
    }

    private static IEnumerable<(int Row, int Col)> Coordinates(JsonElement values) => values.EnumerateArray()
        .Select(value => (value.GetProperty("Row").GetInt32(), value.GetProperty("Col").GetInt32()));

    private static LevelDocument Auto()
    {
        var input = new ProductionGenerationInput(6, DifficultyRank.R1, 20260907, 1, 0);
        var search = input.CreateSearch(out var state); while (!search.IsFinished) search.Step(2);
        Assert.True(search.Result.Success, search.Result.FailureDetail);
        return LevelDocument.Create(input.Seed, [new(0, 1, 6, DifficultyRank.R1, input.Seed)], input, search.Result, state);
    }

    private LevelDocument Manual(bool withClue)
    {
        var draft = ValidManualDraft();
        draft.SetSelectedDifficulty(ManualSelectedDifficulty.R1);
        draft.SetRegionColor(0, "#01020304");
        if (withClue) draft.ToggleClueX(draft.Snapshot().XAnswers[0]);
        var check = ManualLevelChecker.Check(draft.Snapshot(), []);
        Assert.True(check.CanSave, string.Join("; ", check.Issues.Select(issue => issue.Message)));
        return new DocumentRepository(folder).CommitManual(ManualLevelDocumentMapper.CreateCandidate(check));
    }

    private static ManualLevelDraft ValidManualDraft()
    {
        var solution = CatSolutionGenerator.Generate(5, 2, new SolverLimits(4_000_000, 5));
        var regions = SeededRegionGenerator.Generate(5, solution.SolutionCats, RegionStrategy.Irregular, 2, 10_000);
        var draft = new ManualLevelDraft(5, "TXT manual");
        for (var region = 0; region < 5; region++) draft.PaintStroke(Enumerable.Range(0, 25).Where(cell => regions.RegionIds[cell] == region), region);
        foreach (var answer in solution.SolutionCats) draft.ToggleXAnswer(answer.Row * 5 + answer.Col);
        return draft;
    }
}
