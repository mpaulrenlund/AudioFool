using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AudioFool;
using AudioFool.Core.Art;
using AudioFool.Core.Models;
using AudioFool.Core.Theme;
using AudioFool.Theming;
using AudioFool.ViewModels;

namespace ThemeLab;

/// <summary>
/// --window miniplayer [--theme dark] (2026-12-07): the mini player. Ctrl+U through
/// MainWindow.HandleShortcut hides the main window and shows the mini player
/// (cloaked, never activated: MainWindow.ShowMiniPlayerWindow is replaced), in the
/// main display's bottom-right corner. Its title, artist and album; the progress
/// line's played part; the cover's colour on the artist, the three icons and the
/// played part, and the theme's with no cover; a long title trimmed; a theme
/// switch. Ctrl+W does nothing there; Ctrl+U in it closes it and the main window
/// is back. Renders &lt;out&gt;-nocover.png, -cover.png, -paused.png, -long.png and
/// -switched.png.
/// </summary>
internal static partial class Program
{
    private static int RunMiniPlayer(MainWindow main, MainViewModel vm, string outPath, double scale)
    {
        var stem = System.IO.Path.ChangeExtension(outPath, null);
        var allOk = true;
        void Check(bool ok, string what)
        {
            allOk &= ok;
            Console.WriteLine($"  {(ok ? "OK" : "WRONG")}: {what}");
        }

        var showMini = MainWindow.ShowMiniPlayerWindow;
        var showMain = MainWindow.ShowMainAgain;
        MainWindow.ShowMiniPlayerWindow = mini =>
        {
            mini.ShowActivated = false;
            mini.ShowInTaskbar = false;
            mini.SourceInitialized += (_, _) =>
            {
                var on = 1;
                DwmSetWindowAttribute(new System.Windows.Interop.WindowInteropHelper(mini).Handle, 13, ref on, 4);   // DWMWA_CLOAK
            };
            mini.Show();
        };
        MainWindow.ShowMainAgain = m => m.Show();

        try
        {
            vm.NowPlaying = new Track
            {
                FilePath = @"C:\x\a.flac", Title = "One Of These Days", Artist = "Pink Floyd", Album = "Meddle",
                Kind = "FLAC", Bitrate = 1516, BitDepth = 24, SampleRate = 96000,
            };
            vm.NowPlayingArt = null;
            vm.NowPlayingCoverColor = null;
            vm.DurationSeconds = 300;
            vm.PositionSeconds = 120;
            vm.IsPlaying = true;
            Pump();

            const System.Reflection.BindingFlags own = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            bool Handle(Key key) =>
                (bool)typeof(MainWindow).GetMethod("HandleShortcut", own)!.Invoke(main, [key, ModifierKeys.Control, false, null])!;
            bool MiniKey(Key key) =>
                (bool)typeof(MainWindow).GetMethod("HandleMiniPlayerKey", own)!.Invoke(main, [key, ModifierKeys.Control, false])!;
            MiniPlayerWindow? Mini() =>
                (MiniPlayerWindow?)typeof(MainWindow).GetProperty("MiniPlayer", own)!.GetValue(main);

            // ------------------------------------------------------- Ctrl+U opens it
            Check(Handle(Key.U), "Ctrl+U is a shortcut in the main window");
            Settle(400);
            var mini = Mini();
            Check(mini is { IsVisible: true }, "the mini player is shown");
            Check(!main.IsVisible, "the main window is hidden");
            if (mini is null)
                return Finish(false);

            var work = SystemParameters.WorkArea;
            var margin = TokenResources.Current!.Numbers["miniPlayer.screenMargin"];
            Console.WriteLine($"  placed at {mini.Left:0.#},{mini.Top:0.#} size {mini.ActualWidth:0.#}x{mini.ActualHeight:0.#}; work area {work}");
            Check(Math.Abs(mini.Left + mini.ActualWidth + margin - work.Right) < 1, "its right edge is the margin in from the work area's");
            Check(Math.Abs(mini.Top + mini.ActualHeight + margin - work.Bottom) < 1, "its bottom edge is the margin above the work area's (the taskbar)");
            Check(Math.Abs(mini.ActualWidth - TokenResources.Current!.Numbers["miniPlayer.width"]) < 0.5, "as wide as miniPlayer.width");

            TextBlock Text(string name) => (TextBlock)mini.FindName(name);
            Check(Text("MiniTitle").Text == "One Of These Days" && Text("MiniArtist").Text == "Pink Floyd"
                  && Text("MiniAlbum").Text == "Meddle", "title, artist, album");

            var progress = (FrameworkElement)mini.FindName("Progress");
            var fill = (Border)mini.FindName("ProgressFill");
            Check(Math.Abs(fill.Width - progress.ActualWidth * 0.4) < 0.5, $"played part {fill.Width:0.#} of {progress.ActualWidth:0.#} (2:00 of 5:00)");

            // --------------------------------------------- colours, no cover, then one
            var app = Application.Current;
            Color Theme(string key) => ((SolidColorBrush)app.FindResource(key)).Color;
            Color? Ink(Brush? b) => (b as SolidColorBrush)?.Color;
            var previous = (Button)mini.FindName("MiniPrevious");
            var play = (Button)mini.FindName("MiniPlayPause");
            var next = (Button)mini.FindName("MiniNext");

            void Colours(Color? cover)
            {
                var dark = ThemeService.Current == AppTheme.Dark;
                var range = (double)app.FindResource("playbackBar.coverAccent.lightnessRange");
                var greyOnDark = (double)app.FindResource("playbackBar.coverAccent.greyOnDark");
                Color Want(string key) => cover is { } c
                    ? FromArgb(CoverColor.Accent(Argb(c), Argb((Color)app.FindResource("color.accent.playback.value")), dark, range, greyOnDark))
                    : Theme(key);

                Check(Ink(Text("MiniArtist").Foreground) == Want("color.accent.playback"), $"artist {Hex(Ink(Text("MiniArtist").Foreground))}");
                Check(Ink(previous.Foreground) == Want("color.control.iconNeutral"), $"Previous {Hex(Ink(previous.Foreground))}");
                Check(Ink(play.Foreground) == Want("color.control.playPause"), $"Play/Pause {Hex(Ink(play.Foreground))}");
                Check(Ink(next.Foreground) == Want("color.control.iconNeutral"), $"Next {Hex(Ink(next.Foreground))}");
                Check(Ink(fill.Background) == Want("color.slider.seekFill"), $"played part {Hex(Ink(fill.Background))}");
                Check(Ink(Text("MiniTitle").Foreground) == Theme("color.text.primary"), "title in text.primary");
                Check(Ink(Text("MiniAlbum").Foreground) == Theme("color.text.muted"), "album in text.muted");
            }

            void Render(string name)
            {
                mini.UpdateLayout();
                Settle(200);
                var path = $"{stem}-{name}.png";
                Save((Visual)mini.Content, path, mini.ActualWidth, mini.ActualHeight, scale);
                Console.WriteLine($"  rendered {System.IO.Path.GetFileName(path)} {mini.ActualWidth:0.#}x{mini.ActualHeight:0.#}");
            }

            Console.WriteLine($"no cover ({ThemeService.Current}):");
            Colours(null);
            Render("nocover");

            var red = CoverDeepRed();
            vm.NowPlayingArt = red;
            vm.NowPlayingCoverColor = CoverAccent.MainColorOf(red);
            Pump();
            Console.WriteLine("deep red cover:");
            Colours(vm.NowPlayingCoverColor);
            Render("cover");

            vm.IsPlaying = false;
            Pump();
            Render("paused");
            vm.IsPlaying = true;

            // ------------------------------------------------------- a long title
            vm.NowPlaying = new Track
            {
                FilePath = @"C:\x\b.flac", Title = "Shine On You Crazy Diamond (Parts I-V) [2011 Remastered Version]",
                Artist = "Pink Floyd", Album = "Wish You Were Here (Experience Edition)",
                Kind = "FLAC", Bitrate = 1516, BitDepth = 24, SampleRate = 96000,
            };
            Pump();
            mini.UpdateLayout();
            var title = Text("MiniTitle");
            Check(title.ActualWidth <= ((FrameworkElement)title.Parent).ActualWidth + 0.5
                  && Math.Abs(mini.ActualWidth - TokenResources.Current!.Numbers["miniPlayer.width"]) < 0.5,
                  $"a long title is cut short ({title.ActualWidth:0.#} px); the window keeps its width");
            Render("long");

            // ----------------------------------------------------------- a switch
            var start = ThemeService.Current;
            ThemeService.Switch(start == AppTheme.Dark ? AppTheme.Light : AppTheme.Dark);
            Pump();
            Console.WriteLine($"switched to {ThemeService.Current}:");
            Colours(vm.NowPlayingCoverColor);
            Check(Ink(((Border)mini.FindName("Root")).Background) == Theme("color.panel.bg"), "background in the new panel.bg");
            Render("switched");
            ThemeService.Switch(start);
            Pump();

            // ------------------------------------------------- keys in the mini player
            Check(!MiniKey(Key.W), "Ctrl+W (Statistics) does nothing in the mini player");
            Check(MiniKey(Key.U), "Ctrl+U in the mini player is taken");
            Settle(400);
            Check(Mini() is null && !mini.IsVisible, "the mini player is closed");
            Check(main.IsVisible, "the main window is back");

            return Finish(allOk);
        }
        finally
        {
            MainWindow.ShowMiniPlayerWindow = showMini;
            MainWindow.ShowMainAgain = showMain;
        }

        static int Finish(bool ok)
        {
            Console.WriteLine(ok ? "miniplayer: ALL OK" : "miniplayer: SOMETHING WRONG");
            return ok ? 0 : 1;
        }
    }
}
