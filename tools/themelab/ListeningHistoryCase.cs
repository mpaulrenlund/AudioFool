using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using AudioFool;
using AudioFool.Core.History;
using AudioFool.Core.Library;
using AudioFool.ViewModels;

namespace ThemeLab;

/// <summary>
/// --window listening [--state loaded|empty|local|syncfail] (session 74; on
/// AudioFool's own record since 2026-12-02): Listening History over the real
/// library.json (read only), with listens made up in a scratch folder from names
/// in it plus two it doesn't hold, on a fixed clock. Nothing is saved and nothing
/// reaches GitHub. Checks the tiles, the rows and which can be clicked, the
/// period switch, the phone's plays arriving with a sync, the sync line, and
/// clicks on an artist, an album and a song, the three columns, applied to the main window,
/// and the SUMMARY card (a stand-in cover, the songs asked for it recorded).
/// Renders &lt;out&gt;.png, and for loaded also &lt;out&gt;-lastyear.png.
/// </summary>
internal static partial class Program
{
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private static readonly DateTimeOffset HistoryNow = new(2026, 12, 2, 20, 0, 0, TimeSpan.Zero);

    private static int RunListeningHistory(MainWindow main, MainViewModel vm, string outPath, double w, double scale, string state)
    {
        LoadRealLibrary(vm);
        Settle(300);

        var allOk = true;
        void Check(bool ok, string what)
        {
            allOk &= ok;
            Console.WriteLine($"  {(ok ? "OK" : "WRONG")}: {what}");
        }

        var library = LibraryScanner.Build([.. vm.StatisticsTracks]);
        List<(string Artist, string Album, string Song)> picks = [.. library.Artists
            .Where(a => a.Albums.Count > 0 && a.Albums[0].Tracks.Count > 0 && a.Albums[0].Tracks[0].Title.Length > 0)
            .OrderByDescending(a => a.Albums.Sum(al => al.Tracks.Count))
            .Take(8)
            .Select(a => (a.Name, a.Albums[0].Title, a.Albums[0].Tracks[0].Title))];
        var owned = picks.Count;
        picks.Add(("Nobody In The Library", "An Album You Don't Own", "A Song You Don't Own"));
        picks.Add(("Another Stranger", "Borrowed Record", "Heard Elsewhere"));

        var log = ListenLog.Load(Path.Combine(Path.GetTempPath(), "ThemeLabListens", Guid.NewGuid().ToString("N")), DateTime.UtcNow);
        Listen Make(int i, DateTimeOffset at, long heardMs, string device) => new()
        {
            At = at.ToUnixTimeMilliseconds(),
            Device = device,
            Title = picks[i].Song,
            Artist = picks[i].Artist,
            Album = picks[i].Album,
            AlbumArtist = picks[i].Artist,
            LengthMs = 240_000,
            HeardMs = heardMs,
        };

        if (state != "empty")
        {
            // This week: 10 plays of the first, 9 of the second ... 1 of the last,
            // two minutes each, every third on the phone, the first's second on the
            // Shanling Q2 (2026-12-27); and one skip.
            for (var i = 0; i < picks.Count; i++)
                for (var k = 1; k <= picks.Count - i; k++)
                    log.Add(Make(i, HistoryNow.AddHours(-(i * 3 + k)).AddMinutes(-i), 120_000,
                        k % 3 == 0 ? "phone" : (i, k) == (0, 2) ? "q2" : "desktop"));
            log.Add(Make(0, HistoryNow.AddMinutes(-30), 20_000, "desktop"));

            // Last year: five plays each of the first four.
            for (var i = 0; i < 4; i++)
                for (var k = 0; k < 5; k++)
                    log.Add(Make(i, new DateTimeOffset(2025, 6, 1 + k, 12, i, 0, TimeSpan.Zero), 180_000, "desktop"));
        }

        var sync = state is "local" or "empty" ? null : new LabSync
        {
            IsSetUp = true,
            SyncedAt = state == "loaded" ? HistoryNow.AddMinutes(-12) : null,
            Error = state == "syncfail" ? "GitHub can't be reached. Check the internet connection." : null,
        };
        if (sync is not null && state == "loaded")
            sync.OnSync = () => log.Add(Make(0, HistoryNow.AddMinutes(-5), 200_000, "phone")); // the phone's latest, arriving with the sync

        var clock = new HistorySyncClock(HistoryNow);

        // The SUMMARY cover: a stand-in picture, whichever song is asked; the songs asked are kept.
        var coversAsked = new List<AudioFool.Core.Models.Track>();
        Task<System.Windows.Media.Imaging.BitmapSource?> LoadCover(AudioFool.Core.Models.Track t)
        {
            coversAsked.Add(t);
            return Task.FromResult<System.Windows.Media.Imaging.BitmapSource?>(MakeCover());
        }

        using var history = new ListeningHistoryViewModel(log, vm.StatisticsTracks, sync, clock, LoadCover);
        var dialog = new ListeningHistoryWindow(history, main);
        var load = history.LoadAsync();
        for (var i = 0; i < 100 && !load.IsCompleted; i++)
            Settle(50);

        FrameworkElement Render(string path)
        {
            dialog.ApplyTemplate();
            var root = (FrameworkElement)dialog.Content;
            // Twice: the SUMMARY cover's height follows its width, known only after the first pass.
            var height = 0.0;
            for (var pass = 0; pass < 2; pass++)
            {
                root.Measure(new Size(w, double.PositiveInfinity));
                height = Math.Ceiling(root.DesiredSize.Height);
                root.Arrange(new Rect(0, 0, w, height));
                root.UpdateLayout();
            }
            var bar = Descendants<Wpf.Ui.Controls.TitleBar>(root).First();
            RaiseLoaded(bar);
            Settle(400);
            Save(root, path, w, height, scale);
            Console.WriteLine($"  rendered {Path.GetFileName(path)} {w}x{height}");
            return root;
        }

        Console.WriteLine($"listening {state}: title '{history.Title}', loaded {history.IsLoaded}, sync '{history.SyncText}'");
        var root = Render(outPath);
        PrintTitleBar(Descendants<Wpf.Ui.Controls.TitleBar>(root).First(), root);

        void PrintRows(string name, IReadOnlyList<ListeningRow> rows)
        {
            Console.WriteLine($"  [{name}] {rows.Count} rows, {rows.Count(r => r.IsClickable)} clickable");
            foreach (var r in rows.Take(4))
                Console.WriteLine($"    {r.Label,-36} {r.Value,-22} {r.Detail,-44} bar={r.HasBar} {r.Fill.Value:0.00} clickable={r.IsClickable}");
        }
        foreach (var t in history.Tiles)
            Console.WriteLine($"  tile {t.Label,-10} {t.Value}");
        PrintRows("top artists", history.TopArtists);
        PrintRows("top albums", history.TopAlbums);
        PrintRows("top tracks", history.TopTracks);
        PrintRows("recent", history.Recent);
        Check(history.IsLoaded, "loaded");
        Check(history.Periods.Single(p => p.IsSelected).Label == "Year to Date", "opens on Year to Date");
        Check(history.Periods.Select(p => p.Label).SequenceEqual(["Last Week", "Last Month", "Last 3 Months", "Year to Date", "Last Year", "All Time"]),
            "the six periods, in order");
        Check(history.Tiles.Select(t => t.Label).SequenceEqual(["Minutes", "Plays", "Artists", "Albums", "Songs"]), "five tiles: Minutes, Plays, Artists, Albums, Songs");

        var expectSync = state switch
        {
            "loaded" => "Synced with GitHub 12 min ago.",
            "syncfail" => "Couldn't sync with GitHub. GitHub can't be reached. Check the internet connection.",
            _ => "Recorded on this PC only. To add the phone's plays, set up Settings › History Sync.",
        };
        Check(history.SyncText == expectSync, $"sync line '{history.SyncText}'");
        var syncText = (TextBlock)dialog.FindName("SyncText");
        var close = (Button)dialog.FindName("CloseButton");
        var syncBox = syncText.TransformToAncestor(root).TransformBounds(new Rect(syncText.RenderSize));
        var closeBox = close.TransformToAncestor(root).TransformBounds(new Rect(close.RenderSize));
        Console.WriteLine($"  sync line {syncBox}, Close {closeBox}");
        Check(syncBox.Right <= closeBox.Left && syncBox.Height > 0, "the sync line sits left of Close");
        var recent = (FrameworkElement)dialog.FindName("RecentList");
        var recentBox = recent.TransformToAncestor(root).TransformBounds(new Rect(recent.RenderSize));
        Console.WriteLine($"  recent list {recentBox}, content bottom {root.ActualHeight:0}");
        Check(closeBox.Top > recentBox.Bottom && syncBox.Left >= recentBox.Left - 20 && closeBox.Right <= root.ActualWidth,
            "Close and the sync line sit under RECENTLY PLAYED, in its column");

        // The window shown for real, cloaked by DWM before it is first shown, so
        // it is never on screen and never active: it opens at the screen's
        // height, then fits the cards once they load (2026-12-03).
        void CheckShown()
        {
            using var shownVm = new ListeningHistoryViewModel(log, vm.StatisticsTracks, null, clock);
            var shown = new ListeningHistoryWindow(shownVm, main) { ShowActivated = false, ShowInTaskbar = false };
            var hwnd = new System.Windows.Interop.WindowInteropHelper(shown).EnsureHandle();
            var cloak = 1;
            DwmSetWindowAttribute(hwnd, 13, ref cloak, sizeof(int));
            var opened = 0.0;
            shown.Loaded += (_, _) => opened = shown.ActualHeight;
            shown.Show();
            Settle(100);
            var work = AudioFool.Services.DialogPlacement.WorkAreaOf(main);
            for (var i = 0; i < 100 && !shownVm.IsLoaded; i++)
                Settle(50);
            Settle(500);
            var content = (FrameworkElement)shown.Content;
            var scroller = Descendants<ScrollViewer>(content).First();
            var fitted = shown.ActualHeight;
            var closeShown = (Button)shown.FindName("CloseButton");
            var closeBottom = closeShown.TranslatePoint(new Point(0, closeShown.ActualHeight), shown).Y;
            Console.WriteLine($"  shown: work area {work.Height:0}, opened {opened:0}, fitted {fitted:0}, extent {scroller.ExtentHeight:0} in {scroller.ViewportHeight:0}, "
                + $"Close bottom {closeBottom:0}, top {shown.Top:0} (work {work.Top:0}..{work.Bottom:0}), SizeToContent {shown.SizeToContent}, MaxHeight {shown.MaxHeight}");
            var fits = scroller.ExtentHeight <= work.Height - (fitted - scroller.ViewportHeight);
            Check(Math.Abs(opened - work.Height) < 1, "opens at the screen's height while loading");
            Check(fits ? fitted < work.Height - 1 && scroller.ExtentHeight - scroller.ViewportHeight < 1
                         && (fitted - closeBottom < 40 || Math.Abs(fitted - shown.MinHeight) < 1)
                       : Math.Abs(fitted - work.Height) < 1,
                fits ? "fitted to the cards (or the minimum height): no scroll left, Close near the bottom" : "taller than the screen: stays at its height and scrolls");
            Check(shown.SizeToContent == SizeToContent.Manual && double.IsPositiveInfinity(shown.MaxHeight)
                  && shown.Top >= work.Top - 1 && shown.Top + fitted <= work.Bottom + 1,
                "then resizable again, and on the screen");
            shown.Close();
            Settle(100);
        }

        // One play from each device, and one with no artist or album, in a record of
        // their own: only the phone's and the Q2's are labelled (2026-12-27).
        void CheckDeviceLabels()
        {
            (string Device, string Label)[] devices = [("desktop", ""), ("phone", "Phone"), ("q2", "Q2"), ("lastfm", ""), ("spotify", ""), ("tablet", "")];
            var each = ListenLog.Load(Path.Combine(Path.GetTempPath(), "ThemeLabListens", Guid.NewGuid().ToString("N")), DateTime.UtcNow);
            for (var i = 0; i < devices.Length; i++)
            {
                var play = Make(0, HistoryNow.AddHours(-1 - 2 * i), 120_000, devices[i].Device);
                each.Add(play);
                each.Add(play with { At = HistoryNow.AddHours(-2 - 2 * i).ToUnixTimeMilliseconds(), Artist = "", Album = "", AlbumArtist = "" });
            }

            using var labels = new ListeningHistoryViewModel(each, vm.StatisticsTracks, null, clock);
            var loading = labels.LoadAsync();
            for (var i = 0; i < 100 && !loading.IsCompleted; i++)
                Settle(50);

            var names = $"{picks[0].Artist} · {picks[0].Album}";
            var expected = devices.SelectMany(d => new[] { d.Label.Length == 0 ? names : $"{names} · {d.Label}", d.Label.Length == 0 ? null : d.Label });
            Check(labels.Recent.Select(r => r.Detail).SequenceEqual(expected),
                "device labels, alone and after the names: " + string.Join(", ", devices.Select((d, i) => $"{d.Device} '{labels.Recent.ElementAtOrDefault(2 * i + 1)?.Detail}'")));
        }

        var card = (FrameworkElement)dialog.FindName("SummaryCard");
        if (state == "empty")
        {
            Check(!history.HasSummary && card.Visibility == Visibility.Collapsed && history.SummaryCover is null && coversAsked.Count == 0,
                "nothing played: no SUMMARY card, no cover asked for");
            CheckShown();
            Check(history.Tiles.All(t => t.Value == "0") && history.TopArtists.Count == 0 && history.Recent.Count == 0,
                "nothing played: zeros, no rows");
            Check(history.TopEmptyText == "Nothing played this year yet.", $"empty text '{history.TopEmptyText}'");
            Console.WriteLine(allOk ? "ALL OK" : "SOMETHING WRONG");
            return allOk ? 0 : 1;
        }

        // 55 plays of two minutes (110), the skip's 20 s, and with the sync the
        // phone's 200 s: 56 plays, 113 minutes.
        var (plays, minutes) = state == "loaded" ? ("56", "113") : ("55", "110");
        Check(history.Tiles[1].Value == plays && history.Tiles[0].Value == minutes && history.Tiles[2].Value == "10",
            $"tiles {plays} plays, {minutes} minutes, 10 artists");
        Check(history.TopArtists.Count == 10 && history.TopAlbums.Count == 10 && history.TopTracks.Count == 10 && history.Recent.Count == 20,
            "10 / 10 / 10 / 20 rows");
        Check(history.TopArtists.Count(r => r.IsClickable) == owned && history.TopAlbums.Count(r => r.IsClickable) == owned
              && history.TopTracks.Count(r => r.IsClickable) == owned,
            $"the {owned} the library holds can be clicked in each top list, the rest can't");
        Check(history.TopArtists.All(r => r.HasBar) && history.Recent.All(r => !r.HasBar) && history.TopArtists[0].Fill.Value == 1,
            "bars on the top lists only, the first full");
        Check(history.TopArtists.All(r => r.Detail is null && !r.Label.Contains(" · "))
              && history.TopAlbums.Concat(history.TopTracks).All(r => r.Detail is null && r.Label.Contains(" · ")),
            "top rows: one line, albums and tracks as 'Name · Artist', nothing under the bar");
        Check(history.TopAlbums[0].Label == $"{picks[0].Album} · {picks[0].Artist}" && history.TopTracks[0].Label == $"{picks[0].Song} · {picks[0].Artist}",
            $"first album '{history.TopAlbums[0].Label}', first track '{history.TopTracks[0].Label}'");
        var lists = new[] { "TopArtistList", "TopAlbumList", "TopTrackList", "RecentList" }
            .Select(n => ((FrameworkElement)dialog.FindName(n)).TranslatePoint(new Point(0, 0), root)).ToList();
        Console.WriteLine("  columns: " + string.Join("  ", lists.Select(p => $"({p.X:0},{p.Y:0})")));
        Check(lists.Zip(lists.Skip(1)).All(p => p.Second.X > p.First.X && Math.Abs(p.Second.Y - p.First.Y) < 1),
            "artists, albums, tracks, recent: four columns, tops aligned");
        Check(dialog.FindName("DecadeList") is null, "no TRACKS BY DECADE");
        var firstFigure = state == "loaded" ? "11 plays · 23 min" : "10 plays · 20 min";
        Check(history.TopArtists[0].Value == firstFigure, $"first artist '{history.TopArtists[0].Value}'");
        Check(state == "loaded"
                ? history.Recent[0].Value == "5 min ago" && history.Recent[0].Detail!.EndsWith(" · Phone")
                : history.Recent[0].Value == "1 hour ago" && !history.Recent[0].Detail!.EndsWith(" · Phone"),
            $"recent first '{history.Recent[0].Value}' '{history.Recent[0].Detail}'");

        // Each recent row beside the play it shows, so its device is known.
        var recentPlays = ListenStats.Recent(log.All(), ListeningHistoryViewModel.RecentCount).Zip(history.Recent).ToList();
        bool EndsAs(string device, string label) =>
            recentPlays.Any(p => p.First.Device == device)
            && recentPlays.Where(p => p.First.Device == device).All(p => p.Second.Detail == $"{p.First.Artist} · {p.First.Album}{label}");
        Check(EndsAs("phone", " · Phone") && EndsAs("desktop", ""), "phone plays marked, the desktop's not");
        Check(recentPlays.Count(p => p.First.Device == "q2") == 1 && EndsAs("q2", " · Q2"),
            $"the Q2's play marked: '{recentPlays.FirstOrDefault(p => p.First.Device == "q2").Second?.Detail}'");
        CheckDeviceLabels();
        Check(state != "loaded" || sync!.Calls == 1, "one sync when the window opens");

        // The SUMMARY card (2026-12-07): under TOP TRACKS, a square cover of the top
        // artist's, five artists and five track titles side by side, the minutes.
        void CheckSummary(string when)
        {
            Console.WriteLine($"  summary ({when}): artists [{string.Join(", ", history.SummaryArtists.Select(l => l.AccessibleName))}]");
            Console.WriteLine($"  summary ({when}): tracks [{string.Join(", ", history.SummaryTracks.Select(l => l.AccessibleName))}], minutes {history.SummaryMinutes}, "
                + $"covers asked: {string.Join(" | ", coversAsked.Select(t => $"{t.Artist} / {t.Album}"))}");
            var expectCount = Math.Min(ListeningHistoryViewModel.SummaryCount, history.TopArtists.Count);
            Check(history.HasSummary && card.Visibility == Visibility.Visible, $"{when}: the SUMMARY card shows");
            Check(history.SummaryArtists.Count == expectCount
                  && history.SummaryArtists.Select(l => l.Name).SequenceEqual(history.TopArtists.Take(expectCount).Select(r => r.Label))
                  && history.SummaryArtists.Select(l => l.Rank).SequenceEqual(Enumerable.Range(1, expectCount)),
                $"{when}: the top {expectCount} artists, numbered, as TOP ARTISTS");
            Check(history.SummaryTracks.Count == Math.Min(ListeningHistoryViewModel.SummaryCount, history.TopTracks.Count)
                  && history.SummaryTracks.Zip(history.TopTracks).All(p => p.Second.Label.StartsWith(p.First.Name + " · ") || p.Second.Label == p.First.Name)
                  && history.SummaryTracks.All(l => !l.Name.Contains(" · ")),
                $"{when}: the top tracks by title alone, as TOP TRACKS");
            Check(history.SummaryMinutes == history.Tiles[0].Value, $"{when}: minutes '{history.SummaryMinutes}' as the Minutes tile");
            var top = ListeningMatch.Key(history.TopArtists[0].Label);
            Check(history.SummaryCover is not null && coversAsked.Count > 0 && ListeningMatch.Key(coversAsked[^1].Artist) == top,
                $"{when}: a cover shown, from a song of the top artist's");
        }
        CheckSummary("Year to Date");
        Check(coversAsked.Count == 1 && ListeningMatch.Key(coversAsked[0].Album) == ListeningMatch.Key(picks[0].Album),
            $"the cover asked for is the top artist's most-played album, '{picks[0].Album}'");

        var trackPanel = (FrameworkElement)dialog.FindName("TopTrackList");
        var coverBox = ((FrameworkElement)dialog.FindName("SummaryCover")).TransformToAncestor(root).TransformBounds(new Rect(((FrameworkElement)dialog.FindName("SummaryCover")).RenderSize));
        var cardBox = card.TransformToAncestor(root).TransformBounds(new Rect(card.RenderSize));
        var tracksBox = trackPanel.TransformToAncestor(root).TransformBounds(new Rect(trackPanel.RenderSize));
        var artistsBox = ((FrameworkElement)dialog.FindName("SummaryArtistList")).TransformToAncestor(root).TransformBounds(new Rect(((FrameworkElement)dialog.FindName("SummaryArtistList")).RenderSize));
        var songsBox = ((FrameworkElement)dialog.FindName("SummaryTrackList")).TransformToAncestor(root).TransformBounds(new Rect(((FrameworkElement)dialog.FindName("SummaryTrackList")).RenderSize));
        var minutesBox = ((FrameworkElement)dialog.FindName("SummaryMinutes")).TransformToAncestor(root).TransformBounds(new Rect(((FrameworkElement)dialog.FindName("SummaryMinutes")).RenderSize));
        Console.WriteLine($"  summary card {cardBox}, cover {coverBox}, artists {artistsBox}, tracks {songsBox}, minutes {minutesBox}; TOP TRACKS list {tracksBox}; RECENTLY PLAYED list {recentBox}, Close {closeBox}");
        Check(cardBox.Top > tracksBox.Bottom && Math.Abs(cardBox.Left - (tracksBox.Left - 15)) < 2, "the card sits under TOP TRACKS, in its column");
        Check(Math.Abs(coverBox.Width - coverBox.Height) < 1 && Math.Abs(coverBox.Width - tracksBox.Width) < 1 && coverBox.Left >= cardBox.Left && coverBox.Right <= cardBox.Right,
            $"the cover is square ({coverBox.Width:0} x {coverBox.Height:0}) and inside the card");
        Check(artistsBox.Top > coverBox.Bottom && Math.Abs(artistsBox.Top - songsBox.Top) < 1 && songsBox.Left > artistsBox.Right
              && minutesBox.Top > Math.Max(artistsBox.Bottom, songsBox.Bottom) && minutesBox.Bottom < cardBox.Bottom,
            "under the cover: artists and tracks side by side, then the minutes, all inside the card");

        var buttons = Descendants<Button>(root).Where(b => b.DataContext is ListeningRow).ToList();
        Check(buttons.Count(b => b.IsEnabled) == buttons.Count(b => ((ListeningRow)b.DataContext).IsClickable), "row buttons enabled only when clickable");
        var radios = Descendants<RadioButton>(root).ToList();
        Console.WriteLine("  periods: " + string.Join("  ", radios.Select(r =>
            $"{(r.DataContext is PeriodChoice c ? c.Label : "?")} at {r.TranslatePoint(new Point(0, 0), root).X:0} w {r.ActualWidth:0}{(r.IsChecked == true ? " (chosen)" : "")}")));
        var widths = radios.Select(r => r.ActualWidth).ToList();

        if (state != "loaded")
        {
            Console.WriteLine(allOk ? "ALL OK" : "SOMETHING WRONG");
            return allOk ? 0 : 1;
        }

        // Last Year, by the radio button as a click would.
        radios[4].IsChecked = true;
        Settle(200);
        Check(history.Tiles[1].Value == "20" && history.Tiles[0].Value == "60" && history.Tiles[2].Value == "4"
              && history.TopArtists.Count == 4 && history.TopArtists[0].Value == "5 plays · 15 min",
            $"Last Year: {history.Tiles[1].Value} plays, {history.Tiles[0].Value} min, {history.TopArtists.Count} artists, first '{history.TopArtists.FirstOrDefault()?.Value}'");
        Check(history.Recent.Count == 20 && history.Recent[0].Value == "5 min ago", "recent plays don't follow the period");
        Check(radios.Select(r => r.ActualWidth).SequenceEqual(widths), "the words keep their widths when the choice moves");
        CheckSummary("Last Year");
        Render(Path.ChangeExtension(outPath, null) + "-lastyear.png");

        // The Year word and its menu (2026-12-14): after All Time, the years
        // holding a play, newest first; a year shows that calendar year, the
        // period words all unchosen, until one is chosen again.
        var yearWord = (Button)dialog.FindName("YearChoice");
        var allTime = radios[5];
        var yearAt = yearWord.TranslatePoint(new Point(0, 0), root);
        var allTimeAt = allTime.TranslatePoint(new Point(0, 0), root);
        Console.WriteLine($"  year word '{history.YearLabel}' at {yearAt.X:0},{yearAt.Y:0} w {yearWord.ActualWidth:0} h {yearWord.ActualHeight:0}; All Time at {allTimeAt.X:0},{allTimeAt.Y:0} h {allTime.ActualHeight:0}");
        Check(history.YearLabel == "Year" && !history.IsYearChosen && yearAt.X > allTimeAt.X + allTime.ActualWidth
              && Math.Abs(yearAt.Y + yearWord.ActualHeight / 2 - (allTimeAt.Y + allTime.ActualHeight / 2)) < 1.5,
            "the Year word follows All Time on its line");
        Check(history.Years.SequenceEqual([2026, 2025]), $"years [{string.Join(", ", history.Years)}]");

        var menu = dialog.BuildYearMenu()!;
        var items = menu.Items.OfType<MenuItem>().ToList();
        Check(items.Select(i => (string)i.Header).SequenceEqual(["2026", "2025"]) && items.All(i => i.IsCheckable && !i.IsChecked),
            "the menu: 2026, 2025, none ticked");

        items[1].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, items[1]));
        Settle(200);
        Check(history.IsYearChosen && history.YearLabel == "2025" && history.ChosenYear == 2025 && radios.All(r => r.IsChecked != true),
            "2025 chosen: the word reads 2025, no period word chosen");
        Check(history.Tiles[1].Value == "20" && history.Tiles[0].Value == "60" && history.TopArtists.Count == 4,
            $"2025: {history.Tiles[1].Value} plays, {history.Tiles[0].Value} min, {history.TopArtists.Count} artists (as Last Year)");
        Check(radios.Select(r => r.ActualWidth).SequenceEqual(widths), "the period words keep their widths");
        CheckSummary("2025");
        Render(Path.ChangeExtension(outPath, null) + "-year.png");

        var ticked = dialog.BuildYearMenu()!.Items.OfType<MenuItem>().ToList();
        Check(!ticked[0].IsChecked && ticked[1].IsChecked, "the menu ticks 2025");
        // The menu itself, drawn off-screen as its own element (never opened on the desktop).
        var menuRoot = (ContextMenu)ticked[0].Parent;
        menuRoot.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        menuRoot.Arrange(new Rect(menuRoot.DesiredSize));
        menuRoot.UpdateLayout();
        Settle(200);
        Save(menuRoot, Path.ChangeExtension(outPath, null) + "-yearmenu.png", Math.Ceiling(menuRoot.DesiredSize.Width), Math.Ceiling(menuRoot.DesiredSize.Height), scale);
        Console.WriteLine($"  rendered year menu {menuRoot.DesiredSize.Width:0}x{menuRoot.DesiredSize.Height:0}");

        history.SelectYear(2026);
        Settle(200);
        Check(history.YearLabel == "2026" && history.Tiles[1].Value == "56", "2026: this year's plays");
        radios[3].IsChecked = true;   // Year to Date, chosen before the year: a click on it leaves the year
        Settle(200);
        Check(!history.IsYearChosen && history.YearLabel == "Year" && history.ChosenYear is null && radios[3].IsChecked == true
              && history.Tiles[1].Value == "56",
            "Year to Date again: the word reads Year, the year left");

        radios[1].IsChecked = true;
        Settle(200);
        Check(history.Tiles[1].Value == "56", "Last Month: this week's plays");
        radios[3].IsChecked = true;
        Settle(200);

        // Clicks: the row records the choice (DialogResult then throws, as the
        // window was never shown), and the main window goes to it.
        root = Render(Path.ChangeExtension(outPath, null) + "-again.png");
        var navigate = typeof(MainViewModel).GetMethod("NavigateTo", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        void Click(IReadOnlyList<ListeningRow> rows, string what)
        {
            var row = rows.First(r => r.IsClickable);
            var button = Descendants<Button>(root).First(b => ReferenceEquals(b.DataContext, row));
            history.Chosen = null;
            vm.SelectedArtist = vm.Artists[^1];
            Settle(200);
            try
            {
                button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
            }
            catch (InvalidOperationException)
            {
            }
            if (history.Chosen is not { Target: { } target } chosen)
            {
                Check(false, $"{what}: nothing chosen");
                return;
            }
            navigate.Invoke(vm, [target, chosen.Kind]);
            Settle(300);
            var grid = (DataGrid)main.FindName("TrackGrid");
            var artistOk = vm.SelectedArtist?.Albums.Any(a => a.Tracks.Any(t => t.FilePath == target.FilePath)) == true;
            var albumOk = vm.SelectedAlbum?.Album.Tracks.Any(t => t.FilePath == target.FilePath) == true;
            var songOk = grid.SelectedItem is AudioFool.Core.Models.Track t2 && t2.FilePath == target.FilePath;
            var ok = chosen.Kind switch
            {
                ListeningKind.Artist => artistOk && ListeningMatch.Key(vm.SelectedArtist!.Name) == ListeningMatch.Key(row.Label),
                ListeningKind.Album => artistOk && albumOk,
                _ => artistOk && albumOk && songOk,
            };
            Check(ok, $"{what} '{row.Label}': artist '{vm.SelectedArtist?.Name}', album '{vm.SelectedAlbum?.Album.Title}', song selected {songOk}");
        }
        Click(history.TopArtists, "artist");
        Click(history.TopAlbums, "album");
        Click(history.TopTracks, "song");
        Click(history.Recent, "recent song");

        var unmatched = Descendants<Button>(root).First(b => b.DataContext is ListeningRow { IsClickable: false });
        Check(!unmatched.IsEnabled, $"a row the library doesn't hold ('{((ListeningRow)unmatched.DataContext).Label}') is disabled");

        CheckShown();

        Console.WriteLine(allOk ? "ALL OK" : "SOMETHING WRONG");
        return allOk ? 0 : 1;
    }
}
