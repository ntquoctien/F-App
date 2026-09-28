using System.ComponentModel;
using System.Runtime.CompilerServices;
using FarmDoku.Generator.Application;
using FarmDoku.Generator.Documents;

namespace FarmDoku.Generator.Desktop;

public sealed class RowViewModel : INotifyPropertyChanged
{
    public int Ordinal { get; init; }
    public int Index { get; init; }
    public int Seed { get; init; }
    public string Title => $"Request index {Index}";
    public int[] Sizes { get; } = [6, 7, 8, 9, 10, 11, 12];
    public DifficultyRank[] Tiers { get; } = [DifficultyRank.R1, DifficultyRank.R2, DifficultyRank.R3, DifficultyRank.R4];
    private int size;
    private DifficultyRank tier;
    public Action<RowViewModel>? OverrideRequested { get; set; }
    public int Size { get => size; set { if (size == value) return; size = value; Changed(); OverrideRequested?.Invoke(this); } }
    public DifficultyRank Tier { get => tier; set { if (tier == value) return; tier = value; Changed(); OverrideRequested?.Invoke(this); } }
    private string status = "Ready";
    public string Status { get => status; set { status = value; Changed(); } }
    private string detail = "";
    public string Detail { get => detail; set { detail = value; Changed(); } }
    public LevelDocument? Document { get; set; }
    public LogicFirstGenerationResultSnapshot? FailedResult { get; set; }
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed([CallerMemberName] string? property = null) => PropertyChanged?.Invoke(this, new(property));
}

public sealed class RepositoryItem(LevelDocument document)
{
    public LevelDocument Document { get; } = document;
    public string Title => Document.DisplayName;
    public string Identity => "ID: " + Document.LevelId;
    public string Subtitle => $"{Document.GetData().BoardSize.x} × {Document.GetData().BoardSize.y}  ·  {Document.GetData().ActualDifficulty}  ·  {Document.GetBlueprintFamily()}";
    public override string ToString() => Title + "\n" + Identity;
}

public sealed class LibraryItemViewModel(LibraryIndexEntry entry)
{
    public LibraryIndexEntry Entry { get; } = entry;
    public string Completion => Entry.ManualCompletionStatus == ManualCompletionStatus.Incomplete ? "Incomplete draft" : "Complete";
    public string Title => Entry.PrimaryName;
    public string Identity => Entry.SecondaryIdentity;
    public string Subtitle => $"{Entry.Width} × {Entry.Height}  ·  target {Entry.TargetDifficulty} / actual {Entry.ActualDifficulty}  ·  {Entry.BlueprintFamily}";
    public string Scores => Entry.ManualCompletionStatus == ManualCompletionStatus.Incomplete
        ? "Incomplete draft · Manual"
        : $"Quality {Entry.QualityScore:F3}  ·  Diversity {Entry.DiversityScore:F3}  ·  {Entry.AuthoringSource}  ·  {Entry.ReviewStatus}";
    public string Tags => Entry.Tags.Length == 0 ? "No tags" : string.Join("  ·  ", Entry.Tags);
    public override string ToString() => Title;
}
