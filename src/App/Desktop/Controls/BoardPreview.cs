using FarmDoku.Generator.Documents;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace FarmDoku.Generator.Desktop.Controls;

public sealed class BoardPreview : Canvas
{
    private GeneratedLevelDataSnapshot? data;
    private static readonly string[] Palette = ["BFDD87", "6AC58E", "F4D77B", "FFB385", "E67C66", "F8BAD1", "FE789D", "88E9F0", "75C7DD", "829EDF", "D7BEF4", "A68DE3"];
    public BoardPreview() { SizeChanged += (_, _) => Draw(); MinHeight = 260; }
    public void Show(GeneratedLevelDataSnapshot? value) { data = value; Draw(); }
    private static SolidColorBrush Brush(string hex) => new(ColorHelper.FromArgb(255,
        Convert.ToByte(hex[..2], 16), Convert.ToByte(hex.Substring(2, 2), 16), Convert.ToByte(hex.Substring(4, 2), 16)));
    private void Draw()
    {
        Children.Clear(); if (data == null || ActualWidth <= 0) return;
        var w = data.BoardSize.x; var h = data.BoardSize.y;
        var side = Math.Min(ActualWidth, ActualHeight); var cell = side / Math.Max(w, h); var left = (ActualWidth - cell * w) / 2;
        var cats = data.SolutionCats.Select(c => c.Row * w + c.Col).ToHashSet();
        for (var r = 0; r < h; r++) for (var c = 0; c < w; c++)
        {
            var index = r * w + c; var region = data.RegionIds[index];
            var rect = new Rectangle { Width = cell, Height = cell, Fill = Brush(Palette[Math.Abs(region % Palette.Length)]), Stroke = new SolidColorBrush(Colors.White), StrokeThickness = .5 };
            SetLeft(rect, left + c * cell); SetTop(rect, r * cell); Children.Add(rect);
            void Edge(double x1, double y1, double x2, double y2)
            {
                Children.Add(new Line { X1 = left + x1, Y1 = y1, X2 = left + x2, Y2 = y2, Stroke = Brush("27392A"), StrokeThickness = 2.2 });
            }
            if (r == 0 || data.RegionIds[index - w] != region) Edge(c * cell, r * cell, (c + 1) * cell, r * cell);
            if (c == 0 || data.RegionIds[index - 1] != region) Edge(c * cell, r * cell, c * cell, (r + 1) * cell);
            if (r == h - 1) Edge(c * cell, (r + 1) * cell, (c + 1) * cell, (r + 1) * cell);
            if (c == w - 1) Edge((c + 1) * cell, r * cell, (c + 1) * cell, (r + 1) * cell);
            if (!cats.Contains(index)) continue;
            var cat = new TextBlock { Text = "●", FontSize = cell * .55, Foreground = Brush("26392A"), Width = cell, TextAlignment = TextAlignment.Center };
            SetLeft(cat, left + c * cell); SetTop(cat, r * cell + cell * .06); Children.Add(cat);
            // Two ears keep the marker recognizable as a cat without external fonts/images.
            foreach (var offset in new[] { .27, .56 })
            {
                var ear = new Polygon { Fill = Brush("26392A"), Points = new PointCollection { new(offset * cell, .28 * cell), new((offset + .17) * cell, .28 * cell), new(offset * cell, .13 * cell) } };
                SetLeft(ear, left + c * cell); SetTop(ear, r * cell); Children.Add(ear);
            }
        }
    }
}
