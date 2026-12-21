using AudioFool.Core.Analysis;

namespace AudioFool.Core.Visualizer;

/// <summary>
/// What a scene hears and knows each frame, in MilkDrop's terms where it has them
/// (time, fps, bass, mid, treb, the _att forms, vol) plus the beat: the kick drum
/// as <see cref="BeatDetector"/> finds it, and <see cref="Punch"/>, the kick scaled
/// by the intensity, which is what a scene moves on. Filled by
/// <see cref="VisualizerInputs"/>; one object, overwritten every frame.
/// </summary>
public sealed class SceneInput
{
    /// <summary>MilkDrop's waveform length: the samples a wave is drawn from, per channel.</summary>
    public const int WaveSamples = 576;

    /// <summary>Seconds since the visualizer started, and since the last frame.</summary>
    public double Time, Seconds;

    /// <summary>Frames drawn so far, and the frame rate lately.</summary>
    public long Frame;
    public double Fps = 60;

    /// <summary>bass, mid, treb: each against its own usual level of the last few seconds, 1 usual, 0 silence.</summary>
    public double Bass, Mid, Treb;

    /// <summary>bass_att, mid_att, treb_att: the same, smoothed over about half a second.</summary>
    public double BassAtt, MidAtt, TrebAtt;

    /// <summary>vol and vol_att: the three averaged.</summary>
    public double Vol, VolAtt;

    /// <summary>Whether this frame had sound to read (not paused, not between songs).</summary>
    public bool Heard;

    /// <summary>A beat in this frame; beats so far; seconds since the last.</summary>
    public bool Beat;
    public long BeatCount;
    public double SinceBeat = double.PositiveInfinity;

    /// <summary>1 on a beat, dying away; the same with a soft rise; the last beat's strength, 0.3 to 1.</summary>
    public double Kick, KickSoft, Strength;

    /// <summary>1 (calm) to 10 (lively): how hard the beat hits.</summary>
    public int Intensity = LiveSpectrum.DefaultIntensity;

    /// <summary><see cref="Kick"/> times <see cref="Gain"/>: what a scene's beat-led motion follows.</summary>
    public double Punch;

    /// <summary>The waveform: the last <see cref="WaveSamples"/> of each channel, scaled so loud music reaches about 0.5.</summary>
    public readonly float[] WaveLeft = new float[WaveSamples];
    public readonly float[] WaveRight = new float[WaveSamples];

    /// <summary>How hard the beat hits at an intensity: 1 at 5, about 0.5 at 1, 2.5 at 10.</summary>
    public static double Gain(int intensity) => Math.Pow(1.2, intensity - LiveSpectrum.DefaultIntensity);
}

/// <summary>
/// Turns the feed (<see cref="VisualizerFeed"/>) into a <see cref="SceneInput"/> each
/// frame: the analysis's bass, mid and treble, the beat, the waveform. One per
/// visualizer; nothing is allocated per frame once the sound's rate is known.
/// </summary>
public sealed class VisualizerInputs
{
    /// <summary>The _att values' smoothing.</summary>
    private const double AttSeconds = 0.5;

    /// <summary>The waveform's level follows loud music at once and quiet music over a few seconds.</summary>
    private const double WaveFallSeconds = 3;

    private BeatDetector? _beats;
    private double _wavePeak = 0.05;

    public VisualizerInputs(VisualizerFeed feed) => Feed = feed;

    public VisualizerFeed Feed { get; }

    public SceneInput Input { get; } = new();

    /// <summary>The detector in use, once the sound's rate is known.</summary>
    public BeatDetector? Beats => _beats;

    /// <summary>1 to 10; the feed's analysis follows it too.</summary>
    public int Intensity
    {
        get => Feed.Intensity;
        set => Feed.Intensity = value;
    }

    /// <summary>One frame, <paramref name="seconds"/> after the last; <paramref name="listening"/> false is silence.</summary>
    public void Next(double seconds, bool listening)
    {
        seconds = Math.Clamp(seconds, 0, 0.25);
        Feed.Next(seconds, listening);

        var input = Input;
        input.Seconds = seconds;
        input.Time += seconds;
        input.Frame++;
        if (seconds > 0)
            input.Fps += (1 / seconds - input.Fps) * 0.05;
        input.Heard = Feed.Heard;
        input.Intensity = Feed.Intensity;

        var att = 1 - Math.Exp(-seconds / AttSeconds);
        if (Feed.Spectrum is { } spectrum)
        {
            input.Bass = spectrum.Bass;
            input.Mid = spectrum.Mid;
            input.Treb = spectrum.Treble;
        }
        input.Vol = (input.Bass + input.Mid + input.Treb) / 3;
        input.BassAtt += (input.Bass - input.BassAtt) * att;
        input.MidAtt += (input.Mid - input.MidAtt) * att;
        input.TrebAtt += (input.Treb - input.TrebAtt) * att;
        input.VolAtt += (input.Vol - input.VolAtt) * att;

        var pcm = Feed.Pcm;
        var channels = Feed.PcmChannels;
        if (pcm is not null && Feed.PcmRate > 0 && channels > 0)
        {
            if (_beats is null || _beats.SampleRate != Feed.PcmRate)
                _beats = new BeatDetector(Feed.PcmRate);
            _beats.Update(pcm, channels, Feed.PcmNow, seconds, Feed.Heard);
            input.Beat = _beats.Beat;
            input.BeatCount = _beats.Count;
            input.SinceBeat = _beats.SinceBeat;
            input.Kick = _beats.Kick;
            input.KickSoft = _beats.KickSoft;
            input.Strength = _beats.Strength;
        }
        else
        {
            input.Beat = false;
            input.Kick *= Math.Exp(-seconds / BeatDetector.KickSeconds);
            input.KickSoft = input.Kick;
            input.SinceBeat += seconds;
        }
        input.Punch = input.Kick * SceneInput.Gain(input.Intensity);

        FillWave(input, pcm, channels, seconds);
    }

    /// <summary>The last 576 frames up to the centre, each channel, scaled by a slowly following peak.</summary>
    private void FillWave(SceneInput input, float[]? pcm, int channels, double seconds)
    {
        var end = Feed.PcmNow;
        if (!input.Heard || pcm is null || channels <= 0 || end < SceneInput.WaveSamples || pcm.Length < end * channels)
        {
            // Silence lets the wave settle flat rather than freeze.
            var fade = (float)Math.Exp(-seconds / 0.1);
            for (var i = 0; i < SceneInput.WaveSamples; i++)
            {
                input.WaveLeft[i] *= fade;
                input.WaveRight[i] *= fade;
            }
            return;
        }

        var start = end - SceneInput.WaveSamples;
        var right = channels > 1 ? 1 : 0;
        double peak = 0;
        for (var i = 0; i < SceneInput.WaveSamples; i++)
        {
            var l = pcm[(start + i) * channels];
            var r = pcm[(start + i) * channels + right];
            peak = Math.Max(peak, Math.Max(Math.Abs(l), Math.Abs(r)));
        }

        _wavePeak = peak > _wavePeak
            ? peak
            : _wavePeak + (peak - _wavePeak) * (1 - Math.Exp(-seconds / WaveFallSeconds));
        var scale = (float)(0.5 / Math.Max(_wavePeak, 0.02));

        for (var i = 0; i < SceneInput.WaveSamples; i++)
        {
            input.WaveLeft[i] = pcm[(start + i) * channels] * scale;
            input.WaveRight[i] = pcm[(start + i) * channels + right] * scale;
        }
    }
}
