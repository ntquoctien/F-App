using FarmDoku.Generator.Application;
using FarmDoku.Generator.Desktop;
using Xunit;

namespace FarmDoku.Generator.Tests;

public sealed class WorkspacePreferenceTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "FarmDokuWorkspacePreferences-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    [Fact]
    public void NewPreferencesUseLevelSavingBesideRunningApplication()
    {
        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "LevelSaving"), new LocalPreferences().Workspace);
    }

    [Fact]
    public void MissingPreferenceUsesNewDefaultAndRepositoryCreatesAndReusesIt()
    {
        var preferences = LocalPreferences.Load(folder);
        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "LevelSaving"), preferences.Workspace);
        var workspace = Path.Combine(folder, "app", "LevelSaving");
        var repository = new DocumentRepository(workspace);
        Assert.True(Directory.Exists(repository.LevelsFolder));
        var sentinel = Path.Combine(repository.LevelsFolder, "keep.txt");
        File.WriteAllText(sentinel, "keep");
        _ = new DocumentRepository(workspace);
        Assert.Equal("keep", File.ReadAllText(sentinel));
    }

    [Fact]
    public void SelectedCustomWorkspaceSavesAndReopensExactly()
    {
        var custom = Path.Combine(folder, "other workspace");
        var preferences = LocalPreferences.Load(folder);
        preferences.Workspace = custom;
        preferences.Save(folder);
        Assert.Equal(custom, LocalPreferences.Load(folder).Workspace);
    }

    [Fact]
    public void ExistingLegacyWorkspacePreferenceIsNeverMigrated()
    {
        var legacy = Path.Combine(folder, "Documents", "FarmDokuWorkspace");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "settings.json"), System.Text.Json.JsonSerializer.Serialize(new { Workspace = legacy }));
        Assert.Equal(legacy, LocalPreferences.Load(folder).Workspace);
    }
}
