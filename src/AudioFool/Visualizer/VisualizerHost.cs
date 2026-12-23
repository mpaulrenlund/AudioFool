using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using AudioFool.Core.Analysis;
using AudioFool.Core.Playback;
using AudioFool.Core.Visualizer;

namespace AudioFool.Visualizer;

/// <summary>
/// The visualizer's picture: a plain child window with Direct3D 11 drawing into it
/// on a thread of its own (session 94), so its GPU work never holds up AudioFool's
/// windows and a busy main window can't make it stutter.
/// <para>
/// The thread owns everything it draws with: the renderer, its own
/// <see cref="VisualizerFeed"/> (the engine's tap may be read from any thread), the
/// beat and the scenes. Each frame it waits for the screen (vsync), reads the sound
/// about to be heard when the frame shows, runs the scenes, draws and presents. The
/// window talks to it through commands and a few plain values.
/// </para>
/// <para>
/// WPF can't draw over a child window, and doesn't see its mouse: double-clicks and
/// moves are passed on as events, and the cursor is hidden here.
/// </para>
/// </summary>
public sealed class VisualizerHost : HwndHost
{
    /// <summary>How long a frame takes to reach the screen, in frames: the lead the sound is read with.</summary>
    private const double LeadFrames = 1.5;

    private readonly AudioEngine _engine;
    private readonly ConcurrentQueue<Action<SceneDirector>> _commands = new();
    private Thread? _thread;
    private volatile bool _stop;
    private volatile bool _paused;
    private volatile int _width = 1;
    private volatile int _height = 1;
    private volatile int _intensity = LiveSpectrum.DefaultIntensity;
    private volatile int _delayMs;
    private volatile int _delayBitPerfectMs;
    private IntPtr _hwnd;
    private long _framesDrawn;
    private long _beats;
    private string? _scene;
    private double _longestFrameMs;
    private TaskCompletionSource<(byte[], int, int)>? _snapshot;

    public VisualizerHost(AudioEngine engine) => _engine = engine;

    /// <summary>It couldn't draw at all, and why. On the UI thread.</summary>
    public event Action<string>? Failed;

    public event Action? DoubleClicked;

    public event Action? MouseMoved;

    /// <summary>Whether the cursor is hidden over the picture (fullscreen, still).</summary>
    public bool HideCursor { get; set; }

    /// <summary>Nothing drawn while true: minimised, locked.</summary>
    public bool Paused
    {
        get => _paused;
        set => _paused = value;
    }

    /// <summary>How hard the beat hits, 1 to 10.</summary>
    public int Intensity
    {
        get => _intensity;
        set => _intensity = Math.Clamp(value, LiveSpectrum.LowestIntensity, LiveSpectrum.HighestIntensity);
    }

    /// <summary>
    /// The timing nudge, in ms, in shared output and in Bit-Perfect: above 0 the
    /// picture comes that much later, below 0 earlier. The one for the way the DAC
    /// is open is used each frame, so toggling Bit-Perfect switches it.
    /// </summary>
    public int DelayMs
    {
        get => _delayMs;
        set => _delayMs = value;
    }

    public int DelayBitPerfectMs
    {
        get => _delayBitPerfectMs;
        set => _delayBitPerfectMs = value;
    }

    /// <summary>Frames drawn so far, beats found, the scene showing and the GPU: for ThemeLab and the log.</summary>
    public long FramesDrawn => Interlocked.Read(ref _framesDrawn);
    public long Beats => Interlocked.Read(ref _beats);
    public string? Scene => Volatile.Read(ref _scene);
    public string? Renderer { get; private set; }

    /// <summary>
    /// The longest time between two frames since this was last asked, in milliseconds,
    /// taken on the visualizer's own thread: for ThemeLab.
    /// </summary>
    public double TakeLongestFrameMs() => Interlocked.Exchange(ref _longestFrameMs, 0);

    /// <summary>Right: the next scene. Left: the one before.</summary>
    public void NextScene() => _commands.Enqueue(director => director.Next());
    public void PreviousScene() => _commands.Enqueue(director => director.Back());

    /// <summary>The next frame's pixels (BGRA, top row first) and size, read back before it is shown: for ThemeLab.</summary>
    public Task<(byte[] Pixels, int Width, int Height)> SnapshotAsync()
    {
        var done = new TaskCompletionSource<(byte[], int, int)>(TaskCreationOptions.RunContinuationsAsynchronously);
        Volatile.Write(ref _snapshot, done);
        return done.Task;
    }

    protected override HandleRef BuildWindowCore(HandleRef hwndParent)
    {
        RegisterClass();
        _hwnd = CreateWindowExW(0, ClassName, "", WsChild | WsVisible | WsClipChildren | WsClipSiblings,
            0, 0, _width, _height, hwndParent.Handle, IntPtr.Zero, GetModuleHandleW(null), IntPtr.Zero);
        if (_hwnd == IntPtr.Zero)
            throw new InvalidOperationException($"Couldn't make the visualizer's window ({Marshal.GetLastWin32Error()}).");

        _stop = false;
        _thread = new Thread(Run) { IsBackground = true, Name = "Visualizer" };
        _thread.Start();
        return new HandleRef(this, _hwnd);
    }

    protected override void DestroyWindowCore(HandleRef hwnd)
    {
        _stop = true;
        _thread?.Join(TimeSpan.FromSeconds(5));
        _thread = null;
        DestroyWindow(hwnd.Handle);
        _hwnd = IntPtr.Zero;
    }

    protected override IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (msg)
        {
            case WmSize:
                _width = Math.Max(1, (int)(lParam.ToInt64() & 0xFFFF));
                _height = Math.Max(1, (int)((lParam.ToInt64() >> 16) & 0xFFFF));
                break;
            case WmEraseBackground:
                handled = true;
                return 1;
            case WmLeftButtonDoubleClick:
                DoubleClicked?.Invoke();
                handled = true;
                return IntPtr.Zero;
            case WmMouseMove:
                MouseMoved?.Invoke();
                break;
            case WmSetCursor when HideCursor:
                _ = SetCursor(IntPtr.Zero);
                handled = true;
                return 1;
        }

        return base.WndProc(hwnd, msg, wParam, lParam, ref handled);
    }

    /// <summary>The thread: a renderer, then a frame at a time until stopped; a lost device is made again.</summary>
    private void Run()
    {
        var frame = new MilkFrame();
        var inputs = new VisualizerInputs(VisualizerFeed.For(_engine));
        var director = new SceneDirector(AudioFool.Core.Visualizer.Scene.All(), new Random());
        var losses = 0;

        while (!_stop)
        {
            MilkRenderer? renderer = null;
            try
            {
                renderer = MilkRenderer.Create(frame.Grid);
                renderer.AttachWindow(_hwnd, _width, _height);
                renderer.Prepare(director.Scenes);
                Renderer = renderer.Adapter;
                PlaybackDiagnostics.Note($"visualizer: Direct3D 11 on {renderer.Adapter} ({renderer.Level}), {_width}x{_height}, " +
                                         $"scene {director.Current.Name}, intensity {_intensity}");
                Draw(renderer, frame, inputs, director);
                return;
            }
            catch (DeviceLostException ex) when (++losses <= 3)
            {
                PlaybackDiagnostics.Note($"visualizer: {ex.Message}; starting again");
                Thread.Sleep(500);
            }
            catch (Exception ex)
            {
                Fail($"{ex.GetType().Name}: {ex.Message}");
                return;
            }
            finally
            {
                renderer?.Dispose();
            }
        }
    }

    private void Draw(MilkRenderer renderer, MilkFrame frame, VisualizerInputs inputs, SceneDirector director)
    {
        var clock = Stopwatch.StartNew();
        var last = clock.Elapsed;
        var frameSeconds = 1.0 / 60;
        int width = 0, height = 0;

        while (!_stop)
        {
            if (_paused)
            {
                Thread.Sleep(50);
                last = clock.Elapsed;
                continue;
            }

            renderer.WaitForFrame(100);

            while (_commands.TryDequeue(out var command))
                command(director);

            if (width != _width || height != _height)
            {
                (width, height) = (_width, _height);
                renderer.Resize(width, height);
                frame.SetSize(width, height);
            }

            var now = clock.Elapsed;
            var seconds = Math.Clamp((now - last).TotalSeconds, 0, 0.25);
            if ((now - last).TotalMilliseconds > Volatile.Read(ref _longestFrameMs))
                Volatile.Write(ref _longestFrameMs, (now - last).TotalMilliseconds);
            last = now;
            if (seconds > 0)
                frameSeconds += (Math.Min(seconds, 0.05) - frameSeconds) * 0.05;

            // The sound heard when this frame reaches the screen, a frame and a half from
            // now, less the user's nudge for this way of reaching the DAC: what the
            // device reports leaves out the time the sound takes after it (Windows'
            // mixer in shared output), which differs between the two (2026-12-21).
            var delay = _engine.HeardThroughExclusive ? _delayBitPerfectMs : _delayMs;
            inputs.Feed.LeadSeconds = Math.Clamp(frameSeconds * LeadFrames, 0.008, 0.05) - delay / 1000.0;
            inputs.Intensity = _intensity;
            inputs.Next(seconds, _engine.State == PlaybackState.Playing);
            director.Frame(inputs.Input, frame);
            renderer.Render(frame);

            if (Interlocked.Exchange(ref _snapshot, null) is { } snapshot)
                snapshot.TrySetResult((renderer.ReadPixels(), renderer.Width, renderer.Height));

            renderer.Present();
            Interlocked.Increment(ref _framesDrawn);
            Interlocked.Exchange(ref _beats, inputs.Input.BeatCount);
            Volatile.Write(ref _scene, director.Current.Name);
        }
    }

    private void Fail(string reason)
    {
        PlaybackDiagnostics.Note($"visualizer: can't draw: {reason}");
        Dispatcher.BeginInvoke(() => Failed?.Invoke(reason));
    }

    // ------------------------------------------------------------ Win32

    private const string ClassName = "AudioFoolVisualizer";
    private static readonly object ClassLock = new();
    private static bool _classRegistered;

    private static void RegisterClass()
    {
        lock (ClassLock)
        {
            if (_classRegistered)
                return;

            var user32 = NativeLibrary.Load("user32.dll");
            var windowClass = new WindowClass
            {
                Size = (uint)Marshal.SizeOf<WindowClass>(),
                Style = CsDoubleClicks | CsHorizontalRedraw | CsVerticalRedraw,
                WindowProcedure = NativeLibrary.GetExport(user32, "DefWindowProcW"),
                Instance = GetModuleHandleW(null),
                Cursor = LoadCursorW(IntPtr.Zero, IdcArrow),
                Background = GetStockObject(BlackBrush),
                ClassName = ClassName,
            };
            if (RegisterClassExW(ref windowClass) == 0 && Marshal.GetLastWin32Error() != ErrorClassAlreadyExists)
                throw new InvalidOperationException($"Couldn't register the visualizer's window class ({Marshal.GetLastWin32Error()}).");
            _classRegistered = true;
        }
    }

    private const int WmSize = 0x0005;
    private const int WmEraseBackground = 0x0014;
    private const int WmSetCursor = 0x0020;
    private const int WmMouseMove = 0x0200;
    private const int WmLeftButtonDoubleClick = 0x0203;
    private const uint WsChild = 0x40000000;
    private const uint WsVisible = 0x10000000;
    private const uint WsClipChildren = 0x02000000;
    private const uint WsClipSiblings = 0x04000000;
    private const uint CsVerticalRedraw = 0x0001;
    private const uint CsHorizontalRedraw = 0x0002;
    private const uint CsDoubleClicks = 0x0008;
    private const int IdcArrow = 32512;
    private const int BlackBrush = 4;
    private const int ErrorClassAlreadyExists = 1410;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WindowClass
    {
        public uint Size;
        public uint Style;
        public IntPtr WindowProcedure;
        public int ClassExtra;
        public int WindowExtra;
        public IntPtr Instance;
        public IntPtr Icon;
        public IntPtr Cursor;
        public IntPtr Background;
        public string? MenuName;
        public string ClassName;
        public IntPtr SmallIcon;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ushort RegisterClassExW(ref WindowClass windowClass);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowExW(uint exStyle, string className, string windowName, uint style,
        int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyWindow(IntPtr hwnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadCursorW(IntPtr instance, int name);

    [DllImport("user32.dll")]
    private static extern IntPtr SetCursor(IntPtr cursor);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandleW(string? name);

    [DllImport("gdi32.dll")]
    private static extern IntPtr GetStockObject(int index);
}
