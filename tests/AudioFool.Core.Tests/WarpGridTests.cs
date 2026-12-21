using AudioFool.Core.Visualizer;

namespace AudioFool.Core.Tests;

public class WarpGridTests
{
    private const double Frame = 1.0 / 60;

    private static MilkValues Still() => new() { Warp = 0 };

    /// <summary>The point at MilkDrop's grid column <paramref name="x"/> and row <paramref name="y"/> (row 0 at the bottom).</summary>
    private static int At(WarpGrid grid, int x, int y) => y * (grid.Columns + 1) + x;

    [Fact]
    public void With_no_motion_every_point_reads_where_it_is()
    {
        var grid = new WarpGrid();
        grid.SetSize(1920, 1080);

        grid.Compute(Still(), time: 3, Frame, motion: null);

        for (var n = 0; n < grid.VertexCount; n++)
        {
            Assert.Equal(grid.UOrig[n], grid.U[n], 5);
            Assert.Equal(grid.VOrig[n], grid.V[n], 5);
        }
    }

    [Fact]
    public void The_grid_is_MilkDrop_s()
    {
        var grid = new WarpGrid();

        Assert.Equal(49 * 37, grid.VertexCount);
        Assert.Equal(-1, grid.X[At(grid, 0, 0)]);
        Assert.Equal(-1, grid.Y[At(grid, 0, 0)]);       // row 0 at the bottom
        Assert.Equal(1, grid.VOrig[At(grid, 0, 0)]);    // which is the bottom of the picture
        Assert.Equal(0, grid.VOrig[At(grid, 0, 36)]);
    }

    [Fact]
    public void Zoom_reads_nearer_the_middle()
    {
        // MilkDrop: u = x * 0.5 / zoom + 0.5 on a square picture.
        var grid = new WarpGrid();
        var values = Still();
        values.Zoom = 1.1;

        grid.Compute(values, 0, Frame, null);

        var right = At(grid, 48, 18);
        Assert.Equal(0.5 + 0.5 / 1.1, grid.U[right], 5);
        Assert.Equal(0.5, grid.V[right], 5);
        Assert.Equal(0.5, grid.U[At(grid, 24, 18)], 5);
    }

    [Fact]
    public void Rotation_turns_about_the_centre()
    {
        var grid = new WarpGrid();
        var values = Still();
        values.Rot = 0.1;

        grid.Compute(values, 0, Frame, null);

        var right = At(grid, 48, 18);
        Assert.Equal(0.5 + 0.5 * Math.Cos(0.1), grid.U[right], 5);
        Assert.Equal(0.5 + 0.5 * Math.Sin(0.1), grid.V[right], 5);
    }

    [Fact]
    public void Drift_and_stretch_move_the_point_read()
    {
        var grid = new WarpGrid();
        var values = Still();
        values.Dx = 0.01;
        values.Dy = -0.02;
        values.Sx = 2;

        grid.Compute(values, 0, Frame, null);

        var right = At(grid, 48, 18);
        Assert.Equal((1 - 0.5) / 2 + 0.5 - 0.01, grid.U[right], 5);
        Assert.Equal(0.5 + 0.02, grid.V[right], 5);
    }

    [Fact]
    public void A_second_looks_the_same_at_any_frame_rate()
    {
        // 60 frames of zoom 1.02 at 60 Hz, 144 at 144 Hz: the same 1.02^60 in the end.
        var at60 = Enumerable.Repeat(WarpGrid.PerFrame(1.02, 1.0 / 60), 60).Aggregate(1.0, (a, b) => a * b);
        var at144 = Enumerable.Repeat(WarpGrid.PerFrame(1.02, 1.0 / 144), 144).Aggregate(1.0, (a, b) => a * b);
        Assert.Equal(Math.Pow(1.02, 60), at60, 9);
        Assert.Equal(at60, at144, 9);

        // And the grid uses it: a 144 Hz frame zooms by 1.02^(60/144).
        var grid = new WarpGrid();
        var values = Still();
        values.Zoom = 1.02;
        values.Rot = 0.01;
        grid.Compute(values, 0, 1.0 / 144, null);
        var right = At(grid, 48, 18);
        var zoom = Math.Pow(1.02, 60.0 / 144);
        var turn = 0.01 * 60 / 144;
        Assert.Equal(0.5 + 0.5 / zoom * Math.Cos(turn), grid.U[right], 5);
    }

    [Fact]
    public void A_wide_picture_has_MilkDrop_s_aspect_rad_and_ang()
    {
        var grid = new WarpGrid();
        grid.SetSize(1920, 1080);

        Assert.Equal(1, grid.AspectX);
        Assert.Equal(0.5625, grid.AspectY, 6);
        Assert.Equal(Math.Sqrt(1 + 0.5625 * 0.5625), grid.Rad[At(grid, 48, 36)], 5);
        Assert.Equal(0, grid.Rad[At(grid, 24, 18)]);
        Assert.Equal(0, grid.Ang[At(grid, 24, 18)]);
        Assert.Equal(Math.PI / 2, grid.Ang[At(grid, 24, 36)], 5);
    }

    private sealed class Recorder : IVertexMotion
    {
        public readonly List<VertexPoint> Points = [];
        public double AddZoom;

        public void Move(ref VertexMotion m, in VertexPoint p)
        {
            Points.Add(p);
            m.Zoom += AddZoom;
        }
    }

    [Fact]
    public void Per_vertex_motion_sees_MilkDrop_s_x_and_y_and_changes_the_point()
    {
        var grid = new WarpGrid();
        var recorder = new Recorder { AddZoom = 0.1 };

        grid.Compute(Still(), 0, Frame, recorder);

        Assert.Equal(grid.VertexCount, recorder.Points.Count);
        var topLeft = recorder.Points[At(grid, 0, 36)];
        Assert.Equal(0, topLeft.X, 6);
        Assert.Equal(0, topLeft.Y, 6);
        Assert.Equal(0.5 + 0.5 / 1.1, grid.U[At(grid, 48, 18)], 5);
    }

    [Fact]
    public void A_change_of_scene_mixes_the_points()
    {
        var grid = new WarpGrid();
        var zoomed = Still();
        zoomed.Zoom = 1.1;

        grid.Compute(zoomed, 0, Frame, null);
        grid.BlendWith(Still(), 0, Frame, null, newWeight: 0.25);

        var right = At(grid, 48, 18);
        Assert.Equal(0.25 * (0.5 + 0.5 / 1.1) + 0.75 * 1.0, grid.U[right], 5);
    }

    [Fact]
    public void The_triangles_cover_the_grid()
    {
        var grid = new WarpGrid();
        var triangles = grid.Triangles();

        Assert.Equal(48 * 36 * 6, triangles.Length);
        Assert.All(triangles, i => Assert.InRange(i, 0, grid.VertexCount - 1));
        Assert.Equal(grid.VertexCount, triangles.Distinct().Count());
    }

    [Fact]
    public void A_frame_allocates_nothing()
    {
        var grid = new WarpGrid();
        var values = new MilkValues();
        var motion = new TunnelScene();
        grid.Compute(values, 0, Frame, motion);

        Assert.Equal(0, Allocations.Fewest(() =>
        {
            for (var i = 0; i < 5; i++)
            {
                grid.Compute(values, i * Frame, Frame, motion);
                grid.BlendWith(values, i * Frame, Frame, null, 0.5);
            }
        }));
    }
}
