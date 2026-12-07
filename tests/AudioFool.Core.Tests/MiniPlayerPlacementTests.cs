using AudioFool.Core.Settings;

namespace AudioFool.Core.Tests;

public class MiniPlayerPlacementTests
{
    [Fact]
    public void It_sits_in_the_bottom_right_corner_above_a_bottom_taskbar()
    {
        // 1920x1080 with a 48 px taskbar at the bottom.
        var (left, top) = MiniPlayerPlacement.BottomRight(0, 0, 1920, 1032, 340, 92, 16);

        Assert.Equal(1920 - 340 - 16, left);
        Assert.Equal(1032 - 92 - 16, top);
    }

    [Fact]
    public void It_follows_the_work_area_when_the_taskbar_is_on_the_right()
    {
        var (left, top) = MiniPlayerPlacement.BottomRight(0, 0, 1872, 1080, 340, 92, 16);

        Assert.Equal(1872 - 340 - 16, left);
        Assert.Equal(1080 - 92 - 16, top);
    }

    [Fact]
    public void A_window_too_big_for_the_corner_stays_on_the_work_area()
    {
        var (left, top) = MiniPlayerPlacement.BottomRight(100, 50, 400, 120, 340, 92, 16);

        Assert.Equal(100, left);
        Assert.Equal(50, top);
    }
}
