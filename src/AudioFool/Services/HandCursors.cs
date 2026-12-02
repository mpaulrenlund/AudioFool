using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace AudioFool.Services;

/// <summary>
/// The art viewer's grab pointers (2026-11-30, the user's request): an open hand
/// over a cover that can be dragged, a closed one while it is. Windows has none of
/// its own, so they are drawn here, from shapes on a 32-unit grid, at the size the
/// pointer has on the window's monitor: the user's pointer size (Settings, Mouse
/// pointer; 32 by default) times the monitor's scale. Each size is made once.
/// <para>
/// White with a black outline, as Windows' default pointers, and the same in both
/// themes: the pointer belongs to Windows, not to the theme (the user's call). They
/// don't follow Windows' black or coloured pointer styles.
/// </para>
/// </summary>
public static class HandCursors
{
    /// <summary>The grid the shapes are drawn on: the size of a pointer at 100% and the default pointer size.</summary>
    public const int Grid = 32;

    /// <summary>Where the pointer points, on the grid: the middle of the palm.</summary>
    private static readonly Point OpenHotspot = new(17, 20);
    private static readonly Point ClosedHotspot = new(17, 19);

    /// <summary>Where the pointer points, in pixels, at <paramref name="size"/>.</summary>
    public static (int X, int Y) Hotspot(bool closed, int size)
    {
        var at = closed ? ClosedHotspot : OpenHotspot;
        return ((int)Math.Round(at.X * size / Grid), (int)Math.Round(at.Y * size / Grid));
    }

    private static readonly Dictionary<(bool Closed, int Size), Cursor> Made = [];

    /// <summary>The open hand for a pointer over <paramref name="visual"/>, at its monitor's size.</summary>
    public static Cursor Open(Visual visual) => For(closed: false, visual);

    /// <summary>The closed hand for a pointer over <paramref name="visual"/>, at its monitor's size.</summary>
    public static Cursor Closed(Visual visual) => For(closed: true, visual);

    private static Cursor For(bool closed, Visual visual)
    {
        var size = SizeFor(VisualTreeHelper.GetDpi(visual).PixelsPerDip, PointerBaseSize());
        if (!Made.TryGetValue((closed, size), out var cursor))
            Made[(closed, size)] = cursor = Make(closed, size);
        return cursor;
    }

    /// <summary>The pointer's size in pixels: the user's pointer size scaled with the monitor, 16 to 256.</summary>
    public static int SizeFor(double pixelsPerDip, int baseSize) =>
        Math.Clamp((int)Math.Round(baseSize * pixelsPerDip), 16, 256);

    /// <summary>The user's pointer size (Settings, Mouse pointer), 32 unless it has been changed.</summary>
    private static int PointerBaseSize()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors");
            return key?.GetValue("CursorBaseSize") is int size and >= 16 and <= 256 ? size : Grid;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or IOException or UnauthorizedAccessException)
        {
            return Grid;
        }
    }

    private static Cursor Make(bool closed, int size)
    {
        try
        {
            var (x, y) = Hotspot(closed, size);
            var file = CursorFile(Draw(closed, size), x, y);
            using var stream = new MemoryStream(file);
            return new Cursor(stream, scaleWithDpi: false);
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or InvalidOperationException
                                       or System.Runtime.InteropServices.ExternalException)
        {
            // Never worth failing over: Windows' own pointing hand still says "drag".
            return Cursors.Hand;
        }
    }

    /// <summary>The hand drawn at <paramref name="size"/> pixels square, straight (not premultiplied) BGRA.</summary>
    public static BitmapSource Draw(bool closed, int size)
    {
        var scale = size / (double)Grid;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(scale, scale));
            var pen = new Pen(Brushes.Black, 1) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
            dc.DrawGeometry(Brushes.White, pen, closed ? ClosedHand() : OpenHand());

            // The lines between the fingers, from the notch between their tips (or
            // knuckles) down into the palm. On half units, as every straight edge
            // here, so at 32 px each is one whole pixel wide.
            (double X, double From, double To)[] lines = closed
                ? [(13.5, 11.5, 14.5), (17.5, 11.5, 14.5), (21.5, 13, 15)]
                : [(13.5, 8, 16), (17.5, 7, 16), (21.5, 9.5, 16)];
            foreach (var (x, from, to) in lines)
                dc.DrawLine(pen, new Point(x, from), new Point(x, to));

            dc.Pop();
        }

        var target = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        target.Render(visual);
        var straight = new FormatConvertedBitmap(target, PixelFormats.Bgra32, null, 0);
        straight.Freeze();
        return straight;
    }

    /// <summary>Fingers up, side by side, the thumb out to the left.</summary>
    private static Geometry OpenHand()
    {
        var thumb = Rounded(-2, -5, 2, 5, 2);
        thumb.Transform = new TransformGroup { Children = { new RotateTransform(-38), new TranslateTransform(7.8, 18.8) } };

        return Union(
            Rounded(9.5, 14.5, 24.5, 28.5, 4.5),   // palm
            Rounded(9.5, 6.5, 13.5, 20, 2),        // index
            Rounded(13.5, 4.5, 17.5, 20, 2),       // middle
            Rounded(17.5, 5.5, 21.5, 20, 2),       // ring
            Rounded(21.5, 8.5, 24.5, 20, 1.5),     // little
            thumb);
    }

    /// <summary>The fingers curled into the palm, their knuckles along the top, the thumb tucked at the left.</summary>
    private static Geometry ClosedHand() =>
        Union(
            Rounded(9.5, 12.5, 24.5, 27.5, 4.5),   // palm
            Rounded(9.5, 9.5, 13.5, 17, 2),        // knuckles, index to little
            Rounded(13.5, 8.5, 17.5, 17, 2),
            Rounded(17.5, 9.5, 21.5, 17, 2),
            Rounded(21.5, 11.5, 24.5, 17, 1.5),
            Rounded(6.5, 14.5, 12.5, 20.5, 3));    // thumb

    private static RectangleGeometry Rounded(double left, double top, double right, double bottom, double radius) =>
        new(new Rect(left, top, right - left, bottom - top), radius, radius);

    private static Geometry Union(params Geometry[] parts) =>
        parts.Aggregate((a, b) => Geometry.Combine(a, b, GeometryCombineMode.Union, null));

    /// <summary>
    /// A one-image .cur file: the icon directory (type 2, a cursor, whose entry
    /// carries the hotspot), then a 32-bit BMP of twice the height, the colour rows
    /// bottom-up followed by the 1-bit mask (set where the pointer is see-through).
    /// </summary>
    internal static byte[] CursorFile(BitmapSource bgra, int hotspotX, int hotspotY)
    {
        int width = bgra.PixelWidth, height = bgra.PixelHeight;
        var pixels = new byte[width * height * 4];
        bgra.CopyPixels(pixels, width * 4, 0);

        var maskStride = (width + 31) / 32 * 4;
        var imageBytes = 40 + pixels.Length + (maskStride * height);

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write((ushort)0);
        writer.Write((ushort)2);
        writer.Write((ushort)1);

        writer.Write((byte)(width >= 256 ? 0 : width));
        writer.Write((byte)(height >= 256 ? 0 : height));
        writer.Write((byte)0);
        writer.Write((byte)0);
        writer.Write((ushort)hotspotX);
        writer.Write((ushort)hotspotY);
        writer.Write(imageBytes);
        writer.Write(6 + 16);

        writer.Write(40);
        writer.Write(width);
        writer.Write(height * 2);
        writer.Write((ushort)1);
        writer.Write((ushort)32);
        writer.Write(0);
        writer.Write(pixels.Length + (maskStride * height));
        writer.Write(0);
        writer.Write(0);
        writer.Write(0);
        writer.Write(0);

        for (var y = height - 1; y >= 0; y--)
            writer.Write(pixels, y * width * 4, width * 4);

        var mask = new byte[maskStride];
        for (var y = height - 1; y >= 0; y--)
        {
            Array.Clear(mask);
            for (var x = 0; x < width; x++)
            {
                if (pixels[(((y * width) + x) * 4) + 3] == 0)
                    mask[x / 8] |= (byte)(0x80 >> (x % 8));
            }

            writer.Write(mask);
        }

        writer.Flush();
        return stream.ToArray();
    }
}
