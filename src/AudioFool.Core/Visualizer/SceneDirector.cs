namespace AudioFool.Core.Visualizer;

/// <summary>
/// Everything one frame draws, made by <see cref="SceneDirector.Frame"/> for the
/// renderer: the values (blended during a change of scene), the grid's coordinates,
/// the triangles to draw over the warped picture, and the warp and the composite:
/// the scene's own shaders or MilkDrop's, with the leaving scene's mixed in during a
/// change.
/// </summary>
public sealed class MilkFrame
{
    public MilkFrame(int columns = WarpGrid.DefaultColumns, int rows = WarpGrid.DefaultRows)
    {
        Grid = new WarpGrid(columns, rows);
    }

    /// <summary>The frame's values: the scene's, or a blend of two during a change.</summary>
    public MilkValues Values { get; } = new();

    /// <summary>The scene's own values, and the leaving one's during a change: each composite reads its own.</summary>
    public MilkValues SceneValues { get; } = new();
    public MilkValues LeavingValues { get; } = new();

    public WarpGrid Grid { get; }

    public MilkGeometry Geometry { get; } = new();

    /// <summary>The scene's warp shader (null: MilkDrop's own warp).</summary>
    public string? WarpShader { get; internal set; }

    /// <summary>During a change, whether the leaving scene's warp differs and is drawn too, and its shader.</summary>
    public bool BlendsWarp { get; internal set; }
    public string? LeavingWarpShader { get; internal set; }

    /// <summary>The scene's comp shader (null: MilkDrop's own composite).</summary>
    public string? CompShader { get; internal set; }

    /// <summary>During a change, whether the leaving scene's composite differs and is drawn too, and its shader.</summary>
    public bool BlendsComposite { get; internal set; }
    public string? LeavingCompShader { get; internal set; }

    /// <summary>How far into a change of scene, 0 to 1 (1: none under way).</summary>
    public double Blend { get; internal set; } = 1;

    /// <summary>The time and the sound, for the shaders.</summary>
    public double Time, Seconds, Fps = 60;
    public long Frame;
    public double Bass, Mid, Treb, Vol, BassAtt, MidAtt, TrebAtt, VolAtt;

    /// <summary>The picture's size in pixels.</summary>
    public void SetSize(int width, int height)
    {
        Grid.SetSize(width, height);
        Geometry.SetSize(width, height);
    }
}

/// <summary>
/// Runs the scenes: one at a time, a change about once a minute, on a beat if one
/// comes within a few seconds, blended over three; Right and Left
/// (<see cref="Next"/>, <see cref="Back"/>) change it at once. Each frame it runs
/// the scene (and the leaving one during a change) and fills a <see cref="MilkFrame"/>.
/// </summary>
public sealed class SceneDirector
{
    /// <summary>A scene lasts this long, give or take <see cref="SceneJitterSeconds"/>.</summary>
    public const double SceneSeconds = 60;
    public const double SceneJitterSeconds = 10;

    /// <summary>A change blends over this long.</summary>
    public const double BlendSeconds = 3;

    /// <summary>A change waits for a beat at most this long.</summary>
    public const double BeatWaitSeconds = 4;

    private readonly IReadOnlyList<Scene> _scenes;
    private readonly Random _random;
    private readonly List<MilkShape> _shapes = new(256);
    private int _current;
    private int _leaving = -1;
    private double _inScene;
    private double _due;
    private double _blend = 1;

    public SceneDirector(IReadOnlyList<Scene> scenes, Random random)
    {
        if (scenes.Count == 0) throw new ArgumentException("No scenes.", nameof(scenes));

        _scenes = scenes;
        _random = random;
        _current = random.Next(scenes.Count);
        Begin(_current, blend: false);
    }

    public IReadOnlyList<Scene> Scenes => _scenes;

    public Scene Current => _scenes[_current];

    /// <summary>The scene fading out during a change, or null.</summary>
    public Scene? Leaving => _leaving >= 0 ? _scenes[_leaving] : null;

    /// <summary>How far into a change, 0 to 1; 1 when none is under way.</summary>
    public double Blend => _blend;

    /// <summary>Seconds the current scene has shown.</summary>
    public double InScene => _inScene;

    /// <summary>Right: the next scene, at once (blended).</summary>
    public void Next() => Begin((_current + 1) % _scenes.Count, blend: true);

    /// <summary>Left: the one before, at once (blended).</summary>
    public void Back() => Begin((_current + _scenes.Count - 1) % _scenes.Count, blend: true);

    private void Begin(int index, bool blend)
    {
        if (blend && _scenes.Count > 1)
        {
            _leaving = _current;
            _blend = 0;
        }
        _current = index;
        _scenes[index].Start(_random);
        _inScene = 0;
        _due = SceneSeconds + (_random.NextDouble() * 2 - 1) * SceneJitterSeconds;
    }

    /// <summary>One frame: the scenes run on <paramref name="input"/> and fill <paramref name="frame"/>.</summary>
    public void Frame(SceneInput input, MilkFrame frame)
    {
        var seconds = input.Seconds;
        _inScene += seconds;

        if (_leaving >= 0)
        {
            _blend = Math.Min(1, _blend + seconds / BlendSeconds);
            if (_blend >= 1)
                _leaving = -1;
        }
        else if (_scenes.Count > 1 && _inScene >= _due && (input.Beat || _inScene >= _due + BeatWaitSeconds))
        {
            var next = _random.Next(_scenes.Count - 1);
            Begin(next >= _current ? next + 1 : next, blend: true);
        }

        // Eased, as MilkDrop's blends are.
        var w = _blend * _blend * (3 - 2 * _blend);
        var scene = Current;
        var leaving = Leaving;

        frame.SceneValues.Reset();
        scene.Frame(input, frame.SceneValues);
        if (leaving is not null)
        {
            frame.LeavingValues.Reset();
            leaving.Frame(input, frame.LeavingValues);
            frame.Values.Blend(frame.LeavingValues, frame.SceneValues, w);
        }
        else
        {
            frame.Values.CopyFrom(frame.SceneValues);
        }

        frame.Grid.Compute(frame.SceneValues, input.Time, seconds, scene.MovesVertices ? scene : null);
        if (leaving is not null)
            frame.Grid.BlendWith(frame.LeavingValues, input.Time, seconds, leaving.MovesVertices ? leaving : null, w);

        var geometry = frame.Geometry;
        geometry.Clear();
        Draw(scene, frame.SceneValues, input, geometry, leaving is null ? 1 : w);
        if (leaving is not null)
            Draw(leaving, frame.LeavingValues, input, geometry, 1 - w);

        frame.WarpShader = scene.WarpShader;
        frame.BlendsWarp = leaving is not null && leaving.WarpShader != scene.WarpShader;
        frame.LeavingWarpShader = frame.BlendsWarp ? leaving!.WarpShader : null;
        frame.CompShader = scene.CompShader;
        frame.BlendsComposite = leaving is not null && leaving.CompShader != scene.CompShader;
        frame.LeavingCompShader = frame.BlendsComposite ? leaving!.CompShader : null;
        frame.Blend = leaving is null ? 1 : w;

        frame.Time = input.Time;
        frame.Seconds = seconds;
        frame.Fps = input.Fps;
        frame.Frame = input.Frame;
        frame.Bass = input.Bass;
        frame.Mid = input.Mid;
        frame.Treb = input.Treb;
        frame.Vol = input.Vol;
        frame.BassAtt = input.BassAtt;
        frame.MidAtt = input.MidAtt;
        frame.TrebAtt = input.TrebAtt;
        frame.VolAtt = input.VolAtt;
    }

    private void Draw(Scene scene, MilkValues values, SceneInput input, MilkGeometry geometry, double weight)
    {
        if (values.DarkenCenter)
            geometry.DarkenCenter(weight);
        _shapes.Clear();
        scene.Shapes(input, _shapes);
        foreach (var shape in _shapes)
            geometry.Shape(shape, weight);
        geometry.Wave(values, input, input.Time, weight);
        geometry.Borders(values, weight);
    }
}
