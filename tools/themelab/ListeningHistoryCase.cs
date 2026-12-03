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
/// clicks on an artist, an album and a song, applied to the main window.
/// Renders &lt;out&gt;.png, and for loaded also &lt;out&gt;-lastyear.png.
/// </summary>
internal static partial class Program
{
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
            // two minutes each, every third on the phone; and one skip.
            for (var i = 0; i < picks.Count; i++)
                for (var k = 1; k <= picks.Count - i; k++)
                    log.Add(Make(i, HistoryNow.AddHours(-(i * 3 + k)).AddMinutes(-i), 120_000, k % 3 == 0 ? "phone" : "desktop"));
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
        using var history = new ListeningHistoryViewModel(log, vm.StatisticsTracks, sync, clock);
        var dialog = new ListeningHistoryWindow(history, main);
        var load = history.LoadAsync();
        for (var i = 0; i < 100 && !load.IsCompleted; i++)
            Settle(50);

        FrameworkElement Render(string path)
        {
            dialog.ApplyTemplate();
            var root = (FrameworkElement)dialog.Content;
            root.Measure(new Size(w, double.PositiveInfinity));
            var height = Math.Ceiling(root.DesiredSize.Height);
            root.Arrange(new Rect(0, 0, w, height));
            root.UpdateLayout();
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
        PrintRows("decades", history.Decades);
        Check(history.Decades.Count > 0 && history.Decades.All(r => r.IsClickable && r.HasBar && r.Filter is not null)
              && history.Decades.Max(r => r.Fill.Value) == 1,
            "TRACKS BY DECADE: every row clickable with a bar, the busiest full");
        Check(history.Decades.Sum(r => int.Parse(r.Value.Split('·')[0].Trim(), System.Globalization.NumberStyles.AllowThousands, System.Globalization.CultureInfo.CurrentCulture)) == vm.StatisticsTracks.Count,
            "the decades add up to the library's tracks");

        Check(history.IsLoaded, "loaded");
        Check(history.Periods.Single(p => p.IsSelected).Label == "Year to Date", "opens on Year to Date");
        Check(history.Periods.Select(p => p.Label).SequenceEqual(["Last Week", "Last Month", "Last 3 Months", "Year to Date", "Last Year", "All Time"]),
            "the six periods, in order");
        Check(history.Tiles.Select(t => t.Label).SequenceEqual(["Plays", "Minutes", "Artists", "Albums", "Songs"]), "five tiles: Plays, Minutes, Artists, Albums, Songs");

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

        if (state == "empty")
        {
            Check(history.Tiles.All(t => t.Value == "0") && history.TopArtists.Count == 0 && history.Recent.Count == 0,
                "nothing played: zeros, no rows");
            Check(history.TopEmptyText == "Nothing played this year yet.", $"empty text '{history.TopEmptyText}'");
            Console.WriteLine(allOk ? "ALL OK" : "SOMETHING WRONG");
            return allOk ? 0 : 1;
        }

        // 55 plays of two minutes (110), the skip's 20 s, and with the sync the
        // phone's 200 s: 56 plays, 113 minutes.
        var (plays, minutes) = state == "loaded" ? ("56", "113") : ("55", "110");
        Check(history.Tiles[0].Value == plays && history.Tiles[1].Value == minutes && history.Tiles[2].Value == "10",
            $"tiles {plays} plays, {minutes} minutes, 10 artists");
        Check(history.TopArtists.Count == 10 && history.TopAlbums.Count == 10 && history.TopTracks.Count == 10 && history.Recent.Count == 20,
            "10 / 10 / 10 / 20 rows");
        Check(history.TopArtists.Count(r => r.IsClickable) == owned && history.TopAlbums.Count(r => r.IsClickable) == owned
              && history.TopTracks.Count(r => r.IsClickable) == owned,
            $"the {owned} the library holds can be clicked in each top list, the rest can't");
        Check(history.TopArtists.All(r => r.HasBar) && history.Recent.All(r => !r.HasBar) && history.TopArtists[0].Fill.Value == 1,
            "bars on the top lists only, the first full");
        var firstFigure = state == "loaded" ? "11 plays · 23 min" : "10 plays · 20 min";
        Check(history.TopArtists[0].Value == firstFigure, $"first artist '{history.TopArtists[0].Value}'");
        Check(state == "loaded"
                ? history.Recent[0].Value == "5 min ago" && history.Recent[0].Detail!.EndsWith(" · Phone")
                : history.Recent[0].Value == "1 hour ago" && !history.Recent[0].Detail!.EndsWith(" · Phone"),
            $"recent first '{history.Recent[0].Value}' '{history.Recent[0].Detail}'");
        Check(history.Recent.Any(r => r.Detail?.EndsWith(" · Phone") == true) && history.Recent.Any(r => r.Detail?.EndsWith(" · Phone") == false),
            "phone plays marked, the desktop's not");
        Check(state != "loaded" || sync!.Calls == 1, "one sync when the window opens");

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
        Check(history.Tiles[0].Value == "20" && history.Tiles[1].Value == "60" && history.Tiles[2].Value == "4"
              && history.TopArtists.Count == 4 && history.TopArtists[0].Value == "5 plays · 15 min",
            $"Last Year: {history.Tiles[0].Value} plays, {history.Tiles[1].Value} min, {history.TopArtists.Count} artists, first '{history.TopArtists.FirstOrDefault()?.Value}'");
        Check(history.Recent.Count == 20 && history.Recent[0].Value == "5 min ago", "recent plays don't follow the period");
        Check(radios.Select(r => r.ActualWidth).SequenceEqual(widths), "the words keep their widths when the choice moves");
        Render(Path.ChangeExtension(outPath, null) + "-lastyear.png");

        radios[1].IsChecked = true;
        Settle(200);
        Check(history.Tiles[0].Value == "56", "Last Month: this week's plays");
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

        // A decade row: the choice carries its filter, applied as the main window applies it.
        {
            var decade = history.Decades[0];
            var button = Descendants<Button>(root).First(b => ReferenceEquals(b.DataContext, decade));
            history.Chosen = null;
            try
            {
                button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
            }
            catch (InvalidOperationException)
            {
            }
            Check(history.Chosen is { Filter: { } f } && ReferenceEquals(f, decade.Filter), $"decade '{decade.Label}' chosen with its filter");
            if (history.Chosen?.Filter is { } filter)
            {
                vm.LibraryFilter = filter;
                Settle(300);
                Check(vm.LibraryFilter?.Description == filter.Description, $"library narrowed: '{vm.LibraryFilter?.Description}'");
                vm.LibraryFilter = null;
                Settle(200);
            }
        }

        var unmatched = Descendants<Button>(root).First(b => b.DataContext is ListeningRow { IsClickable: false });
        Check(!unmatched.IsEnabled, $"a row the library doesn't hold ('{((ListeningRow)unmatched.DataContext).Label}') is disabled");

        Console.WriteLine(allOk ? "ALL OK" : "SOMETHING WRONG");
        return allOk ? 0 : 1;
    }
}
