using System.Text.Json;
using AudioFool.Core.Settings;

namespace AudioFool.Core.Tests;

/// <summary>
/// AppSettings.VisualizerIntensity and VisualizerWindow: 5 and nothing when missing,
/// saved and read back, the intensity kept between 1 and 10. A file saved by
/// session 58's visualizer (the same keys) loads as it was.
/// </summary>
public class VisualizerSettingTests
{
    [Fact]
    public void A_file_without_them_is_at_5_with_no_place()
    {
        var settings = JsonSerializer.Deserialize<AppSettings>("""{"Volume":1.0}""")!;

        Assert.Equal(5, settings.VisualizerIntensity);
        Assert.Null(settings.VisualizerWindow);
        Assert.Equal(5, new AppSettings().VisualizerIntensity);
    }

    [Fact]
    public void They_are_saved_and_read_back()
    {
        var json = JsonSerializer.Serialize(new AppSettings
        {
            VisualizerIntensity = 8,
            VisualizerWindow = new WindowBounds(10, 20, 960, 540, Maximized: false),
        });

        Assert.Contains("\"VisualizerIntensity\":8", json);
        var back = JsonSerializer.Deserialize<AppSettings>(json)!;
        Assert.Equal(8, back.VisualizerIntensity);
        Assert.Equal(960, back.VisualizerWindow!.Width);
    }

    [Fact]
    public void A_file_from_the_first_visualizer_loads_as_it_was()
    {
        var settings = JsonSerializer.Deserialize<AppSettings>(
            """{"VisualizerIntensity":8,"VisualizerWindow":{"Left":10,"Top":20,"Width":960,"Height":540},"Volume":0.5}""")!;

        Assert.Equal(8, settings.VisualizerIntensity);
        Assert.Equal(20, settings.VisualizerWindow!.Top);
        Assert.Equal(0.5, settings.Volume);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-3, 1)]
    [InlineData(11, 10)]
    [InlineData(99, 10)]
    public void A_number_out_of_range_is_brought_in(int saved, int expected)
    {
        var settings = JsonSerializer.Deserialize<AppSettings>($$"""{"VisualizerIntensity":{{saved}},"Volume":0.5}""")!;

        Assert.Equal(expected, settings.VisualizerIntensity);
        Assert.Equal(0.5, settings.Volume);
    }

    [Fact]
    public void The_timing_nudges_are_0_when_missing_and_kept_apart_per_mode()
    {
        var missing = JsonSerializer.Deserialize<AppSettings>("""{"Volume":1.0}""")!;
        Assert.Equal(0, missing.VisualizerDelayMs);
        Assert.Equal(0, missing.VisualizerDelayBitPerfectMs);

        var json = JsonSerializer.Serialize(new AppSettings { VisualizerDelayMs = 10, VisualizerDelayBitPerfectMs = -25 });
        var back = JsonSerializer.Deserialize<AppSettings>(json)!;
        Assert.Equal(10, back.VisualizerDelayMs);
        Assert.Equal(-25, back.VisualizerDelayBitPerfectMs);
    }

    [Theory]
    [InlineData(500, AppSettings.VisualizerDelayMaxMs)]
    [InlineData(-500, -AppSettings.VisualizerDelayMaxMs)]
    [InlineData(-40, -40)]
    public void A_timing_nudge_out_of_range_is_brought_in(int saved, int expected)
    {
        var settings = JsonSerializer.Deserialize<AppSettings>(
            $$"""{"VisualizerDelayMs":{{saved}},"VisualizerDelayBitPerfectMs":{{saved}}}""")!;

        Assert.Equal(expected, settings.VisualizerDelayMs);
        Assert.Equal(expected, settings.VisualizerDelayBitPerfectMs);
    }
}
