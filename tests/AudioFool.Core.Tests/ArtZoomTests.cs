using AudioFool.Core.Art;

namespace AudioFool.Core.Tests;

public class ArtZoomTests
{
    private const double Tolerance = 1e-9;

    /// <summary>A 3000 px cover in a 600 × 600 frame at 100% scaling: the fit shows 20%.</summary>
    private static ArtZoom Framed(double nativeWidth = 3000, double width = 600, double height = 600)
    {
        var zoom = new ArtZoom(nativeWidth);
        zoom.SetFrame(width, height);
        return zoom;
    }

    /// <summary>Where a point of the frame lands on the cover, as a fraction of it.</summary>
    private static (double U, double V) CoverPointAt(ArtZoom zoom, double x, double y) =>
        ((x - zoom.OffsetX) / (zoom.FrameWidth * zoom.Zoom), (y - zoom.OffsetY) / (zoom.FrameHeight * zoom.Zoom));

    [Fact]
    public void Opens_on_the_whole_cover()
    {
        var zoom = Framed();

        Assert.Equal(1, zoom.Zoom);
        Assert.False(zoom.IsZoomed);
        Assert.Equal((0.0, 0.0), (zoom.OffsetX, zoom.OffsetY));
        Assert.Equal(20, zoom.Percent, Tolerance);
    }

    [Fact]
    public void Zooming_keeps_the_point_under_the_pointer()
    {
        var zoom = Framed();
        var before = CoverPointAt(zoom, 150, 420);

        zoom.ZoomBy(2, 150, 420);
        zoom.ZoomByWheel(240, 150, 420);

        Assert.Equal(2 * 1.25 * 1.25, zoom.Zoom, Tolerance);
        var after = CoverPointAt(zoom, 150, 420);
        Assert.Equal(before.U, after.U, Tolerance);
        Assert.Equal(before.V, after.V, Tolerance);
    }

    [Fact]
    public void A_wheel_notch_and_a_key_are_one_step_and_a_pinch_part_of_one()
    {
        var zoom = Framed();

        zoom.ZoomByWheel(ArtZoom.WheelNotch, 300, 300);
        Assert.Equal(ArtZoom.StepFactor, zoom.Zoom, Tolerance);

        zoom.Step(+1);
        Assert.Equal(ArtZoom.StepFactor * ArtZoom.StepFactor, zoom.Zoom, Tolerance);

        zoom.Step(-1);
        zoom.ZoomByWheel(-ArtZoom.WheelNotch / 4, 300, 300);
        Assert.Equal(ArtZoom.StepFactor * Math.Pow(ArtZoom.StepFactor, -0.25), zoom.Zoom, Tolerance);
    }

    [Fact]
    public void Zooming_out_stops_at_the_whole_cover()
    {
        var zoom = Framed();
        zoom.ZoomBy(3, 100, 100);
        zoom.PanBy(-500, -500);

        for (var i = 0; i < 20; i++)
            zoom.ZoomByWheel(-ArtZoom.WheelNotch, 50, 550);

        Assert.Equal(1, zoom.Zoom);
        Assert.False(zoom.IsZoomed);
        Assert.Equal((0.0, 0.0), (zoom.OffsetX, zoom.OffsetY));
    }

    [Fact]
    public void Pinching_in_and_back_out_ends_exactly_on_the_whole_cover()
    {
        var zoom = Framed();
        for (var i = 0; i < 37; i++)
            zoom.ZoomByWheel(7, 113, 457);   // a pinch's small deltas
        Assert.True(zoom.IsZoomed);

        for (var i = 0; i < 37; i++)
            zoom.ZoomByWheel(-7, 113, 457);

        Assert.Equal(1, zoom.Zoom);
        Assert.False(zoom.IsZoomed);
        Assert.Equal((0.0, 0.0), (zoom.OffsetX, zoom.OffsetY));
    }

    [Fact]
    public void Zooming_in_stops_at_four_hundred_percent_of_the_file()
    {
        var zoom = Framed();

        for (var i = 0; i < 40; i++)
            zoom.Step(+1);

        Assert.Equal(ArtZoom.MaxPercent, zoom.Percent, Tolerance);
        Assert.Equal(20, zoom.Zoom, Tolerance);   // 20% at fit, so 20 times
        Assert.Equal(12000, zoom.ShownPixelWidth, Tolerance);
    }

    [Fact]
    public void The_monitor_scale_decides_what_a_hundred_percent_is()
    {
        var zoom = Framed();
        zoom.SetPixelsPerDip(1.5);

        Assert.Equal(30, zoom.Percent, Tolerance);   // 600 DIPs are 900 screen pixels
        Assert.Equal(4000.0 / 300, zoom.MaxZoom, Tolerance);
    }

    [Fact]
    public void A_cover_already_shown_at_four_hundred_percent_does_not_zoom()
    {
        // A 100 px cover stretched to the viewer's smallest frame.
        var zoom = Framed(nativeWidth: 100, width: 400, height: 400);

        zoom.Step(+1);
        zoom.ZoomByWheel(ArtZoom.WheelNotch * 3, 10, 10);

        Assert.Equal(1, zoom.MaxZoom);
        Assert.False(zoom.IsZoomed);
    }

    [Fact]
    public void The_cover_always_fills_the_frame()
    {
        var zoom = Framed(width: 600, height: 400);
        zoom.ZoomBy(2, 0, 0);

        zoom.PanBy(1000, 1000);
        Assert.Equal((0.0, 0.0), (zoom.OffsetX, zoom.OffsetY));

        zoom.PanBy(-5000, -5000);
        Assert.Equal((-600.0, -400.0), (zoom.OffsetX, zoom.OffsetY));

        zoom.PanBy(250, 100);
        Assert.Equal((-350.0, -300.0), (zoom.OffsetX, zoom.OffsetY));
    }

    [Fact]
    public void A_drag_at_the_whole_cover_does_nothing()
    {
        var zoom = Framed();

        zoom.PanBy(80, -40);

        Assert.Equal((0.0, 0.0), (zoom.OffsetX, zoom.OffsetY));
    }

    [Fact]
    public void A_pointer_outside_the_frame_zooms_at_its_nearest_edge()
    {
        var outside = Framed();
        var edge = Framed();

        outside.ZoomBy(2, 300, 9000);   // over the caption below the cover
        edge.ZoomBy(2, 300, 600);

        Assert.Equal((edge.OffsetX, edge.OffsetY), (outside.OffsetX, outside.OffsetY));
        Assert.Equal(-600, outside.OffsetY, Tolerance);
    }

    [Fact]
    public void Zooming_in_and_back_out_at_the_same_point_returns_to_the_start()
    {
        var zoom = Framed();
        zoom.ZoomBy(4, 200, 200);
        var (x, y) = (zoom.OffsetX, zoom.OffsetY);

        zoom.ZoomBy(2, 410, 130);
        zoom.ZoomBy(0.5, 410, 130);

        Assert.Equal(4, zoom.Zoom, Tolerance);
        Assert.Equal(x, zoom.OffsetX, Tolerance);
        Assert.Equal(y, zoom.OffsetY, Tolerance);
    }

    [Fact]
    public void Resizing_the_window_keeps_the_size_on_screen_and_the_centre()
    {
        var zoom = Framed();
        zoom.ZoomBy(5, 120, 480);   // 100%
        var percent = zoom.Percent;
        var centre = CoverPointAt(zoom, 300, 300);

        zoom.SetFrame(900, 900);

        Assert.Equal(percent, zoom.Percent, Tolerance);
        Assert.Equal(3000, 900 * zoom.Zoom, Tolerance);
        var after = CoverPointAt(zoom, 450, 450);
        Assert.Equal(centre.U, after.U, Tolerance);
        Assert.Equal(centre.V, after.V, Tolerance);
    }

    [Fact]
    public void Growing_the_window_past_the_zoom_shows_the_whole_cover()
    {
        var zoom = Framed();
        zoom.ZoomBy(1.5, 300, 300);   // a 900 px cover on screen

        zoom.SetFrame(1000, 1000);

        Assert.False(zoom.IsZoomed);
        Assert.Equal((0.0, 0.0), (zoom.OffsetX, zoom.OffsetY));
    }

    [Fact]
    public void Resizing_at_the_whole_cover_stays_there()
    {
        var zoom = Framed();

        zoom.SetFrame(450, 450);

        Assert.False(zoom.IsZoomed);
        Assert.Equal(15, zoom.Percent, Tolerance);
    }

    [Fact]
    public void Reset_goes_back_to_the_whole_cover()
    {
        var zoom = Framed();
        zoom.ZoomBy(6, 500, 100);

        zoom.Reset();

        Assert.Equal(1, zoom.Zoom);
        Assert.Equal((0.0, 0.0), (zoom.OffsetX, zoom.OffsetY));
    }

    [Fact]
    public void Nothing_moves_before_the_frame_is_laid_out()
    {
        var zoom = new ArtZoom(3000);

        zoom.Step(+1);
        zoom.ZoomByWheel(ArtZoom.WheelNotch, 10, 10);
        zoom.PanBy(10, 10);

        Assert.Equal(1, zoom.Zoom);
        Assert.Equal((0.0, 0.0), (zoom.OffsetX, zoom.OffsetY));
    }
}
