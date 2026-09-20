using FarmDoku.Generator.Application;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.UI;

namespace FarmDoku.Generator.Desktop.Controls;

public sealed partial class CustomColorEditor : UserControl
{
    private bool syncing = true; private double saturation = 100, lightness = 50;
    public RgbaColor Color { get; private set; }
    public event Action<RgbaColor>? ColorChanged;

    public CustomColorEditor() { InitializeComponent(); SetColors(RgbaColor.Parse("#0078FFFF"), RgbaColor.Parse("#0078FFFF")); }
    public async Task VerifySmokeAsync()
    {
        if (!IsLoaded)
        {
            var loaded = new TaskCompletionSource();
            void OnLoaded(object sender, RoutedEventArgs args) => loaded.TrySetResult();
            Loaded += OnLoaded;
            try { await loaded.Task.WaitAsync(TimeSpan.FromSeconds(5)); } finally { Loaded -= OnLoaded; }
        }
        SetColors(RgbaColor.Parse("#0078FFFF"), RgbaColor.Parse("#FF000080"));
        HNumber.Value = 120;
        if (Color.G != 255 || Color.R != 0 || Color.A != 128) throw new Exception("HSL input did not synchronize.");
        var changed = new TaskCompletionSource();
        void Changed(object sender, TextChangedEventArgs args) { if (Color.Hex == "#12345678") changed.TrySetResult(); }
        Hex.TextChanged += Changed;
        Hex.Text = "#12345678";
        try { await changed.Task.WaitAsync(TimeSpan.FromSeconds(3)); } catch (TimeoutException ex) { throw new Exception($"HEX sync timed out: text={Hex.Text}, color={Color.Hex}, syncing={syncing}, R={Red.Value}, A={AlphaNumber.Value}", ex); } finally { Hex.TextChanged -= Changed; }
        if (Red.Value != 18 || AlphaNumber.Value != 120) throw new Exception("HEX did not synchronize RGBA.");
        LNumber.Value = 0; Hue.Value = 240; LNumber.Value = 50;
        if (Color.B <= Color.R) throw new Exception("Hue was lost at black.");
    }
    public void SetColors(RgbaColor previous, RgbaColor current)
    {
        PreviousSwatch.Background = Brush(previous); PreviousHex.Text = previous.Hex; Color = current; SyncFromColor(true);
    }
    private static SolidColorBrush Brush(RgbaColor c) => new(Windows.UI.Color.FromArgb(c.A, c.R, c.G, c.B));
    private static int Whole(double value) => double.IsNaN(value) ? 0 : (int)Math.Round(value);
    private void SyncFromColor(bool redraw, bool preserveHsl = false)
    {
        syncing = true; var hsl = preserveHsl ? new HslColor(Hue.Value, saturation, lightness, Color.A) : Color.ToHsl(); saturation = hsl.S; lightness = hsl.L;
        Hue.Value = hsl.H; Alpha.Value = Color.A; Hex.Text = Color.Hex;
        Red.Value = Color.R; Green.Value = Color.G; Blue.Value = Color.B; AlphaNumber.Value = Color.A;
        HNumber.Value = Math.Round(hsl.H); SNumber.Value = Math.Round(hsl.S); LNumber.Value = Math.Round(hsl.L);
        CurrentSwatch.Background = Brush(Color); CurrentHex.Text = Color.Hex; syncing = false;
        if (redraw) DrawSpectrum(); ColorChanged?.Invoke(Color);
    }
    private void SyncFromHsl(bool redraw = true)
    {
        if (syncing) return; Color = RgbaColor.FromHsl(new(Hue.Value, saturation, lightness, (byte)Whole(Alpha.Value))); SyncFromColor(redraw, true);
    }
    private void HslChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e) => SyncFromHsl(ReferenceEquals(sender, Hue));
    private void HslNumberChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (syncing || double.IsNaN(HNumber.Value) || double.IsNaN(SNumber.Value) || double.IsNaN(LNumber.Value)) return;
        syncing = true; Hue.Value = Whole(HNumber.Value); saturation = Math.Clamp(SNumber.Value, 0, 100); lightness = Math.Clamp(LNumber.Value, 0, 100); syncing = false; SyncFromHsl();
    }
    private void RgbChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (syncing) return;
        Color = new((byte)Whole(Red.Value), (byte)Whole(Green.Value), (byte)Whole(Blue.Value), (byte)Whole(AlphaNumber.Value)); SyncFromColor(true);
    }
    private void HexChanged(object sender, TextChangedEventArgs e)
    {
        if (syncing) return;
        try { Color = RgbaColor.Parse(Hex.Text); SyncFromColor(true); }
        catch (ArgumentException) { /* Partial text remains editable until it is valid. */ }
    }
    private void SpectrumSized(object sender, SizeChangedEventArgs e) => DrawSpectrum();
    private void SpectrumPointer(object sender, PointerRoutedEventArgs e)
    {
        if (e.Pointer.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Mouse && !e.GetCurrentPoint(Spectrum).Properties.IsLeftButtonPressed) return;
        var p = e.GetCurrentPoint(Spectrum).Position; saturation = Math.Clamp(p.X / Math.Max(1, Spectrum.ActualWidth) * 100, 0, 100);
        lightness = Math.Clamp((1 - p.Y / Math.Max(1, Spectrum.ActualHeight)) * 100, 0, 100); SyncFromHsl(false); DrawSpectrum();
    }
    private void DrawSpectrum()
    {
        if (syncing || Spectrum == null || Hue == null) return;
        if (Spectrum.ActualWidth <= 0) return; const int columns = 96, rows = 72;
        var pixels = new byte[columns * rows * 4];
        for (var row = 0; row < rows; row++) for (var col = 0; col < columns; col++)
        {
            var c = RgbaColor.FromHsl(new(Hue.Value, (col + .5) * 100 / columns, (rows - row - .5) * 100 / rows));
            var offset = (row * columns + col) * 4;
            pixels[offset] = c.B; pixels[offset + 1] = c.G; pixels[offset + 2] = c.R; pixels[offset + 3] = 255;
        }
        var bitmap = new WriteableBitmap(columns, rows);
        using (var stream = bitmap.PixelBuffer.AsStream()) stream.Write(pixels);
        bitmap.Invalidate(); SpectrumImage.Source = bitmap;
        Canvas.SetLeft(SpectrumRing, saturation / 100 * Spectrum.ActualWidth - 9);
        Canvas.SetTop(SpectrumRing, (1 - lightness / 100) * Spectrum.ActualHeight - 9);
    }
}
