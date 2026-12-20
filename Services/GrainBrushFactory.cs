using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Notch2027.Services;

/// <summary>
/// Generates a lightweight 128x128 tileable monochromatic film-grain ImageBrush in memory (~64 KB)
/// to give glass cards the subtle tactile frosted-grain texture seen in premium macOS UIs.
/// </summary>
public static class GrainBrushFactory
{
    public static ImageBrush CreateGrainBrush(double opacity = 0.055)
    {
        const int size = 128;
        var pixels = new byte[size * size * 4];
        var rng = new Random(2027);

        for (int i = 0; i < pixels.Length; i += 4)
        {
            byte v = (byte)rng.Next(120, 256);
            byte a = (byte)rng.Next(0, 145);
            pixels[i] = v;     // B
            pixels[i + 1] = v; // G
            pixels[i + 2] = v; // R
            pixels[i + 3] = a; // A
        }

        var bmp = new WriteableBitmap(size, size, 96, 96, PixelFormats.Bgra32, null);
        bmp.WritePixels(new Int32Rect(0, 0, size, size), pixels, size * 4, 0);
        bmp.Freeze();

        var brush = new ImageBrush(bmp)
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, size, size),
            ViewportUnits = BrushMappingMode.Absolute,
            Opacity = opacity
        };
        brush.Freeze();
        return brush;
    }
}
