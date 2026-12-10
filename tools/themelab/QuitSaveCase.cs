using System.IO;
using AudioFool.Core.Library;
using AudioFool.Core.Playback;
using ManagedBass.Wasapi;

namespace ThemeLab;

/// <summary>
/// --window quitsave (2026-12-10): closing while a save has the playing song.
/// The real engine and the default device in shared mode at 5%, on a silent WAV in
/// a scratch folder; no window. A save that hands the song back must bring it back
/// (the control), but not once <see cref="AudioEngine.Silence"/> has run: closing
/// silences, then waits for the save. After Silence nothing starts the device: not
/// Resume, Play or Next. "ALL OK".
/// </summary>
internal static partial class Program
{
    private static int RunQuitSave()
    {
        // Never the real playback.log (see HANDOFF, Claude's shells and AppData).
        PlaybackDiagnostics.LogPath = Path.Combine(Path.GetTempPath(), "themelab-quitsave-" + Guid.NewGuid().ToString("N")[..8] + ".log");
        var dir = Path.Combine(Path.GetTempPath(), "themelab-quitsave-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(dir);

        var allOk = true;
        void Check(bool ok, string what)
        {
            allOk &= ok;
            Console.WriteLine($"  {(ok ? "OK" : "WRONG")}: {what}");
        }

        var runtime = new BassRuntime();
        var engine = new AudioEngine(runtime);
        try
        {
            Console.WriteLine($"init {runtime.Initialise()} {runtime.InitError}");
            engine.Volume = 0.05;

            var song = TagReader.Read(WriteSilentWav(Path.Combine(dir, "Song.wav"), 44100, 30));
            var other = TagReader.Read(WriteSilentWav(Path.Combine(dir, "Other.wav"), 44100, 30));
            List<AudioFool.Core.Models.Track> queue = [song, other];

            Console.WriteLine("1. playing");
            Check(engine.Play(queue, 0), "Play");
            Settle(500);
            Check(engine.State == PlaybackState.Playing && BassWasapi.IsStarted, $"engine {engine.State}, device running {BassWasapi.IsStarted}");

            Console.WriteLine("2. a save that hands the song back brings it back (control)");
            var held = false;
            engine.Saving(song.FilePath, () => held = true, () => 0);
            Settle(300);
            Check(held, "the save had to take the song");
            Check(engine.State == PlaybackState.Playing && BassWasapi.IsStarted, $"engine {engine.State}, device running {BassWasapi.IsStarted}");

            Console.WriteLine("3. closing during the save: Silence, then the save ends");
            engine.Saving(song.FilePath, () => true, () =>
            {
                engine.Silence();
                Check(!BassWasapi.IsStarted, "device stopped by Silence");
                return 0;
            });
            Check(!BassWasapi.IsStarted, $"device still stopped after the save handed the song back: running {BassWasapi.IsStarted}");
            Settle(1000);
            Check(!BassWasapi.IsStarted, $"a second later: running {BassWasapi.IsStarted}");

            Console.WriteLine("4. after Silence nothing starts the device");
            engine.Resume();
            Check(!engine.Play(queue, 1), "Play refused");
            Check(!engine.Next(), "Next refused");
            Settle(500);
            Check(!BassWasapi.IsStarted, $"device running {BassWasapi.IsStarted}");
        }
        finally
        {
            engine.Dispose();
            Settle(200);
            try { Directory.Delete(dir, recursive: true); } catch (IOException) { }
        }

        Console.WriteLine(allOk ? "ALL OK" : "FAILURES");
        return allOk ? 0 : 1;
    }
}
