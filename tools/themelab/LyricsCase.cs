using System.ComponentModel;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using AudioFool;
using AudioFool.Core.Lyrics;
using AudioFool.Core.Models;
using AudioFool.Core.Playback;
using AudioFool.ViewModels;
using Track = AudioFool.Core.Models.Track;

namespace ThemeLab;

/// <summary>
/// --window lyrics (2026-11-30): the Lyrics window over a made-up LRCLIB and a
/// scratch song with its own .lrc file, so nothing reaches lrclib.net. Renders
/// the song playing with a line lit (&lt;out&gt;-timed.png, a fixed height so the
/// list follows), the same song not playing (-idle), the lit line in a cover's
/// colour (-cover), plain lyrics (-plain), none found (-none), an instrumental
/// (-instrumental), no network (-offline) and the lookup waiting (-loading).
/// Also Ctrl+K, the song menu's order and a click on a line. "ALL OK".
/// </summary>
internal static partial class Program
{
    private static int RunLyrics(MainWindow main, string outPath, double w, double h, double scale)
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));

        var allOk = true;
        void Check(bool ok, string what)
        {
            allOk &= ok;
            Console.WriteLine($"  {(ok ? "OK" : "WRONG")}: {what}");
        }

        // ------------------------------------------------ Ctrl+K and the menu
        const System.Reflection.BindingFlags own = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var resolved = typeof(MainWindow).GetMethod("ResolveShortcut", own)!
            .Invoke(main, [System.Windows.Input.Key.K, System.Windows.Input.ModifierKeys.Control, null])!.ToString();
        Check(resolved == "Lyrics", $"Ctrl+K resolves to {resolved}");
        var grid = (DataGrid)main.FindName("TrackGrid");
        var menu = grid.RowStyle.Setters.OfType<Setter>().Single(s => s.Property == FrameworkElement.ContextMenuProperty).Value as ContextMenu;
        var items = menu!.Items.OfType<MenuItem>().ToList();
        var headers = items.Select(i => i.Header as string ?? "(bound)").ToList();
        Console.WriteLine("  song menu: " + string.Join(" | ", headers));
        Check(headers.Take(4).SequenceEqual(["Analyze…", "Edit Tags…", "Genius…", "Lyrics…"]), "the first four are Analyze, Edit Tags, Genius, Lyrics");
        Check(items[3].InputGestureText == "Ctrl+K", $"Lyrics… shows Ctrl+K ('{items[3].InputGestureText}')");
        Check(ShortcutGuide.For(false).SelectMany(g => g.Rows).Any(i => i.Keys == "Ctrl+K"), "Ctrl+K is in the shortcut guide");

        // ------------------------------------------------------------ setup
        var scratch = Directory.CreateTempSubdirectory("lyricslab").FullName;
        var fake = new FakeLrcLib();
        var online = new OnlineLyrics(new LrcLibClient(new HttpClient(fake)));
        var cover = MakeCover();
        using var model = new LyricsViewModel(online, _ => Task.FromResult<BitmapSource?>(cover));
        var playback = new FakePlayback();
        var heard = new HeardPoint(null, TimeSpan.Zero);
        List<(Track Track, TimeSpan At)> played = [];
        var dialog = new LyricsWindow(model, main, playback, () => heard, (t, at) => played.Add((t, at)));
        // Its own layout pass uses its own size (the work area's height), not the render's.
        dialog.Width = w;
        dialog.Height = h;
        dialog.MaxHeight = h;
        var basePath = Path.ChangeExtension(outPath, null);

        void Wait(Task task)
        {
            for (var i = 0; i < 200 && !task.IsCompleted; i++)
                Settle(25);
            Settle(400);
        }

        FrameworkElement Render(string name, double? height = null)
        {
            dialog.ApplyTemplate();
            var root = (FrameworkElement)dialog.Content;
            if (height is { } fixedHeight)
            {
                // The window lays itself out again while the dispatcher runs; at this size.
                dialog.Measure(new Size(w, fixedHeight));
                dialog.Arrange(new Rect(0, 0, w, fixedHeight));
            }
            root.Measure(new Size(w, height ?? double.PositiveInfinity));
            var hh = height ?? Math.Ceiling(root.DesiredSize.Height);
            root.Arrange(new Rect(0, 0, w, hh));
            root.UpdateLayout();
            RaiseLoaded(Descendants<Wpf.Ui.Controls.TitleBar>(root).First());
            Settle(500);
            var path = $"{basePath}-{name}.png";
            Save(root, path, w, hh, scale);
            Console.WriteLine($"  rendered {Path.GetFileName(path)} {w}x{hh}");
            return root;
        }

        TextBlock? Lit(FrameworkElement root) =>
            Descendants<TextBlock>(root).FirstOrDefault(t => t.Name == "Words" && t.DataContext is LyricRow { IsCurrent: true });

        Color? Ink(TextBlock? t) => (t?.Foreground as SolidColorBrush)?.Color;
        Color Theme(string key) => ((SolidColorBrush)Application.Current.FindResource(key)).Color;

        try
        {
            // --------------------------------------- the song's own .lrc file
            var song = MakeSong(scratch, "01 Made-Up Song.flac", "Made-Up Song", "The Made-Up Band", "Made-Up Album", 2003, 214);
            File.WriteAllText(Path.ChangeExtension(song.FilePath, ".lrc"), string.Join("\n",
                "[ar:The Made-Up Band]", "[ti:Made-Up Song]",
                "[00:12.00]Morning paper folded on the stair",
                "[00:16.50]Kettle singing something no one hears",
                "[00:21.00]I left the window open for the light",
                "[00:25.40]And all the little noises of the street",
                "[00:30.00]",
                "[00:38.00]Hold on, hold on, the bus is running late",
                "[00:42.20]Hold on, hold on, the afternoon can wait",
                "[00:46.80]A line that runs a good deal longer than the others do, so it has to wrap onto a second line in the window",
                "[00:52.00]Hold on",
                "[01:10.00]Evening comes and someone hums the tune",
                "[01:14.50]Half the words are wrong but it will do",
                "[01:19.00]Turn the lamp down low and close the door",
                "[01:23.50]Count the cars and listen for the rain",
                "[01:28.00]Hold on, hold on, the night is nearly here",
                "[01:32.40]Hold on, hold on"), new UTF8Encoding(false));

            heard = new HeardPoint(song, TimeSpan.FromSeconds(22));
            Wait(dialog.ShowSong(song));
            var root = Render("timed", h);
            PrintTitleBar(Descendants<Wpf.Ui.Controls.TitleBar>(root).First(), root);
            Console.WriteLine($"  timed: title '{model.Title}', lines {model.Lines.Count}, lit {model.CurrentIndex}, source '{model.SourceText}'");
            Check(model.Title == "Made-Up Song · Lyrics" && model.DetailLine == "Made-Up Album · 2003" && model.Art is not null, "header: title, album · year, cover");
            Check(model.SourceText == "Timed lyrics from the song's .lrc file" && fake.Asked.Count == 0, "from the .lrc file; LRCLIB not asked");
            Check(model.Lines.Count == 15 && model.Lines[4].IsBreak, "15 lines, the pause kept as a break");
            Check(model.CurrentIndex == 2 && model.Lines[2].IsCurrent, $"at 0:22 the third line is lit ({model.CurrentIndex})");
            Check(model.Lines[0].State == LyricState.Sung && model.Lines[1].State == LyricState.Sung && model.Lines[3].State == LyricState.Coming, "sung lines before, coming after");
            var lit = Lit(root);
            Check(Ink(lit) == Theme("color.accent.playback"), $"lit line in accent.playback ({Ink(lit)})");
            Check(Ink(Descendants<TextBlock>(root).First(t => t.Name == "Words" && t.DataContext == model.Lines[0])) == Theme("color.text.muted"), "a sung line in text.muted");
            Check(Ink(Descendants<TextBlock>(root).First(t => t.Name == "Words" && t.DataContext == model.Lines[3])) == Theme("color.text.secondary"), "a coming line in text.secondary");
            Check(lit?.RenderTransform is ScaleTransform { ScaleX: > 1.05 } s && Math.Abs(s.ScaleX - 1.06) < 0.001, $"lit line grown to 1.06 ({(lit?.RenderTransform as ScaleTransform)?.ScaleX})");
            var longLine = Descendants<TextBlock>(root).First(t => t.Name == "Words" && t.Text.StartsWith("A line that runs"));
            var lineButton = Descendants<Button>(root).First(b => b.DataContext == longLine.DataContext);
            var room = lineButton.ActualWidth - lineButton.Padding.Left - lineButton.Padding.Right;
            Check(longLine.ActualWidth * 1.06 <= room + 0.5 && longLine.ActualHeight > 40,
                $"the long line wraps narrow enough to grow (width {longLine.ActualWidth:0}, room {room:0}, height {longLine.ActualHeight:0})");
            var cut = Descendants<TextBlock>(root).Where(t => t.Name == "Words" && t.IsVisible && t.RenderSize.Width < t.DesiredSize.Width - 0.5).ToList();
            Check(cut.Count == 0, $"no line placed narrower than its words ({cut.Count} cut{(cut.Count > 0 ? ": " + cut[0].Text : "")})");
            Check(Descendants<ScrollViewer>(root).All(sv => sv.ComputedVerticalScrollBarVisibility != Visibility.Visible), "no visible scrollbar");
            Check(Descendants<FrameworkElement>(root).All(e => e.ToolTip is null), "no tooltips");

            // Later in the song: the list follows, the lit line about 0.3 of the way down.
            Console.WriteLine($"  before: root {root.ActualHeight:0}, dialog {dialog.ActualHeight:0}/{dialog.Height:0}, scroller {((FrameworkElement)dialog.FindName("Scroller")).ActualHeight:0}");
            heard = new HeardPoint(song, TimeSpan.FromSeconds(89));
            Settle(600);
            // Off-screen, the window lays itself out at its own height whenever the
            // dispatcher runs, so the follow and its glide are stepped here at the
            // render's height without it.
            var scroller = (ScrollViewer)dialog.FindName("Scroller");
            void LayOut()
            {
                root.Measure(new Size(w, h));
                root.Arrange(new Rect(0, 0, w, h));
                root.UpdateLayout();
            }
            LayOut();
            typeof(LyricsWindow).GetMethod("FollowLine", own)!.Invoke(dialog, [model.CurrentIndex]);
            var glide = typeof(LyricsWindow).GetMethod("Glide", own)!;
            for (var i = 0; i < 120; i++)
            {
                glide.Invoke(dialog, [null, EventArgs.Empty]);
                LayOut();
            }
            var litNow = Lit(root);
            var y = litNow is null ? double.NaN : litNow.TranslatePoint(default, scroller).Y;
            Console.WriteLine($"  following: lit {model.CurrentIndex}, offset {scroller.VerticalOffset:0}, line at {y:0} of {scroller.ViewportHeight:0}, scrollable {scroller.ScrollableHeight:0}, root {root.ActualHeight:0}, extent {scroller.ExtentHeight:0}");
            Check(model.CurrentIndex == 13 && scroller.VerticalOffset > 0, "at 1:29 line 14 is lit and the list has moved");
            Check(scroller.VerticalOffset >= scroller.ScrollableHeight - 1 || Math.Abs(y - scroller.ViewportHeight * 0.3) < 24, "the lit line sits about 0.3 down (or the list is at its end)");
            Render("following", h);

            // A click on a line plays the song from there.
            var target = Descendants<Button>(root).First(b => b.DataContext == model.Lines[5]);
            target.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, target));
            Check(played.Count == 1 && played[0].At == TimeSpan.FromSeconds(38) && played[0].Track == song, $"click on line 6 plays from 0:38 ({(played.Count > 0 ? played[0].At : default)})");
            var breakRow = Descendants<Button>(root).Where(b => b.DataContext is LyricRow { IsBreak: true }).ToList();
            Check(breakRow.All(b => b.Visibility != Visibility.Visible), "a break is no button");

            // Another song playing: nothing lit.
            heard = new HeardPoint(MakeSong(scratch, "02 Other.flac", "Other", "Someone", "X", null, 100), TimeSpan.FromSeconds(22));
            Settle(300);
            scroller.ScrollToTop();
            root = Render("idle", h);
            Check(model.CurrentIndex == -1 && model.Lines.Where(l => !l.IsBreak).All(l => l.State == LyricState.Coming) && Lit(root) is null,
                "another song playing: nothing lit, every line text.secondary");

            // The cover's colour stands in for the lit line's.
            heard = new HeardPoint(song, TimeSpan.FromSeconds(22));
            playback.NowPlayingCoverColor = Color.FromRgb(0xC0, 0x30, 0x30);
            Settle(300);
            root = Render("cover", h);
            var coverInk = Ink(Lit(root));
            Console.WriteLine($"  cover: lit line {coverInk}, theme {Theme("color.accent.playback")}");
            Check(coverInk is { } ci && ci != Theme("color.accent.playback") && ci.R > ci.G && ci.R > ci.B, "with a red cover the lit line is a red, not the theme's");
            playback.NowPlayingCoverColor = null;
            Settle(200);
            Check(Ink(Lit(root)) == Theme("color.accent.playback"), "no cover: back to accent.playback");

            // ------------------------------------------ plain lyrics in the tags
            var plain = MakeSong(scratch, "03 Plain.mp3", "Plain Song", "The Made-Up Band", "Made-Up Album", 2003, 180, withTags: true);
            heard = new HeardPoint(plain, TimeSpan.FromSeconds(30));
            Wait(dialog.ShowSong(plain));
            root = Render("plain");
            Console.WriteLine($"  plain: lines {model.Lines.Count}, source '{model.SourceText}', message '{model.Message}'");
            Check(model.SourceText == "Lyrics from the song's tags, without timing" && model.Lines.All(l => l.State == LyricState.Plain), "untimed lyrics from the tags, as written");
            Check(Descendants<Button>(root).All(b => b.DataContext is not LyricRow || b.Visibility != Visibility.Visible), "untimed lines are not buttons");
            Check(model.CurrentIndex == -1, "nothing lit in untimed lyrics");

            // ------------------------------------------------- from LRCLIB
            var fromLrcLib = MakeSong(scratch, "04 Online.flac", "Online Song", "The Made-Up Band", "Made-Up Album", 2003, 200);
            heard = default;
            Wait(dialog.ShowSong(fromLrcLib));
            Check(model.SourceText == "Timed lyrics from LRCLIB" && model.Lines.Count == 3, $"LRCLIB's timed lyrics: '{model.SourceText}'");
            Console.WriteLine($"  asked LRCLIB: {string.Join(" ; ", fake.Asked)}");

            var none = MakeSong(scratch, "05 Nothing.flac", "Nothing Here", "The Made-Up Band", "Made-Up Album", 2003, 200);
            Wait(dialog.ShowSong(none));
            Render("none");
            Check(model.Message == LyricsViewModel.NoneFound && !model.HasLines && !model.CanRetry, $"none: '{model.Message}'");

            var instrumental = MakeSong(scratch, "06 Instrumental.flac", "Instrumental Piece", "The Made-Up Band", "Made-Up Album", 2003, 200);
            Wait(dialog.ShowSong(instrumental));
            Render("instrumental");
            Check(model.Message == LyricsViewModel.InstrumentalNote, $"instrumental: '{model.Message}'");

            fake.Offline = true;
            var offline = MakeSong(scratch, "07 Offline.flac", "Offline Song", "The Made-Up Band", "Made-Up Album", 2003, 200);
            Wait(dialog.ShowSong(offline));
            Render("offline");
            Check(model.Message == LyricsViewModel.FailedNote && model.MessageDetail == "LRCLIB can't be reached. Check the internet connection." && model.CanRetry,
                $"offline: '{model.Message}' / '{model.MessageDetail}'");
            fake.Offline = false;
            Wait(model.RetryAsync());
            Check(model.Message == LyricsViewModel.NoneFound && !model.CanRetry && fake.Asked.Count(a => a.Contains("Offline Song")) == 3,
                $"Try again asks LRCLIB again once back online: '{model.Message}'");

            fake.Never = true;
            var waiting = MakeSong(scratch, "08 Waiting.flac", "Waiting Song", "The Made-Up Band", "Made-Up Album", 2003, 200);
            var never = dialog.ShowSong(waiting);
            Settle(400);
            Render("loading");
            Check(model.Message == LyricsViewModel.Looking && !never.IsCompleted, $"loading: '{model.Message}'");
            fake.Never = false;
            Wait(dialog.ShowSong(song));
            Wait(never);
            Check(model.SongTitle == "Made-Up Song" && model.HasLines, "a new song drops the one still waiting");
        }
        finally
        {
            dialog.Close();
            try { Directory.Delete(scratch, true); } catch (IOException) { }
        }

        Console.WriteLine(allOk ? "ALL OK" : "SOMETHING WRONG");
        return allOk ? 0 : 1;
    }

    /// <summary>A scratch song file. An MP3 given tags gets plain lyrics in an ID3v2 USLT frame.</summary>
    private static Track MakeSong(string folder, string name, string title, string artist, string album, int? year, int seconds, bool withTags = false)
    {
        var path = Path.Combine(folder, name);
        if (withTags)
        {
            // An ID3v2 tag with one USLT frame, rendered by TagLib, then a few silent
            // MPEG-1 Layer III frames (128 kbps, 44.1 kHz: 417 bytes each) so it opens.
            var id3 = new TagLib.Id3v2.Tag
            {
                Lyrics = "Nothing here is timed at all\nJust the words the way they're sung\n\nA second verse to show the gap\nAnd one more line to end it on",
            };
            var bytes = new List<byte>(id3.Render().Data);
            for (var i = 0; i < 8; i++)
            {
                bytes.AddRange([0xFF, 0xFB, 0x90, 0x64]);
                bytes.AddRange(new byte[413]);
            }
            File.WriteAllBytes(path, [.. bytes]);
        }
        else
        {
            File.WriteAllBytes(path, new byte[16]);
        }

        return new Track
        {
            FilePath = path,
            Title = title,
            Artist = artist,
            AlbumArtist = artist,
            Album = album,
            Year = year,
            Duration = TimeSpan.FromSeconds(seconds),
        };
    }

    /// <summary>Stands in for MainViewModel's NowPlayingCoverColor.</summary>
    private sealed class FakePlayback : INotifyPropertyChanged
    {
        private Color? _colour;

        public event PropertyChangedEventHandler? PropertyChanged;

        public Color? NowPlayingCoverColor
        {
            get => _colour;
            set
            {
                _colour = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(NowPlayingCoverColor)));
            }
        }
    }

    /// <summary>
    /// LRCLIB, made up: "Online Song" has timed lyrics under its exact names,
    /// "Instrumental Piece" is an instrumental, anything else is not found.
    /// </summary>
    private sealed class FakeLrcLib : HttpMessageHandler
    {
        public List<string> Asked { get; } = [];
        public bool Offline { get; set; }
        public bool Never { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var path = Uri.UnescapeDataString(request.RequestUri!.PathAndQuery);
            Asked.Add(path);
            if (Offline)
                throw new HttpRequestException("No such host is known.");
            if (Never)
                await Task.Delay(Timeout.Infinite, ct);

            (HttpStatusCode, string) answer = path switch
            {
                _ when path.Contains("track_name=Online Song") && path.Contains("/get?") => (HttpStatusCode.OK, JsonSerializer.Serialize(new
                {
                    id = 1, trackName = "Online Song", artistName = "The Made-Up Band", albumName = "Made-Up Album", duration = 200.0,
                    instrumental = false, plainLyrics = "One\nTwo\nThree", syncedLyrics = "[00:05.00]One\n[00:09.00]Two\n[00:13.00]Three",
                })),
                _ when path.Contains("track_name=Instrumental Piece") && path.Contains("/get?") => (HttpStatusCode.OK, JsonSerializer.Serialize(new
                {
                    id = 2, trackName = "Instrumental Piece", artistName = "The Made-Up Band", albumName = "Made-Up Album", duration = 200.0,
                    instrumental = true, plainLyrics = (string?)null, syncedLyrics = (string?)null,
                })),
                _ when path.Contains("/search?") => (HttpStatusCode.OK, "[]"),
                _ => (HttpStatusCode.NotFound, """{"code":404,"name":"TrackNotFound","message":"Failed to find specified track"}"""),
            };
            return new HttpResponseMessage(answer.Item1) { Content = new StringContent(answer.Item2, Encoding.UTF8, "application/json") };
        }
    }
}
