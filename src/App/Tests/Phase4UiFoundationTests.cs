using FarmDoku.Generator.Application;
using Xunit;

namespace FarmDoku.Generator.Tests;

public sealed class Phase4UiFoundationTests
{
    [Fact]
    public void BrushDragAndRectangleEachCommitAsOneUndoAction()
    {
        var draft = new ManualLevelDraft(5, "Board"); var editor = new ManualEditorInteraction(draft) { ActiveRegion = 2 };
        editor.PointerPressed(0); editor.PointerMoved(1); editor.PointerMoved(2); editor.PointerReleased();
        Assert.All(new[] { 0, 1, 2 }, cell => Assert.Equal(2, draft.RegionAt(cell)));
        Assert.True(draft.Undo()); Assert.All(new[] { 0, 1, 2 }, cell => Assert.Equal(-1, draft.RegionAt(cell)));
        editor.Tool = ManualRegionTool.Rectangle; editor.ActiveRegion = 3;
        editor.PointerPressed(6); editor.PointerMoved(12); Assert.Equal(4, editor.PendingCells.Count); editor.PointerReleased();
        Assert.All(new[] { 6, 7, 11, 12 }, cell => Assert.Equal(3, draft.RegionAt(cell)));
        Assert.True(draft.Undo()); Assert.Equal(-1, draft.RegionAt(6));
    }

    [Fact]
    public void FillPickerEraserAndReplaceUseStableRegionIdentity()
    {
        var draft = new ManualLevelDraft(5, "Tools"); draft.PaintStroke([0, 1, 5, 6], 1); draft.PaintStroke([2, 3], 2);
        var editor = new ManualEditorInteraction(draft) { Tool = ManualRegionTool.Picker };
        editor.PointerPressed(0); Assert.Equal(1, editor.ActiveRegion);
        editor.Tool = ManualRegionTool.ReplaceRegion; editor.ActiveRegion = 3; editor.PointerPressed(2);
        Assert.Equal(3, draft.RegionAt(3));
        editor.Tool = ManualRegionTool.Eraser; editor.PointerPressed(0); editor.PointerMoved(1); editor.PointerReleased();
        Assert.Equal(-1, draft.RegionAt(0)); Assert.Equal(-1, draft.RegionAt(1));
        editor.Tool = ManualRegionTool.Fill; editor.ActiveRegion = 4; editor.PointerPressed(24);
        Assert.Equal(4, draft.RegionAt(23));
    }

    [Fact]
    public void DisplayStateClampsZoomAndNeverDirtiesDraft()
    {
        var draft = new ManualLevelDraft(5, "Display"); var display = new ManualDisplayOptions();
        for (var i = 0; i < 20; i++) display.ZoomIn(); Assert.Equal(2, display.Zoom, 3);
        display.ShowGrid = false; display.ShowClueX = false; display.ShowRegionIds = false; display.HoverCell = 8;
        Assert.False(display.ShowRegionIds);
        for (var i = 0; i < 30; i++) display.ZoomOut(); Assert.Equal(.5, display.Zoom, 3);
        display.Fit(); Assert.Equal(1, display.Zoom, 3); Assert.False(draft.IsDirty);
    }

    [Theory]
    [InlineData("#FF000080", 0, 100, 50)]
    [InlineData("#00FF00FF", 120, 100, 50)]
    [InlineData("#0000FFFF", 240, 100, 50)]
    public void HexRgbRgbaAndHslStayInSync(string hex, double hue, double saturation, double lightness)
    {
        var rgba = RgbaColor.Parse(hex); var hsl = rgba.ToHsl();
        Assert.Equal(hex, rgba.Hex); Assert.Equal(hue, hsl.H, 3); Assert.Equal(saturation, hsl.S, 3); Assert.Equal(lightness, hsl.L, 3);
        Assert.Equal(rgba, RgbaColor.FromHsl(hsl));
    }

    [Fact]
    public void CustomPaletteNormalizesDeduplicatesAndProtectsPresets()
    {
        var palette = new RegionPalette(["#010203", "#010203FF", RegionPalette.Presets[0]]);
        Assert.Single(palette.Custom); Assert.False(palette.Add("#010203ff")); Assert.True(palette.Add("#AABBCC80"));
        Assert.False(palette.Remove(RegionPalette.Presets[0])); Assert.True(palette.Remove("#010203"));
    }

    [Fact]
    public void VeryLowAlphaIsVisibleAsANonBlockingWarning()
    {
        var draft = new ManualLevelDraft(5, "Alpha"); draft.SetRegionColor(2, "#12345610");
        var issue = Assert.Single(ManualLevelValidator.ValidateLive(draft.Snapshot()), i => i.Code == "Color.LowAlpha");
        Assert.Equal(ManualIssueSeverity.Warning, issue.Severity); Assert.Equal(2, issue.RegionId);
    }
    [Fact]
    public void FastDragFillsSkippedCellsAndCanBeCanceledWithoutHistory()
    {
        var draft = new ManualLevelDraft(5, "Fast stroke"); var editor = new ManualEditorInteraction(draft);
        editor.PointerPressed(0); editor.PointerMoved(4); editor.PointerReleased();
        Assert.All(Enumerable.Range(0, 5), c => Assert.Equal(0, draft.RegionAt(c)));
        Assert.True(draft.Undo()); Assert.False(draft.CanUndo);
        editor.PointerPressed(0); editor.PointerMoved(4); editor.CancelPointer(); editor.PointerReleased();
        Assert.False(draft.CanUndo); Assert.Equal(0, draft.RegionCount);
    }
}
