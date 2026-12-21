using AudioFool.Core.Visualizer;

namespace AudioFool.Core.Tests;

/// <summary>
/// Made-up music for the visualizer's tests, at 44.1 kHz: the 120 BPM drum loop the
/// projectM screen used (session 58), and its parts on their own.
/// </summary>
internal static class Drums
{
    public const int Rate = 44100;
    public const double BeatsPerSecond = 2;

    private static readonly float[] Noise = MakeNoise();

    private static float[] MakeNoise()
    {
        var random = new Random(1);
        var noise = new float[48000];
        for (var i = 0; i < noise.Length; i++)
            noise[i] = (float)(random.NextDouble() - 0.5);
        return noise;
    }

    /// <summary>Seconds since the last kick at <paramref name="t"/>.</summary>
    public static double SinceKick(double t) => (t * BeatsPerSecond - Math.Floor(t * BeatsPerSecond)) / BeatsPerSecond;

    /// <summary>A kick on every beat: a thump sweeping from 85 Hz down to 45 Hz, and a click.</summary>
    public static float Kick(long frame)
    {
        if (frame < 0)
            return 0;
        var kick = SinceKick(frame / (double)Rate);
        var n = Noise[frame % Noise.Length];
        var v = 0.6 * Math.Exp(-kick * 12) * Math.Sin(2 * Math.PI * (45 * kick + 40 * (1 - Math.Exp(-kick * 30)) / 30));
        v += 0.5 * Math.Exp(-kick * 400) * n;
        return (float)v;
    }

    /// <summary>A hi-hat between the kicks: a short burst of bright noise.</summary>
    public static float Hats(long frame)
    {
        if (frame < 0)
            return 0;
        var t = frame / (double)Rate;
        var hat = (t * BeatsPerSecond + 0.5 - Math.Floor(t * BeatsPerSecond + 0.5)) / BeatsPerSecond;
        var hiss = Noise[frame % Noise.Length] - Noise[(frame + 1) % Noise.Length];
        return (float)(0.25 * Math.Exp(-hat * 60) * hiss);
    }

    /// <summary>A held chord (220, 277, 330 Hz), <paramref name="level"/> each.</summary>
    public static float Pads(long frame, double level = 0.04)
    {
        if (frame < 0)
            return 0;
        var t = frame / (double)Rate;
        return (float)(level * (Math.Sin(2 * Math.PI * 220 * t) + Math.Sin(2 * Math.PI * 277 * t) + Math.Sin(2 * Math.PI * 330 * t)));
    }

    public static float Loop(long frame) => Kick(frame) + Hats(frame) + Pads(frame);

    /// <summary>
    /// Runs <paramref name="detector"/> as the visualizer would: a window of 2,048
    /// stereo frames centred on each video frame's moment, <paramref name="fps"/> a
    /// second (with up to <paramref name="jitter"/> of each frame's time either way),
    /// for <paramref name="seconds"/>. Returns when each beat fell.
    /// <paramref name="step"/> above 0 is a hearing clock that moves in steps that
    /// long, as an exclusive device's does (it takes its sound a period at a time):
    /// the window's centre stays put between steps while the frames' time runs on.
    /// </summary>
    public static List<double> Beats(BeatDetector detector, Func<long, float> signal, double fps, double seconds,
        double jitter = 0, double from = 0, double step = 0)
    {
        const int half = 1024;
        var window = new float[half * 2 * 2];
        var beats = new List<double>();
        var random = new Random(7);
        var last = from;
        for (var k = 1; ; k++)
        {
            var t = from + k / fps + (k > 1 ? (random.NextDouble() * 2 - 1) * jitter : 0);
            if (t > from + seconds)
                break;
            var heardAt = step > 0 ? Math.Floor(t / step) * step : t;
            var centre = (long)Math.Round(heardAt * Rate);
            for (var i = 0; i < half * 2; i++)
            {
                var v = signal(centre - half + i);
                window[i * 2] = v;
                window[i * 2 + 1] = v;
            }
            detector.Update(window, 2, half, t - last, heard: true);
            last = t;
            if (detector.Beat)
                beats.Add(t - detector.SinceBeat);
        }
        return beats;
    }
}
