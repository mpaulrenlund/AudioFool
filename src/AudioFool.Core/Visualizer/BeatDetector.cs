namespace AudioFool.Core.Visualizer;

/// <summary>
/// Finds the kick drum in what is heard, for the visualizer: the moment the low end
/// (about 35 to 130 Hz) jumps well above the moment before it, as a foot tapping
/// along would. A steady bass note doesn't count, and nor does a small bump under
/// loud music.
/// <para>
/// One call per video frame with the feed's window
/// (<see cref="Analysis.VisualizerFeed.Pcm"/>), centred on the moment the picture
/// is aimed at. The low end is followed as one stream across frames: each call
/// filters only the sound since the last one, so a beat is placed to within a
/// few milliseconds whatever the frame rate. Nothing is allocated per frame.
/// </para>
/// </summary>
public sealed class BeatDetector
{
    /// <summary>The low end's edges: a 2nd-order high-pass, then a 4th-order low-pass.</summary>
    public const double LowHz = 35;
    public const double HighHz = 130;

    /// <summary>The low end's power is followed in blocks this long.</summary>
    public const double BlockSeconds = 0.004;

    /// <summary>A beat: the power of the last 8 ms at least this many times that of the 32 ms before...</summary>
    public const double Rise = 2.5;

    /// <summary>...and this many times the usual power of the last couple of seconds...</summary>
    public const double AboveUsual = 1.3;

    /// <summary>...and at least this long after the last beat.</summary>
    public const double Refractory = 0.12;

    /// <summary>How long "usual" takes to follow the music.</summary>
    public const double UsualSeconds = 2.0;

    /// <summary>How quickly <see cref="Kick"/> dies away: to a third after this long.</summary>
    public const double KickSeconds = 0.15;

    /// <summary>How quickly <see cref="KickSoft"/> rises: no instant flash for anything that brightens.</summary>
    public const double SoftRiseSeconds = 0.03;

    /// <summary>The blocks the "now" and the "before" are read over.</summary>
    private const int NowBlocks = 2;
    private const int BeforeBlocks = 8;
    private const int Blocks = NowBlocks + BeforeBlocks;

    /// <summary>Quieter than this (power, a full-scale sine 0.5) is silence: about -70 dB.</summary>
    private const double SilentPower = 1e-7;

    /// <summary>A restart reads this much of the window first, so the filters settle.</summary>
    private const double PrimeSeconds = 0.02;

    private readonly Biquad _highPass;
    private readonly Biquad _lowPass1;
    private readonly Biquad _lowPass2;
    private readonly int _blockLength;
    private readonly double _usualStep;
    private readonly double[] _powers = new double[Blocks];

    private int _filled;
    private int _next;
    private double _sum;
    private int _count;
    private double _usual;
    private bool _usualStarted;
    private bool _running;

    public BeatDetector(int sampleRate)
    {
        if (sampleRate <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRate));

        SampleRate = sampleRate;
        _highPass = Biquad.HighPass(sampleRate, LowHz);
        _lowPass1 = Biquad.LowPass(sampleRate, HighHz);
        _lowPass2 = Biquad.LowPass(sampleRate, HighHz);
        _blockLength = Math.Max(1, (int)Math.Round(sampleRate * BlockSeconds));
        _usualStep = 1 - Math.Exp(-BlockSeconds / UsualSeconds);
        SinceBeat = double.PositiveInfinity;
    }

    public int SampleRate { get; }

    /// <summary>Whether a beat fell in the sound since the last call.</summary>
    public bool Beat { get; private set; }

    /// <summary>Beats found since this was made.</summary>
    public long Count { get; private set; }

    /// <summary>Seconds from the last beat to the window's centre; infinite before the first.</summary>
    public double SinceBeat { get; private set; }

    /// <summary>1 on a beat, dying away over <see cref="KickSeconds"/>; 0 before the first.</summary>
    public double Kick { get; private set; }

    /// <summary><see cref="Kick"/> with a 30 ms rise, for brightness: it swells rather than flashes.</summary>
    public double KickSoft { get; private set; }

    /// <summary>How far the last beat stood above the usual, from 0.3 (just a beat) to 1 (9 dB or more).</summary>
    public double Strength { get; private set; }

    /// <summary>
    /// Takes the sound up to the window's <paramref name="centre"/> frame (the feed's
    /// <see cref="Analysis.VisualizerFeed.PcmNow"/>): the last <paramref name="seconds"/>
    /// of it, the time since the last call. <paramref name="heard"/> false (paused,
    /// nothing to read) is silence: the stream starts again when sound returns.
    /// </summary>
    public void Update(ReadOnlySpan<float> window, int channels, int centre, double seconds, bool heard)
    {
        Beat = false;
        seconds = Math.Clamp(seconds, 0, 0.25);
        SinceBeat += seconds;

        if (heard && channels > 0 && window.Length >= channels)
        {
            var frames = window.Length / channels;
            var end = Math.Clamp(centre, 0, frames);
            int count;
            if (!_running)
            {
                Restart();
                count = (int)Math.Round(PrimeSeconds * SampleRate);
            }
            else
            {
                count = (int)Math.Round(seconds * SampleRate);
            }

            count = Math.Clamp(count, 0, end);
            for (var i = end - count; i < end; i++)
            {
                double x = 0;
                for (var c = 0; c < channels; c++)
                    x += window[i * channels + c];
                x /= channels;

                var y = _lowPass2.Next(_lowPass1.Next(_highPass.Next(x)));
                _sum += y * y;
                if (++_count == _blockLength)
                {
                    Block(_sum / _count, end - i - 1);
                    _sum = 0;
                    _count = 0;
                }
            }
        }
        else
        {
            _running = false;
        }

        var kick = Count == 0 ? 0 : Math.Exp(-SinceBeat / KickSeconds);
        Kick = kick;
        KickSoft = kick > KickSoft
            ? KickSoft + (kick - KickSoft) * (1 - Math.Exp(-seconds / SoftRiseSeconds))
            : kick;
    }

    /// <summary>Back to nothing heard, no beats.</summary>
    public void Reset()
    {
        _running = false;
        _usualStarted = false;
        _usual = 0;
        Count = 0;
        SinceBeat = double.PositiveInfinity;
        Kick = KickSoft = Strength = 0;
        Beat = false;
    }

    private void Restart()
    {
        _highPass.Clear();
        _lowPass1.Clear();
        _lowPass2.Clear();
        _filled = 0;
        _next = 0;
        _sum = 0;
        _count = 0;
        _running = true;
    }

    /// <summary>One block's power, which ended <paramref name="framesBeforeCentre"/> before the window's centre.</summary>
    private void Block(double power, int framesBeforeCentre)
    {
        _powers[_next] = power;
        _next = (_next + 1) % Blocks;
        if (_filled < Blocks)
            _filled++;

        if (_usualStarted)
            _usual += (power - _usual) * _usualStep;
        else
        {
            _usual = power;
            _usualStarted = true;
        }

        if (_filled < Blocks)
            return;

        // The newest NowBlocks are "now"; the BeforeBlocks ahead of them "before".
        double now = 0, before = 0;
        for (var k = 0; k < Blocks; k++)
        {
            var value = _powers[(_next + k) % Blocks];
            if (k >= BeforeBlocks)
                now += value;
            else
                before += value;
        }
        now /= NowBlocks;
        before /= BeforeBlocks;

        var ago = (double)framesBeforeCentre / SampleRate;
        if (now < SilentPower || now < Rise * before || now < AboveUsual * _usual || SinceBeat - ago < Refractory)
            return;

        Beat = true;
        Count++;
        SinceBeat = ago;
        var db = 10 * Math.Log10(now / Math.Max(_usual, SilentPower));
        Strength = 0.3 + 0.7 * Math.Clamp((db - 1.1) / 8, 0, 1);
    }

    /// <summary>A 2nd-order section (RBJ's cookbook, Q 0.7071), transposed direct form II.</summary>
    private sealed class Biquad
    {
        private readonly double _b0, _b1, _b2, _a1, _a2;
        private double _z1, _z2;

        private Biquad(double b0, double b1, double b2, double a0, double a1, double a2)
        {
            _b0 = b0 / a0;
            _b1 = b1 / a0;
            _b2 = b2 / a0;
            _a1 = a1 / a0;
            _a2 = a2 / a0;
        }

        public static Biquad LowPass(int rate, double hz)
        {
            var (cos, alpha) = Shape(rate, hz);
            return new Biquad((1 - cos) / 2, 1 - cos, (1 - cos) / 2, 1 + alpha, -2 * cos, 1 - alpha);
        }

        public static Biquad HighPass(int rate, double hz)
        {
            var (cos, alpha) = Shape(rate, hz);
            return new Biquad((1 + cos) / 2, -(1 + cos), (1 + cos) / 2, 1 + alpha, -2 * cos, 1 - alpha);
        }

        private static (double Cos, double Alpha) Shape(int rate, double hz)
        {
            var w0 = 2 * Math.PI * hz / rate;
            return (Math.Cos(w0), Math.Sin(w0) / (2 * Math.Sqrt(0.5)));
        }

        public double Next(double x)
        {
            var y = _b0 * x + _z1;
            _z1 = _b1 * x - _a1 * y + _z2;
            _z2 = _b2 * x - _a2 * y;
            return y;
        }

        public void Clear() => _z1 = _z2 = 0;
    }
}
