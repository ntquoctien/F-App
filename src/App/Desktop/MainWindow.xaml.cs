using System.Collections.ObjectModel;
using FarmDoku.Generator.Application;
using FarmDoku.Generator.Documents;
using Meowdoku.Generation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;

namespace FarmDoku.Generator.Desktop;

public sealed partial class MainWindow : Window
{
    private bool ready, busy, closing, filtering, planning, editing, loadingWorkspace;
    private long reloadVersion, previewLoadVersion;
    private ProductionPlan? plan;
    private ProductionBatchSession? session;
    private DocumentRepository? repository;
    private LibraryRepositoryIndex? libraryIndex;
    private LibraryIndexSnapshot? librarySnapshot;
    private readonly ObservableCollection<RowViewModel> rows = [];
    private List<LibraryItemViewModel> catalog = [];
    private List<LibraryItemViewModel> filteredCatalog = [];
    private readonly ObservableCollection<RepositoryItem> recent = [];
    private readonly StackPanel analyticsDifficultyRows = new() { Spacing = 6, Margin = new Thickness(0, 8, 0, 0) };
    private readonly LibrarySelection librarySelection = new();
    private LevelDocument? selected;
    private string? selectedLibraryFile;
    private bool fromPlan;
    private int planPosition;
    private long lastProgress;
    private string autoSection = "Configure", librarySection = "Levels";

    public MainWindow()
    {
        InitializeComponent();
        DistributionPanel.Content = null;
        var analyticsContent = new StackPanel { Spacing = 8 }; analyticsContent.Children.Add(analyticsDifficultyRows);
        analyticsContent.Children.Add(new Expander { Header = "Raw report", Content = AnalyticsDistributions }); DistributionPanel.Content = analyticsContent;
        Root.SizeChanged += (_, _) => UpdateResponsiveLayout();
        var area = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(AppWindow.Id, Microsoft.UI.Windowing.DisplayAreaFallback.Primary).WorkArea;
        var width = Math.Min(1460, area.Width); var height = Math.Min(1000, area.Height);
        AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(area.X + (area.Width - width) / 2, area.Y + (area.Height - height) / 2, width, height));
        PlanList.ItemsSource = rows; Recent.ItemsSource = HomeRecent.ItemsSource = recent;
        var preferences = LocalPreferences.Load(); Workspace.Text = preferences.Workspace;
        ManualDesigner.WorkspacePath = () => Workspace.Text; ManualDesigner.HostXamlRoot = () => Root.XamlRoot; ManualDesigner.RepositoryChanged += async () => await Reload();
        ManualDesigner.DirtyChanged += unsaved => SetNavigationState(ManualNav, "Manual Designer", unsaved ? "Unsaved" : null);
        var s = preferences.Settings;
        StartIndex.Value = s.StartLevelIndex; Count.Value = s.LevelCount; Seed.Value = s.BaseSeed;
        SizeMode.SelectedIndex = (int)s.SizeMode; FixedSize.SelectedIndex = s.FixedBoardSize - 6;
        TierMode.SelectedIndex = (int)s.DifficultyMode; FixedTier.SelectedIndex = (int)s.FixedDifficulty - 1;
        SetWeights(SizeWeightBoxes(), s.SizeWeights); SetWeights(TierWeightBoxes(), s.DifficultyWeights); Overwrite.IsChecked = s.Overwrite;
        Navigation.SelectedItem = HomeNav;
        ready = true; SetModeControls();
        Root.Loaded += async (_, _) =>
        {
            UpdateResponsiveLayout();
            if (await RunVisualCheckIfRequested()) return;
            await Reload();
            if (!await RunLibraryPerformanceIfRequested()) await RunSmokeIfRequested();
        };
        AppWindow.Closing += async (_, args) =>
        {
            if (closing) return;
            if (busy)
            {
                args.Cancel = true; if (!await ManualDesigner.ConfirmLeaveAsync()) return; if (session != null) await session.DisposeAsync();
                closing = true; Close();
            }
            else
            {
                args.Cancel = true;
                if (!await ManualDesigner.ConfirmLeaveAsync()) return;
                SavePreferences(); closing = true; Close();
            }
        };
    }
    private void Error(Exception ex)
    {
        Message.Title = "Action could not complete"; Message.Message = ex.Message; Message.Severity = InfoBarSeverity.Error; Message.IsOpen = true;
        LocalPreferences.Log(ex.ToString());
    }
    private void Info(string text)
    {
        Message.Title = "Level studio"; Message.Message = text; Message.Severity = InfoBarSeverity.Informational; Message.IsOpen = true;
    }
    private static int Integer(double value, string label)
    {
        if (double.IsNaN(value) || value < int.MinValue || value > int.MaxValue || value != Math.Truncate(value))
            throw new ArgumentException(label + " must be a whole 32-bit number.");
        return (int)value;
    }
    private GeneratorSettings ReadSettings() => new()
    {
        StartLevelIndex = Integer(StartIndex.Value, "Start index"), LevelCount = Integer(Count.Value, "Level count"), BaseSeed = Integer(Seed.Value, "Seed"),
        SizeMode = (ProductionDistributionMode)SizeMode.SelectedIndex, FixedBoardSize = FixedSize.SelectedIndex + 6,
        DifficultyMode = (ProductionDistributionMode)TierMode.SelectedIndex, FixedDifficulty = (DifficultyRank)(FixedTier.SelectedIndex + 1),
        SizeWeights = ReadWeights(SizeWeightBoxes(), "Board weights"), DifficultyWeights = ReadWeights(TierWeightBoxes(), "Difficulty weights"), Overwrite = Overwrite.IsChecked == true
    };
    private NumberBox[] SizeWeightBoxes() => [SizeWeight6, SizeWeight7, SizeWeight8, SizeWeight9, SizeWeight10, SizeWeight11, SizeWeight12];
    private NumberBox[] TierWeightBoxes() => [TierWeight1, TierWeight2, TierWeight3, TierWeight4];
    private static void SetWeights(NumberBox[] boxes, IReadOnlyList<int> weights)
    {
        for (var i = 0; i < boxes.Length; i++) boxes[i].Value = i < weights.Count ? weights[i] : 0;
    }
    private static int[] ReadWeights(NumberBox[] boxes, string label) => boxes.Select((box, index) => Integer(box.Value, $"{label} item {index + 1}")).ToArray();
    private void SavePreferences()
    {
        try { var preferences = LocalPreferences.Load(); preferences.Workspace = Workspace.Text; preferences.Settings = ReadSettings(); preferences.Save(); }
        catch (Exception ex) { LocalPreferences.Log("Settings: " + ex.Message); }
    }
    private void SetModeControls()
    {
        FixedSize.Visibility = SizeMode.SelectedIndex == 0 ? Visibility.Visible : Visibility.Collapsed;
        SizeWeights.Visibility = SizeMode.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
        FixedTier.Visibility = TierMode.SelectedIndex == 0 ? Visibility.Visible : Visibility.Collapsed;
        TierWeights.Visibility = TierMode.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
        var sizeTotal = SizeWeightBoxes().Sum(box => double.IsNaN(box.Value) ? 0 : box.Value);
        var tierTotal = TierWeightBoxes().Sum(box => double.IsNaN(box.Value) ? 0 : box.Value);
        SizeWeightTotal.Text = $"Total: {sizeTotal:0}%"; TierWeightTotal.Text = $"Total: {tierTotal:0}%";
    }
    private void Dirty()
    {
        if (!ready || busy) return; SetModeControls(); StartButton.IsEnabled = false;
        if (plan != null) PlanSummary.Text = "Configuration changed — preview the plan again.";
    }
    private void SettingsChanged(object sender, TextChangedEventArgs e) => Dirty();
    private void NumberChanged(NumberBox sender, NumberBoxValueChangedEventArgs args) => Dirty();
    private void SelectionChangedSetting(object sender, SelectionChangedEventArgs e) => Dirty();
    private void ToggleChanged(object sender, RoutedEventArgs e) => Dirty();
    private void RandomSeed(object sender, RoutedEventArgs e) => Seed.Value = System.Security.Cryptography.RandomNumberGenerator.GetInt32(int.MaxValue);
    private async void ChooseWorkspace(object sender, RoutedEventArgs e)
    {
        if (busy || planning || editing || loadingWorkspace) { Info("Finish the active operation before changing workspace."); return; }
        if (!await ManualDesigner.ConfirmLeaveAsync()) return;
        try
        {
            var picker = new FolderPicker(); picker.FileTypeFilter.Add("*");
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            var folder = await picker.PickSingleFolderAsync(); if (folder == null) return;
            await Reload(true, folder.Path);
        }
        catch (Exception ex) { Error(ex); }
    }
    private void SetWorkspaceLoading(bool value)
    {
        loadingWorkspace = value;
        ChangeWorkspaceButton.IsEnabled = Navigation.IsEnabled = ManualDesigner.IsEnabled = !value;
        AutoPage.IsHitTestVisible = LibraryPage.IsHitTestVisible = !value;
        if (value) { Message.Title = "Workspace"; Message.Message = "Loading workspace…"; Message.Severity = InfoBarSeverity.Informational; Message.IsOpen = true; }
    }
    private async Task Reload(bool forceRebuild = false, string? candidatePath = null)
    {
        if (busy || editing || loadingWorkspace) return;
        var version = ++reloadVersion;
        var path = candidatePath ?? Workspace.Text;
        var switching = candidatePath != null && !path.Equals(Workspace.Text, StringComparison.OrdinalIgnoreCase);
        SetWorkspaceLoading(true);
        try
        {
            var loaded = await Task.Run(() =>
            {
                var repo = new DocumentRepository(path); var index = new LibraryRepositoryIndex(path);
                var snapshot = forceRebuild ? index.Rebuild() : index.Load();
                return (Repo: repo, Index: index, Snapshot: snapshot, Analytics: LibraryAnalytics.Analyze(snapshot));
            });
            if (version != reloadVersion || (!switching && path != Workspace.Text) || busy) return;
            if (switching)
            {
                Workspace.Text = path; librarySelection.Clear(); Library.SelectedItems.Clear(); selectedLibraryFile = null;
                plan = null; rows.Clear(); recent.Clear(); ClearPreview(); ManualDesigner.ResetForWorkspace();
            }
            repository = loaded.Repo; libraryIndex = loaded.Index; librarySnapshot = loaded.Snapshot;
            catalog = loaded.Snapshot.Entries.Select(entry => new LibraryItemViewModel(entry)).ToList();
            librarySelection.Retain(loaded.Snapshot.Entries); ApplyFilter(); ShowIndexState(loaded.Snapshot); RenderAnalytics(loaded.Analytics, loaded.Snapshot);
            if (selected != null && !fromPlan)
            {
                var current = catalog.FirstOrDefault(item => item.Entry.FileName.Equals(selectedLibraryFile, StringComparison.OrdinalIgnoreCase));
                if (current != null) await ShowLibraryItem(current); else ClearPreview();
            }
            SavePreferences();
            Message.IsOpen = false;
        }
        catch (Exception ex)
        {
            if (version != reloadVersion || (!switching && path != Workspace.Text) || busy) return;
            if (!switching) { repository = null; libraryIndex = null; librarySnapshot = null; catalog.Clear(); ApplyFilter(); StartButton.IsEnabled = false; }
            Error(ex);
        }
        finally { if (version == reloadVersion) SetWorkspaceLoading(false); }
    }
    private void ShowIndexState(LibraryIndexSnapshot snapshot)
    {
        var state = snapshot.Rebuilt ? "index rebuilt" : "cached index";
        LibrarySummary.Text = $"{filteredCatalog.Count} of {snapshot.Entries.Count} levels · {librarySelection.Count} selected · {state} · {snapshot.BuiltUtc.LocalDateTime:g}";
        var lines = snapshot.Issues.Select(issue => $"{(issue.FileName.Length == 0 ? "repository" : issue.FileName)}: {issue.Message}")
            .Concat(snapshot.DuplicateGroups.Select(group => $"Duplicate content: {string.Join(", ", group.LevelIds)}\nFiles: {string.Join(", ", group.FileNames)}"))
            .ToList();
        if (!string.IsNullOrWhiteSpace(snapshot.PersistenceWarning)) lines.Insert(0, snapshot.PersistenceWarning);
        ConsistencyDetails.Text = lines.Count == 0 ? "No consistency issues." : string.Join("\n\n", lines);
        ConsistencyPanel.Visibility = lines.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        ConsistencyPanel.Header = lines.Count == 0 ? "Repository consistency" : $"Repository consistency · {lines.Count} findings";
    }
    private void RenderAnalytics(LibraryAnalyticsReport report, LibraryIndexSnapshot snapshot)
    {
        AnalyticsOverview.Text = $"{report.TotalLevels:N0} levels · {report.ExactDuplicateGroups:N0} exact duplicate groups · index {snapshot.BuiltUtc.LocalDateTime:g}";
        AnalyticsTotal.Text = report.TotalLevels.ToString("N0");
        var manual = report.AuthoringSources.FirstOrDefault(item => item.Label.Equals("Manual", StringComparison.OrdinalIgnoreCase))?.Count ?? 0;
        var auto = report.AuthoringSources.FirstOrDefault(item => item.Label.Equals("Auto", StringComparison.OrdinalIgnoreCase))?.Count ?? 0;
        AnalyticsSources.Text = $"{manual:N0} / {auto:N0}";
        AnalyticsApproved.Text = (report.ReviewStatuses.FirstOrDefault(item => item.Label.Equals("Approved", StringComparison.OrdinalIgnoreCase))?.Count ?? 0).ToString("N0");
        AnalyticsIntegrity.Text = (snapshot.Issues.Count + snapshot.DuplicateGroups.Count).ToString("N0");
        analyticsDifficultyRows.Children.Clear();
        foreach (var item in report.ActualDifficulties)
        {
            var button = new Button { Tag = item.Label, HorizontalAlignment = HorizontalAlignment.Stretch };
            button.Content = new TextBlock { Text = $"{item.Label} · {item.Count:N0} ({item.Percentage:F1}%)   View matching levels" };
            button.Click += OpenAnalyticsDifficulty; analyticsDifficultyRows.Children.Add(button);
        }
        HomeTotal.Text = AnalyticsTotal.Text;
        HomeSources.Text = AnalyticsSources.Text;
        HomeApproved.Text = AnalyticsApproved.Text;
        HomeIntegrity.Text = AnalyticsIntegrity.Text;
        HomeRecentEmpty.Visibility = recent.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        AnalyticsDistributions.Text = string.Join("\n\n", new[]
        {
            FormatCounts("Size", report.Sizes), FormatCounts("Target difficulty", report.TargetDifficulties),
            FormatCounts("Actual difficulty", report.ActualDifficulties), FormatCounts("Blueprint family", report.Families, 30),
            FormatCounts("Review status", report.ReviewStatuses), FormatCounts("Authoring source", report.AuthoringSources)
        });
        AnalyticsQuality.Text = string.Join("\n\n", new[] { FormatScore(report.Quality), FormatScore(report.RegionShape), FormatScore(report.Diversity) });
        AnalyticsDiversity.Text = string.Join("\n\n", new[]
        {
            FormatFrequencies("Exact content signatures", report.DuplicateSignatures),
            FormatFrequencies("R4 logic signatures", report.LogicSignatures),
            FormatFrequencies("R4 topology signatures", report.TopologySignatures),
            FormatFrequencies("R4 cat signatures", report.CatSignatures),
            FormatFrequencies("R4 breakthrough patterns", report.BreakthroughPatterns)
        });
        AnalyticsDuplicates.Text = snapshot.DuplicateGroups.Count == 0 ? "No exact duplicate groups." : string.Join("\n\n",
            snapshot.DuplicateGroups.Select((group, index) => $"Group {index + 1} · {group.FileNames.Length} files\nIDs: {string.Join(", ", group.LevelIds)}\nFiles: {string.Join(", ", group.FileNames)}"));
    }
    private static string FormatCounts(string title, IReadOnlyList<AnalyticsCount> counts, int limit = 20)
    {
        var shown = counts.Take(limit).Select(item => $"  {item.Label}: {item.Count:N0} ({item.Percentage:F1}%)").ToList();
        if (counts.Count > limit) shown.Add($"  … {counts.Count - limit:N0} more values");
        return title + (shown.Count == 0 ? "\n  No data" : "\n" + string.Join("\n", shown));
    }
    private static string FormatScore(ScoreSummary score) =>
        $"{score.Name}\n  Count {score.Count:N0} · Min {score.Minimum:F3} · Max {score.Maximum:F3} · Average {score.Average:F3}\n" +
        string.Join("\n", score.Buckets.Select(bucket => $"  {bucket.Label}: {bucket.Count:N0} ({bucket.Percentage:F1}%)"));
    private static string FormatFrequencies(string title, IReadOnlyList<SignatureFrequency> frequencies)
    {
        var shown = frequencies.Take(15).Select(item => $"  {item.Count:N0} ({item.Percentage:F1}%) · {item.Signature}").ToList();
        if (frequencies.Count > 15) shown.Add($"  … {frequencies.Count - 15:N0} more signatures");
        return $"{title} · {frequencies.Count:N0} distinct" + (shown.Count == 0 ? "\n  No evaluated data" : "\n" + string.Join("\n", shown));
    }
    private async void RefreshRepository(object sender, RoutedEventArgs e) => await Reload(true);
    private async void PreviewPlan(object sender, RoutedEventArgs e) => await BuildPlan();
    private async Task BuildPlan()
    {
        if (busy || planning || editing) return;
        planning = true; PreviewButton.IsEnabled = false; StartButton.IsEnabled = false;
        try
        {
            var settings = ReadSettings(); var path = Workspace.Text;
            var result = await Task.Run(() => { var r = new DocumentRepository(path); return (Repo: r, Plan: new ProductionPlan(settings, r.ReadAll())); });
            if (path != Workspace.Text || settings.Fingerprint() != ReadSettings().Fingerprint()) { Info("Configuration changed while planning. Preview again."); return; }
            repository = result.Repo; plan = result.Plan; rows.Clear();
            foreach (var p in plan.Rows)
            {
                var vm = new RowViewModel { Ordinal = p.Ordinal, Index = p.LevelIndex, Seed = p.Seed, Size = p.BoardSize, Tier = p.TargetDifficulty,
                    Status = plan.Conflicts.Contains(p.Ordinal) ? "Conflict" : "Ready" };
                vm.OverrideRequested = row =>
                {
                    if (busy || plan == null) return;
                    plan.Override(row.Ordinal, row.Size, row.Tier); row.Document = null;
                    row.Status = plan.Conflicts.Contains(row.Ordinal) ? "Conflict" : "Ready";
                    row.Detail = ""; PlanSummary.Text = $"{rows.Count} requests · row overrides applied";
                    if (PlanList.SelectedItem == row) SelectRow(row);
                };
                rows.Add(vm);
            }
            PlanSummary.Text = $"{rows.Count} requests · {plan.Conflicts.Count} local identity conflicts";
            StartButton.IsEnabled = plan.Conflicts.Count < rows.Count; Message.IsOpen = false;
            if (rows.Count > 0) PlanList.SelectedIndex = 0; SavePreferences();
            if (Root.ActualWidth < 1100) { autoSection = "Plan"; UpdateResponsiveLayout(); }
        }
        catch (Exception ex) { plan = null; StartButton.IsEnabled = false; Error(ex); }
        finally { planning = false; PreviewButton.IsEnabled = !busy; }
    }
    private void SetBusy(bool value)
    {
        SetNavigationState(AutoNav, "Auto Generator", value ? "Running" : null);
        busy = value; EnableControls(Configuration, !value); PreviewButton.IsEnabled = !value;
        StartButton.IsEnabled = false; PlanList.IsEnabled = !value; Library.IsEnabled = !value;
        EnableControls(RepositoryActions, !value); EnableControls(RenameControls, !value && !fromPlan);
        PauseButton.IsEnabled = value; PauseButton.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
        ResumeButton.IsEnabled = false; ResumeButton.Visibility = Visibility.Collapsed;
        CancelButton.IsEnabled = value; CancelButton.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }
    private static void EnableControls(DependencyObject parent, bool enabled)
    {
        if (parent is Control control) { control.IsEnabled = enabled; return; }
        for (var i = 0; i < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
            EnableControls(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(parent, i), enabled);
    }
    private async void StartBatch(object sender, RoutedEventArgs e) => await Generate();
    private async Task Generate()
    {
        if (busy || planning || editing || plan == null || repository == null) return;
        try
        {
            if (ReadSettings().Fingerprint() != plan.SettingsFingerprint) { Info("Preview the changed configuration before generating."); return; }
            SetBusy(true); Message.IsOpen = false;
            session = new ProductionBatchSession(); session.NotificationError += ex => LocalPreferences.Log(ex.ToString());
            session.Progress += progress =>
            {
                var now = Environment.TickCount64;
                if (progress.Update == null && progress.State == BatchState.Running && now - lastProgress < 100) return;
                lastProgress = now;
                DispatcherQueue.TryEnqueue(() =>
                {
                    try { ApplyProgress(progress); }
                    catch (Exception ex) { LocalPreferences.Log("Progress rendering failed: " + ex); }
                });
            };
            await session.StartAsync(plan, repository);
            await session.DisposeAsync(); session = null;
        }
        catch (Exception ex) { Error(ex); }
        finally { SetBusy(false); await Reload(); }
    }
    private void ApplyProgress(BatchProgress p)
    {
        SetNavigationState(AutoNav, "Auto Generator", p.State == BatchState.Paused ? "Paused" : busy ? "Running" : null);
        ProgressBar.Maximum = Math.Max(1, p.Total); ProgressBar.Value = p.Processed;
        Status.Text = $"{p.Stage} · {p.Processed}/{p.Total} · Saved {p.Success} · Failed {p.Failure} · Conflicts {p.Conflicts}";
        PauseButton.IsEnabled = busy && p.State == BatchState.Running;
        PauseButton.Visibility = busy && p.State == BatchState.Running ? Visibility.Visible : Visibility.Collapsed;
        ResumeButton.IsEnabled = busy && p.State == BatchState.Paused;
        ResumeButton.Visibility = busy && p.State == BatchState.Paused ? Visibility.Visible : Visibility.Collapsed;
        if (p.Update is { } update && update.Ordinal >= 0 && update.Ordinal < rows.Count)
        {
            var row = rows[update.Ordinal]; row.Status = update.Status.ToString(); row.Detail = update.Detail; row.Document = update.Document; row.FailedResult = update.Result;
            if (update.Result != null) SelectRow(row);
            if (update.Document != null)
            {
                Show(update.Document, true); planPosition = update.Ordinal;
                if (update.Status == RowStatus.Generated)
                {
                    recent.Insert(0, new(update.Document)); while (recent.Count > 20) recent.RemoveAt(recent.Count - 1);
                }
            }
            if (update.Status is RowStatus.GenerationFailed or RowStatus.SaveFailed) LocalPreferences.Log($"Request {row.Index}: {update.Detail}");
        }
    }
    private void PauseBatch(object sender, RoutedEventArgs e) => session?.Pause();
    private void ResumeBatch(object sender, RoutedEventArgs e) => session?.Resume();
    private void CancelBatch(object sender, RoutedEventArgs e) => session?.Cancel();
    private void PlanSelected(object sender, SelectionChangedEventArgs e) { if (PlanList.SelectedItem is RowViewModel row) SelectRow(row); }
    private void SelectRow(RowViewModel row)
    {
        planPosition = row.Ordinal; fromPlan = true;
        if (row.Document != null) Show(row.Document, true);
        else { ClearPreview(); fromPlan = true; PreviewTitle.Text = $"Request index {row.Index} · {row.Size} × {row.Size} · {row.Tier}"; Details.Text = row.Status + "\n" + row.Detail;
            if (row.FailedResult != null) { Board.Show(row.FailedResult.Data); Evidence.Text = DocumentCodec.EvidenceJson(row.FailedResult); } }
    }
    private void ClearPreview() { selected = null; selectedLibraryFile = null; Board.Show(null); Details.Text = ""; Details.Visibility = Visibility.Visible; DetailMetadata.Visibility = Visibility.Collapsed; DetailMetadata.ItemsSource = null; Evidence.Text = ""; DisplayName.Text = ""; PreviewIdentity.Text = ""; PreviewIdentity.Visibility = Visibility.Collapsed; }
    private void Show(LevelDocument d, bool isPlan)
    {
        if (d.IsIncompleteManual)
        {
            selected = d; fromPlan = isPlan; if (isPlan) selectedLibraryFile = null;
            PreviewTitle.Text = d.DisplayName; PreviewIdentity.Text = "ID: " + d.LevelId; PreviewIdentity.Visibility = Visibility.Visible; Board.Show(null);
            Details.Visibility = Visibility.Visible; DetailMetadata.Visibility = Visibility.Collapsed; DetailMetadata.ItemsSource = null;
            Details.Text = $"Incomplete Manual draft\nBoard {d.ManualDraft!.BoardSize} × {d.ManualDraft.BoardSize}\nOpen in Manual Designer to continue editing. This draft cannot play or export.\nRevision {d.Revision} · {d.ModifiedUtc.LocalDateTime:g}";
            DisplayName.Text = d.DisplayName; Evidence.Text = "No Full Check evidence — draft is incomplete.";
            RenameControls.Visibility = isPlan ? Visibility.Collapsed : Visibility.Visible; EnableControls(RenameControls, !busy && !isPlan); DetailSplit.IsPaneOpen = true; return;
        }
        selected = d; fromPlan = isPlan; if (isPlan) selectedLibraryFile = null; PreviewTitle.Text = d.DisplayName; PreviewIdentity.Text = "ID: " + d.LevelId; PreviewIdentity.Visibility = Visibility.Visible; Board.Show(d.GetData());
        var b = d.GetData(); var evaluation = d.GetEvaluation(); var human = d.GetHumanSolve();
        var tags = d.Tags.Length == 0 ? "No tags" : string.Join(", ", d.Tags);
        var sourceEvidence = d.AuthoringSource == AuthoringSource.Auto
            ? $"{d.GetBlueprintFamily()}\nBlueprint {d.GetBlueprintId()}\nR4 {d.Result!.R4Analysis.Status} · advanced depth {d.Result.R4Analysis.AdvancedDependencyDepth}"
            : $"Manual evidence · checked {d.ManualEvidence!.CheckedUtc.LocalDateTime:g}";
        Details.Visibility = Visibility.Collapsed; DetailMetadata.Visibility = Visibility.Visible;
        DetailMetadata.ItemsSource = new KeyValuePair<string, string>[]
        {
            new("Difficulty", $"{b.ActualDifficulty} (target {b.TargetDifficulty})"), new("Size", $"{b.BoardSize.x} × {b.BoardSize.y}"),
            new("Source", d.AuthoringSource.ToString()), new("Seed", b.Seed.ToString()),
            new("Quality", evaluation == null ? "Not evaluated" : $"{evaluation.QualityScore:F3}"), new("Shape", evaluation == null ? "Not evaluated" : $"{evaluation.RegionShapeScore:F3}"),
            new("Diversity", evaluation == null ? "Not evaluated" : $"{evaluation.DiversityScore:F3}"), new("Review", d.ReviewStatus.ToString()),
            new("Tags", tags), new("Evidence", sourceEvidence.Replace('\n', ' ')),
            new("Human", human == null ? "Not evaluated" : $"{human.Status} · {human.Trace.Count} steps"), new("Revision", $"{d.Revision} · {d.ModifiedUtc.LocalDateTime:g}")
        };
        DisplayName.Text = d.DisplayName; Evidence.Text = DocumentCodec.EvidenceJson(d.AuthoringSource == AuthoringSource.Auto ? d.Result! : d.ManualEvidence!);
        RenameControls.Visibility = isPlan ? Visibility.Collapsed : Visibility.Visible;
        EnableControls(RenameControls, !busy && !isPlan);
        DetailSplit.IsPaneOpen = true;
    }
    private void FilterChanged(object sender, TextChangedEventArgs e) { if (ready) ApplyFilter(); }
    private void ApplyLibraryFilters(object sender, RoutedEventArgs e) => ApplyFilter(true);
    private void ResetLibraryFilters(object sender, RoutedEventArgs e)
    {
        Search.Text = ""; SizeFilter.SelectedIndex = TargetTierFilter.SelectedIndex = TierFilter.SelectedIndex = 0;
        FamilyFilter.Text = TagsFilter.Text = ""; SourceFilter.SelectedIndex = ReviewFilter.SelectedIndex = 0;
        QualityMin.Value = QualityMax.Value = DiversityMin.Value = DiversityMax.Value = double.NaN;
        CreatedFrom.Date = CreatedTo.Date = ModifiedFrom.Date = ModifiedTo.Date = null;
        SortField.SelectedIndex = SortDirection.SelectedIndex = 0; ApplyFilter(true);
    }
    private static float? OptionalNumber(NumberBox box) => double.IsNaN(box.Value) ? null : checked((float)box.Value);
    private static DateTimeOffset? FromDate(CalendarDatePicker picker) => picker.Date?.Date;
    private static DateTimeOffset? ThroughDate(CalendarDatePicker picker) => picker.Date?.Date.AddDays(1).AddTicks(-1);
    private LibraryQuery ReadLibraryQuery() => new()
    {
        Search = Search.Text, Size = SizeFilter.SelectedIndex == 0 ? null : SizeFilter.SelectedIndex + 4,
        TargetDifficulty = TargetTierFilter.SelectedIndex == 0 ? null : (DifficultyRank)TargetTierFilter.SelectedIndex,
        ActualDifficulty = TierFilter.SelectedIndex == 0 ? null : (DifficultyRank)TierFilter.SelectedIndex,
        BlueprintFamily = FamilyFilter.Text, MinimumQuality = OptionalNumber(QualityMin), MaximumQuality = OptionalNumber(QualityMax),
        MinimumDiversity = OptionalNumber(DiversityMin), MaximumDiversity = OptionalNumber(DiversityMax),
        CreatedFrom = FromDate(CreatedFrom), CreatedTo = ThroughDate(CreatedTo), ModifiedFrom = FromDate(ModifiedFrom), ModifiedTo = ThroughDate(ModifiedTo),
        AuthoringSource = SourceFilter.SelectedIndex == 0 ? null : (AuthoringSource)(SourceFilter.SelectedIndex - 1),
        ReviewStatus = ReviewFilter.SelectedIndex == 0 ? null : (ReviewStatus)(ReviewFilter.SelectedIndex - 1),
        RequiredTags = TagsFilter.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
        SortBy = (LibrarySortField)Math.Max(0, SortField.SelectedIndex), Descending = SortDirection.SelectedIndex == 1
    };
    private void ApplyFilter()
        => ApplyFilter(false);
    private void ApplyFilter(bool reportError)
    {
        if (!ready) return;
        try
        {
            filtering = true;
            filteredCatalog = librarySnapshot == null ? [] : LibraryRepositoryIndex.Query(librarySnapshot, ReadLibraryQuery())
                .Select(entry => new LibraryItemViewModel(entry)).ToList();
            Library.ItemsSource = filteredCatalog;
            foreach (var item in filteredCatalog.Where(item => librarySelection.Contains(item.Entry))) Library.SelectedItems.Add(item);
            UpdateLibrarySummary();
        }
        catch (Exception ex) { if (reportError) Error(ex); }
        finally { filtering = false; }
    }
    private void UpdateLibrarySummary()
    {
        var soleFile = librarySelection.Count == 1 ? librarySelection.FileNames.Single() : null;
        RepositoryActions.Visibility = librarySelection.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        OpenDetailButton.Visibility = librarySelection.Count == 1 ? Visibility.Visible : Visibility.Collapsed;
        var soleLoaded = soleFile != null && selected != null && !fromPlan && soleFile.Equals(selectedLibraryFile, StringComparison.OrdinalIgnoreCase);
        EditSelectedButton.IsEnabled = soleLoaded;
        RenameControls.Visibility = soleLoaded ? Visibility.Visible : Visibility.Collapsed;
        if (librarySnapshot != null)
        {
            var visibleSelected = filteredCatalog.Count(item => librarySelection.Contains(item.Entry));
            var hiddenSelected = librarySelection.Count - visibleSelected;
            LibrarySummary.Text = $"{filteredCatalog.Count} of {librarySnapshot.Entries.Count} levels · Selected {librarySelection.Count} / Hidden {hiddenSelected} · indexed {librarySnapshot.BuiltUtc.LocalDateTime:g}";
        }
    }
    private async void LibrarySelected(object sender, SelectionChangedEventArgs e)
    {
        if (filtering) return;
        foreach (LibraryItemViewModel item in e.RemovedItems) librarySelection.Remove(item.Entry);
        foreach (LibraryItemViewModel item in e.AddedItems) librarySelection.Add(item.Entry);
        UpdateLibrarySummary();
        if (librarySelection.Count == 1)
        {
            var file = librarySelection.FileNames.Single(); var sole = filteredCatalog.FirstOrDefault(item => item.Entry.FileName.Equals(file, StringComparison.OrdinalIgnoreCase));
            if (sole != null) await ShowLibraryItem(sole);
        }
        else { ++previewLoadVersion; ClearPreview(); DetailSplit.IsPaneOpen = false; UpdateLibrarySummary(); }
    }
    private async Task ShowLibraryItem(LibraryItemViewModel item)
    {
        if (libraryIndex == null) return;
        var index = libraryIndex; var path = Workspace.Text; var request = ++previewLoadVersion;
        selectedLibraryFile = item.Entry.FileName;
        try
        {
            var document = await Task.Run(() => index.ReadDocument(item.Entry));
            if (request == previewLoadVersion && path == Workspace.Text) { selectedLibraryFile = item.Entry.FileName; Show(document, false); UpdateLibrarySummary(); }
        }
        catch (Exception ex) { if (request == previewLoadVersion) Error(ex); }
    }
    private void RecentSelected(object sender, SelectionChangedEventArgs e)
    {
        if ((sender as ListView)?.SelectedItem is not RepositoryItem item) return;
        Navigation.SelectedItem = AutoNav; Show(item.Document, true);
    }
    private static void SetNavigationState(NavigationViewItem item, string label, string? state)
    {
        item.Content = state == null ? label : $"{label} · {state}";
        AutomationProperties.SetName(item, state == null ? label : $"{label}, {state}");
    }
    private async void Previous(object sender, RoutedEventArgs e) => await Navigate(-1);
    private async void Next(object sender, RoutedEventArgs e) => await Navigate(1);
    private async Task Navigate(int offset)
    {
        if (fromPlan && rows.Count > 0) { planPosition = Math.Clamp(planPosition + offset, 0, rows.Count - 1); PlanList.SelectedIndex = planPosition; PlanList.ScrollIntoView(rows[planPosition]); }
        else if (filteredCatalog.Count > 0)
        {
            var position = filteredCatalog.FindIndex(item => item.Entry.FileName.Equals(selectedLibraryFile, StringComparison.OrdinalIgnoreCase));
            var item = filteredCatalog[Math.Clamp(position + offset, 0, filteredCatalog.Count - 1)];
            await ShowLibraryItem(item); Library.ScrollIntoView(item);
        }
    }
    private async void Rename(object sender, RoutedEventArgs e) => await RenameTo(DisplayName.Text);
    private async void ResetName(object sender, RoutedEventArgs e) { if (selected != null) await RenameTo(LevelDocument.DefaultName(selected.LevelIndex)); }
    private async Task RenameTo(string name)
    {
        if (busy || planning || editing || repository == null || selected == null || selectedLibraryFile == null || fromPlan) return;
        var currentRepo = repository; var path = Workspace.Text;
        editing = true;
        try { var file = selectedLibraryFile; var renamed = await Task.Run(() => currentRepo.RenameFile(file, name)); if (path == Workspace.Text) selected = renamed; }
        catch (Exception ex) { Error(ex); }
        finally { editing = false; await Reload(); }
    }
    private void SelectFiltered(object sender, RoutedEventArgs e) { librarySelection.AddRange(filteredCatalog.Select(item => item.Entry)); Library.SelectAll(); UpdateLibrarySummary(); }
    private void ClearSelection(object sender, RoutedEventArgs e) { librarySelection.Clear(); Library.SelectedItems.Clear(); UpdateLibrarySummary(); }
    private async void ApplyReviewStatus(object sender, RoutedEventArgs e)
        => await MutateSelection((repo, files) => repo.SetReviewStatusByFiles(files, (ReviewStatus)ReviewAction.SelectedIndex), "review status");
    private async void AddTag(object sender, RoutedEventArgs e)
        => await MutateSelection((repo, files) => repo.AddTagByFiles(files, TagAction.Text), "tag");
    private async void RemoveTag(object sender, RoutedEventArgs e)
        => await MutateSelection((repo, files) => repo.RemoveTagByFiles(files, TagAction.Text), "tag");
    private async Task MutateSelection(Func<DocumentRepository, string[], IReadOnlyList<LevelDocument>> mutation, string label)
    {
        if (busy || planning || editing || repository == null || librarySelection.Count == 0) return;
        var currentRepo = repository; var files = librarySelection.FileNames.ToArray(); editing = true;
        try
        {
            var changed = await Task.Run(() => mutation(currentRepo, files));
            Info($"Updated {label} on {changed.Count} of {files.Length} selected levels.");
        }
        catch (Exception ex) { Error(ex); }
        finally { editing = false; await Reload(); }
    }
    private async void DeleteSelected(object sender, RoutedEventArgs e)
    {
        if (busy || planning || editing || repository == null || librarySelection.Count == 0) return;
        var currentRepo = repository; editing = true;
        var files = librarySelection.FileNames.ToArray();
        var ids = catalog.Where(item => files.Contains(item.Entry.FileName, StringComparer.OrdinalIgnoreCase)).Select(item => item.Entry.LevelIndex).ToHashSet();
        var dialog = new ContentDialog { XamlRoot = Root.XamlRoot, Title = $"Delete {files.Length} local levels?", Content = "The selected JSON documents will be permanently deleted from this standalone workspace.", PrimaryButtonText = "Delete", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close };
        try { if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
            await Task.Run(() => currentRepo.DeleteFiles(files)); librarySelection.Clear(); foreach (var i in recent.Where(i => ids.Contains(i.Document.LevelIndex)).ToArray()) recent.Remove(i); }
        catch (Exception ex) { Error(ex); }
        finally { editing = false; await Reload(); }
    }

    private void NavigationChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs e)
    {
        if (e.SelectedItemContainer?.Tag is not string destination) return;
        ++previewLoadVersion; ClearPreview();
        DetailSplit.IsPaneOpen = false;
        HomePage.Visibility = destination == "Home" ? Visibility.Visible : Visibility.Collapsed;
        AutoPage.Visibility = destination == "Auto" ? Visibility.Visible : Visibility.Collapsed;
        ManualDesigner.Visibility = destination == "Manual" ? Visibility.Visible : Visibility.Collapsed;
        LibraryPage.Visibility = destination == "Library" ? Visibility.Visible : Visibility.Collapsed;
        AnalyticsPage.Visibility = destination == "Analytics" ? Visibility.Visible : Visibility.Collapsed;
        (PageTitle.Text, PageSubtitle.Text) = destination switch
        {
            "Home" => ("Farmdoku Home", "Create, explore and analyze farm-themed logic puzzles."),
            "Manual" => ("Manual Designer", "Create and edit Farmdoku levels with a focused board workflow."),
            "Library" => ("Level Library", "Browse, search and manage levels in the standalone workspace."),
            "Analytics" => ("Analytics", "Inspect quality, diversity and repository integrity."),
            _ => ("Auto Generator", "Create batches of Farmdoku levels with repeatable settings.")
        };
        UpdateResponsiveLayout();
        if (destination == "Manual") ManualDesigner.Focus(FocusState.Programmatic);
    }
    private void OpenDestination(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string destination) return;
        Navigation.SelectedItem = destination switch
        {
            "Auto" => AutoNav,
            "Manual" => ManualNav,
            "Library" => LibraryNav,
            "Analytics" => AnalyticsNav,
            _ => HomeNav
        };
    }
    private void OpenAnalyticsDifficulty(object sender, RoutedEventArgs e)
    {
        var label = (sender as FrameworkElement)?.Tag as string;
        if (label?.Length < 2 || !int.TryParse(label.AsSpan(1), out var rank) || rank is < 1 or > 4) return;
        ResetLibraryFilters(sender, e); TierFilter.SelectedIndex = rank; ApplyFilter(true); Navigation.SelectedItem = LibraryNav;
    }
    private void AutoSectionChanged(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string section) return;
        if (section == "Result") { DetailSplit.IsPaneOpen = true; return; }
        autoSection = section; UpdateResponsiveLayout();
    }
    private void LibrarySectionChanged(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is string section) librarySection = section;
        UpdateResponsiveLayout();
    }
    private void UpdateResponsiveLayout()
    {
        var wide = Root.ActualWidth >= 1400;
        var compact = Root.ActualWidth < 1100;
        PageSubtitle.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        DetailSplit.DisplayMode = wide || LibraryPage.Visibility == Visibility.Visible && !compact ? SplitViewDisplayMode.Inline : SplitViewDisplayMode.Overlay;
        DetailSplit.OpenPaneLength = LibraryPage.Visibility == Visibility.Visible && compact ? 390 : 380;
        Board.Height = LibraryPage.Visibility == Visibility.Visible && compact ? 220 : 285;
        Navigation.PaneDisplayMode = wide ? NavigationViewPaneDisplayMode.Left : NavigationViewPaneDisplayMode.LeftCompact;
        Navigation.IsPaneOpen = wide;
        AutoSectionBar.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
        if (compact)
        {
            var configure = autoSection == "Configure";
            ConfigurationPanel.Visibility = configure ? Visibility.Visible : Visibility.Collapsed;
            PlanPanel.Visibility = configure ? Visibility.Collapsed : Visibility.Visible;
            AutoPage.ColumnDefinitions[0].Width = configure ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
            AutoPage.ColumnDefinitions[1].Width = configure ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        }
        else
        {
            ConfigurationPanel.Visibility = PlanPanel.Visibility = Visibility.Visible;
            AutoPage.ColumnDefinitions[0].Width = new GridLength(300);
            AutoPage.ColumnDefinitions[1].Width = new GridLength(1, GridUnitType.Star);
        }
        LibrarySectionBar.Visibility = wide ? Visibility.Collapsed : Visibility.Visible;
        if (!wide)
        {
            var filters = librarySection == "Filters";
            LibraryFiltersPanel.Visibility = filters ? Visibility.Visible : Visibility.Collapsed;
            LibraryLevelsPanel.Visibility = filters ? Visibility.Collapsed : Visibility.Visible;
            LibraryPage.ColumnDefinitions[0].Width = filters ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
            LibraryPage.ColumnDefinitions[1].Width = filters ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        }
        else
        {
            LibraryFiltersPanel.Visibility = LibraryLevelsPanel.Visibility = Visibility.Visible;
            LibraryPage.ColumnDefinitions[0].Width = new GridLength(290);
            LibraryPage.ColumnDefinitions[1].Width = new GridLength(1, GridUnitType.Star);
        }
        AnalyticsKpis.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
        AnalyticsKpis.ColumnDefinitions[1].Width = new GridLength(1, GridUnitType.Star);
        AnalyticsKpis.ColumnDefinitions[2].Width = compact ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        AnalyticsKpis.ColumnDefinitions[3].Width = compact ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        Grid.SetColumn(AnalyticsTotalCard, 0); Grid.SetRow(AnalyticsTotalCard, 0);
        Grid.SetColumn(AnalyticsSourcesCard, 1); Grid.SetRow(AnalyticsSourcesCard, 0);
        Grid.SetColumn(AnalyticsApprovedCard, compact ? 0 : 2); Grid.SetRow(AnalyticsApprovedCard, compact ? 1 : 0);
        Grid.SetColumn(AnalyticsIntegrityCard, compact ? 1 : 3); Grid.SetRow(AnalyticsIntegrityCard, compact ? 1 : 0);
        AnalyticsGroups.ColumnDefinitions[1].Width = compact ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        Grid.SetColumn(DistributionPanel, 0); Grid.SetRow(DistributionPanel, 0);
        Grid.SetColumn(QualityPanel, compact ? 0 : 1); Grid.SetRow(QualityPanel, compact ? 1 : 0);
        Grid.SetColumn(DiversityPanel, 0); Grid.SetRow(DiversityPanel, compact ? 2 : 1);
        Grid.SetColumn(IntegrityPanel, compact ? 0 : 1); Grid.SetRow(IntegrityPanel, compact ? 3 : 1);
    }
    private void CloseDetail(object sender, RoutedEventArgs e) => DetailSplit.IsPaneOpen = false;
    private void OpenDetail(object sender, RoutedEventArgs e) { if (selected != null && librarySelection.Count == 1) DetailSplit.IsPaneOpen = true; }
    private async void EditSelectedManual(object sender, RoutedEventArgs e)
    {
        if (selected == null || fromPlan) { Info("Select a saved level in the Library first."); return; }
        if (busy || planning || !await ManualDesigner.ConfirmLeaveAsync()) return;
        try { ManualDesigner.LoadDocument(selected); Navigation.SelectedItem = ManualNav; }
        catch (Exception ex) { Error(ex); }
    }
    private async Task<bool> RunLibraryPerformanceIfRequested()
    {
        var args = Environment.GetCommandLineArgs(); var argument = Array.IndexOf(args, "--library-performance");
        if (argument < 0 || argument + 1 >= args.Length) return false;
        var path = Path.GetFullPath(args[argument + 1]);
        try
        {
            Workspace.Text = path;
            var heartbeats = 0; var timer = DispatcherQueue.CreateTimer(); timer.Interval = TimeSpan.FromMilliseconds(10);
            timer.Tick += (_, _) => heartbeats++; timer.Start();
            var reload = System.Diagnostics.Stopwatch.StartNew(); await Reload(true); reload.Stop(); timer.Stop();
            if (catalog.Count == 0 || librarySnapshot == null) throw new Exception("Large-library workspace is empty.");
            var querySamples = new List<double>(); Search.Text = "Level 99";
            for (var run = 0; run < 20; run++)
            {
                var watch = System.Diagnostics.Stopwatch.StartNew(); ApplyFilter(true); watch.Stop(); querySamples.Add(watch.Elapsed.TotalMilliseconds);
            }
            Search.Text = ""; ApplyFilter(true); await Task.Delay(100);
            var selection = System.Diagnostics.Stopwatch.StartNew(); librarySelection.AddRange(filteredCatalog.Select(item => item.Entry)); Library.SelectAll(); selection.Stop();
            var preview = System.Diagnostics.Stopwatch.StartNew();
            var positions = Enumerable.Range(0, Math.Min(25, catalog.Count)).Select(i => i * (catalog.Count - 1) / Math.Max(1, Math.Min(25, catalog.Count) - 1));
            foreach (var position in positions) await ShowLibraryItem(catalog[position]);
            preview.Stop();
            var process = System.Diagnostics.Process.GetCurrentProcess(); process.Refresh(); querySamples.Sort();
            var evidence = new
            {
                MeasuredUtc = DateTimeOffset.UtcNow, Levels = catalog.Count, ForcedReloadAndBindMs = reload.Elapsed.TotalMilliseconds,
                DispatcherHeartbeatsDuringReload = heartbeats, QueryAndBindMedianMs = querySamples[querySamples.Count / 2],
                SelectAllMs = selection.Elapsed.TotalMilliseconds, Preview25Ms = preview.Elapsed.TotalMilliseconds,
                ManagedBytes = GC.GetTotalMemory(false), WorkingSetBytes = process.WorkingSet64
            };
            File.WriteAllText(Path.Combine(path, "library-ui-performance.json"),
                System.Text.Json.JsonSerializer.Serialize(evidence, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) { Directory.CreateDirectory(path); File.WriteAllText(Path.Combine(path, "library-ui-performance-failure.txt"), ex.ToString()); Error(ex); }
        if (args.Contains("--exit")) { closing = true; Close(); }
        return true;
    }

    private static async Task<(int Width, int Height)> CaptureAsync(UIElement element, string path)
    {
        element.UpdateLayout(); await Task.Delay(50); element.UpdateLayout();
        var bitmap = new Microsoft.UI.Xaml.Media.Imaging.RenderTargetBitmap(); await bitmap.RenderAsync(element);
        if (bitmap.PixelWidth == 0 || bitmap.PixelHeight == 0) throw new InvalidOperationException("WinUI capture produced a zero-size bitmap.");
        var buffer = await bitmap.GetPixelsAsync(); var pixels = new byte[buffer.Length];
        using (var reader = Windows.Storage.Streams.DataReader.FromBuffer(buffer)) reader.ReadBytes(pixels);
        using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
        var encoder = await Windows.Graphics.Imaging.BitmapEncoder.CreateAsync(Windows.Graphics.Imaging.BitmapEncoder.PngEncoderId, stream);
        encoder.SetPixelData(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied,
            (uint)bitmap.PixelWidth, (uint)bitmap.PixelHeight, 96, 96, pixels);
        await encoder.FlushAsync(); stream.Seek(0);
        using var data = new Windows.Storage.Streams.DataReader(stream.GetInputStreamAt(0));
        await data.LoadAsync((uint)stream.Size); var bytes = new byte[stream.Size]; data.ReadBytes(bytes);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllBytes(path, bytes);
        if (new FileInfo(path).Length == 0) throw new InvalidOperationException("WinUI capture did not write a PNG.");
        return (bitmap.PixelWidth, bitmap.PixelHeight);
    }
    private async Task ResizeClientAsync(double width, double height)
    {
        var scale = Root.XamlRoot?.RasterizationScale ?? 1;
        var chromeWidth = Math.Max(0, AppWindow.Size.Width - Root.ActualWidth * scale);
        var chromeHeight = Math.Max(0, AppWindow.Size.Height - Root.ActualHeight * scale);
        AppWindow.Resize(new Windows.Graphics.SizeInt32((int)Math.Ceiling(width * scale + chromeWidth), (int)Math.Ceiling(height * scale + chromeHeight)));
        for (var attempt = 0; attempt < 10 && (Math.Abs(Root.ActualWidth - width) > 2 || Math.Abs(Root.ActualHeight - height) > 2); attempt++) await Task.Delay(50);
        UpdateResponsiveLayout();
    }

    // Explicit development mode captures the real client visual without touching a user workspace or release output.
    private async Task<bool> RunVisualCheckIfRequested()
    {
        var args = Environment.GetCommandLineArgs();
        if (Array.IndexOf(args, "--visual-check") < 0) return false;
        string Value(string name)
        {
            var index = Array.IndexOf(args, name);
            if (index < 0 || index + 1 >= args.Length || string.IsNullOrWhiteSpace(args[index + 1])) throw new ArgumentException($"--visual-check requires {name}.");
            return args[index + 1];
        }
        var output = Path.GetFullPath(Value("--output"));
        var result = output + ".result.txt"; var failure = output + ".failure.txt";
        try
        {
            var screen = Value("--screen").ToLowerInvariant();
            var widthText = Value("--width"); var heightText = Value("--height");
            if (!int.TryParse(widthText, out var width) || !int.TryParse(heightText, out var height) || width <= 0 || height <= 0)
                throw new ArgumentException($"--width and --height must be positive whole numbers (received '{widthText}' and '{heightText}').");
            var workspaceArgument = Array.IndexOf(args, "--workspace");
            Workspace.Text = workspaceArgument >= 0 ? Path.GetFullPath(Value("--workspace")) : Path.Combine(Path.GetDirectoryName(output)!, "workspace");
            await Reload(); await ResizeClientAsync(width, height);
            var exactViewport = Math.Abs(Root.ActualWidth - width) <= 2 && Math.Abs(Root.ActualHeight - height) <= 2;
            Navigation.SelectedItem = screen switch
            {
                "home" => HomeNav,
                "auto" => AutoNav,
                "library" => LibraryNav,
                "manual" => ManualNav,
                "analytics" => AnalyticsNav,
                _ => throw new ArgumentException($"Unknown visual-check screen '{screen}'. Use Home, Auto, Library, Manual, or Analytics.")
            };
            if (screen == "manual") ManualDesigner.ConfigureResponsiveSmoke(10, false);
            if (screen == "library")
            {
                var stateArgument = Array.IndexOf(args, "--library-state");
                var state = stateArgument >= 0 ? Value("--library-state").ToLowerInvariant() : "none";
                if (state is not ("none" or "selected" or "multi")) throw new ArgumentException($"Unknown Library visual-check state '{state}'.");
                if (state != "none")
                {
                    if (filteredCatalog.Count < (state == "multi" ? 2 : 1)) throw new InvalidOperationException($"Library visual-check state '{state}' needs populated levels.");
                    Library.SelectedItems.Add(filteredCatalog[0]);
                    if (state == "multi") Library.SelectedItems.Add(filteredCatalog[1]);
                    await Task.Delay(250);
                }
            }
            await Task.Delay(200);
            var pixels = await CaptureAsync(Root, output);
            File.WriteAllText(result, $"PASS screen={screen}; requested={width}x{height}; actual={Root.ActualWidth:0.#}x{Root.ActualHeight:0.#}; exactViewport={exactViewport}; png={pixels.Width}x{pixels.Height}; output={output}");
        }
        catch (Exception ex)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(output)!); File.WriteAllText(failure, ex.ToString()); LocalPreferences.Log(ex.ToString());
        }
        finally
        {
            if (args.Contains("--exit")) { closing = true; Close(); }
        }
        return true;
    }

    // Explicit acceptance mode exercises the real WinUI view + worker + store in a chosen disposable workspace.
    private async Task RunSmokeIfRequested()
    {
        var args = Environment.GetCommandLineArgs(); var i = Array.IndexOf(args, "--smoke");
        if (i < 0 || i + 1 >= args.Length) return;
        var path = Path.GetFullPath(args[i + 1]);
        try
        {
            Workspace.Text = path; StartIndex.Value = 1; Count.Value = 1; Seed.Value = 20260907;
            SizeMode.SelectedIndex = 0; FixedSize.SelectedIndex = 0; TierMode.SelectedIndex = 0; FixedTier.SelectedIndex = 0; Overwrite.IsChecked = false;
            await Reload();
            if (catalog.Count == 0) { await BuildPlan(); await Generate(); }
            await Reload();
            if (catalog.Count != 1) throw new Exception("Smoke did not save/reopen one level.");
            if (!AnalyticsOverview.Text.Contains("1 levels", StringComparison.Ordinal)) throw new Exception("Library analytics did not render.");
            await ShowLibraryItem(catalog[0]);
            await BuildPlan();
            if (plan?.Conflicts.Count != 1) throw new Exception("Reopened identity index missing.");
            await ShowLibraryItem(catalog[0]);
            await RenameTo("Smoke preview");
            if (catalog[0].Entry.DisplayName != "Smoke preview") throw new Exception("Rename did not reload.");
            await RenameTo(LevelDocument.DefaultName(1));
            var smokeFile = catalog[0].Entry.FileName;
            repository!.SetReviewStatusByFiles([smokeFile], ReviewStatus.Approved);
            repository.AddTagByFiles([smokeFile], "smoke-tested");
            await Reload();
            if (catalog[0].Entry.ReviewStatus != ReviewStatus.Approved || !catalog[0].Entry.Tags.Contains("smoke-tested"))
                throw new Exception("Library review/tag actions did not refresh the index.");
            repository.SetReviewStatusByFiles([smokeFile], ReviewStatus.Unreviewed);
            repository.RemoveTagByFiles([smokeFile], "smoke-tested");
            await Reload();
            Search.Text = "missing-level-for-smoke"; ApplyFilter();
            if (Library.Items.Count != 0) throw new Exception("Search did not filter.");
            Search.Text = ""; ApplyFilter();
            if (Library.Items.Count != 1) throw new Exception("Search did not restore.");
            SizeMode.SelectedIndex = 1; TierMode.SelectedIndex = 1; Count.Value = 1000;
            await BuildPlan();
            rows[0].Size = 12; rows[0].Tier = DifficultyRank.R4;
            if (plan?.Rows.Count != 1000 || plan.Rows[0].BoardSize != 12 || plan.Rows[0].TargetDifficulty != DifficultyRank.R4)
                throw new Exception("Weighted plan/row override failed.");
            Seed.Value++;
            Dirty();
            if (StartButton.IsEnabled) throw new Exception("Dirty plan remained runnable.");
            var lifecycle = new DocumentRepository(Path.Combine(path, "lifecycle-" + Guid.NewGuid().ToString("N")));
            await using var probe = new ProductionBatchSession();
            var requested = false; var didPause = false; var didResume = false; var heartbeat = false;
            BatchProgress? final = null;
            probe.Progress += p =>
            {
                final = p;
                if (!requested && p.Stage == "Starting request") { requested = true; probe.Pause(); }
                if (p.State == BatchState.Paused && !didPause)
                {
                    didPause = true;
                    DispatcherQueue.TryEnqueue(async () => { await Task.Delay(100); heartbeat = true; probe.Resume(); });
                }
                if (didPause && p.State == BatchState.Running) didResume = true;
                if (p.Update?.Status == RowStatus.Generated) probe.Cancel();
            };
            await probe.StartAsync(new(new GeneratorSettings { LevelCount = 3 }, []), lifecycle).WaitAsync(TimeSpan.FromSeconds(60));
            if (!didPause || !didResume || !heartbeat || final?.Success != 1 || final.Processed != 1 || lifecycle.ReadAll().Count != 1)
                throw new Exception("Real worker pause/resume/cancel or UI heartbeat failed.");
            var modules = System.Diagnostics.Process.GetCurrentProcess().Modules.Cast<System.Diagnostics.ProcessModule>()
                .Where(m => m.ModuleName is "coreclr.dll" or "Microsoft.UI.Xaml.dll" or "hostpolicy.dll")
                .Select(m => m.FileName);
            await ShowLibraryItem(catalog[0]);
            Navigation.SelectedItem = ManualNav; await ManualDesigner.RunSmokeAsync(path);
            var responsiveManifest = new List<string>
            {
                "requested_dip,actual_dip,raster_scale,state,variant,png_pixels,layout_metrics"
            };
            double responsiveBoardAt1400 = 0, responsiveBoardAt1920 = 0;
            foreach (var (width, height, state) in new[]
            {
                (900d, 640d, "Compact"), (1100d, 700d, "Medium"), (1366d, 768d, "Medium"),
                (1400d, 800d, "Wide"), (1920d, 1080d, "Wide")
            })
            {
                await ResizeClientAsync(width, height); Navigation.SelectedItem = ManualNav; await Task.Delay(100);
                var key = $"{width:0}x{height:0}"; var labels = state != "Compact";

                ManualDesigner.ConfigureResponsiveSmoke(5, false); await Task.Delay(50);
                var mainMetrics = ManualDesigner.VerifyResponsiveLayoutSmoke(state, false);
                var mainPixels = await CaptureAsync(Root, Path.Combine(path, $"manual-responsive-{key}-main.png"));
                var boardSize = ManualDesigner.VerifyResponsiveBoardSmoke(5, labels, 32);
                if (width == 1400) responsiveBoardAt1400 = boardSize;
                if (width == 1920) responsiveBoardAt1920 = boardSize;
                responsiveManifest.Add($"{key},{Root.ActualWidth:0.#}x{Root.ActualHeight:0.#},{Root.XamlRoot?.RasterizationScale ?? 1:0.###},{state},main,{mainPixels.Width}x{mainPixels.Height},{mainMetrics}");

                ManualDesigner.ConfigureResponsiveSmoke(5, true); await Task.Delay(50);
                var inspectorMetrics = ManualDesigner.VerifyResponsiveLayoutSmoke(state, true);
                var inspectorPixels = await CaptureAsync(Root, Path.Combine(path, $"manual-responsive-{key}-inspector.png"));
                ManualDesigner.VerifyResponsiveBoardSmoke(5, labels, 32);
                responsiveManifest.Add($"{key},{Root.ActualWidth:0.#}x{Root.ActualHeight:0.#},{Root.XamlRoot?.RasterizationScale ?? 1:0.###},{state},inspector,{inspectorPixels.Width}x{inspectorPixels.Height},{inspectorMetrics}");
                if (width == 1400)
                {
                    var main = Path.Combine(path, "manual-main.png");
                    await CaptureAsync(Root, main);
                    File.Copy(main, Path.Combine(path, "manual-palette.png"), true);
                    ManualDesigner.ConfigureResponsiveSmoke(5, true, "Validation"); await Task.Delay(50);
                    ManualDesigner.VerifyResponsiveLayoutSmoke(state, true);
                    await CaptureAsync(Root, Path.Combine(path, "manual-validation.png"));
                }

                ManualDesigner.ConfigureResponsiveSmoke(10, false); await Task.Delay(50);
                var tenMetrics = ManualDesigner.VerifyResponsiveLayoutSmoke(state, false);
                var tenPixels = await CaptureAsync(Root, Path.Combine(path, $"manual-responsive-{key}-10x10.png"));
                var tenBoardSize = ManualDesigner.VerifyResponsiveBoardSmoke(10, labels, 32);
                responsiveManifest.Add($"{key},{Root.ActualWidth:0.#}x{Root.ActualHeight:0.#},{Root.XamlRoot?.RasterizationScale ?? 1:0.###},{state},10x10,{tenPixels.Width}x{tenPixels.Height},{tenMetrics}");
                if (width == 900 && tenBoardSize < 320) throw new Exception("10×10 Board is below the 320 DIP operable target at 900×640.");
            }
            if (responsiveBoardAt1920 <= responsiveBoardAt1400)
                throw new Exception($"Manual Board did not grow from 1400×800 to 1920×1080 ({responsiveBoardAt1400:0} → {responsiveBoardAt1920:0} DIP).");
            File.WriteAllLines(Path.Combine(path, "manual-responsive-manifest.csv"), responsiveManifest);
            await ResizeClientAsync(900, 640);
            ManualDesigner.ConfigureResponsiveSmoke(5, false); await Task.Delay(50);
            await CaptureAsync(Root, Path.Combine(path, "ui5-manual-900x640.png"));
            ManualDesigner.VerifyResponsiveBoardSmoke(5, false, 32);
            ManualDesigner.ResizeForResponsiveSmoke(10);
            await CaptureAsync(Root, Path.Combine(path, "ui5-manual-10x10-900x640.png"));
            ManualDesigner.VerifyResponsiveBoardSmoke(10, false, 32);
            ManualDesigner.ResizeForResponsiveSmoke(5);
            Navigation.SelectedItem = AutoNav; await CaptureAsync(Root, Path.Combine(path, "ui5-auto-900x640.png"));
            Navigation.SelectedItem = LibraryNav; await CaptureAsync(Root, Path.Combine(path, "ui5-library-900x640.png"));
            Navigation.SelectedItem = AnalyticsNav; await CaptureAsync(Root, Path.Combine(path, "ui5-analytics-900x640.png"));
            Navigation.SelectedItem = HomeNav; await CaptureAsync(Root, Path.Combine(path, "ui5-home-900x640.png"));
            await ResizeClientAsync(1100, 700);
            Navigation.SelectedItem = ManualNav; await CaptureAsync(Root, Path.Combine(path, "ui5-manual-1100x700.png"));
            ManualDesigner.VerifyResponsiveBoardSmoke(5, true, 32);
            await ResizeClientAsync(1366, 768);
            Navigation.SelectedItem = HomeNav; await CaptureAsync(Root, Path.Combine(path, "ui5-home-1366x768.png"));
            Navigation.SelectedItem = AutoNav; await CaptureAsync(Root, Path.Combine(path, "ui5-auto-1366x768.png"));
            Navigation.SelectedItem = ManualNav; await CaptureAsync(Root, Path.Combine(path, "ui5-manual-1366x768.png"));
            Navigation.SelectedItem = LibraryNav; await CaptureAsync(Root, Path.Combine(path, "ui5-library-1366x768.png"));
            Navigation.SelectedItem = AnalyticsNav; await CaptureAsync(Root, Path.Combine(path, "ui5-analytics-1366x768.png"));
            await ResizeClientAsync(1400, 800);
            Navigation.SelectedItem = HomeNav; await CaptureAsync(Root, Path.Combine(path, "ui5-home-1400x800.png"));
            Navigation.SelectedItem = AutoNav; await CaptureAsync(Root, Path.Combine(path, "ui5-auto-1400x800.png"));
            Navigation.SelectedItem = ManualNav; await CaptureAsync(Root, Path.Combine(path, "ui5-manual-1400x800.png"));
            var boardAt1400 = ManualDesigner.VerifyResponsiveBoardSmoke(5, true, 32);
            Navigation.SelectedItem = LibraryNav; await CaptureAsync(Root, Path.Combine(path, "ui5-library-1400x800.png"));
            Navigation.SelectedItem = AnalyticsNav; await CaptureAsync(Root, Path.Combine(path, "ui5-analytics-1400x800.png"));
            await ResizeClientAsync(1920, 1080);
            Navigation.SelectedItem = ManualNav; await CaptureAsync(Root, Path.Combine(path, "ui5-manual-1920x1080.png"));
            var boardAt1920 = ManualDesigner.VerifyResponsiveBoardSmoke(5, true, 32);
            if (boardAt1920 <= boardAt1400) throw new Exception($"Manual Board did not grow at 1920×1080 ({boardAt1400:0} → {boardAt1920:0} DIP).");
            foreach (var file in new[] { "manual-main.png", "manual-palette.png", "manual-validation.png", "manual-new.png", "manual-resize-shrink.png", "manual-save-success.png", "manual-unsaved.png" })
            {
                var canonical = Path.Combine(path, file);
                if (!File.Exists(canonical) || new FileInfo(canonical).Length == 0)
                    throw new Exception($"Canonical Manual Designer capture is missing or empty: {file}");
            }
            Navigation.SelectedItem = HomeNav;
            File.WriteAllText(Path.Combine(path, "winui-smoke.txt"), $"PASS {DateTimeOffset.UtcNow:O}\nWinUI loaded; indexed library/lazy preview/analytics; generate/save/reopen; identity; rename/reset/search; review/tag; 1000 weighted rows/override/dirty; real worker pause/resume/cancel; dispatcher heartbeat.\n.NET {Environment.Version}\n{AppContext.BaseDirectory}\n" + string.Join('\n', modules));
        }
        catch (Exception ex) { Directory.CreateDirectory(path); File.WriteAllText(Path.Combine(path, "winui-smoke-failure.txt"), ex.ToString()); Error(ex); }
        if (args.Contains("--exit")) { closing = true; Close(); }
    }
}
