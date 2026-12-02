namespace AudioFool.Core.Art;

/// <summary>
/// The art viewer's zoom and drag (2026-11-30, the user's request). The cover is
/// laid out to fit its frame; zooming scales it inside the frame, which clips it,
/// so the window never changes size. Everything is in the frame's own units (WPF's
/// device-independent pixels), with the frame's top-left corner at 0,0.
/// <para>
/// <see cref="Zoom"/> is relative to that fit: 1 is the whole cover, as the viewer
/// opens, and as far out as it goes. The far end is <see cref="MaxPercent"/> of
/// the file's own pixels on screen. The cover always fills the frame: it can't be
/// dragged so that its edge comes inside.
/// </para>
/// </summary>
public sealed class ArtZoom
{
    /// <summary>The furthest in: one pixel of the file four screen pixels wide.</summary>
    public const double MaxPercent = 400;

    /// <summary>One notch of the mouse wheel, or one press of + or −, zooms by this much.</summary>
    public const double StepFactor = 1.25;

    /// <summary>The wheel's delta for one notch. A touchpad pinch sends smaller ones, which zoom by a part of a step.</summary>
    public const int WheelNotch = 120;

    /// <summary>Closer to the whole cover than this is the whole cover, so rounding never leaves it a hair zoomed in.</summary>
    private const double AtFit = 1.0005;

    private readonly double _nativeWidth;
    private double _pixelsPerDip = 1;

    /// <param name="nativeWidth">The file's own width in pixels (not the viewer's decoded copy, which may be smaller).</param>
    public ArtZoom(double nativeWidth)
    {
        _nativeWidth = nativeWidth > 0 ? nativeWidth : 1;
    }

    /// <summary>The frame's size; 0 until it has been laid out.</summary>
    public double FrameWidth { get; private set; }
    public double FrameHeight { get; private set; }

    /// <summary>The cover's scale over its fitted size: 1 shows it whole.</summary>
    public double Zoom { get; private set; } = 1;

    /// <summary>Where the scaled cover's top-left corner is, in the frame: 0 or less.</summary>
    public double OffsetX { get; private set; }
    public double OffsetY { get; private set; }

    public bool IsZoomed => Zoom > 1;

    /// <summary>Screen pixels across the cover as it is now shown: how wide a bitmap has to be to show it sharp.</summary>
    public double ShownPixelWidth => Zoom * FrameWidth * _pixelsPerDip;

    /// <summary>The file's pixels on screen, as a percentage: 100 is one screen pixel each.</summary>
    public double Percent => ShownPixelWidth / _nativeWidth * 100;

    /// <summary>The furthest <see cref="Zoom"/> goes: <see cref="MaxPercent"/>, or 1 when the fit already shows that much.</summary>
    public double MaxZoom => FrameWidth > 0
        ? Math.Max(1, MaxPercent / 100 * _nativeWidth / (FrameWidth * _pixelsPerDip))
        : 1;

    /// <summary>
    /// The frame was laid out, or resized with the window. The cover stays at the
    /// same size on screen and the point at the frame's centre stays there, as far
    /// as the new frame allows.
    /// </summary>
    public void SetFrame(double width, double height)
    {
        if (width <= 0 || height <= 0)
            return;

        if (FrameWidth <= 0 || !IsZoomed)
        {
            (FrameWidth, FrameHeight) = (width, height);
            Reset();
            return;
        }

        // The point at the centre, as a fraction of the cover.
        var u = ((FrameWidth / 2) - OffsetX) / (FrameWidth * Zoom);
        var v = ((FrameHeight / 2) - OffsetY) / (FrameHeight * Zoom);
        var zoom = Zoom * FrameWidth / width;

        (FrameWidth, FrameHeight) = (width, height);
        Zoom = Clamp(zoom);
        OffsetX = (width / 2) - (u * width * Zoom);
        OffsetY = (height / 2) - (v * height * Zoom);
        KeepCovered();
    }

    /// <summary>The monitor's scale (1.25 at 125%), which decides what 100% is.</summary>
    public void SetPixelsPerDip(double pixelsPerDip)
    {
        if (pixelsPerDip > 0)
        {
            _pixelsPerDip = pixelsPerDip;
            Zoom = Clamp(Zoom);
            KeepCovered();
        }
    }

    /// <summary>
    /// Zooms by <paramref name="factor"/>, keeping the point under (x, y) where it
    /// is. A point outside the frame counts as the nearest point on its edge.
    /// </summary>
    public void ZoomBy(double factor, double x, double y)
    {
        if (FrameWidth <= 0 || factor <= 0)
            return;

        x = Math.Clamp(x, 0, FrameWidth);
        y = Math.Clamp(y, 0, FrameHeight);
        var zoom = Clamp(Zoom * factor);

        OffsetX = x - ((x - OffsetX) * zoom / Zoom);
        OffsetY = y - ((y - OffsetY) * zoom / Zoom);
        Zoom = zoom;
        KeepCovered();
    }

    /// <summary>The wheel's (or a pinch's) delta: a notch is one step, in at the pointer for a positive delta.</summary>
    public void ZoomByWheel(int delta, double x, double y) =>
        ZoomBy(Math.Pow(StepFactor, delta / (double)WheelNotch), x, y);

    /// <summary>One step in (+1) or out (−1), at the frame's centre: the + and − keys.</summary>
    public void Step(int direction) =>
        ZoomBy(Math.Pow(StepFactor, Math.Sign(direction)), FrameWidth / 2, FrameHeight / 2);

    /// <summary>Moves the cover by a drag's distance, as far as it still fills the frame.</summary>
    public void PanBy(double dx, double dy)
    {
        OffsetX += dx;
        OffsetY += dy;
        KeepCovered();
    }

    /// <summary>Back to the whole cover.</summary>
    public void Reset()
    {
        Zoom = 1;
        OffsetX = 0;
        OffsetY = 0;
    }

    private double Clamp(double zoom)
    {
        zoom = Math.Min(zoom, MaxZoom);
        return zoom < AtFit ? 1 : zoom;
    }

    /// <summary>No gap between the cover's edge and the frame's.</summary>
    private void KeepCovered()
    {
        OffsetX = Math.Clamp(OffsetX, FrameWidth - (FrameWidth * Zoom), 0);
        OffsetY = Math.Clamp(OffsetY, FrameHeight - (FrameHeight * Zoom), 0);
    }
}
