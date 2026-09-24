using System.Text;
using System.Text.Json;
using FarmDoku.Generator.Application;
using FarmDoku.Generator.Documents;
using Meowdoku.Generation;
using Xunit;

namespace FarmDoku.Generator.Tests;

public sealed class LevelTxtV1E2EFixtureTests : IDisposable
{
    private readonly string workspace = Path.Combine(Path.GetTempPath(), "FarmDokuTxtE2E-" + Guid.NewGuid().ToString("N"));
    private static readonly string FixtureFolder = Path.Combine(FindRepositoryRoot(), "src", "App", "Tests", "Fixtures", "TxtV1E2E");

    public void Dispose() { if (Directory.Exists(workspace)) Directory.Delete(workspace, true); }

    [Fact]
    public void GeneratesAutoFixtureThroughPersistReopenAndProductionExporter()
    {
        var repository = new DocumentRepository(workspace);
        var saved = repository.Commit(Auto(), false);
        var reopened = repository.ReadAll().Single();
        var path = Path.Combine(FixtureFolder, "auto_e2e_v1.txt");

        Assert.Empty(reopened.GetData().InitialCats);
        Assert.Equal(saved.GetRegionDisplayColors(), reopened.GetRegionDisplayColors());
        LevelTxtV1Exporter.Write(path, reopened);
        var first = File.ReadAllBytes(path);
        LevelTxtV1Exporter.Write(path, reopened);

        Assert.Equal(first, File.ReadAllBytes(path));
        Assert.False(first.AsSpan().StartsWith(Encoding.UTF8.Preamble));
        AssertFixture(path, reopened);
    }

    [Fact]
    public void GeneratesFinalizedManualFixtureWithCustomColorsAndClueThroughProductionExporter()
    {
        var source = ManualWithCustomColorsAndClue();
        var path = Path.Combine(FixtureFolder, "manual_e2e_v1.txt");

        Assert.Equal(ManualCompletionStatus.Complete, source.ManualCompletionStatus);
        Assert.NotNull(source.ManualEvidence);
        Assert.NotEmpty(source.GetData().InitialCats);
        Assert.Equal(CustomColors, source.GetRegionDisplayColors());
        LevelTxtV1Exporter.Write(path, source);
        var first = File.ReadAllBytes(path);
        LevelTxtV1Exporter.Write(path, source);

        Assert.Equal(first, File.ReadAllBytes(path));
        Assert.False(first.AsSpan().StartsWith(Encoding.UTF8.Preamble));
        AssertFixture(path, source);
    }

    private static void AssertFixture(string path, LevelDocument source)
    {
        using var json = JsonDocument.Parse(File.ReadAllText(path, Encoding.UTF8));
        var root = json.RootElement;
        var data = source.GetData();
        Assert.Equal(9, root.EnumerateObject().Count());
        Assert.Equal(1, root.GetProperty("formatVersion").GetInt32());
        Assert.Equal(source.LevelId, root.GetProperty("levelId").GetString());
        Assert.Equal(source.DisplayName, root.GetProperty("displayName").GetString());
        Assert.Equal((int)data.ActualDifficulty, root.GetProperty("difficulty").GetInt32());
        Assert.Equal(data.BoardSize.x, root.GetProperty("boardSize").GetProperty("x").GetInt32());
        Assert.Equal(data.BoardSize.y, root.GetProperty("boardSize").GetProperty("y").GetInt32());
        Assert.Equal(data.RegionIds, root.GetProperty("regionIds").EnumerateArray().Select(item => item.GetInt32()));
        Assert.Equal(source.GetRegionDisplayColors(), root.GetProperty("regionDisplayColors").EnumerateArray().Select(item => item.GetString()));
        Assert.Equal(data.SolutionCats.Select(cell => (cell.Row, cell.Col)), Coordinates(root.GetProperty("solutionCats")));
        Assert.Equal(data.InitialCats.Select(cell => (cell.Row, cell.Col)), Coordinates(root.GetProperty("initialCats")));
    }

    private static IEnumerable<(int Row, int Col)> Coordinates(JsonElement values) =>
        values.EnumerateArray().Select(item => (item.GetProperty("Row").GetInt32(), item.GetProperty("Col").GetInt32()));

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "Farmdoku-App.sln"))) return directory.FullName;
        throw new DirectoryNotFoundException("Could not locate the Farmdoku-App repository root.");
    }

    private static LevelDocument Auto()
    {
        var input = new ProductionGenerationInput(6, DifficultyRank.R1, 20260907, 1, 0);
        var search = input.CreateSearch(out var state); while (!search.IsFinished) search.Step(2);
        Assert.True(search.Result.Success, search.Result.FailureDetail);
        return LevelDocument.Create(input.Seed, [new(0, 1, 6, DifficultyRank.R1, input.Seed)], input, search.Result, state);
    }

    private LevelDocument ManualWithCustomColorsAndClue()
    {
        var solution = CatSolutionGenerator.Generate(5, 2, new SolverLimits(4_000_000, 5));
        var regions = SeededRegionGenerator.Generate(5, solution.SolutionCats, RegionStrategy.Irregular, 2, 10_000);
        var draft = new ManualLevelDraft(5, "TXT V1 E2E Manual");
        draft.SetSelectedDifficulty(ManualSelectedDifficulty.R2);
        for (var region = 0; region < 5; region++) draft.PaintStroke(Enumerable.Range(0, 25).Where(cell => regions.RegionIds[cell] == region), region);
        foreach (var answer in solution.SolutionCats) draft.ToggleXAnswer(answer.Row * 5 + answer.Col);
        draft.ToggleClueX(solution.SolutionCats[0].Row * 5 + solution.SolutionCats[0].Col);
        for (var region = 0; region < CustomColors.Length; region++) draft.SetRegionColor(region, CustomColors[region]);
        var check = ManualLevelChecker.Check(draft.Snapshot(), []);
        Assert.True(check.CanSave, string.Join("; ", check.Issues.Select(issue => issue.Message)));
        return new DocumentRepository(workspace).CommitManual(ManualLevelDocumentMapper.CreateCandidate(check));
    }

    private static readonly string[] CustomColors = ["#102030FF", "#405060FF", "#708090FF", "#A0B0C0FF", "#D0E0F0FF"];
}
