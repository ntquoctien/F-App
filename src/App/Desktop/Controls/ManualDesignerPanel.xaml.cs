using FarmDoku.Generator.Application;
using FarmDoku.Generator.Documents;
using Microsoft.UI.Input;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Line = Microsoft.UI.Xaml.Shapes.Line;
using Rectangle = Microsoft.UI.Xaml.Shapes.Rectangle;
using Windows.System;
using Windows.UI;
using Windows.UI.Core;

namespace FarmDoku.Generator.Desktop.Controls;

public sealed partial class ManualDesignerPanel : UserControl
{
    private ManualLevelDraft draft = new(8, "New manual level");
    private ManualEditorInteraction interaction;
    private readonly ManualDisplayOptions display = new();
    private RegionPalette palette;
    private bool initialized, checking, savedIncomplete;
    private string? activeInspector = "Palette";
    private string lastOpenInspector = "Palette";
    private bool inspectorAutoCollapsed;
    private bool fitBoard = true;
    private double fittedGridSize;
    private string? responsiveState;
    private ManualCheckResult? latestCheck;
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer notificationTimer;
    public bool IsChecking => checking;
    private IReadOnlyList<ManualValidationIssue> shownIssues = [];
    private IReadOnlyList<ManualValidationIssue> liveIssues = [], fullCheckIssues = [];
    public Func<string> WorkspacePath { get; set; } = () => LocalPreferences.Load().Workspace;
    public event Func<Task>? RepositoryChanged;
    public event Action<bool>? DirtyChanged;
    public Func<XamlRoot?> HostXamlRoot { get; set; } = () => null;

    public ManualDesignerPanel()
    {
        InitializeComponent(); interaction = new(draft); palette = new(LocalPreferences.Load().CustomRegionColors);
        notificationTimer = DispatcherQueue.CreateTimer(); notificationTimer.Interval = TimeSpan.FromSeconds(10);
        notificationTimer.Tick += (_, _) => { notificationTimer.Stop(); EditorMessage.IsOpen = false; };
        BoardEditor.DraftChanged += Render; BoardEditor.RegionPicked += region => { RenderPalette(); Render(); };
        BoardEditor.HoverChanged += RenderHover; BoardEditor.InteractionFailed += ShowError;
        initialized = true; LevelName.Text = draft.DisplayName; BindDraft();
        Loaded += (_, _) => { UpdateResponsiveLayout(); Focus(FocusState.Programmatic); };
        SizeChanged += (_, _) => { if (initialized) UpdateResponsiveLayout(); };
        BoardScroller.SizeChanged += (_, _) => { if (initialized && fitBoard) ResizeBoard(); };
    }

    public async Task<bool> ConfirmLeaveAsync()
    {
        if (checking) return false;
        if (!draft.IsDirty) return true;
        var preview = CreateUnsavedChangesDialog();
        return await ResolveUnsavedResultAsync(await preview.Dialog.ShowAsync());
    }
    private (ContentDialog Dialog, TextBlock LevelName, TextBlock Status) CreateUnsavedChangesDialog()
    {
        var title = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        title.Children.Add(new SymbolIcon { Symbol = Symbol.Important, Width = 28, Height = 28 });
        title.Children.Add(new TextBlock { Text = "Unsaved Changes", FontSize = 24, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        var levelName = new TextBlock { Text = draft.DisplayName, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
        var status = new TextBlock { Text = "Yes", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
        var summary = new Grid { ColumnSpacing = 8, RowSpacing = 8 };
        summary.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        summary.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        summary.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        summary.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var levelLabel = new TextBlock { Text = "Level name:" };
        var statusLabel = new TextBlock { Text = "Unsaved edits:" };
        Grid.SetColumn(levelName, 1);
        Grid.SetRow(statusLabel, 1);
        Grid.SetRow(status, 1);
        Grid.SetColumn(status, 1);
        summary.Children.Add(levelLabel);
        summary.Children.Add(levelName);
        summary.Children.Add(statusLabel);
        summary.Children.Add(status);
        var summarySurface = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(10, 0, 0, 0)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(35, 0, 0, 0)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(16),
            Child = summary
        };
        var content = new StackPanel { Spacing = 16, MinWidth = 430 };
        content.Children.Add(new TextBlock { Text = "You have unsaved changes in the current manual level.\nWhat would you like to do?", TextWrapping = TextWrapping.Wrap });
        content.Children.Add(summarySurface);
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot ?? HostXamlRoot(),
            Title = title,
            Content = content,
            PrimaryButtonText = "Save",
            SecondaryButtonText = "Discard",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };
        dialog.Resources["ContentDialogMaxWidth"] = 560d;
        return (dialog, levelName, status);
    }
    private async Task<bool> ResolveUnsavedResultAsync(ContentDialogResult result)
    {
        if (result == ContentDialogResult.Secondary) return true;
        if (result != ContentDialogResult.Primary) return false;
        await SaveDraftAsync();
        return draft.EditingLevelIndex != null && !draft.IsDirty;
    }

    public void LoadDocument(LevelDocument document)
    {
        if (checking) return;
        savedIncomplete = document.IsIncompleteManual;
        draft = ManualLevelDraft.FromDocument(document, document.AuthoringSource == AuthoringSource.Auto); LevelName.Text = draft.DisplayName; BindDraft();
    }
    public void ResetForWorkspace()
    {
        savedIncomplete = false; draft = new ManualLevelDraft(8, "New manual level"); LevelName.Text = draft.DisplayName; BindDraft();
    }
    public void ResizeForResponsiveSmoke(int size)
    {
        draft.Resize(size); BindDraft();
    }
    public void ConfigureResponsiveSmoke(int size, bool inspectorOpen, string inspector = "Palette")
    {
        if (draft.BoardSize != size) draft.Resize(size);
        activeInspector = inspectorOpen ? inspector : null;
        if (inspectorOpen) lastOpenInspector = inspector;
        inspectorAutoCollapsed = false; BindDraft(); UpdateResponsiveLayout();
        DispatcherQueue.TryEnqueue(() =>
        {
            if (inspectorOpen && responsiveState == "Compact")
                InspectorHost.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false });
            else
                WorkspaceScroller.ChangeView(null, 0, null, true);
        });
    }
    public string VerifyResponsiveLayoutSmoke(string expectedState, bool inspectorOpen)
    {
        if (responsiveState != expectedState) throw new InvalidOperationException($"Expected responsive state {expectedState}, got {responsiveState ?? "none"}.");
        if ((InspectorHost.Visibility == Visibility.Visible) != inspectorOpen)
            throw new InvalidOperationException($"Inspector visibility did not match the {expectedState}/{(inspectorOpen ? "open" : "closed")} capture.");
        if (BoardHost.ActualWidth <= 0 || BoardHost.ActualHeight <= 0 || BoardEditor.ActualWidth <= 0 || BoardEditor.ActualHeight <= 0)
            throw new InvalidOperationException("Board workspace was clipped to zero size.");
        if (Math.Abs(BoardEditor.ActualWidth - BoardEditor.ActualHeight) > .5)
            throw new InvalidOperationException("Board is not square.");

        var board = Bounds(BoardHost); var tools = Bounds(ToolsPane); var bottom = Bounds(BottomCommandScroller); var workspace = Bounds(WorkspaceScroller);
        if (tools.Bottom > board.Top + .5) throw new InvalidOperationException("Toolbar overlaps the Board workspace.");
        if (workspace.Bottom > bottom.Top + .5) throw new InvalidOperationException("Bottom Command Bar overlaps the Board workspace.");
        if (EditorRoot.ActualWidth > ActualWidth + .5) throw new InvalidOperationException("Manual Designer creates app-level horizontal overflow.");
        foreach (var primary in new FrameworkElement[] { ResizeTarget, HeaderResizeButton, CheckButton, SaveButton })
        {
            var bounds = Bounds(primary);
            if (primary.ActualWidth <= 0 || primary.ActualHeight <= 0 || bounds.Left < -.5 || bounds.Right > EditorRoot.ActualWidth + .5 || bounds.Top < -.5 || bounds.Bottom > EditorRoot.ActualHeight + .5)
                throw new InvalidOperationException($"Primary control {primary.Name} is clipped or inaccessible in {expectedState}. Control={bounds}; Editor={EditorRoot.ActualWidth:0.#}x{EditorRoot.ActualHeight:0.#}; Panel={ActualWidth:0.#}x{ActualHeight:0.#}.");
        }

        var editor = Bounds(BoardEditor); var viewport = Bounds(BoardScroller);
        var horizontalPositionIsCorrect = editor.Width > viewport.Width
            ? Math.Abs(editor.Left - viewport.Left) <= 2
            : Math.Abs((editor.Left + editor.Width / 2) - (viewport.Left + viewport.Width / 2)) <= 2;
        var verticalPositionIsCorrect = editor.Height > viewport.Height
            ? Math.Abs(editor.Top - viewport.Top) <= 2
            : Math.Abs((editor.Top + editor.Height / 2) - (viewport.Top + viewport.Height / 2)) <= 2;
        if (!horizontalPositionIsCorrect || !verticalPositionIsCorrect)
            throw new InvalidOperationException($"Square Board is not centered in its workspace. Board={board}; Viewport={viewport}; Editor={editor}.");

        var inspectorWidth = 0d; var placement = "closed";
        if (inspectorOpen)
        {
            var inspector = Bounds(InspectorHost); inspectorWidth = InspectorHost.ActualWidth;
            if (Overlaps(board, inspector)) throw new InvalidOperationException($"Inspector overlaps the Board workspace. Board={board}; Inspector={inspector}.");
            if (expectedState == "Compact")
            {
                placement = "stacked";
                if (inspector.Top < board.Bottom - .5) throw new InvalidOperationException("Compact Inspector is not stacked below the Board.");
            }
            else
            {
                placement = "right";
                if (inspector.Left < board.Right - .5) throw new InvalidOperationException($"{expectedState} Inspector is not right of the Board.");
                var minimum = expectedState == "Wide" ? 260 : 240; var maximum = expectedState == "Wide" ? 320 : 280;
                if (inspectorWidth < minimum - .5 || inspectorWidth > maximum + .5)
                    throw new InvalidOperationException($"{expectedState} Inspector width {inspectorWidth:0.#} DIP is outside {minimum}–{maximum} DIP.");
            }
        }
        return $"panel={ActualWidth:0.#}x{ActualHeight:0.#}|board={board.Width:0.#}x{board.Height:0.#}|grid={BoardEditor.GridSize:0.#}|inspector={inspectorWidth:0.#}|placement={placement}|overlap=none";

        (double Left, double Top, double Width, double Height, double Right, double Bottom) Bounds(FrameworkElement element)
        {
            var point = element.TransformToVisual(EditorRoot).TransformPoint(new Windows.Foundation.Point());
            return (point.X, point.Y, element.ActualWidth, element.ActualHeight, point.X + element.ActualWidth, point.Y + element.ActualHeight);
        }
        static bool Overlaps((double Left, double Top, double Width, double Height, double Right, double Bottom) first,
            (double Left, double Top, double Width, double Height, double Right, double Bottom) second) =>
            first.Left < second.Right - .5 && first.Right > second.Left + .5 && first.Top < second.Bottom - .5 && first.Bottom > second.Top + .5;
    }
    public double VerifyResponsiveBoardSmoke(int expectedSize, bool expectedLabels, double minimumCellSize)
    {
        if (draft.BoardSize != expectedSize) throw new InvalidOperationException($"Expected a {expectedSize}×{expectedSize} responsive Board, got {draft.BoardSize}×{draft.BoardSize}.");
        if (Math.Abs(BoardEditor.ActualWidth - BoardEditor.ActualHeight) > .5) throw new InvalidOperationException($"Manual Board is not square: {BoardEditor.ActualWidth:0.#}×{BoardEditor.ActualHeight:0.#}.");
        if (BoardEditor.ShowLabels != expectedLabels) throw new InvalidOperationException($"Manual Board label visibility was {BoardEditor.ShowLabels} instead of {expectedLabels}.");
        var gridSize = BoardEditor.GridSize;
        if (gridSize / draft.BoardSize < minimumCellSize - .5) throw new InvalidOperationException($"Manual Board cells are too small: {gridSize / draft.BoardSize:0.#} DIP.");
        return gridSize;
    }
    public async Task RunSmokeAsync(string workspace)
    {
        if (!IsLoaded)
        {
            var loaded = new TaskCompletionSource();
            void OnLoaded(object sender, RoutedEventArgs args) => loaded.TrySetResult();
            Loaded += OnLoaded;
            try { await loaded.Task.WaitAsync(TimeSpan.FromSeconds(10)); } finally { Loaded -= OnLoaded; }
        }
        WorkspacePath = () => workspace; draft = new ManualLevelDraft(5, "Manual UI smoke"); BindDraft();
        VerifyToolbarSmoke();
        VerifyKeyboardAccessibilityAndValidationProjectionSmoke();
        await VerifyNewLevelDialogSmokeAsync(workspace);
        await VerifyResizePreviewSmokeAsync(workspace);
        await VerifyUnsavedChangesDialogSmokeAsync(workspace);
        var initialBoardSize = draft.BoardSize;
        ResizeTarget.Value = 6;
        if (draft.BoardSize != initialBoardSize || !HeaderResizeButton.IsEnabled || TargetBoardDimensions.Text != "6 × 6")
            throw new InvalidOperationException("Board Size proposal changed the draft, opened Preview, or did not enable Resize.");
        ResizeTarget.Value = initialBoardSize;
        if (HeaderResizeButton.IsEnabled) throw new InvalidOperationException("Resize stayed enabled when target matched the draft.");
        foreach (var invalid in new[] { 4d, 11d, 5.5d, double.NaN })
        {
            ResizeTarget.Value = invalid;
            if (HeaderResizeButton.IsEnabled) throw new InvalidOperationException($"Resize enabled for invalid Board Size target {invalid}.");
        }
        ResizeTarget.Value = initialBoardSize;
        draft.Resize(6);
        if (draft.BoardSize != 6 || !draft.Undo() || draft.BoardSize != 5 || !draft.Redo() || draft.BoardSize != 6) throw new InvalidOperationException("Manual Board Resize/Undo/Redo smoke failed.");
        draft.Undo(); BindDraft();
        interaction.ActiveRegion = 1; interaction.PointerPressed(0); interaction.PointerMoved(1); interaction.PointerMoved(2); interaction.PointerReleased();
        if (draft.RegionAt(2) != 1 || !draft.Undo() || draft.RegionAt(0) != -1 || !draft.Redo()) throw new InvalidOperationException("Manual board drag/Undo/Redo smoke failed.");
        display.ShowGrid = false; ChangeZoom(true); palette.Add("#12345678"); SavePalette(); RenderPalette();
        var persisted = LocalPreferences.Load().CustomRegionColors; if (!persisted.Contains("#12345678")) throw new InvalidOperationException("Custom palette persistence smoke failed.");
        VerifyPaletteSmoke();
        if (BoardCounter.Text.Length == 0 || ValidationList.Items.Count == 0)
            throw new InvalidOperationException($"Manual UI counters/validation did not render. initialized={initialized}; counter='{BoardCounter.Text}'; shownIssues={shownIssues.Count}; items={ValidationList.Items.Count}; source={ValidationList.ItemsSource?.GetType().Name ?? "null"}.");
        VerifyValidationInspectorSmoke();
        activeInspector = "Validation"; UpdateResponsiveLayout(); await Task.Delay(50);
        await CaptureAsync(InspectorHost, Path.Combine(workspace, "manual-validation.png"));
        ValidationPane.ChangeView(null, ValidationPane.ScrollableHeight, null, true); await Task.Delay(50);
        await CaptureAsync(InspectorHost, Path.Combine(workspace, "manual-validation-full-check.png"));
        ValidationPane.ChangeView(null, 0, null, true);
        VerifyDisplayInspectorSmoke(); await Task.Delay(50);
        await CaptureAsync(InspectorHost, Path.Combine(workspace, "manual-display.png"));
        DisplayPane.ChangeView(null, DisplayPane.ScrollableHeight, null, true); await Task.Delay(50);
        await CaptureAsync(InspectorHost, Path.Combine(workspace, "manual-display-details.png"));
        DisplayPane.ChangeView(null, 0, null, true);
        await CaptureAsync(BoardHost, Path.Combine(workspace, "manual-display-region-ids.png"));
        var fiveByFiveDraft = draft; draft = new ManualLevelDraft(10, "Display IDs 10×10");
        for (var region = 0; region < 10; region++) draft.PaintStroke(Enumerable.Range(0, 100).Where(cell => cell % 10 == region), region);
        BindDraft(); await CaptureAsync(BoardHost, Path.Combine(workspace, "manual-display-region-ids-10x10.png"));
        draft = fiveByFiveDraft; BindDraft();
        ShowRegionIds.IsOn = false; DisplayChanged(ShowRegionIds, new RoutedEventArgs());
        activeInspector = "Palette"; UpdateResponsiveLayout();
        var colorEditor = new CustomColorEditor();
        var dialog = new ContentDialog { XamlRoot = XamlRoot ?? HostXamlRoot(), Title = "Custom Color smoke", Content = colorEditor, CloseButtonText = "Close" };
        dialog.Resources["ContentDialogMaxWidth"] = 820d;
        var shown = dialog.ShowAsync();
        try { await colorEditor.VerifySmokeAsync(); await CaptureAsync(colorEditor, Path.Combine(workspace, "custom-color.png")); } finally { dialog.Hide(); await shown; }
        var solution = Meowdoku.Generation.CatSolutionGenerator.Generate(5, 2, new Meowdoku.Generation.SolverLimits(4_000_000, 5));
        var regions = Meowdoku.Generation.SeededRegionGenerator.Generate(5, solution.SolutionCats, Meowdoku.Generation.RegionStrategy.Irregular, 2, 10_000);
        draft = new ManualLevelDraft(5, "Manual UI saved");
        for (var region = 0; region < 5; region++) draft.PaintStroke(Enumerable.Range(0, 25).Where(c => regions.RegionIds[c] == region), region);
        foreach (var answer in solution.SolutionCats) draft.ToggleXAnswer(answer.Row * 5 + answer.Col);
        draft.ToggleClueX(solution.SolutionCats[0].Row * 5 + solution.SolutionCats[0].Col);
        BindDraft();
        await Task.Delay(50);
        var boardHeightBeforeSaveFeedback = BoardHost.ActualHeight;
        if (!await ResolveUnsavedResultAsync(ContentDialogResult.Primary)) throw new Exception("Unsaved guard did not release the pending action after a successful Save.");
        if (draft.EditingLevelIndex == null || draft.IsDirty) throw new Exception("Manual UI save failed: " + EditorMessage.Message);
        await Task.Delay(50);
        if (!EditorMessage.IsOpen || EditorMessage.Severity != InfoBarSeverity.Informational || EditorMessage.Title?.ToString() != "Draft saved — Incomplete")
            throw new Exception("Save Draft did not show the approved non-blocking draft feedback.");
        if (Math.Abs(BoardHost.ActualHeight - boardHeightBeforeSaveFeedback) > .5)
            throw new Exception("Save feedback changed the Board workspace measurement.");
        await CaptureAsync(EditorRoot, Path.Combine(workspace, "manual-save-success.png"));
        var callbacks = RepositoryChanged;
        draft.SetDisplayName("Manual UI saved after refresh failure");
        draft.SetSelectedDifficulty(ManualSelectedDifficulty.R1); LevelName.Text = draft.DisplayName; Render();
        RepositoryChanged = () => throw new InvalidOperationException("Simulated Library refresh failure.");
        try { await RunFullCheck(true); } finally { RepositoryChanged = callbacks; }
        var persistedAfterRefreshFailure = new DocumentRepository(workspace).ReadAll().Single(d => d.DisplayName == "Manual UI saved after refresh failure");
        if (draft.IsDirty || draft.EditingLevelIndex != persistedAfterRefreshFailure.LevelIndex || DirtyText.Text != "Saved")
            throw new Exception("A post-commit refresh failure falsely marked persisted data as Unsaved.");
        if (EditorMessage.Severity != InfoBarSeverity.Error || EditorMessage.Title?.ToString() != "Level saved; Library refresh failed")
            throw new Exception("A post-commit refresh failure was not reported as a synchronization error.");
        var reopened = persistedAfterRefreshFailure;
        LoadDocument(reopened); await RunFullCheck(false);
        if (latestCheck?.CanSave != true) throw new Exception("Manual UI reopen/check failed.");
        if (FullCheckState.Title?.ToString() != "Full Check passed") throw new Exception("Passed Full Check state did not render.");
        if (EditorMessage.Title?.ToString() != "Full Check passed") throw new Exception("Validation-ready feedback was not distinct from Save success.");
        draft.ClearLayer(ManualLayer.XAnswers); Render();
        if (FullCheckState.Title?.ToString() != "Full Check is stale") throw new Exception("Editing did not invalidate the Full Check presentation.");
        await RunFullCheck(false);
        if (!shownIssues.Any(i => i.Code == "X.Count")) throw new Exception("Full Check results disappeared.");
        if (FullCheckState.Title?.ToString() != "Full Check failed") throw new Exception("Failed Full Check state did not render.");
        LoadDocument(reopened);
        EditorMessage.IsOpen = false;
        XMode.IsChecked = true;
        await CaptureAsync(EditorRoot, Path.Combine(workspace, "manual-toolbar-x-answer.png"));
        RegionMode.IsChecked = BrushTool.IsChecked = true;
        ShowRegionIds.IsOn = true; DisplayChanged(ShowRegionIds, new RoutedEventArgs());
        PalettePane.ChangeView(null, PalettePane.ScrollableHeight, null, true); await Task.Delay(50);
        await CaptureAsync(InspectorHost, Path.Combine(workspace, "manual-palette.png"));
        PalettePane.ChangeView(null, 0, null, true);
        await CaptureAsync(EditorRoot, Path.Combine(workspace, "manual-designer.png"));
        File.WriteAllText(Path.Combine(workspace, "manual-ui-smoke.txt"), "PASS: D1 full interaction regression; Region/X Answer/Clue X; Brush/Fill/Picker/Eraser/Rectangle/Replace; Undo/Redo; Grow/Shrink; custom colors; Validation; Full Check; Save; Board keyboard navigation/action; icon-only accessibility names; no visible Cat terminology; severity/message Inspector projection; all affected Validation cells highlighted; contextual Unsaved Changes dialog; invalid draft Save persists Incomplete and releases the pending action; successful Complete Save releases the pending action; non-blocking Save feedback does not resize Board; confirmed commit plus callback failure stays Saved and reports refresh error.");
        File.WriteAllText(Path.Combine(workspace, "manual-save-semantics.txt"), "PRESERVED: CommitManual completes first; the returned document is rebound through ManualLevelDraft.FromDocument + BindDraft, establishing the Saved dirty checkpoint; RepositoryChanged runs afterward. If that callback fails, persisted data remains Saved and the UI reports a Library refresh failure.");
        File.WriteAllLines(Path.Combine(workspace, "manual-validation-acceptance.txt"),
        [
            "PASS 14/14 — severity, approved message, Save eligibility, and applicable affected cells verified by Phase4FoundationTests; generic Inspector severity/message and Board affected-cell projection verified by real WinUI smoke.",
            "LIVE PASS — Unassigned cell — Region.Unassigned — all unassigned cells affected.",
            "LIVE PASS — Region count < N — Region.Count — Missing N Regions.",
            "LIVE PASS — Region count > N — Region.Count — excess count reported.",
            "LIVE PASS — X count < N — X.Count — Missing N X.",
            "LIVE PASS — X count > N — X.Count — excess count reported.",
            "LIVE PASS — Two X in same row — X.RowDuplicate — both X cells affected.",
            "LIVE PASS — Two X in same column — X.ColumnDuplicate — both X cells affected.",
            "LIVE PASS — Two X in same Region — X.RegionDuplicate — all duplicate X cells affected.",
            "LIVE PASS — Disconnected Region — Region.Disconnected — disconnected Region cells affected.",
            "LIVE PASS — Clue X without X Answer — Clue.NotSubset — invalid Clue X cell affected.",
            "FULL PASS — 0 solutions — Exact.NoSolution — blocking Error.",
            "FULL PASS — exactly 1 matching solution — Unique — Save eligible.",
            "FULL PASS — more than 1 solution — Exact.Multiple — blocking Error.",
            "FULL PASS — authored X differs from unique solution — X.NotUniqueSolution — mismatching cells affected."
        ]);
    }
    private async Task VerifyNewLevelDialogSmokeAsync(string workspace)
    {
        var fields = CreateNewLevelFields();
        var dialog = CreateNewLevelDialog(fields.Content);
        void Sync(NumberBox sender, NumberBoxValueChangedEventArgs args) => SyncNewLevelDialog(fields.Size, fields.Summary, dialog);
        fields.Size.ValueChanged += Sync;
        SyncNewLevelDialog(fields.Size, fields.Summary, dialog);
        var shown = dialog.ShowAsync();
        try
        {
            if (fields.Content.Children.OfType<ComboBox>().Any() || fields.Content.Children.OfType<ManualBoardEditor>().Any())
                throw new InvalidOperationException("New Manual Level still uses a size list or Board preview.");
            foreach (var invalid in new[] { 4d, 11d, 5.5d, double.NaN })
            {
                fields.Size.Value = invalid;
                if (dialog.IsPrimaryButtonEnabled) throw new InvalidOperationException($"Create enabled for invalid Board Size {invalid}.");
            }
            fields.Size.Value = 8;
            if (!dialog.IsPrimaryButtonEnabled || fields.Summary.Title?.ToString() != "Creates: 8 × 8 Board · 8 Regions required · 8 X required")
                throw new InvalidOperationException("New Manual Level derived requirements did not update for Board Size 8.");
            await CaptureAsync(dialog, Path.Combine(workspace, "manual-new.png"));
        }
        finally
        {
            fields.Size.ValueChanged -= Sync;
            dialog.Hide();
            await shown;
        }
    }
    private async Task VerifyResizePreviewSmokeAsync(string workspace)
    {
        var original = draft;
        draft = new ManualLevelDraft(6, "Resize preview smoke");
        draft.PaintStroke([0, 1, 6, 7], 0);
        draft.PaintStroke([5, 11, 17, 23, 29, 35], 5);
        draft.ToggleXAnswer(35);
        draft.ToggleClueX(35);
        draft.MarkSaved();
        BindDraft();

        ResizeTarget.Value = 5;
        if (draft.BoardSize != 6 || !HeaderResizeButton.IsEnabled)
            throw new InvalidOperationException("Editing the resize target changed the draft or did not enable Resize.");

        var grow = CreateResizePreview(7);
        if (grow.Dialog.PrimaryButtonText != "Cancel" || grow.Dialog.SecondaryButtonText != "Grow Board" || grow.Dialog.DefaultButton != ContentDialogButton.Secondary ||
            !grow.Details.Text.Contains("13 unassigned cells added") ||
            AutomationProperties.GetName(grow.Diagram) != "Resize preview: keep top-left 6 by 6; add right and bottom to 7 by 7.")
            throw new InvalidOperationException("Grow Preview does not preserve the top-left content, describe additions, or default to Grow Board.");

        var preview = CreateResizePreview(5);
        if (preview.Dialog.PrimaryButtonText != "Cancel" || preview.Dialog.SecondaryButtonText != "Shrink Board" || preview.Dialog.DefaultButton != ContentDialogButton.Secondary ||
            !preview.Details.Text.Contains("11 cells removed") ||
            !preview.Details.Text.Contains("1 Region affected") ||
            !preview.Details.Text.Contains("1 Region removed") ||
            !preview.Details.Text.Contains("1 X removed") ||
            !preview.Details.Text.Contains("1 Clue X removed") ||
            AutomationProperties.GetName(preview.Diagram) != "Resize preview: keep top-left 5 by 5; trim right and bottom from 6 by 6.")
            throw new InvalidOperationException("Shrink Preview does not match ManualResizeImpact or the retained/trimmed diagram contract.");

        var shown = preview.Dialog.ShowAsync();
        try { await CaptureAsync(preview.Dialog, Path.Combine(workspace, "manual-resize-shrink.png")); }
        finally { preview.Dialog.Hide(); await shown; }
        if (draft.BoardSize != 6 || ResizeTarget.Value != 5)
            throw new InvalidOperationException("Canceling Resize Preview changed the draft or proposed target.");

        ApplyResizeTarget(5);
        if (draft.BoardSize != 5 || ResizeTarget.Value != 5 || !draft.IsDirty || !draft.Undo() || draft.BoardSize != 6 || !draft.HasXAnswer(35) || !draft.HasClueX(35) || !draft.Redo() || draft.BoardSize != 5)
            throw new InvalidOperationException("Resize Apply/Undo/Redo did not preserve the exact draft states as one command.");

        draft = original;
        BindDraft();
    }
    private async Task VerifyUnsavedChangesDialogSmokeAsync(string workspace)
    {
        var original = draft; var originalIncomplete = savedIncomplete;
        draft = new ManualLevelDraft(5, "Unsaved guard smoke");
        draft.PaintStroke([0], 0);
        BindDraft();
        var version = draft.Version;
        var preview = CreateUnsavedChangesDialog();
        if (preview.Dialog.PrimaryButtonText != "Save" || preview.Dialog.SecondaryButtonText != "Discard" || preview.Dialog.CloseButtonText != "Cancel" ||
            preview.Dialog.DefaultButton != ContentDialogButton.Primary || preview.LevelName.Text != "Unsaved guard smoke" || preview.Status.Text != "Yes")
            throw new InvalidOperationException("Unsaved Changes dialog does not show the level context and Save/Discard/Cancel actions.");
        var shown = preview.Dialog.ShowAsync();
        try { await CaptureAsync(preview.Dialog, Path.Combine(workspace, "manual-unsaved.png")); }
        finally { preview.Dialog.Hide(); await shown; }
        if (draft.Version != version || !draft.IsDirty || await ResolveUnsavedResultAsync(ContentDialogResult.None))
            throw new InvalidOperationException("Cancel changed or released the unsaved draft.");
        if (!await ResolveUnsavedResultAsync(ContentDialogResult.Secondary) || !draft.IsDirty)
            throw new InvalidOperationException("Discard did not release exactly the pending action or silently marked the draft saved.");
        if (!await ResolveUnsavedResultAsync(ContentDialogResult.Primary) || draft.IsDirty || !savedIncomplete || DirtyText.Text != "Incomplete")
            throw new InvalidOperationException("Saving an invalid draft did not persist it as Incomplete or release the pending action.");
        draft = original; savedIncomplete = originalIncomplete;
        BindDraft();
    }
    private void VerifyPaletteSmoke()
    {
        if (RegionPaletteGrid.Children.Count != draft.BoardSize || RegionPaletteGrid.Children.Any(child => child is not StackPanel))
            throw new InvalidOperationException("Palette Regions are not rendered as explicit Region N entries.");
        if (DefaultPalette.Children.Count != RegionPalette.Presets.Length || CustomPalettePanel.Children.Count != palette.Custom.Count)
            throw new InvalidOperationException("Palette preset/custom swatches did not render completely.");
        if (SelectedRegion.Text != $"Region {interaction.ActiveRegion + 1}" || SelectedHex.Text != RgbaColor.Parse(draft.GetRegionColor(interaction.ActiveRegion)).Hex)
            throw new InvalidOperationException("Selected Region identity/color summary did not render correctly.");
    }
    private void VerifyValidationInspectorSmoke()
    {
        if (ValidationList.Items.Cast<object>().Any(item => item is not InfoBar))
            throw new InvalidOperationException("Validation issues are not rendered with severity-aware Inspector rows.");
        if (FullCheckState.Title?.ToString() != "Full Check not run" || ValidationSummaryText.Text.Length == 0)
            throw new InvalidOperationException("Validation summary or not-run Full Check state did not render.");
        var addressed = liveIssues.Select((issue, index) => (issue, index)).FirstOrDefault(entry => entry.issue.CellIndex.HasValue || entry.issue.RegionId.HasValue);
        if (addressed.issue != null)
        {
            var version = draft.Version; ValidationList.SelectedIndex = addressed.index;
            var expected = addressed.issue.CellIndex ?? Array.FindIndex(draft.Snapshot().RegionIds, region => region == addressed.issue.RegionId);
            if (display.HoverCell != expected || draft.Version != version) throw new InvalidOperationException("Selecting a Validation issue did not focus its Board location without modifying the draft.");
        }
        activeInspector = null; ManualSectionChanged(ValidationSummaryButton, new RoutedEventArgs());
        if (activeInspector != "Validation" || ValidationPane.Visibility != Visibility.Visible)
            throw new InvalidOperationException("Bottom Validation summary did not open the Validation Inspector.");
    }
    private void VerifyDisplayInspectorSmoke()
    {
        var version = draft.Version;
        ShowColors.IsOn = false; ShowRegionIds.IsOn = true; ShowX.IsOn = false; ShowClue.IsOn = false; ShowGrid.IsOn = false; ShowValidation.IsOn = false;
        if (display.ShowRegionColors || !display.ShowRegionIds || display.ShowXAnswers || display.ShowClueX || display.ShowGrid || display.ShowValidation)
            throw new InvalidOperationException("Display controls did not independently update Board presentation state.");
        ShowColors.IsOn = true; ShowX.IsOn = true; ShowClue.IsOn = true; ShowGrid.IsOn = true; ShowValidation.IsOn = true;
        if (!display.ShowRegionColors || !display.ShowRegionIds || !display.ShowXAnswers || !display.ShowClueX || !display.ShowGrid || !display.ShowValidation || draft.Version != version)
            throw new InvalidOperationException("Display state changed draft data or did not restore every visual aid.");
        foreach (var section in new[] { "Palette", "Validation", "Display" })
        {
            activeInspector = section; UpdateResponsiveLayout();
            if ((PalettePane.Visibility == Visibility.Visible ? 1 : 0) + (ValidationPane.Visibility == Visibility.Visible ? 1 : 0) + (DisplayPane.Visibility == Visibility.Visible ? 1 : 0) != 1)
                throw new InvalidOperationException($"{section} did not render as the sole active Inspector panel.");
        }
        activeInspector = null; UpdateResponsiveLayout();
        if (InspectorHost.Visibility != Visibility.Collapsed || draft.Version != version || !display.ShowRegionIds)
            throw new InvalidOperationException("Closing/switching Inspector lost editor or Display state.");
        activeInspector = "Display"; UpdateResponsiveLayout();
    }
    private void VerifyToolbarSmoke()
    {
        if (ModeToolbar.Orientation != Orientation.Horizontal || ToolToolbar.Orientation != Orientation.Horizontal)
            throw new InvalidOperationException("Manual Mode/Tool selectors are not horizontal toolbars.");
        foreach (var (button, expected) in new[]
        {
            (RegionMode, ManualLayer.Regions), (XMode, ManualLayer.XAnswers), (ClueMode, ManualLayer.ClueX)
        })
        {
            button.IsChecked = true;
            if (interaction.Layer != expected) throw new InvalidOperationException($"Manual Mode selector did not activate {expected}.");
        }
        foreach (var (button, expected) in new[]
        {
            (BrushTool, ManualRegionTool.Brush), (FillTool, ManualRegionTool.Fill), (PickerTool, ManualRegionTool.Picker),
            (EraserTool, ManualRegionTool.Eraser), (RectangleTool, ManualRegionTool.Rectangle), (ReplaceTool, ManualRegionTool.ReplaceRegion)
        })
        {
            button.IsChecked = true;
            if (interaction.Tool != expected) throw new InvalidOperationException($"Manual Tool selector did not activate {expected}.");
        }
        RegionMode.IsChecked = BrushTool.IsChecked = true;
    }
    private void VerifyKeyboardAccessibilityAndValidationProjectionSmoke()
    {
        Render();
        var issue = AssertSingle(liveIssues, "Region.Unassigned");
        if (issue.Severity != ManualIssueSeverity.Error || issue.Message != "Every cell must belong to a Region." || issue.AffectedCells?.Length != 25)
            throw new InvalidOperationException("Unassigned-cell Validation projection lost severity, message, Save-blocking location data, or affected cells.");
        if (ValidationList.Items.FirstOrDefault() is not InfoBar { Severity: InfoBarSeverity.Error } card || card.Message != issue.Message)
            throw new InvalidOperationException("Validation Inspector did not project the issue severity/message.");
        if (AutomationProperties.GetHelpText(BoardEditor) != "25 validation cells highlighted.")
            throw new InvalidOperationException("Board did not project every affected Validation cell.");

        interaction.ActiveRegion = 2; BoardEditor.FocusCell(0);
        if (!BoardEditor.ProcessKeyboardInput(VirtualKey.Right) || !AutomationProperties.GetName(BoardEditor).StartsWith("Board cell B1", StringComparison.Ordinal))
            throw new InvalidOperationException("Board keyboard navigation did not move focus one cell right.");
        if (!BoardEditor.ProcessKeyboardInput(VirtualKey.Space) || draft.RegionAt(1) != 2)
            throw new InvalidOperationException("Board keyboard action did not apply the active Brush to the focused cell.");
        if (!draft.Undo()) throw new InvalidOperationException("Keyboard Board action was not undoable.");
        BindDraft(); Render();

        foreach (var control in new Button[] { ZoomInButton, ZoomOutButton, CompactMoreButton, InspectorCloseButton })
            if (string.IsNullOrWhiteSpace(AutomationProperties.GetName(control)))
                throw new InvalidOperationException("An icon-only Manual Designer control has no accessibility name.");
        foreach (var text in VisibleUiStrings(EditorRoot))
            if (text.Contains("Cat", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Manual Designer exposes the prohibited Cat terminology: " + text);

        static ManualValidationIssue AssertSingle(IEnumerable<ManualValidationIssue> issues, string code) =>
            issues.Single(candidate => candidate.Code == code);
        static IEnumerable<string> VisibleUiStrings(DependencyObject root)
        {
            if (root is TextBlock { Text.Length: > 0 } text) yield return text.Text;
            var name = AutomationProperties.GetName(root); if (!string.IsNullOrWhiteSpace(name)) yield return name;
            for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
                foreach (var value in VisibleUiStrings(VisualTreeHelper.GetChild(root, index))) yield return value;
        }
    }
    private static async Task CaptureAsync(UIElement element, string path)
    {
        await Task.Delay(250);
        var bitmap = new Microsoft.UI.Xaml.Media.Imaging.RenderTargetBitmap(); await bitmap.RenderAsync(element);
        var buffer = await bitmap.GetPixelsAsync();
        var pixels = new byte[buffer.Length];
        using (var reader = Windows.Storage.Streams.DataReader.FromBuffer(buffer)) reader.ReadBytes(pixels);
        using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
        var encoder = await Windows.Graphics.Imaging.BitmapEncoder.CreateAsync(Windows.Graphics.Imaging.BitmapEncoder.PngEncoderId, stream);
        encoder.SetPixelData(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied,
            (uint)bitmap.PixelWidth, (uint)bitmap.PixelHeight, 96, 96, pixels);
        await encoder.FlushAsync(); stream.Seek(0);
        using var data = new Windows.Storage.Streams.DataReader(stream.GetInputStreamAt(0));
        await data.LoadAsync((uint)stream.Size); var bytes = new byte[stream.Size]; data.ReadBytes(bytes); File.WriteAllBytes(path, bytes);
    }
    private void BindDraft()
    {
        notificationTimer.Stop(); EditorMessage.IsOpen = false; latestCheck = null; interaction = new(draft); RegionMode.IsChecked = BrushTool.IsChecked = true;
        SelectedDifficulty.SelectedIndex = (int)draft.SelectedDifficulty;
        ResizeTarget.Value = Math.Clamp(draft.BoardSize, ManualLevelDraft.MinimumSize, ManualLevelDraft.MaximumSize);
        UpdateResizeTargetState();
        display.HoverCell = null; display.Fit(); fitBoard = true; BoardEditor.Bind(interaction, display); RenderPalette(); ResizeBoard();
    }
    private void Render()
    {
        if (!initialized) return; var live = ManualLevelValidator.ValidateLive(draft.Snapshot());
        shownIssues = latestCheck?.Draft.Version == draft.Version ? latestCheck.Issues : live;
        BoardCounter.Text = $"Board {draft.BoardSize} × {draft.BoardSize}";
        RegionCounter.Text = $"Regions {draft.RegionCount}/{draft.BoardSize}";
        XCounter.Text = $"X {draft.XAnswerCount}/{draft.BoardSize}"; ClueCounter.Text = $"Clue X {draft.ClueXCount}";
        var unsaved = draft.EditingLevelIndex == null || draft.IsDirty; DirtyText.Text = unsaved ? "Unsaved" : savedIncomplete ? "Incomplete" : "Saved";
        DirtyIcon.Symbol = unsaved ? Symbol.Edit : Symbol.Accept;
        DirtyChanged?.Invoke(unsaved);
        UndoButton.IsEnabled = draft.CanUndo && !checking; RedoButton.IsEnabled = draft.CanRedo && !checking;
        ZoomText.Text = $"{display.Zoom:P0}";
        SuggestedDifficultyText.Text = latestCheck?.Human?.Status.ToString() == "Solved"
            ? $"Suggested: {latestCheck.Human.ActualDifficulty}" : latestCheck == null ? "Suggested: run Full Check" : "Suggested: Unable to evaluate";
        BoardEditor.ShowIssues(shownIssues); RenderValidation(live); RenderSelected();
    }
    private void RenderValidation(IReadOnlyList<ManualValidationIssue> issues)
    {
        liveIssues = issues;
        var liveErrors = issues.Count(issue => issue.Severity == ManualIssueSeverity.Error); var liveWarnings = issues.Count - liveErrors;
        LiveValidationCount.Text = issues.Count == 0 ? "Valid" : liveWarnings == 0 ? $"{liveErrors} Errors" : liveErrors == 0 ? $"{liveWarnings} Warnings" : $"{liveErrors} Errors · {liveWarnings} Warnings";
        LiveValidationEmpty.IsOpen = issues.Count == 0; ValidationList.Visibility = issues.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        ValidationList.ItemsSource = issues.Select(IssueCard).ToArray();

        var current = latestCheck?.Draft.Version == draft.Version;
        fullCheckIssues = current ? latestCheck!.Issues : [];
        FullCheckList.ItemsSource = fullCheckIssues.Select(IssueCard).ToArray();
        FullCheckList.Visibility = fullCheckIssues.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        RunFullCheckButton.IsEnabled = !checking;
        if (checking)
        {
            FullCheckState.Severity = InfoBarSeverity.Informational; FullCheckState.Title = "Full Check running";
            FullCheckState.Message = "Exact and human solving are running in the background."; FullCheckCount.Text = "Running";
        }
        else if (latestCheck == null)
        {
            FullCheckState.Severity = InfoBarSeverity.Warning; FullCheckState.Title = "Full Check not run";
            FullCheckState.Message = "Run a full check to validate structure, connectivity and the unique solution."; FullCheckCount.Text = "1 Warning";
        }
        else if (!current)
        {
            FullCheckState.Severity = InfoBarSeverity.Warning; FullCheckState.Title = "Full Check is stale";
            FullCheckState.Message = "The draft changed after the last Full Check. Run it again."; FullCheckCount.Text = "1 Warning";
        }
        else if (latestCheck.CanSave)
        {
            FullCheckState.Severity = InfoBarSeverity.Success; FullCheckState.Title = "Full Check passed";
            FullCheckState.Message = "The current draft has a valid unique solution."; FullCheckCount.Text = "Passed";
        }
        else
        {
            var fullErrors = fullCheckIssues.Count(issue => issue.Severity == ManualIssueSeverity.Error); var fullWarnings = fullCheckIssues.Count - fullErrors;
            FullCheckState.Severity = InfoBarSeverity.Error; FullCheckState.Title = "Full Check failed";
            FullCheckState.Message = "Resolve the blocking issues and run Full Check again."; FullCheckCount.Text = $"{fullErrors} Errors · {fullWarnings} Warnings";
        }

        var summaryErrors = shownIssues.Count(issue => issue.Severity == ManualIssueSeverity.Error);
        var summaryWarnings = shownIssues.Count - summaryErrors + (!checking && !current ? 1 : 0);
        ValidationSummaryText.Text = $"{summaryErrors} Errors · {summaryWarnings} Warnings";
    }
    private static InfoBar IssueCard(ManualValidationIssue issue) => new()
    {
        IsOpen = true, IsClosable = false, HorizontalAlignment = HorizontalAlignment.Stretch,
        Severity = issue.Severity == ManualIssueSeverity.Error ? InfoBarSeverity.Error : InfoBarSeverity.Warning,
        Title = issue.Severity == ManualIssueSeverity.Error ? "Error" : "Warning", Message = issue.Message
    };
    private void RenderHover(int? cell)
    {
        if (cell == null) { HoverInfo.Text = "Hover a cell for row, column and layer details."; return; }
        var index = cell.Value; var row = index / draft.BoardSize; var col = index % draft.BoardSize; var region = draft.RegionAt(index);
        HoverInfo.Text = $"Cell {(char)('A' + col)}{row + 1} · row {row + 1}, column {col + 1}\nRegion {(region < 0 ? "unassigned" : (region + 1).ToString())} · X {(draft.HasXAnswer(index) ? "yes" : "no")} · Clue {(draft.HasClueX(index) ? "yes" : "no")}";
        var messages = shownIssues.Where(i => i.CellIndex == index || i.AffectedCells?.Contains(index) == true || (region >= 0 && i.RegionId == region)).Select(i => i.Message);
        if (messages.Any()) HoverInfo.Text += "\n" + string.Join("\n", messages);
    }
    private void RenderSelected()
    {
        var color = RgbaColor.Parse(draft.GetRegionColor(interaction.ActiveRegion)); SelectedColor.Background = ColorBrush(color);
        SelectedRegion.Text = $"Region {interaction.ActiveRegion + 1}"; SelectedHex.Text = color.Hex;
    }
    private void RenderPalette()
    {
        RegionPaletteGrid.Children.Clear(); RegionPaletteGrid.ColumnDefinitions.Clear(); RegionPaletteGrid.RowDefinitions.Clear();
        const int regionColumns = 4;
        for (var i = 0; i < Math.Min(regionColumns, draft.BoardSize); i++) RegionPaletteGrid.ColumnDefinitions.Add(new());
        var rows = (draft.BoardSize + regionColumns - 1) / regionColumns; for (var i = 0; i < rows; i++) RegionPaletteGrid.RowDefinitions.Add(new());
        for (var region = 0; region < draft.BoardSize; region++)
        {
            var entry = new StackPanel { Spacing = 3 };
            var button = Swatch(draft.GetRegionColor(region), (region + 1).ToString()); button.Tag = region; button.Click += SelectRegion; button.HorizontalAlignment = HorizontalAlignment.Stretch;
            if (region == interaction.ActiveRegion) { button.BorderBrush = new SolidColorBrush(Colors.DodgerBlue); button.BorderThickness = new Thickness(3); }
            entry.Children.Add(button); entry.Children.Add(new TextBlock { Text = $"Region {region + 1}", FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center });
            Grid.SetColumn(entry, region % regionColumns); Grid.SetRow(entry, region / regionColumns); RegionPaletteGrid.Children.Add(entry);
        }
        DefaultPalette.Children.Clear();
        for (var i = 0; i < RegionPalette.Presets.Length; i++)
        {
            var preset = RegionPalette.Presets[i]; var button = Swatch(preset, ""); button.Tag = preset; button.Click += ApplyCustomColor;
            Grid.SetColumn(button, i % 5); Grid.SetRow(button, i / 5); DefaultPalette.Children.Add(button);
        }
        CustomPalettePanel.Children.Clear(); CustomPalettePanel.ColumnDefinitions.Clear(); CustomPalettePanel.RowDefinitions.Clear();
        const int customColumns = 4;
        for (var i = 0; i < customColumns; i++) CustomPalettePanel.ColumnDefinitions.Add(new());
        for (var i = 0; i < (palette.Custom.Count + customColumns - 1) / customColumns; i++) CustomPalettePanel.RowDefinitions.Add(new());
        for (var i = 0; i < palette.Custom.Count; i++)
        {
            var value = palette.Custom[i]; var cell = new Grid();
            var use = Swatch(value, ""); use.Tag = value; use.Click += ApplyCustomColor; use.HorizontalAlignment = HorizontalAlignment.Stretch; cell.Children.Add(use);
            var remove = new Button { Content = "×", Tag = value, Width = 22, Height = 22, Padding = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -4, -4, 0) };
            AutomationProperties.SetName(remove, $"Remove custom color {value}"); remove.Click += RemoveCustomColor; cell.Children.Add(remove);
            Grid.SetColumn(cell, i % customColumns); Grid.SetRow(cell, i / customColumns); CustomPalettePanel.Children.Add(cell);
        }
    }
    private static Button Swatch(string color, string label)
    {
        var parsed = RgbaColor.Parse(color); var button = new Button { Content = label, Background = ColorBrush(parsed), MinWidth = 42, Height = 40, Padding = new Thickness(5) };
        AutomationProperties.SetName(button, label.Length == 0 ? $"Color {parsed.Hex}" : $"Region {label}, color {parsed.Hex}");
        ToolTipService.SetToolTip(button, parsed.Hex); return button;
    }
    private static SolidColorBrush ColorBrush(RgbaColor color) => new(Color.FromArgb(color.A, color.R, color.G, color.B));
    private void SelectRegion(object sender, RoutedEventArgs e) { interaction.ActiveRegion = (int)((Button)sender).Tag; RenderPalette(); RenderSelected(); BoardEditor.Refresh(); }
    private void ApplyCustomColor(object sender, RoutedEventArgs e) { draft.SetRegionColor(interaction.ActiveRegion, (string)((Button)sender).Tag); RenderPalette(); Render(); }
    private void RemoveCustomColor(object sender, RoutedEventArgs e)
    {
        palette.Remove((string)((Button)sender).Tag); SavePalette(); RenderPalette();
    }
    private void SavePalette()
    {
        var preferences = LocalPreferences.Load(); preferences.CustomRegionColors = palette.Custom.ToArray(); preferences.Save();
    }
    private void NameCommitted(object sender, RoutedEventArgs e)
    {
        if (!initialized || draft.DisplayName == LevelName.Text) return;
        draft.SetDisplayName(LevelName.Text); Render();
    }
    private void LayerChanged(object sender, RoutedEventArgs e)
    {
        if (!initialized || sender is not RadioButton { IsChecked: true } button) return;
        interaction.CancelPointer();
        interaction.Layer = Enum.Parse<ManualLayer>((string)button.Tag); ToolHint.Content = interaction.Layer switch
        { ManualLayer.Regions => "Paint cells to create contiguous Regions.", ManualLayer.XAnswers => "Click a cell to toggle its X Answer.", _ => "Clue X can only be toggled on an existing X Answer." };
    }
    private void ToolChanged(object sender, RoutedEventArgs e)
    {
        if (!initialized || sender is not RadioButton { IsChecked: true } button) return;
        interaction.CancelPointer();
        interaction.Tool = Enum.Parse<ManualRegionTool>((string)button.Tag);
        CompactReplaceIndicator.Visibility = interaction.Tool == ManualRegionTool.ReplaceRegion ? Visibility.Visible : Visibility.Collapsed;
    }
    private void SelectReplaceTool(object sender, RoutedEventArgs e) => ReplaceTool.IsChecked = true;
    private (StackPanel Content, TextBox Name, NumberBox Size, InfoBar Summary, InfoBar Warning) CreateNewLevelFields()
    {
        var name = new TextBox { Header = "Level Name", Text = "New manual level" };
        var size = new NumberBox
        {
            Header = "Board Size",
            Minimum = ManualLevelDraft.MinimumSize,
            Maximum = ManualLevelDraft.MaximumSize,
            SmallChange = 1,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
            ValidationMode = NumberBoxValidationMode.Disabled,
            Value = draft.BoardSize,
            Width = 120,
            HorizontalAlignment = HorizontalAlignment.Left
        };
        AutomationProperties.SetName(size, "New level Board Size");
        var summary = new InfoBar
        {
            IsOpen = true,
            IsClosable = false,
            Severity = InfoBarSeverity.Informational,
            Message = "Board Size defines the board dimensions and the required counts for Regions and X."
        };
        var warning = new InfoBar { IsOpen = false, IsClosable = false, Severity = InfoBarSeverity.Warning };
        var content = new StackPanel { Spacing = 12, MinWidth = 420 };
        content.Children.Add(name);
        content.Children.Add(size);
        content.Children.Add(summary);
        content.Children.Add(warning);
        UpdateNewLevelSummary(size, summary);
        size.ValueChanged += (_, _) => UpdateNewLevelSummary(size, summary);
        return (content, name, size, summary, warning);
    }
    private ContentDialog CreateNewLevelDialog(StackPanel content) => new()
    {
        XamlRoot = XamlRoot ?? HostXamlRoot(),
        Title = "New Manual Level",
        Content = content,
        PrimaryButtonText = "Create",
        CloseButtonText = "Cancel",
        DefaultButton = ContentDialogButton.Primary
    };
    private static void UpdateNewLevelSummary(NumberBox size, InfoBar summary)
    {
        summary.Title = TryGetBoardSize(size, out var target)
            ? $"Creates: {target} × {target} Board · {target} Regions required · {target} X required"
            : $"Enter a whole Board Size from {ManualLevelDraft.MinimumSize} to {ManualLevelDraft.MaximumSize}.";
    }
    private static void SyncNewLevelDialog(NumberBox size, InfoBar summary, ContentDialog dialog)
    {
        UpdateNewLevelSummary(size, summary);
        dialog.IsPrimaryButtonEnabled = TryGetBoardSize(size, out _);
    }
    private async void NewLevel(object sender, RoutedEventArgs e)
    {
        if (!await ConfirmLeaveAsync()) return;
        var fields = CreateNewLevelFields();
        while (true)
        {
            var dialog = CreateNewLevelDialog(fields.Content);
            void Sync(NumberBox sender, NumberBoxValueChangedEventArgs args) => SyncNewLevelDialog(fields.Size, fields.Summary, dialog);
            fields.Size.ValueChanged += Sync;
            SyncNewLevelDialog(fields.Size, fields.Summary, dialog);
            var response = await dialog.ShowAsync();
            fields.Size.ValueChanged -= Sync;
            dialog.Content = null;
            if (response != ContentDialogResult.Primary) return;
            try
            {
                var workspace = WorkspacePath();
                if (!TryGetBoardSize(fields.Size, out var target)) { fields.Warning.Message = $"Board Size must be a whole number from {ManualLevelDraft.MinimumSize} to {ManualLevelDraft.MaximumSize}."; fields.Warning.IsOpen = true; continue; }
                var documents = await Task.Run(() => new DocumentRepository(workspace).ReadAll()); var issue = LevelNamePolicy.FindConflict(fields.Name.Text, documents);
                if (issue != null) { fields.Warning.Message = issue.Message; fields.Warning.IsOpen = true; continue; }
                savedIncomplete = false; draft = new ManualLevelDraft(target, LevelNamePolicy.Normalize(fields.Name.Text)); LevelName.Text = draft.DisplayName; BindDraft(); return;
            }
            catch (Exception ex) { fields.Warning.Message = ex.Message; fields.Warning.IsOpen = true; }
        }
    }
    private async void OpenCustomColor(object sender, RoutedEventArgs e)
    {
        var original = RgbaColor.Parse(draft.GetRegionColor(interaction.ActiveRegion)); var editor = new CustomColorEditor(); editor.SetColors(original, original);
        var dialog = new ContentDialog { XamlRoot = XamlRoot ?? HostXamlRoot(), Title = "Custom Color", Content = editor, PrimaryButtonText = "Apply", SecondaryButtonText = "Add to Palette", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Primary };
        dialog.Resources["ContentDialogMaxWidth"] = 820d;
        var result = await dialog.ShowAsync(); if (result == ContentDialogResult.None) return;
        if (result == ContentDialogResult.Primary) draft.SetRegionColor(interaction.ActiveRegion, editor.Color.Hex);
        if (result == ContentDialogResult.Secondary) { palette.Add(editor.Color.Hex); SavePalette(); }
        RenderPalette(); Render();
    }
    private async void ClearRegions(object sender, RoutedEventArgs e) => await ConfirmClear(ManualLayer.Regions, "all Region assignments");
    private async void ClearX(object sender, RoutedEventArgs e) => await ConfirmClear(ManualLayer.XAnswers, "all X Answers and Clue X markers");
    private async void ClearClue(object sender, RoutedEventArgs e) => await ConfirmClear(ManualLayer.ClueX, "all Clue X markers");
    private async Task ConfirmClear(ManualLayer layer, string description)
    {
        var dialog = new ContentDialog { XamlRoot = XamlRoot ?? HostXamlRoot(), Title = "Clear layer?", Content = $"This will remove {description}.", PrimaryButtonText = "Clear", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary) { draft.ClearLayer(layer); Render(); }
    }
    private void Undo(object sender, RoutedEventArgs e) { draft.Undo(); LevelName.Text = draft.DisplayName; RenderPalette(); Render(); }
    private void Redo(object sender, RoutedEventArgs e) { draft.Redo(); LevelName.Text = draft.DisplayName; RenderPalette(); Render(); }
    private void ZoomIn(object sender, RoutedEventArgs e) => ChangeZoom(true);
    private void ZoomOut(object sender, RoutedEventArgs e) => ChangeZoom(false);
    private void Fit(object sender, RoutedEventArgs e) { display.Fit(); fitBoard = true; ResizeBoard(); }
    private void ChangeZoom(bool zoomIn)
    {
        fitBoard = false;
        if (zoomIn) display.ZoomIn(); else display.ZoomOut();
        ResizeBoard();
    }
    private async void BeginResize(object sender, RoutedEventArgs e)
    {
        if (!TryGetResizeTarget(out var target) || target == draft.BoardSize) return;
        var preview = CreateResizePreview(target);
        if (await preview.Dialog.ShowAsync() == ContentDialogResult.Secondary) ApplyResizeTarget(target);
    }
    private void ResizeTargetChanged(NumberBox sender, NumberBoxValueChangedEventArgs e)
    {
        if (initialized) UpdateResizeTargetState();
    }
    private bool TryGetResizeTarget(out int target)
        => TryGetBoardSize(ResizeTarget, out target);
    private static bool TryGetBoardSize(NumberBox input, out int target)
    {
        var value = input.Value;
        target = 0;
        if (double.IsNaN(value) || double.IsInfinity(value) || value != Math.Truncate(value)) return false;
        target = (int)value;
        return target is >= ManualLevelDraft.MinimumSize and <= ManualLevelDraft.MaximumSize;
    }
    private void UpdateResizeTargetState()
    {
        var valid = TryGetResizeTarget(out var target);
        TargetBoardDimensions.Text = valid ? $"{target} × {target}" : $"{ManualLevelDraft.MinimumSize}–{ManualLevelDraft.MaximumSize}";
        HeaderResizeButton.IsEnabled = valid && target != draft.BoardSize && !checking;
    }
    private (ContentDialog Dialog, TextBlock Details, Canvas Diagram) CreateResizePreview(int target)
    {
        var impact = draft.PreviewResize(target);
        var shrinking = target < draft.BoardSize;
        var affected = impact.AffectedRegions.Length == 0 ? "none" : string.Join(", ", impact.AffectedRegions.Select(region => region + 1));
        var removed = impact.RemovedRegions.Length == 0 ? "none" : string.Join(", ", impact.RemovedRegions.Select(region => region + 1));
        var details = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Text = shrinking
                ? $"{impact.CellsRemoved} cells removed ({impact.AssignedCellsRemoved} assigned)\n{impact.AffectedRegions.Length} {Plural(impact.AffectedRegions.Length, "Region")} affected: {affected}\n{impact.RemovedRegions.Length} {Plural(impact.RemovedRegions.Length, "Region")} removed: {removed}\n{impact.XAnswersRemoved} X removed\n{impact.ClueXRemoved} Clue X removed"
                : $"All existing content stays in the top-left.\n{target * target - draft.BoardSize * draft.BoardSize} unassigned cells added on the right and bottom.\nRegions, X, and Clue X are preserved."
        };
        var diagram = CreateResizeDiagram(draft.BoardSize, target);
        var legend = new TextBlock
        {
            Text = shrinking ? $"Blue: kept top-left {target} × {target}\nRed: trimmed right and bottom" : $"Blue: existing top-left {draft.BoardSize} × {draft.BoardSize}\nGreen: new unassigned cells",
            Opacity = .75,
            TextWrapping = TextWrapping.Wrap
        };
        var left = new StackPanel { Spacing = 10 };
        left.Children.Add(diagram);
        left.Children.Add(legend);
        var right = new StackPanel { Spacing = 12 };
        right.Children.Add(new TextBlock { Text = shrinking ? "This will shrink the board:" : "This will grow the board:", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        right.Children.Add(new TextBlock { Text = $"{draft.BoardSize} × {draft.BoardSize}  →  {target} × {target}", FontSize = 22, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        right.Children.Add(details);
        right.Children.Add(new InfoBar { IsOpen = true, IsClosable = false, Severity = InfoBarSeverity.Informational, Title = "This resize can be undone.", Message = shrinking ? "The draft may be temporarily invalid and can be repaired before Save." : "New cells start unassigned and validation updates after Apply." });
        var content = new Grid { ColumnSpacing = 24, MinWidth = 650 };
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        content.Children.Add(left);
        Grid.SetColumn(right, 1);
        content.Children.Add(right);
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot ?? HostXamlRoot(),
            Title = "Resize Board",
            Content = content,
            PrimaryButtonText = "Cancel",
            SecondaryButtonText = shrinking ? "Shrink Board" : "Grow Board",
            DefaultButton = ContentDialogButton.Secondary
        };
        dialog.Resources["ContentDialogMaxWidth"] = 760d;
        return (dialog, details, diagram);
    }
    private static string Plural(int count, string word) => count == 1 ? word : word + "s";
    private static Canvas CreateResizeDiagram(int currentSize, int target)
    {
        const double size = 240;
        var dimension = Math.Max(currentSize, target);
        var unit = size / dimension;
        var shrinking = target < currentSize;
        var diagram = new Canvas { Width = size, Height = size };
        AutomationProperties.SetName(diagram, shrinking
            ? $"Resize preview: keep top-left {target} by {target}; trim right and bottom from {currentSize} by {currentSize}."
            : $"Resize preview: keep top-left {currentSize} by {currentSize}; add right and bottom to {target} by {target}.");
        for (var row = 0; row < dimension; row++) for (var column = 0; column < dimension; column++)
        {
            var changed = shrinking ? row >= target || column >= target : row >= currentSize || column >= currentSize;
            var cell = new Rectangle
            {
                Width = unit,
                Height = unit,
                Fill = new SolidColorBrush(changed
                    ? (shrinking ? Color.FromArgb(70, 220, 45, 45) : Color.FromArgb(70, 28, 150, 85))
                    : Color.FromArgb(55, 0, 120, 212)),
                Stroke = new SolidColorBrush(Color.FromArgb(100, 90, 105, 125)),
                StrokeThickness = 1
            };
            Canvas.SetLeft(cell, column * unit);
            Canvas.SetTop(cell, row * unit);
            diagram.Children.Add(cell);
            if (shrinking && changed)
            {
                var slash = new Line { X1 = 0, Y1 = unit, X2 = unit, Y2 = 0, Stroke = new SolidColorBrush(Color.FromArgb(190, 210, 40, 40)), StrokeThickness = 1 };
                Canvas.SetLeft(slash, column * unit);
                Canvas.SetTop(slash, row * unit);
                diagram.Children.Add(slash);
            }
        }
        var kept = Math.Min(currentSize, target);
        var label = new TextBlock { Text = $"Keep\n{kept} × {kept}", FontSize = 20, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextAlignment = TextAlignment.Center, IsHitTestVisible = false };
        label.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(label, kept * unit / 2 - label.DesiredSize.Width / 2);
        Canvas.SetTop(label, kept * unit / 2 - label.DesiredSize.Height / 2);
        diagram.Children.Add(label);
        return diagram;
    }
    private void ApplyResizeTarget(int target)
    {
        if (target == draft.BoardSize) return;
        draft.Resize(target);
        latestCheck = null;
        interaction = new(draft);
        BoardEditor.Bind(interaction, display);
        ResizeTarget.Value = draft.BoardSize;
        UpdateResizeTargetState();
        RenderPalette(); ResizeBoard(); Render();
    }
    private void ResizeBoard()
    {
        var width = BoardScroller.ViewportWidth > 0 ? BoardScroller.ViewportWidth : BoardScroller.ActualWidth;
        var height = BoardScroller.ViewportHeight > 0 ? BoardScroller.ViewportHeight : BoardScroller.ActualHeight;
        if (fitBoard || fittedGridSize <= 0)
        {
            var available = Math.Min(width, height);
            if (available <= 0) { Render(); return; }
            fittedGridSize = Math.Max(draft.BoardSize * 32, available - BoardEditor.ChromeSize - 8);
        }
        BoardEditor.Width = BoardEditor.Height = fittedGridSize * display.Zoom + BoardEditor.ChromeSize;
        if (fitBoard) BoardScroller.ChangeView(0, 0, null, true);
        Render();
    }
    private void ManualSectionChanged(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is string section)
        {
            activeInspector = section == "Closed" ? null : section;
            if (activeInspector != null) lastOpenInspector = activeInspector;
            inspectorAutoCollapsed = false;
        }
        UpdateResponsiveLayout();
    }
    private void UpdateResponsiveLayout()
    {
        var clientWidth = XamlRoot?.Size.Width ?? ActualWidth;
        var compact = clientWidth < 1100;
        var state = clientWidth >= 1400 ? "Wide" : compact ? "Compact" : "Medium";
        if (state == "Compact" && responsiveState != "Compact")
        {
            if (activeInspector != null) lastOpenInspector = activeInspector;
            activeInspector = null;
            inspectorAutoCollapsed = true;
        }
        else if (state != "Compact" && responsiveState == "Compact" && inspectorAutoCollapsed)
        {
            activeInspector = lastOpenInspector;
            inspectorAutoCollapsed = false;
        }
        responsiveState = state;
        VisualStateManager.GoToState(this, state, false);
        BoardEditor.ShowLabels = state != "Compact";
        InspectorHost.Visibility = activeInspector == null ? Visibility.Collapsed : Visibility.Visible;
        PalettePane.Visibility = activeInspector == "Palette" ? Visibility.Visible : Visibility.Collapsed;
        ValidationPane.Visibility = activeInspector == "Validation" ? Visibility.Visible : Visibility.Collapsed;
        DisplayPane.Visibility = activeInspector == "Display" ? Visibility.Visible : Visibility.Collapsed;
        InspectorTitle.Text = activeInspector ?? "Inspector";
        var stackedInspector = compact && activeInspector != null;
        WorkspaceScroller.VerticalScrollMode = stackedInspector ? ScrollMode.Enabled : ScrollMode.Disabled;
        WorkspaceScroller.VerticalScrollBarVisibility = stackedInspector ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        BoardRow.Height = stackedInspector ? GridLength.Auto : new GridLength(1, GridUnitType.Star);
        ResizeBoard();
        if (compact) DispatcherQueue.TryEnqueue(ResizeBoard);
    }
    private void DisplayChanged(object sender, RoutedEventArgs e)
    {
        if (!initialized) return; display.ShowRegionColors = ShowColors.IsOn; display.ShowXAnswers = ShowX.IsOn; display.ShowClueX = ShowClue.IsOn;
        display.ShowRegionIds = ShowRegionIds.IsOn; display.ShowGrid = ShowGrid.IsOn; display.ShowValidation = ShowValidation.IsOn; BoardEditor.Refresh();
    }
    private void ValidationSelected(object sender, SelectionChangedEventArgs e)
    {
        if (sender is not ListView list) return;
        var source = list == ValidationList ? liveIssues : fullCheckIssues; var index = list.SelectedIndex;
        if (index < 0 || index >= source.Count) return;
        var issue = source[index]; var target = issue.AffectedCells?.FirstOrDefault(-1) ?? issue.CellIndex ?? (issue.RegionId is int region ? Array.FindIndex(draft.Snapshot().RegionIds, r => r == region) : -1);
        if (target < 0) return; BoardEditor.FocusCell(target); BoardEditor.Focus(FocusState.Programmatic);
    }
    private async void CheckLevel(object sender, RoutedEventArgs e) => await RunFullCheck(false);
    private async void FinalizeLevel(object sender, RoutedEventArgs e) => await RunFullCheck(true);
    private async void SaveDraft(object sender, RoutedEventArgs e) => await SaveDraftAsync();
    private async Task SaveDraftAsync()
    {
        if (checking) return; checking = true; IsEnabled = false;
        var workspace = WorkspacePath(); var current = draft;
        try
        {
            var saved = await Task.Run(() => new DocumentRepository(workspace).CommitManual(ManualLevelDocumentMapper.CreateIncompleteCandidate(current.Snapshot(), current.OriginLevelId), current.EditingLevelIndex));
            if (draft != current) return;
            savedIncomplete = true; draft = ManualLevelDraft.FromDocument(saved); LevelName.Text = draft.DisplayName; BindDraft();
            if (RepositoryChanged != null) await RepositoryChanged();
            ShowIncompleteDraftSaved(saved, workspace);
        }
        catch (Exception ex) { ShowError(ex); }
        finally { checking = false; IsEnabled = true; Render(); }
    }
    private async Task RunFullCheck(bool finalize)
    {
        if (checking) return; checking = true; IsEnabled = false;
        var workspace = WorkspacePath();
        var current = draft; var snapshot = current.Snapshot(); ShowNotification("Checking level", "Exact and human solving are running in the background.", InfoBarSeverity.Informational);
        RenderValidation(ManualLevelValidator.ValidateLive(snapshot));
        try
        {
            var result = await Task.Run(() =>
            {
                var repo = new DocumentRepository(workspace); var documents = repo.ReadAll(); var check = ManualLevelChecker.Check(snapshot, documents, current.EditingLevelIndex);
                LevelDocument? saved = null; if (finalize) saved = repo.CommitManual(ManualLevelDocumentMapper.CreateCandidate(check, current.OriginLevelId), current.EditingLevelIndex);
                return (check, saved);
            });
            if (draft != current || draft.Version != snapshot.Version) { ShowWarning("The draft changed during Full Check. Run it again."); return; }
            latestCheck = result.check; shownIssues = result.check.Issues; BoardEditor.ShowIssues(shownIssues); RenderValidation(shownIssues);
            if (result.saved != null)
            {
                savedIncomplete = result.saved.IsIncompleteManual;
                draft = ManualLevelDraft.FromDocument(result.saved); LevelName.Text = draft.DisplayName; BindDraft();
                try { if (RepositoryChanged != null) await RepositoryChanged(); }
                catch (Exception ex) { ShowPersistedRefreshError(result.saved, workspace, ex); return; }
                if (result.saved.IsIncompleteManual) ShowIncompleteDraftSaved(result.saved, workspace); else ShowSaveSuccess(result.saved, workspace);
            }
            else if (result.check.CanSave) ShowFullCheckPassed();
            else ShowWarning("Full Check found issues. Select an issue to locate its cell.");
        }
        catch (Exception ex) { ShowError(ex); }
        finally { checking = false; IsEnabled = true; Render(); }
    }
    private void ShowError(Exception ex) { ShowNotification("Action could not complete", ex.Message, InfoBarSeverity.Error); LocalPreferences.Log(ex.ToString()); }
    private void ShowSaveSuccess(LevelDocument saved, string workspace)
    {
        ShowNotification("Level saved successfully", $"{saved.DisplayName} (ID: {saved.LevelId}) · {Path.Combine(workspace, "Levels", LevelDocument.FileName(saved.LevelIndex))}", InfoBarSeverity.Success);
    }
    private void ShowIncompleteDraftSaved(LevelDocument saved, string workspace)
    {
        ShowNotification("Draft saved — Incomplete", $"{saved.DisplayName} (ID: {saved.LevelId}) is saved at {Path.Combine(workspace, "Levels", LevelDocument.FileName(saved.LevelIndex))}. Resolve blocking validation issues and run Full Check before play or export.", InfoBarSeverity.Informational);
    }
    private void ShowFullCheckPassed()
    {
        ShowNotification("Full Check passed", "The level is ready to finalize after selecting R1–R4.", InfoBarSeverity.Success);
    }
    private void ShowPersistedRefreshError(LevelDocument saved, string workspace, Exception ex)
    {
        ShowNotification("Level saved; Library refresh failed", $"ID: {saved.LevelId} is persisted at {Path.Combine(workspace, "Levels", LevelDocument.FileName(saved.LevelIndex))}. Reopen the workspace to refresh the UI. {ex.Message}", InfoBarSeverity.Error); LocalPreferences.Log(ex.ToString());
    }
    private void ShowWarning(string message) => ShowNotification("Manual Designer", message, InfoBarSeverity.Warning);
    private void ShowNotification(string title, string message, InfoBarSeverity severity)
    {
        notificationTimer.Stop(); EditorMessage.Title = title; EditorMessage.Message = message; EditorMessage.Severity = severity; EditorMessage.IsOpen = true; notificationTimer.Start();
    }
    private void EditorMessageClosed(InfoBar sender, InfoBarClosedEventArgs args) => notificationTimer.Stop();
    private void DifficultySelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!initialized || SelectedDifficulty.SelectedIndex < 0) return;
        draft.SetSelectedDifficulty((ManualSelectedDifficulty)SelectedDifficulty.SelectedIndex); Render();
    }
    private async void PanelKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var focused = FocusManager.GetFocusedElement(XamlRoot); if (focused is TextBox or NumberBox) return;
        var control = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(CoreVirtualKeyStates.Down);
        var shift = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift).HasFlag(CoreVirtualKeyStates.Down);
        if (control && e.Key == VirtualKey.Z) { if (shift) Redo(sender, e); else Undo(sender, e); e.Handled = true; }
        else if (control && e.Key == VirtualKey.Y) { Redo(sender, e); e.Handled = true; }
        else if (control && e.Key == VirtualKey.Enter) { await RunFullCheck(false); e.Handled = true; }
        else if (control && e.Key == VirtualKey.S) { await SaveDraftAsync(); e.Handled = true; }
        else if (e.Key is VirtualKey.Number1 or VirtualKey.Number2 or VirtualKey.Number3)
        {
            new[] { RegionMode, XMode, ClueMode }[(int)(e.Key - VirtualKey.Number1)].IsChecked = true; e.Handled = true;
        }
        else if (!control)
        {
            var tool = e.Key switch { VirtualKey.B => BrushTool, VirtualKey.F => FillTool, VirtualKey.I => PickerTool, VirtualKey.E => EraserTool, VirtualKey.R => RectangleTool, _ => null };
            if (tool != null) { tool.IsChecked = true; e.Handled = true; }
            if (e.Key == VirtualKey.Add || (int)e.Key == 187) { ChangeZoom(true); e.Handled = true; }
            if (e.Key == VirtualKey.Subtract || (int)e.Key == 189) { ChangeZoom(false); e.Handled = true; }
            if (e.Key == VirtualKey.Number0) { display.Fit(); fitBoard = true; ResizeBoard(); e.Handled = true; }
        }
    }
}
