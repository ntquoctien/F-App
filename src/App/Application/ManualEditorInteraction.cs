namespace FarmDoku.Generator.Application;

public enum ManualRegionTool { Brush, Fill, Picker, Eraser, Rectangle, ReplaceRegion }

public sealed class ManualDisplayOptions
{
    public bool ShowRegionColors { get; set; } = true;
    public bool ShowRegionIds { get; set; }
    public bool ShowXAnswers { get; set; } = true;
    public bool ShowClueX { get; set; } = true;
    public bool ShowGrid { get; set; } = true;
    public bool ShowValidation { get; set; } = true;
    public int? HoverCell { get; set; }
    public double Zoom { get; private set; } = 1;
    public void ZoomIn() => Zoom = Math.Min(2, Zoom + .1);
    public void ZoomOut() => Zoom = Math.Max(.5, Zoom - .1);
    public void Fit() => Zoom = 1;
}

public sealed class ManualEditorInteraction
{
    private readonly HashSet<int> pending = [];
    private int? anchor;
    private int lastCell;
    public ManualLevelDraft Draft { get; }
    public ManualLayer Layer { get; set; } = ManualLayer.Regions;
    public ManualRegionTool Tool { get; set; } = ManualRegionTool.Brush;
    public int ActiveRegion { get; set; }
    public IReadOnlyCollection<int> PendingCells => pending;

    public ManualEditorInteraction(ManualLevelDraft draft) => Draft = draft ?? throw new ArgumentNullException(nameof(draft));

    public void PointerPressed(int cell)
    {
        CheckCell(cell); pending.Clear(); anchor = null; lastCell = cell;
        if (Layer == ManualLayer.XAnswers) { Draft.ToggleXAnswer(cell); return; }
        if (Layer == ManualLayer.ClueX) { Draft.ToggleClueX(cell); return; }
        switch (Tool)
        {
            case ManualRegionTool.Brush:
            case ManualRegionTool.Eraser: pending.Add(cell); anchor = cell; break;
            case ManualRegionTool.Rectangle: anchor = cell; SetRectangle(cell); break;
            case ManualRegionTool.Fill: Draft.Fill(cell, ActiveRegion); break;
            case ManualRegionTool.Picker:
                if (Draft.RegionAt(cell) >= 0) ActiveRegion = Draft.RegionAt(cell);
                break;
            case ManualRegionTool.ReplaceRegion:
                var source = Draft.RegionAt(cell);
                if (source >= 0 && source != ActiveRegion) Draft.ReplaceRegion(source, ActiveRegion);
                break;
            default: throw new ArgumentOutOfRangeException();
        }
    }

    public void PointerMoved(int cell)
    {
        CheckCell(cell);
        if (anchor == null || Layer != ManualLayer.Regions) return;
        if (Tool is ManualRegionTool.Brush or ManualRegionTool.Eraser)
        {
            var n = Draft.BoardSize; var x = lastCell % n; var y = lastCell / n;
            var targetX = cell % n; var targetY = cell / n;
            var dx = Math.Abs(targetX - x); var dy = -Math.Abs(targetY - y);
            var sx = x < targetX ? 1 : -1; var sy = y < targetY ? 1 : -1; var error = dx + dy;
            while (true)
            {
                pending.Add(y * n + x); if (x == targetX && y == targetY) break;
                var twice = error * 2;
                if (twice >= dy) { error += dy; x += sx; }
                if (twice <= dx) { error += dx; y += sy; }
            }
            lastCell = cell;
        }
        else if (Tool == ManualRegionTool.Rectangle) SetRectangle(cell);
    }

    public void PointerReleased()
    {
        if (Layer == ManualLayer.Regions && pending.Count > 0)
        {
            if (Tool is ManualRegionTool.Brush or ManualRegionTool.Rectangle) Draft.PaintStroke(pending, ActiveRegion);
            else if (Tool == ManualRegionTool.Eraser) Draft.EraseRegions(pending);
        }
        pending.Clear(); anchor = null;
    }

    public void CancelPointer() { pending.Clear(); anchor = null; }

    private void SetRectangle(int cell)
    {
        pending.Clear(); var first = anchor!.Value; var n = Draft.BoardSize;
        var r0 = Math.Min(first / n, cell / n); var r1 = Math.Max(first / n, cell / n);
        var c0 = Math.Min(first % n, cell % n); var c1 = Math.Max(first % n, cell % n);
        for (var row = r0; row <= r1; row++) for (var col = c0; col <= c1; col++) pending.Add(row * n + col);
    }
    private void CheckCell(int cell)
    {
        if (cell < 0 || cell >= Draft.BoardSize * Draft.BoardSize) throw new ArgumentOutOfRangeException(nameof(cell));
    }
}
