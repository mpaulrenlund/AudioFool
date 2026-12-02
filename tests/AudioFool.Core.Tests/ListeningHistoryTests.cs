using AudioFool.Core.History;
using AudioFool.Core.Models;

namespace AudioFool.Core.Tests;

/// <summary>Listening History's wording of times, and its matching of names to the library.</summary>
public class ListeningHistoryTests
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.CreateCustomTimeZone("Test", TimeSpan.FromHours(-5), "Test", "Test");
    private static readonly DateTimeOffset Now = new(2026, 11, 2, 15, 0, 0, TimeSpan.FromHours(-5));

    private static string Ago(TimeSpan before) => HistoryTime.Ago(Now - before, Now, Zone);

    [Fact]
    public void Times_read_as_minutes_hours_yesterday_then_a_date()
    {
        Assert.Equal("Just now", Ago(TimeSpan.FromSeconds(40)));
        Assert.Equal("12 min ago", Ago(TimeSpan.FromMinutes(12)));
        Assert.Equal("1 hour ago", Ago(TimeSpan.FromMinutes(75)));
        Assert.Equal("14 hours ago", Ago(TimeSpan.FromHours(14.5)));
        Assert.Equal("Yesterday", Ago(TimeSpan.FromHours(16)));
        Assert.Equal("Oct 30", Ago(TimeSpan.FromDays(3)));
        Assert.Equal("Dec 30, 2025", Ago(TimeSpan.FromDays(307)));
    }

    // ----------------------------------------------------------- matching

    private static Track T(string title, string artist, string album, string albumArtist = "", string? path = null) => new()
    {
        FilePath = path ?? $@"D:\Music\{artist}\{album}\{title}.flac",
        Title = title,
        Artist = artist,
        AlbumArtist = albumArtist,
        Album = album,
    };

    [Fact]
    public void Names_match_without_case_accents_punctuation_or_ampersands()
    {
        var song = T("Déjà Vu", "Crosby, Stills, Nash & Young", "Déjà Vu");
        var match = new ListeningMatch([song]);

        Assert.Same(song, match.Artist("crosby stills nash and young"));
        Assert.Same(song, match.Album("Crosby, Stills, Nash and Young", "Deja vu"));
        Assert.Same(song, match.Song("CROSBY STILLS NASH & YOUNG", "deja-vu"));
    }

    [Fact]
    public void A_trailing_bracketed_edition_is_tried_without()
    {
        var song = T("Tom Sawyer (2011 Remaster)", "Rush", "Moving Pictures [Deluxe Edition]");
        var match = new ListeningMatch([song]);

        Assert.Same(song, match.Album("Rush", "Moving Pictures"));
        Assert.Same(song, match.Song("Rush", "Tom Sawyer"));
        Assert.Same(song, match.Album("Rush", "Moving Pictures (Remastered)"));
    }

    [Fact]
    public void An_artist_goes_to_their_own_album_before_a_compilation_they_are_on()
    {
        var guest = T("Closer to the Heart", "Rush", "Now That's What I Call Prog", "Various Artists", @"D:\Music\VA\01.flac");
        var own = T("Limelight", "Rush", "Moving Pictures", "Rush", @"D:\Music\Rush\02.flac");
        var match = new ListeningMatch([guest, own]);

        Assert.Same(own, match.Artist("Rush"));
        Assert.Same(guest, match.Album("Rush", "Now That's What I Call Prog"));
        Assert.Same(guest, match.Album("Various Artists", "Now That's What I Call Prog"));
    }

    [Fact]
    public void Nothing_is_matched_on_a_different_artist_or_an_empty_name()
    {
        var match = new ListeningMatch([T("Schism", "Tool", "Lateralus")]);

        Assert.Null(match.Song("Rush", "Schism"));
        Assert.Null(match.Album("Tool", "Aenima"));
        Assert.Null(match.Artist(""));
        Assert.Null(match.Song("", "Schism"));
        Assert.Null(ListeningMatch.Empty.Artist("Tool"));
    }
}
