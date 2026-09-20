using FarmDoku.Generator.Application;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Foundation;
using Windows.System;
using Windows.UI;

namespace FarmDoku.Generator.Desktop.Controls;

public sealed class ManualBoardEditor : Canvas
{
    private ManualEditorInteraction? interaction;
    private ManualDisplayOptions? display;
    private IReadOnlyList<ManualValidationIssue> issues = [];
    private uint? pointerId;
    private Rectangle? hoverVisual;
    private int focusedCell;
    private bool showLabels = true;
    private readonly List<Rectangle> pendingVisuals = [];
    public event Action? DraftChanged;
    public event Action<int>? RegionPicked;
    public event Action<int?>? HoverChanged;
    public event Action<Exception>? InteractionFailed;
    public bool ShowLabels
    {
        get => showLabels;
        set { if (showLabels == value) return; showLabels = value; Draw(); }
    }
    public double ChromeSize => ShowLabels ? 72 : 8;
    public double GridSize => Metrics().Size;

    public ManualBoardEditor()
    {
        Background = new SolidColorBrush(Colors.Transparent); MinWidth = 100; MinHeight = 100; IsTabStop = true;
        SizeChanged += (_, _) => Draw(); PointerPressed += Pressed; PointerMoved += Moved;
        PointerReleased += Released; PointerCaptureLost += Canceled; PointerCanceled += Canceled; PointerExited += Exited;
        KeyDown += KeyPressed; GotFocus += (_, _) => FocusCell(focusedCell);
    }

    public void Bind(ManualEditorInteraction value, ManualDisplayOptions options)
    {
        interaction = value; display = options; Draw();
    }
    public void ShowIssues(IReadOnlyList<ManualValidationIssue>? value) { issues = value ?? []; Draw(); }
    public void Refresh() => Draw();

    private void KeyPressed(object sender, KeyRoutedEventArgs e)
    {
        if (ProcessKeyboardInput(e.Key)) e.Handled = true;
    }

    public bool ProcessKeyboardInput(VirtualKey key)
    {
        if (interaction == null) return false;
        var n = interaction.Draft.BoardSize; var row = focusedCell / n; var col = focusedCell % n;
        var next = key switch
        {
            VirtualKey.Left => row * n + Math.Max(0, col - 1), VirtualKey.Right => row * n + Math.Min(n - 1, col + 1),
            VirtualKey.Up => Math.Max(0, row - 1) * n + col, VirtualKey.Down => Math.Min(n - 1, row + 1) * n + col,
            _ => focusedCell
        };
        if (next != focusedCell) { FocusCell(next); return true; }
        if (key is not (VirtualKey.Space or VirtualKey.Enter)) return false;
        try
        {
            var version = interaction.Draft.Version; interaction.PointerPressed(focusedCell); interaction.PointerReleased();
            if (interaction.Layer == ManualLayer.Regions && interaction.Tool == ManualRegionTool.Picker) RegionPicked?.Invoke(interaction.ActiveRegion);
            if (interaction.Draft.Version != version) DraftChanged?.Invoke(); else UpdatePending();
        }
        catch (Exception ex) { interaction.CancelPointer(); InteractionFailed?.Invoke(ex); Draw(); }
        return true;
    }

    public void FocusCell(int cell)
    {
        if (interaction == null || display == null) return;
        focusedCell = Math.Clamp(cell, 0, interaction.Draft.BoardSize * interaction.Draft.BoardSize - 1); display.HoverCell = focusedCell;
        var row = focusedCell / interaction.Draft.BoardSize; var col = focusedCell % interaction.Draft.BoardSize; var region = interaction.Draft.RegionAt(focusedCell);
        AutomationProperties.SetName(this, $"Board cell {(char)('A' + col)}{row + 1}, Region {(region < 0 ? "unassigned" : (region + 1).ToString())}, X {(interaction.Draft.HasXAnswer(focusedCell) ? "yes" : "no")}, Clue {(interaction.Draft.HasClueX(focusedCell) ? "yes" : "no")}");
        HoverChanged?.Invoke(focusedCell); UpdateHover();
    }

    private void Pressed(object sender, PointerRoutedEventArgs e)
    {
        if (interaction == null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || !TryCell(e.GetCurrentPoint(this).Position, out var cell)) return;
        try
        {
            var version = interaction.Draft.Version;
            interaction.PointerPressed(cell); pointerId = e.Pointer.PointerId; CapturePointer(e.Pointer);
            if (interaction.Layer == ManualLayer.Regions && interaction.Tool == ManualRegionTool.Picker) RegionPicked?.Invoke(interaction.ActiveRegion);
            if (interaction.Draft.Version != version) DraftChanged?.Invoke(); else UpdatePending();
            e.Handled = true;
        }
        catch (Exception ex) { interaction.CancelPointer(); pointerId = null; InteractionFailed?.Invoke(ex); Draw(); }
    }
    private void Moved(object sender, PointerRoutedEventArgs e)
    {
        if (interaction == null) return;
        var inside = TryCell(e.GetCurrentPoint(this).Position, out var cell);
        if (display != null && display.HoverCell != (inside ? cell : null))
        {
            display.HoverCell = inside ? cell : null; HoverChanged?.Invoke(display.HoverCell); UpdateHover();
        }
        if (pointerId != e.Pointer.PointerId || !inside) return;
        interaction.PointerMoved(cell); UpdatePending(); e.Handled = true;
    }
    private void Released(object sender, PointerRoutedEventArgs e)
    {
        if (interaction == null || pointerId != e.Pointer.PointerId) return;
        var version = interaction.Draft.Version;
        interaction.PointerReleased(); ReleasePointerCapture(e.Pointer); pointerId = null;
        if (interaction.Draft.Version != version) DraftChanged?.Invoke(); else UpdatePending();
        e.Handled = true;
    }
    private void Canceled(object sender, PointerRoutedEventArgs e)
    {
        interaction?.CancelPointer(); pointerId = null; UpdatePending();
    }
    private void Exited(object sender, PointerRoutedEventArgs e)
    {
        if (pointerId != null) return;
        if (display != null) display.HoverCell = null; HoverChanged?.Invoke(null); UpdateHover();
    }

    private bool TryCell(Point point, out int cell)
    {
        cell = -1; if (interaction == null) return false;
        var (left, top, size) = Metrics(); var x = point.X - left; var y = point.Y - top;
        if (x < 0 || y < 0 || x >= size || y >= size) return false;
        var unit = size / interaction.Draft.BoardSize;
        cell = Math.Min(interaction.Draft.BoardSize - 1, (int)(y / unit)) * interaction.Draft.BoardSize +
               Math.Min(interaction.Draft.BoardSize - 1, (int)(x / unit));
        return true;
    }

    private (double Left, double Top, double Size) Metrics()
    {
        var size = Math.Max(46, Math.Min(ActualWidth, ActualHeight) - ChromeSize); return ((ActualWidth - size) / 2, (ActualHeight - size) / 2, size);
    }
    private static SolidColorBrush Brush(string hex, byte? alpha = null)
    {
        var value = RgbaColor.Parse(hex); return new(Color.FromArgb(alpha ?? value.A, value.R, value.G, value.B));
    }
    private static SolidColorBrush Brush(Color color) => new(color);

    private void Draw()
    {
        Children.Clear(); pendingVisuals.Clear(); hoverVisual = null; if (interaction == null || display == null || ActualWidth <= 0 || ActualHeight <= 0) return;
        var snapshot = interaction.Draft.Snapshot(); var n = snapshot.BoardSize; var (left, top, size) = Metrics(); var unit = size / n;
        var invalid = display.ShowValidation ? issues.SelectMany(issue => issue.AffectedCells ??
            (issue.RegionId is int region
                ? snapshot.RegionIds.Select((value, cell) => (value, cell)).Where(entry => entry.value == region).Select(entry => entry.cell).ToArray()
                : issue.CellIndex is int cell ? [cell] : [])).ToHashSet() : [];
        AutomationProperties.SetHelpText(this, invalid.Count == 0 ? "No validation cells highlighted." : $"{invalid.Count} validation cells highlighted.");
        var pixelsWide = Math.Max(n, (int)Math.Round(size)); var pixels = new byte[pixelsWide * pixelsWide * 4];
        var unitPixels = (double)pixelsWide / n;
        var chrome = ActualTheme == ElementTheme.Dark ? Color.FromArgb(255, 225, 231, 239) : Color.FromArgb(255, 23, 34, 52);
        var grid = ActualTheme == ElementTheme.Dark ? Color.FromArgb(100, 225, 231, 239) : Color.FromArgb(90, 35, 49, 72);
        void Pixel(int x, int y, Color color)
        {
            if ((uint)x >= pixelsWide || (uint)y >= pixelsWide) return;
            var offset = (y * pixelsWide + x) * 4; var alpha = color.A;
            pixels[offset] = (byte)(color.B * alpha / 255); pixels[offset + 1] = (byte)(color.G * alpha / 255);
            pixels[offset + 2] = (byte)(color.R * alpha / 255); pixels[offset + 3] = alpha;
        }
        void Fill(int x0, int y0, int x1, int y1, Color color)
        {
            for (var y = Math.Max(0, y0); y < Math.Min(pixelsWide, y1); y++)
                for (var x = Math.Max(0, x0); x < Math.Min(pixelsWide, x1); x++) Pixel(x, y, color);
        }
        void Line(int x0, int y0, int x1, int y1, Color color, int thickness = 1)
        {
            var dx = Math.Abs(x1 - x0); var sx = x0 < x1 ? 1 : -1; var dy = -Math.Abs(y1 - y0); var sy = y0 < y1 ? 1 : -1; var error = dx + dy;
            while (true)
            {
                for (var oy = -thickness / 2; oy <= thickness / 2; oy++) for (var ox = -thickness / 2; ox <= thickness / 2; ox++) Pixel(x0 + ox, y0 + oy, color);
                if (x0 == x1 && y0 == y1) break;
                var twice = error * 2; if (twice >= dy) { error += dy; x0 += sx; } if (twice <= dx) { error += dx; y0 += sy; }
            }
        }
        for (var row = 0; row < n; row++) for (var col = 0; col < n; col++)
        {
            var index = row * n + col; var region = snapshot.RegionIds[index];
            var fill = Colors.Transparent;
            if (display.ShowRegionColors && region >= 0) fill = Brush(snapshot.RegionDisplayColors[region]).Color;
            var x0 = (int)Math.Round(col * unitPixels); var y0 = (int)Math.Round(row * unitPixels);
            var x1 = (int)Math.Round((col + 1) * unitPixels); var y1 = (int)Math.Round((row + 1) * unitPixels);
            Fill(x0, y0, x1, y1, fill);
            if (display.ShowGrid) { Line(x0, y0, x1, y0, grid); Line(x0, y0, x0, y1, grid); }
            if (invalid.Contains(index)) { Line(x0, y0, x1, y0, Colors.Red, 3); Line(x0, y0, x0, y1, Colors.Red, 3); Line(x0, y1 - 1, x1, y1 - 1, Colors.Red, 3); Line(x1 - 1, y0, x1 - 1, y1, Colors.Red, 3); }
            var isX = snapshot.XAnswers.Contains(index); var isClue = snapshot.ClueX.Contains(index);
            if (display.ShowXAnswers && isX)
            {
                var inset = Math.Max(5, (x1 - x0) / 3); Line(x0 + inset, y0 + inset, x1 - inset, y1 - inset, chrome, 3); Line(x1 - inset, y0 + inset, x0 + inset, y1 - inset, chrome, 3);
            }
            if (display.ShowClueX && isClue)
            {
                var marker = Math.Max(3, (x1 - x0) / 9); var cx = x1 - marker * 2; var cy = y0 + marker * 2;
                Line(cx - marker, cy, cx, cy - marker, chrome, 2); Line(cx, cy - marker, cx + marker, cy, chrome, 2); Line(cx + marker, cy, cx, cy + marker, chrome, 2); Line(cx, cy + marker, cx - marker, cy, chrome, 2); Pixel(cx, cy, chrome);
            }
        }
        for (var row = 0; row < n; row++) for (var col = 0; col < n; col++)
        {
            var index = row * n + col; var region = snapshot.RegionIds[index];
            var x0 = (int)Math.Round(col * unitPixels); var y0 = (int)Math.Round(row * unitPixels); var x1 = (int)Math.Round((col + 1) * unitPixels); var y1 = (int)Math.Round((row + 1) * unitPixels);
            if (row == 0 || snapshot.RegionIds[index - n] != region) Line(x0, y0, x1, y0, chrome, 3);
            if (col == 0 || snapshot.RegionIds[index - 1] != region) Line(x0, y0, x0, y1, chrome, 3);
            if (row == n - 1) Line(x0, y1 - 1, x1, y1 - 1, chrome, 3);
            if (col == n - 1) Line(x1 - 1, y0, x1 - 1, y1, chrome, 3);
        }
        var bitmap = new WriteableBitmap(pixelsWide, pixelsWide); using (var stream = bitmap.PixelBuffer.AsStream()) stream.Write(pixels); bitmap.Invalidate();
        var image = new Image { Source = bitmap, Width = size, Height = size, Stretch = Stretch.Fill, IsHitTestVisible = false };
        SetLeft(image, left); SetTop(image, top); Children.Add(image);
        if (display.ShowRegionIds) for (var index = 0; index < n * n; index++)
        {
            var region = snapshot.RegionIds[index]; if (region < 0) continue;
            var label = new TextBlock { Text = (region + 1).ToString(), Width = unit, FontSize = Math.Clamp(unit * .36, 10, 18), TextAlignment = TextAlignment.Center, Foreground = Brush(chrome), IsHitTestVisible = false };
            SetLeft(label, left + index % n * unit); SetTop(label, top + index / n * unit + unit / 2 - 10); Children.Add(label);
        }
        if (ShowLabels) for (var i = 0; i < n; i++)
        {
            var rowLabel = new TextBlock { Text = (i + 1).ToString(), Width = 28, TextAlignment = TextAlignment.Center };
            SetLeft(rowLabel, left - 34); SetTop(rowLabel, top + i * unit + unit / 2 - 10); Children.Add(rowLabel);
            var colLabel = new TextBlock { Text = ((char)('A' + i)).ToString(), Width = unit, TextAlignment = TextAlignment.Center };
            SetLeft(colLabel, left + i * unit); SetTop(colLabel, top + size + 7); Children.Add(colLabel);
        }
        hoverVisual = new Rectangle { Width = unit, Height = unit, Fill = Brush(Colors.Transparent), Stroke = Brush(Color.FromArgb(255, 0, 120, 255)), StrokeThickness = 3, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        Children.Add(hoverVisual); UpdatePending(); UpdateHover();
    }

    private void UpdatePending()
    {
        foreach (var visual in pendingVisuals) Children.Remove(visual);
        pendingVisuals.Clear();
        if (interaction == null || interaction.PendingCells.Count == 0 || ActualWidth <= 0 || ActualHeight <= 0) return;
        var snapshot = interaction.Draft.Snapshot();
        var (left, top, size) = Metrics(); var unit = size / snapshot.BoardSize;
        var fill = interaction.Tool == ManualRegionTool.Eraser
            ? Brush(Color.FromArgb(100, 230, 80, 80))
            : Brush(snapshot.RegionDisplayColors[interaction.ActiveRegion], 180);
        foreach (var cell in interaction.PendingCells)
        {
            var visual = new Rectangle { Width = unit, Height = unit, Fill = fill, Stroke = Brush(Color.FromArgb(180, 0, 120, 255)), StrokeThickness = 1, IsHitTestVisible = false };
            SetLeft(visual, left + cell % snapshot.BoardSize * unit); SetTop(visual, top + cell / snapshot.BoardSize * unit);
            Children.Add(visual); pendingVisuals.Add(visual);
        }
        if (hoverVisual != null) { Children.Remove(hoverVisual); Children.Add(hoverVisual); }
    }

    private void UpdateHover()
    {
        if (hoverVisual == null || interaction == null || display?.HoverCell is not int cell)
        {
            if (hoverVisual != null) hoverVisual.Visibility = Visibility.Collapsed;
            return;
        }
        var (left, top, size) = Metrics(); var unit = size / interaction.Draft.BoardSize;
        hoverVisual.Width = hoverVisual.Height = unit;
        SetLeft(hoverVisual, left + cell % interaction.Draft.BoardSize * unit);
        SetTop(hoverVisual, top + cell / interaction.Draft.BoardSize * unit);
        hoverVisual.Visibility = Visibility.Visible;
    }
}
