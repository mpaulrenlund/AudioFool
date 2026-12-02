using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AudioFool;
using AudioFool.Services;

namespace ThemeLab;

/// <summary>
/// --window artzoom [--theme dark] [--dpi 1.25] (2026-11-30): zooming in the art
/// viewer. A made-up 3000 × 2000 PNG cover, wider than the viewer's 2,000 px copy,
/// with a one-pixel black and white checkerboard in its middle that only the
/// file's own pixels keep sharp. The real viewer is shown off-screen, unactivated,
/// and driven by raised key and wheel events. Checks: it opens on the whole cover
/// with the plain caption; + and − step at the centre, the wheel at the pointer
/// (off-screen, the real pointer is past the frame's bottom-right corner, so that
/// corner); 0 back to the whole cover; the caption's percentage; the hand pointer;
/// the clip only while zoomed; 400% the far end; the full-size file swapped in past
/// the copy, not before (the checkerboard sharper than the copy's at the same zoom;
/// smooth, not hard squares); nothing drawn outside the frame; a tiny cover that
/// can't zoom; the zoom keys. Renders &lt;out&gt;-fit.png, -max.png, -maxcopy.png,
/// -reset.png. "ALL OK". Not covered: a real drag (the pointer can't be moved), a
/// real pinch.
/// </summary>
internal static partial class Program
{
    private static int RunArtZoom(MainWindow main, string outPath, double scale)
    {
        // The full-size swap awaits a decode; as in the app, it has to come back on this thread.
        System.Threading.SynchronizationContext.SetSynchronizationContext(
            new System.Windows.Threading.DispatcherSynchronizationContext(System.Windows.Threading.Dispatcher.CurrentDispatcher));
        var stem = Path.ChangeExtension(Path.GetFullPath(outPath), null);
        var allOk = true;
        void Check(bool ok, string what)
        {
            allOk &= ok;
            Console.WriteLine($"  {(ok ? "OK" : "WRONG")}: {what}");
        }

        var dir = stem + "-scratch";
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, "cover.png");
        WriteZoomCover(file, 3000, 2000);

        try
        {
            var service = new AlbumArtService();
            var album = new AudioFool.Core.Models.Album { Title = "Zoom", ArtistName = "ThemeLab", FolderArtPath = file };
            var art = service.GetFullAlbumArtAsync(album).GetAwaiter().GetResult()!;
            Check(art.PixelWidth == 2000, $"the viewer's copy is capped: {art.PixelWidth}x{art.PixelHeight}");

            var viewer = new ArtWindow(art, "ThemeLab · Zoom", main);
            var root = (FrameworkElement)viewer.Content;
            var view = (Grid)viewer.FindName("ArtView");
            var image = (Image)viewer.FindName("ArtImage");
            var caption = (TextBlock)viewer.FindName("Caption");
            var (vw, vh) = (Math.Ceiling(viewer.Width), Math.Ceiling(viewer.Height));
            viewer.ShowActivated = false;
            viewer.ShowInTaskbar = false;
            viewer.Left = -20000;
            viewer.Top = -20000;
            viewer.Show();
            Settle(300);
            root.Measure(new Size(vw, vh));
            root.Arrange(new Rect(0, 0, vw, vh));
            root.UpdateLayout();
            Settle(300);

            // Rendered first: with --dpi, Save lays the window out at that scale,
            // which is when the viewer learns it.
            Save(root, stem + "-fit.png", vw, vh, scale);
            var (fw, fh) = (view.ActualWidth, view.ActualHeight);
            var frame = view.TransformToAncestor(root).TransformBounds(new Rect(0, 0, fw, fh));
            var ppd = VisualTreeHelper.GetDpi(viewer).PixelsPerDip;
            var fitPercent = fw * ppd / 3000 * 100;
            Console.WriteLine($"artzoom: window {vw}x{vh}  frame {frame.X:0.#},{frame.Y:0.#} {fw:0.#}x{fh:0.#}  pixels per DIP {ppd:0.##}  fit {fitPercent:0.#}%  caption '{caption.Text}'");

            Matrix M() => ((MatrixTransform)image.RenderTransform).Matrix;
            string Zoomed(double zoom) => $"3000 × 2000 · PNG · {zoom * fitPercent:0}%";
            bool Near(double a, double b) => Math.Abs(a - b) < 0.01;
            bool At(double zoom, double x, double y) => Near(M().M11, zoom) && Near(M().M22, zoom) && Near(M().OffsetX, x) && Near(M().OffsetY, y);

            void Press(Key key)
            {
                var source = PresentationSource.FromVisual(viewer)!;
                viewer.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
                Settle(30);
            }

            void Wheel(int delta)
            {
                viewer.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, delta) { RoutedEvent = Mouse.PreviewMouseWheelEvent });
                Settle(30);
            }

            // ------------------------------------------------------------ opens whole
            Check(caption.Text == "3000 × 2000 · PNG", $"opens with the plain caption '{caption.Text}'");
            Check(M().IsIdentity, "opens on the whole cover");
            Check(view.Cursor is null, "no hand pointer at the whole cover");
            Check(!view.ClipToBounds, "no clip at the whole cover (one would shift some of its pixels by a level)");
            Check(ReferenceEquals(image.Source, art), "the capped copy shows at the whole cover");

            // ------------------------------------------------------------ keys
            Press(Key.OemPlus);
            Check(At(1.25, -0.125 * fw, -0.125 * fh), $"+ zooms one step at the centre: {M()}");
            Check(caption.Text == Zoomed(1.25), $"caption while zoomed '{caption.Text}'");
            Check(ReferenceEquals(view.Cursor, HandCursors.Open(viewer)) && !ReferenceEquals(view.Cursor, Cursors.Hand), "the open hand over the zoomed cover (drawn, not Windows' pointing hand)");
            Check(view.ClipToBounds, "the frame clips the zoomed cover");
            var shownAt125 = 1.25 * fw * ppd;
            Settle(300);
            if (shownAt125 <= 2000)
                Check(ReferenceEquals(image.Source, art), $"the copy still shows while it holds enough pixels ({shownAt125:0} px shown, 2000 in the copy)");
            else
                Console.WriteLine($"  (one step already shows {shownAt125:0} px, past the copy: its check is skipped)");
            Press(Key.Add);
            Check(Near(M().M11, 1.5625), $"keypad + another step: {M().M11:0.####}");
            Press(Key.OemMinus);
            Press(Key.Subtract);
            Check(M().IsIdentity && caption.Text == "3000 × 2000 · PNG" && view.Cursor is null, $"− twice back to the whole cover, caption '{caption.Text}'");

            // ------------------------------------------------------------ wheel
            var pointer = Mouse.PrimaryDevice.GetPosition(view);
            Console.WriteLine($"  the real pointer is at {pointer.X:0},{pointer.Y:0} in the frame");
            var corner = pointer.X >= fw && pointer.Y >= fh;
            Wheel(120);
            if (corner)
                Check(At(1.25, -0.25 * fw, -0.25 * fh), $"a wheel notch zooms one step at the bottom-right corner: {M()}");
            else
                Check(Near(M().M11, 1.25), $"a wheel notch zooms one step: {M()}");
            Wheel(-120);
            Check(M().IsIdentity, "and back a notch to the whole cover");
            Wheel(30);
            Check(Near(M().M11, Math.Pow(1.25, 0.25)), $"a pinch's quarter notch zooms a quarter step: {M().M11:0.####}");
            Press(Key.D0);
            Check(M().IsIdentity && caption.Text == "3000 × 2000 · PNG", "0 back to the whole cover");
            Wheel(120);
            Press(Key.NumPad0);
            Check(M().IsIdentity, "keypad 0 too");
            Wheel(-360);
            Check(M().IsIdentity, "no further out than the whole cover");

            // ------------------------------------------------------------ far end
            for (var i = 0; i < 40; i++)
                Press(Key.OemPlus);

            Check(caption.Text == "3000 × 2000 · PNG · 400%", $"40 steps in stop at 400% of the file: '{caption.Text}'");
            var maxZoom = 4 / (fw * ppd / 3000);
            Check(At(maxZoom, (fw / 2) - (fw / 2 * maxZoom), (fh / 2) - (fh / 2 * maxZoom)), $"still centred: {M()}");
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (((BitmapSource)image.Source).PixelWidth != 3000 && DateTime.UtcNow < deadline)
                Settle(50);
            var shown = (BitmapSource)image.Source;
            Check(shown.PixelWidth == 3000 && shown.PixelHeight == 2000, $"the file's own pixels swapped in: {shown.PixelWidth}x{shown.PixelHeight}");
            Check(Near(view.ActualWidth, fw) && Near(view.ActualHeight, fh), $"the frame kept its size: {view.ActualWidth:0.##}x{view.ActualHeight:0.##}");
            Save(root, stem + "-max.png", vw, vh, scale);

            // The same zoom drawn from the capped copy, for comparison: put back after.
            image.Source = art;
            Settle(100);
            Save(root, stem + "-maxcopy.png", vw, vh, scale);
            image.Source = shown;
            Settle(100);

            var fit = ReadBgra(stem + "-fit.png", out var bw, out var bh);
            var max = ReadBgra(stem + "-max.png", out _, out _);
            var maxCopy = ReadBgra(stem + "-maxcopy.png", out _, out _);
            var px = frame with { X = frame.X * scale, Y = frame.Y * scale, Width = frame.Width * scale, Height = frame.Height * scale };
            var (cx, cy) = ((int)(px.X + (px.Width / 2) - 20), (int)(px.Y + (px.Height / 2) - 20));
            var spread = LumaSpread(max, bw, cx, cy, 40);
            var spreadCopy = LumaSpread(maxCopy, bw, cx, cy, 40);
            var spreadFit = LumaSpread(fit, bw, cx, cy, 40);
            // Smooth past 100% (the approved plan), so a 1 px checkerboard is blended, not black and white.
            Check(spread > spreadCopy + 40, $"the file's own pixels are sharper at 400% than the copy's (luma spread {spread:0} against {spreadCopy:0}; {spreadFit:0} at the whole cover)");

            // Outside the frame nothing moved but the caption's text.
            var captionTop = caption.TransformToAncestor(root).Transform(new Point(0, 0)).Y * scale;
            var outside = 0;
            for (var y = 0; y < bh && y < captionTop - 1; y++)
            {
                for (var x = 0; x < bw; x++)
                {
                    if (x >= px.X - 1 && x < px.Right + 1 && y >= px.Y - 1 && y < px.Bottom + 1)
                        continue;
                    var i = ((y * bw) + x) * 4;
                    if (fit[i] != max[i] || fit[i + 1] != max[i + 1] || fit[i + 2] != max[i + 2])
                        outside++;
                }
            }

            Check(outside == 0, $"nothing drawn outside the frame at 400% ({outside} pixels differ above the caption)");

            // A drag's pointer: the press itself needs the real pointer over the
            // cover, so the drag's state is set as the press sets it.
            var dragFrom = typeof(ArtWindow).GetField("_dragFrom", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var showPointer = typeof(ArtWindow).GetMethod("ShowPointer", BindingFlags.Instance | BindingFlags.NonPublic)!;
            dragFrom.SetValue(viewer, (Point?)new Point(fw / 2, fh / 2));
            showPointer.Invoke(viewer, null);
            Check(ReferenceEquals(view.Cursor, HandCursors.Closed(viewer)) && !ReferenceEquals(view.Cursor, HandCursors.Open(viewer)), "the closed hand while dragging");
            dragFrom.SetValue(viewer, null);
            showPointer.Invoke(viewer, null);
            Check(ReferenceEquals(view.Cursor, HandCursors.Open(viewer)), "the open hand again after it");

            Press(Key.D0);
            Check(M().IsIdentity && caption.Text == "3000 × 2000 · PNG" && view.Cursor is null, "0 from 400% back to the whole cover");
            Save(root, stem + "-reset.png", vw, vh, scale);
            var reset = ReadBgra(stem + "-reset.png", out _, out _);
            var differ = 0;
            for (var i = 0; i < fit.Length; i += 4)
                if (fit[i] != reset[i] || fit[i + 1] != reset[i + 1] || fit[i + 2] != reset[i + 2])
                    differ++;
            Console.WriteLine($"  reset against the first render: {differ} pixels differ (inside the frame the full-size file is drawn now, not the copy)");
            Check(Near(view.ActualWidth, fw) && Near(view.ActualHeight, fh), "the frame is where it was");
            viewer.Close();

            // ------------------------------------------------------------ a tiny cover
            var tiny = BitmapSource.Create(2, 2, 96, 96, PixelFormats.Bgr32, null, new byte[16], 8);
            var small = new ArtWindow(tiny, "ThemeLab · Tiny", main) { ShowActivated = false, ShowInTaskbar = false, Left = -20000, Top = -20000 };
            small.Show();
            Settle(300);
            small.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(small)!, 0, Key.OemPlus) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            Settle(30);
            var smallImage = (Image)small.FindName("ArtImage");
            Check(((MatrixTransform)smallImage.RenderTransform).Matrix.IsIdentity && ((TextBlock)small.FindName("Caption")).Text == "2 × 2",
                "a 2 px cover, already past 400% at the whole cover, doesn't zoom");
            small.Close();

            // ------------------------------------------------------------ the keys
            var zoomKey = typeof(ArtWindow).GetMethod("ZoomKey", BindingFlags.Static | BindingFlags.NonPublic)!;
            var closesOn = typeof(ArtWindow).GetMethod("ClosesOn", BindingFlags.Static | BindingFlags.NonPublic)!;
            int? ZoomKey(Key k, ModifierKeys m) => (int?)zoomKey.Invoke(null, [k, m]);
            var none = ModifierKeys.None;
            Check(ZoomKey(Key.OemPlus, none) == 1 && ZoomKey(Key.Add, none) == 1, "+ and keypad + step in");
            Check(ZoomKey(Key.OemPlus, ModifierKeys.Shift) == 1, "Shift+= (a US +) steps in");
            Check(ZoomKey(Key.OemPlus, ModifierKeys.Control) == 1 && ZoomKey(Key.OemMinus, ModifierKeys.Control) == -1 && ZoomKey(Key.D0, ModifierKeys.Control) == 0, "with Ctrl too, as a browser");
            Check(ZoomKey(Key.OemMinus, none) == -1 && ZoomKey(Key.Subtract, none) == -1, "− and keypad − step out");
            Check(ZoomKey(Key.D0, none) == 0 && ZoomKey(Key.NumPad0, none) == 0, "0 and keypad 0 go back to the whole cover");
            Check(ZoomKey(Key.OemPlus, ModifierKeys.Alt) is null && ZoomKey(Key.OemPlus, ModifierKeys.Windows) is null, "not with Alt or the Windows key");
            Check(ZoomKey(Key.D, ModifierKeys.Control) is null && ZoomKey(Key.Escape, none) is null && ZoomKey(Key.D1, none) is null, "other keys aren't zoom keys");
            Check((bool)closesOn.Invoke(null, [Key.Escape, none, false])! && (bool)closesOn.Invoke(null, [Key.D, ModifierKeys.Control, false])!, "Escape and Ctrl+D still close");

            // ------------------------------------------------------------ the hands
            Check(HandCursors.SizeFor(1, 32) == 32 && HandCursors.SizeFor(1.25, 32) == 40 && HandCursors.SizeFor(1.5, 32) == 48
                  && HandCursors.SizeFor(2, 32) == 64 && HandCursors.SizeFor(1, 48) == 48 && HandCursors.SizeFor(4, 128) == 256,
                "pointer size: the pointer size setting times the monitor's scale, at most 256");
            int[] sizes = [32, 40, 48, 56, 64, 96, 128];
            foreach (var size in sizes)
            {
                foreach (var closed in new[] { false, true })
                {
                    var hand = HandCursors.Draw(closed, size);
                    var hp = new byte[size * size * 4];
                    hand.CopyPixels(hp, size * 4, 0);
                    int A(int x, int y) => hp[(((y * size) + x) * 4) + 3];
                    int Luma(int x, int y) => hp[((y * size) + x) * 4 + 1];
                    var edge = Enumerable.Range(0, size).Any(i => A(i, 0) > 0 || A(i, size - 1) > 0 || A(0, i) > 0 || A(size - 1, i) > 0);
                    var white = 0;
                    var black = 0;
                    var grey = 0;
                    for (var y = 0; y < size; y++)
                    {
                        for (var x = 0; x < size; x++)
                        {
                            if (A(x, y) == 0)
                                continue;
                            if (A(x, y) == 255 && Luma(x, y) >= 250)
                                white++;
                            else if (A(x, y) == 255 && Luma(x, y) <= 5)
                                black++;
                            else
                                grey++;
                        }
                    }

                    // The outline is the black and the in-between (its curves, and
                    // every edge off the pixel grid at sizes other than 32).
                    var (hx, hy) = HandCursors.Hotspot(closed, size);
                    Check(hand.PixelWidth == size && !edge && white > size && black > 0 && black + grey > 2 * size && A(hx, hy) == 255 && Luma(hx, hy) >= 250,
                        $"{(closed ? "closed" : "open")} hand at {size} px: within its square, {white} white, {black} black and {grey} in-between pixels, the hotspot ({hx},{hy}) on the palm");
                }
            }

            SavePointerSheet(stem + "-pointers.png", sizes);
            Console.WriteLine($"  wrote {stem}-pointers.png");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch (IOException) { }
        }

        Console.WriteLine(allOk ? "ALL OK" : "SOMETHING WRONG");
        return allOk ? 0 : 1;
    }

    /// <summary>
    /// Both hands at each size, as drawn, on the Light and the Dark window colours,
    /// and the 32 px ones again four times over with hard pixels, to look at.
    /// </summary>
    private static void SavePointerSheet(string path, int[] sizes)
    {
        const int gap = 12;
        var rowWidth = sizes.Sum(s => (2 * s) + gap) + gap;
        var height = (2 * (sizes.Max() + gap)) + (4 * 32) + (2 * gap);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            Color[] backs = [Color.FromRgb(0xD6, 0xD3, 0xCF), Color.FromRgb(0x14, 0x14, 0x16)];
            for (var row = 0; row < 2; row++)
            {
                var top = row * (sizes.Max() + gap);
                dc.DrawRectangle(new SolidColorBrush(backs[row]), null, new Rect(0, top, rowWidth, sizes.Max() + gap));
                var x = (double)gap;
                foreach (var size in sizes)
                {
                    dc.DrawImage(HandCursors.Draw(false, size), new Rect(x, top + (gap / 2), size, size));
                    dc.DrawImage(HandCursors.Draw(true, size), new Rect(x + size, top + (gap / 2), size, size));
                    x += (2 * size) + gap;
                }
            }

            var big = (2 * (sizes.Max() + gap)) + gap;
            dc.DrawRectangle(new SolidColorBrush(backs[0]), null, new Rect(0, big - gap, rowWidth, (4 * 32) + (2 * gap)));
            RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.NearestNeighbor);
            dc.DrawImage(HandCursors.Draw(false, 32), new Rect(gap, big, 128, 128));
            dc.DrawImage(HandCursors.Draw(true, 32), new Rect(gap + 140, big, 128, 128));
        }

        var bitmap = new RenderTargetBitmap(rowWidth, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    /// <summary>A soft colour gradient with a 300 × 300 one-pixel black and white checkerboard in the middle.</summary>
    private static void WriteZoomCover(string path, int width, int height)
    {
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var i = ((y * width) + x) * 4;
                if (Math.Abs(x - (width / 2)) < 150 && Math.Abs(y - (height / 2)) < 150)
                {
                    var v = (byte)(((x + y) & 1) == 0 ? 0 : 255);
                    (pixels[i], pixels[i + 1], pixels[i + 2]) = (v, v, v);
                }
                else
                {
                    pixels[i] = (byte)(60 + (120 * y / height));
                    pixels[i + 1] = (byte)(90 + (100 * x / width));
                    pixels[i + 2] = (byte)(160 - (100 * x / width));
                }

                pixels[i + 3] = 255;
            }
        }

        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private static byte[] ReadBgra(string path, out int width, out int height)
    {
        var frame = BitmapFrame.Create(new Uri(path), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        var bgra = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
        (width, height) = (bgra.PixelWidth, bgra.PixelHeight);
        var pixels = new byte[width * height * 4];
        bgra.CopyPixels(pixels, width * 4, 0);
        return pixels;
    }

    /// <summary>The brightest less the darkest pixel's luma in a square: 255 for black beside white, near 0 for grey mush.</summary>
    private static double LumaSpread(byte[] bgra, int width, int left, int top, int side)
    {
        double lo = 255, hi = 0;
        for (var y = top; y < top + side; y++)
        {
            for (var x = left; x < left + side; x++)
            {
                var i = ((y * width) + x) * 4;
                var luma = (0.0722 * bgra[i]) + (0.7152 * bgra[i + 1]) + (0.2126 * bgra[i + 2]);
                lo = Math.Min(lo, luma);
                hi = Math.Max(hi, luma);
            }
        }

        return hi - lo;
    }
}
