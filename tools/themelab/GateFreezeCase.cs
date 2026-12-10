using System.Diagnostics;
using System.IO;
using System.Reflection;
using AudioFool.Core.Library;
using AudioFool.Core.Playback;
using ManagedBass.Wasapi;
using ManagedBass.Mix;

namespace ThemeLab;

/// <summary>
/// --window gatefreeze --call stop|pause|remove|queued|position|engine-pause|engine-next|engine-stop [--at end|mid]
/// (2026-12-10): the freeze suspected in the cleanup review. The END sync runs on
/// the device's thread, inside its pull, and takes the engine's lock; the app's
/// paths hold that lock while they stop the device or unplug a stream. A thread
/// here takes the lock, as those paths do, keeps it across the end of a 1 s song
/// (--at end) or not (--at mid, the control), then makes one of those calls
/// under it: stop (BassWasapi.Stop(true), as Next, Stop, a save), pause
/// (BassWasapi.Stop(false)), remove (BassMix.MixerRemoveChannel, as a save and
/// the teardown), queued (BassWasapi.GetData, as Heard), position
/// (BassMix.ChannelGetPosition, as Position); or the engine's own Pause, Next or
/// Stop, made under the lock as a user's press at that moment would be, then
/// checked: paused on A and B after Resume, playing B, stopped. A call that never returns is the
/// freeze: the process prints FROZE and ends itself, so run one call per process.
/// Shared mode at 5%, silent WAVs in a scratch folder, no window.
/// </summary>
internal static partial class Program
{
    private static int RunGateFreeze(string call, bool atEnd)
    {
        PlaybackDiagnostics.LogPath = Path.Combine(Path.GetTempPath(), "themelab-gatefreeze-" + Guid.NewGuid().ToString("N")[..8] + ".log");
        var dir = Path.Combine(Path.GetTempPath(), "themelab-gatefreeze-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(dir);

        var runtime = new BassRuntime();
        var engine = new AudioEngine(runtime);
        Console.WriteLine($"init {runtime.Initialise()} {runtime.InitError}");
        engine.Volume = 0.05;

        var short1 = TagReader.Read(WriteSilentWav(Path.Combine(dir, "A.wav"), 44100, 1));
        var long5 = TagReader.Read(WriteSilentWav(Path.Combine(dir, "B.wav"), 44100, 5));

        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        T Field<T>(string name) => (T)typeof(AudioEngine).GetField(name, Private)!.GetValue(engine)!;
        var gate = Field<object>("_gate");
        long PulledFrames() => Field<HearingTimeline>("_heard").TotalFrames;

        engine.Play([short1, long5], 0);
        Thread.Sleep(150);

        var current = Field<int>("_currentStream");
        Console.WriteLine($"playing A (1 s), stream {current}; call '{call}' under the lock {(atEnd ? "across A's end" : "mid-song (control)")}");

        Action act = call switch
        {
            "stop" => () => BassWasapi.Stop(true),
            "pause" => () => BassWasapi.Stop(false),
            "remove" => () => BassMix.MixerRemoveChannel(current),
            "queued" => () => _ = BassWasapi.GetData(IntPtr.Zero, (int)ManagedBass.DataFlags.Available),
            "position" => () => _ = BassMix.ChannelGetPosition(current),
            "engine-pause" => engine.Pause,
            "engine-next" => () => engine.Next(),
            "engine-stop" => engine.Stop,
            _ => throw new ArgumentException($"unknown --call {call}"),
        };

        long callMs = -1;
        var stuck = "";
        var holder = new Thread(() =>
        {
            lock (gate)
            {
                if (atEnd)
                {
                    // A is mixed to its end ~0.8 s in (the device holds 0.2 s); by
                    // 1.3 s the END sync has fired and is waiting for this lock.
                    Thread.Sleep(1150);
                    var before = PulledFrames();
                    Thread.Sleep(150);
                    stuck = PulledFrames() == before ? "device thread stuck (no pull in 150 ms)" : "device thread still pulling";
                }

                var clock = Stopwatch.StartNew();
                act();
                callMs = clock.ElapsedMilliseconds;
            }
        }) { IsBackground = true };

        holder.Start();
        if (!holder.Join(TimeSpan.FromSeconds(atEnd ? 8 : 5)))
        {
            Console.WriteLine($"  {stuck}");
            Console.WriteLine($"  FROZE: '{call}' under the lock never returned (5 s+)");
            Console.Out.Flush();
            Process.GetCurrentProcess().Kill();
        }

        if (atEnd)
            Console.WriteLine($"  {stuck}");
        Console.WriteLine($"  returned: '{call}' took {callMs} ms");

        var allOk = true;
        string Now()
        {
            Thread.Sleep(600);
            return $"{engine.State} on {Path.GetFileNameWithoutExtension(engine.CurrentTrack?.FilePath ?? "(none)")}";
        }

        void Expect(string now, string wanted)
        {
            allOk &= now == wanted;
            Console.WriteLine($"  {(now == wanted ? "OK" : "WRONG")}: afterwards {now} (want {wanted})");
        }

        switch (call)
        {
            case "engine-pause":
                Expect(Now(), "Paused on A");
                engine.Resume();
                Expect(Now(), "Playing on B");
                break;
            case "engine-next":
                Expect(Now(), "Playing on B");
                break;
            case "engine-stop":
                Expect(Now(), "Stopped on (none)");
                break;
            default:
                Console.WriteLine($"  afterwards: {Now()}");
                break;
        }

        engine.Dispose();
        try { Directory.Delete(dir, recursive: true); } catch (IOException) { }
        Console.WriteLine(allOk ? "DONE" : "FAILURES");
        return allOk ? 0 : 1;
    }
}
