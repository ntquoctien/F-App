using FarmDoku.Generator.Documents;

namespace FarmDoku.Generator.Application;

public readonly record struct HslColor(double H, double S, double L, byte A = 255);

public readonly record struct RgbaColor(byte R, byte G, byte B, byte A = 255)
{
    public string Hex => $"#{R:X2}{G:X2}{B:X2}{A:X2}";
    public static RgbaColor Parse(string value)
    {
        var text = RegionColor.Normalize(value);
        return new(Convert.ToByte(text.Substring(1, 2), 16), Convert.ToByte(text.Substring(3, 2), 16),
            Convert.ToByte(text.Substring(5, 2), 16), Convert.ToByte(text.Substring(7, 2), 16));
    }
    public HslColor ToHsl()
    {
        var r = R / 255d; var g = G / 255d; var b = B / 255d;
        var max = Math.Max(r, Math.Max(g, b)); var min = Math.Min(r, Math.Min(g, b));
        var l = (max + min) / 2; var h = 0d; var s = 0d; var delta = max - min;
        if (delta > 0)
        {
            s = delta / (1 - Math.Abs(2 * l - 1));
            if (max == r) h = 60 * (((g - b) / delta) % 6);
            else if (max == g) h = 60 * (((b - r) / delta) + 2);
            else h = 60 * (((r - g) / delta) + 4);
            if (h < 0) h += 360;
        }
        return new(h, s * 100, l * 100, A);
    }
    public static RgbaColor FromHsl(HslColor color)
    {
        var h = ((color.H % 360) + 360) % 360; var s = Math.Clamp(color.S, 0, 100) / 100; var l = Math.Clamp(color.L, 0, 100) / 100;
        var c = (1 - Math.Abs(2 * l - 1)) * s; var x = c * (1 - Math.Abs((h / 60) % 2 - 1)); var m = l - c / 2;
        var (r, g, b) = h switch { < 60 => (c, x, 0d), < 120 => (x, c, 0d), < 180 => (0d, c, x), < 240 => (0d, x, c), < 300 => (x, 0d, c), _ => (c, 0d, x) };
        return new(ToByte(r + m), ToByte(g + m), ToByte(b + m), color.A);
    }
    private static byte ToByte(double value) => (byte)Math.Round(Math.Clamp(value, 0, 1) * 255, MidpointRounding.AwayFromZero);
}

public sealed class RegionPalette
{
    public static readonly string[] Presets = Enumerable.Range(0, 10).Select(LevelDocument.DefaultRegionColor).ToArray();
    private readonly List<string> custom;
    public IReadOnlyList<string> Custom => custom;
    public RegionPalette(IEnumerable<string>? colors = null)
    {
        custom = (colors ?? []).Select(RegionColor.Normalize).Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(c => !Presets.Contains(c, StringComparer.OrdinalIgnoreCase)).ToList();
    }
    public bool Add(string color)
    {
        var normalized = RegionColor.Normalize(color);
        if (Presets.Contains(normalized, StringComparer.OrdinalIgnoreCase) || custom.Contains(normalized, StringComparer.OrdinalIgnoreCase)) return false;
        custom.Add(normalized); return true;
    }
    public bool Remove(string color)
    {
        var normalized = RegionColor.Normalize(color);
        if (Presets.Contains(normalized, StringComparer.OrdinalIgnoreCase)) return false;
        return custom.RemoveAll(value => value.Equals(normalized, StringComparison.OrdinalIgnoreCase)) > 0;
    }
}
