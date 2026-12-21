using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;
using Wpf.Ui.Controls;
using AudioFool.Core.Playback;
using AudioFool.Core.Settings;
using AudioFool.Services;
using AudioFool.Theming;
using AudioFool.ViewModels;
using AudioFool.Visualizer;

namespace AudioFool;

/// <summary>
/// The visualizer (session 58; our own MilkDrop-style engine since session 94): a
/// picture drawn by Direct3D on a thread of its own (<see cref="VisualizerHost"/>),
/// scenes built round the kick drum.
/// <para>
/// Its own window, not owned by the main one, so it stays up when AudioFool is
/// minimised; the main window closes it on the way out. Opening it turns the
/// engine's tap on and closing it turns it off.
/// </para>
/// <para>
/// Double-click the picture or Alt+Enter: fullscreen on the monitor it is on, title
/// bar hidden, the cursor hidden after a few seconds still and the display kept
/// awake while music plays; again, or Escape, to come back. Escape in a window, or
/// Ctrl+Shift+F, closes it. Up and Down set how hard the beat hits, shown as a number
/// that fades; Right and Left change the scene; [ and ] move the picture 5 ms earlier
/// or later, kept apart for shared output and Bit-Perfect. The main window's playback
/// shortcuts work here too.
/// </para>
/// </summary>
public partial class VisualizerWindow : FluentWindow
{
    private readonly MainViewModel _viewModel;
    private readonly AudioEngine _engine;
    private readonly Window _main;
    private readonly Func<Key, ModifierKeys, bool, bool> _playbackShortcut;
    private readonly VisualizerHost _host;
    private readonly TimeSpan _levelShow;
    private readonly TimeSpan _levelFade;
    private readonly double _levelMargin;
    private readonly DispatcherTimer _cursorTimer;
    private readonly DispatcherTimer _awakeTimer;

    private bool _locked;
    private bool _fullscreen;
    private WindowBounds? _restoreTo;
    private PixelRect _covering;
    private bool _keepingAwake;
    private Point _lastMouse = new(double.NaN, double.NaN);
    private System.Drawing.Point _lastCursor = new(int.MinValue, int.MinValue);
    private Popup? _levelPopup;
    private System.Windows.Controls.TextBlock? _levelText;
    private bool _levelShowing;
    private bool _quiet;

    public VisualizerWindow(MainViewModel viewModel, AudioEngine engine, Window main,
        Func<Key, ModifierKeys, bool, bool> playbackShortcut)
    {
        _viewModel = viewModel;
        _engine = engine;
        _main = main;
        _playbackShortcut = playbackShortcut;

        InitializeComponent();

        var n = TokenResources.Current!.Numbers;
        _levelShow = TimeSpan.FromMilliseconds(n["visualizer.levelShowMs"]);
        _levelFade = TimeSpan.FromMilliseconds(n["visualizer.levelFadeMs"]);
        _levelMargin = n["visualizer.levelMargin"];

        _host = new VisualizerHost(engine)
        {
            Intensity = viewModel.VisualizerIntensity,
            DelayMs = viewModel.VisualizerDelayMs(bitPerfect: false),
            DelayBitPerfectMs = viewModel.VisualizerDelayMs(bitPerfect: true),
        };
        _host.DoubleClicked += ToggleFullscreen;
        _host.MouseMoved += HostMouseMoved;
        Picture.Children.Add(_host);

        _cursorTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(n["visualizer.cursorHideMs"]) };
        _cursorTimer.Tick += (_, _) =>
        {
            _cursorTimer.Stop();
            if (!_fullscreen)
                return;
            Cursor = Cursors.None;
            _host.HideCursor = true;
        };

        // Keeps the display awake while fullscreen and playing; checked each second.
        _awakeTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
        _awakeTimer.Tick += (_, _) => KeepAwake(_fullscreen && _engine.State == PlaybackState.Playing);

        SourceInitialized += (_, _) => Place();
        Loaded += (_, _) =>
        {
            PlaybackDiagnostics.Note($"visualizer: opened at {WindowPlacement.RectOf(this)}");
            _engine.TapEnabled = true;
            UpdateRendering();
            _awakeTimer.Start();
        };
        IsVisibleChanged += (_, _) => UpdateRendering();
        StateChanged += (_, _) => UpdateRendering();
        MouseMove += OnMouseMoved;
        SystemEvents.SessionSwitch += OnSessionSwitch;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
    }

    public bool IsFullscreen => _fullscreen;

    /// <summary>The picture, for ThemeLab: frames drawn, beats, the scene, a frame read back.</summary>
    public VisualizerHost Host => _host;

    /// <summary>The level number's text while it shows, for ThemeLab.</summary>
    public string? LevelText => _levelShowing ? _levelText?.Text : null;

    /// <summary>Whether it is cloaked (on no screen), for ThemeLab to check before going on.</summary>
    public bool IsCloaked
    {
        get
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            return hwnd != IntPtr.Zero && DwmGetWindowAttribute(hwnd, DwmwaCloaked, out var cloaked, sizeof(uint)) == 0 && cloaked != 0;
        }
    }

    /// <summary>
    /// For ThemeLab, before it is shown: cloaked, so DWM composes it (and its picture
    /// draws) but it is never on a screen; never activated; no taskbar button; and the
    /// level number, a window of its own, is never opened. Session 94's first check
    /// put the window on the user's screen: it is centred on the main window, which
    /// ThemeLab keeps off-screen, so it was clamped onto the nearest monitor.
    /// </summary>
    internal void MakeQuiet()
    {
        _quiet = true;
        ShowActivated = false;
        ShowInTaskbar = false;
        var hwnd = new WindowInteropHelper(this).EnsureHandle();
        var on = 1u;
        _ = DwmSetWindowAttribute(hwnd, DwmwaCloak, ref on, sizeof(uint));
    }

    /// <summary>Ctrl+Shift+F, the shortcut that opens it, closes it from here too (as Ctrl+D does the art viewer).</summary>
    internal static bool ClosesOn(Key key, ModifierKeys modifiers, bool isRepeat) =>
        key is Key.F && modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && !isRepeat;

    // ------------------------------------------------------------ placement

    /// <summary>Where it last was if that's still on a screen, else centred on the main window.</summary>
    private void Place()
    {
        if (_viewModel.SavedVisualizerBounds is { } bounds && WindowPlacement.Apply(this, bounds))
            return;
        CentreOnMain();
    }

    /// <summary>
    /// Centred on where the main window is on screen, kept inside that screen's work
    /// area. In pixels: a maximised main window's Left and Top are where it would
    /// restore to, which can be on a monitor that has gone (session 58's bug: the
    /// visualizer opened past the right edge of the only screen).
    /// </summary>
    private void CentreOnMain()
    {
        if (WindowPlacement.RectOf(_main) is not { } main || WindowPlacement.WorkAreaOf(_main) is not { } area
            || WindowPlacement.RectOf(this) is not { } own)
            return;

        var width = own.Right - own.Left;
        var height = own.Bottom - own.Top;
        var x = Math.Clamp((main.Left + main.Right - width) / 2, area.Left, Math.Max(area.Left, area.Right - width));
        var y = Math.Clamp((main.Top + main.Bottom - height) / 2, area.Top, Math.Max(area.Top, area.Bottom - height));
        WindowPlacement.MoveTo(this, x, y);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel)
            return;

        // Fullscreen, it is remembered where it will come back to.
        if ((_fullscreen ? _restoreTo : WindowPlacement.Capture(this)) is { } bounds)
            _viewModel.SaveVisualizerBounds(bounds);
    }

    protected override void OnClosed(EventArgs e)
    {
        Picture.Children.Remove(_host);
        _host.Dispose();
        if (_levelPopup is not null)
            _levelPopup.IsOpen = false;
        _engine.TapEnabled = false;
        KeepAwake(false);
        _cursorTimer.Stop();
        _awakeTimer.Stop();
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        PlaybackDiagnostics.Note($"visualizer: closed after {_host.FramesDrawn} frames, {_host.Beats} beats; " +
                                 $"nudge {DelayText(_host.DelayMs)} shared, {DelayText(_host.DelayBitPerfectMs)} Bit-Perfect");
        base.OnClosed(e);
    }

    /// <summary>Draws while it can be seen: not minimised, not hidden, the PC not locked.</summary>
    private void UpdateRendering() =>
        _host.Paused = !(IsVisible && WindowState != WindowState.Minimized && !_locked);

    // ------------------------------------------------------------ fullscreen

    public void ToggleFullscreen()
    {
        if (_fullscreen)
            LeaveFullscreen();
        else
            EnterFullscreen();
    }

    /// <summary>
    /// Covers the whole monitor it is on, taskbar included, which Windows takes as
    /// fullscreen. In pixels, through Win32, so a monitor of another DPI is covered
    /// exactly. What it comes back to is kept first, maximised or not.
    /// </summary>
    private void EnterFullscreen()
    {
        if (WindowPlacement.MonitorOf(this) is not { } monitor)
            return;

        _restoreTo = WindowPlacement.Capture(this);
        _fullscreen = true;
        _covering = monitor;
        ShowAsFullscreen(true);
        if (WindowState != WindowState.Normal)
            WindowState = WindowState.Normal;
        WindowPlacement.Cover(this, monitor);
        _cursorTimer.Start();
        KeepAwake(_engine.State == PlaybackState.Playing);
    }

    private void LeaveFullscreen()
    {
        _fullscreen = false;
        _cursorTimer.Stop();
        Cursor = null;
        _host.HideCursor = false;
        KeepAwake(false);
        ShowAsFullscreen(false);
        if (_restoreTo is not { } bounds || !WindowPlacement.Apply(this, bounds))
            CentreOnMain();
    }

    /// <summary>
    /// The look of fullscreen, apart from the size: no title bar, square corners,
    /// no resizing, and no border from Windows. ThemeLab renders with it too.
    /// </summary>
    public void ShowAsFullscreen(bool on)
    {
        Bar.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
        WindowCornerPreference = on ? WindowCornerPreference.DoNotRound : WindowCornerPreference.Round;
        ResizeMode = on ? ResizeMode.NoResize : ResizeMode.CanResize;

        // Windows 11 draws a 1 px border round a window; none round a fullscreen one.
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
        {
            var colour = on ? DwmColourNone : DwmColourDefault;
            _ = DwmSetWindowAttribute(hwnd, DwmwaBorderColour, ref colour, sizeof(uint));
        }
    }

    /// <summary>
    /// A monitor came or went. Fullscreen on one that has gone (the dock unplugged),
    /// it comes back to a window on a screen that's still there; a window left off
    /// every screen is brought back over the main window.
    /// </summary>
    private void OnDisplaySettingsChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(() =>
    {
        if (_fullscreen)
        {
            if (!WindowPlacement.Monitors().Contains(_covering))
                LeaveFullscreen();
        }
        else if (WindowPlacement.Capture(this) is { } bounds && !bounds.IsReachableOn(WindowPlacement.WorkAreas()))
        {
            CentreOnMain();
        }
    });

    private void OnSessionSwitch(object? sender, SessionSwitchEventArgs e) => Dispatcher.BeginInvoke(() =>
    {
        if (e.Reason == SessionSwitchReason.SessionLock)
            _locked = true;
        else if (e.Reason == SessionSwitchReason.SessionUnlock)
            _locked = false;
        UpdateRendering();
    });

    /// <summary>Keeps the display from sleeping, from this thread, while asked to.</summary>
    private void KeepAwake(bool on)
    {
        if (on == _keepingAwake)
            return;
        _keepingAwake = on;
        _ = SetThreadExecutionState(on ? EsContinuous | EsDisplayRequired : EsContinuous);
    }

    // ------------------------------------------------------------ input

    /// <summary>A move of the mouse over the title bar shows the cursor again; still for a few seconds, fullscreen hides it.</summary>
    private void OnMouseMoved(object sender, MouseEventArgs e)
    {
        // WPF also raises a move when what is under a still cursor changes.
        var at = e.GetPosition(this);
        if (Math.Abs(at.X - _lastMouse.X) < 2 && Math.Abs(at.Y - _lastMouse.Y) < 2)
            return;
        _lastMouse = at;
        CursorMoved();
    }

    /// <summary>
    /// A move over the picture's window, which WPF doesn't see. Windows sends a move
    /// when nothing moved too (a window appearing under the cursor), so the cursor's
    /// position decides.
    /// </summary>
    private void HostMouseMoved()
    {
        if (!GetCursorPos(out var at) || (Math.Abs(at.X - _lastCursor.X) < 2 && Math.Abs(at.Y - _lastCursor.Y) < 2))
            return;
        _lastCursor = at;
        CursorMoved();
    }

    private void CursorMoved()
    {
        if (!_fullscreen)
            return;
        Cursor = null;
        _host.HideCursor = false;
        _cursorTimer.Stop();
        _cursorTimer.Start();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        var modifiers = Keyboard.Modifiers;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        if (key == Key.Enter && modifiers == ModifierKeys.Alt)
        {
            if (!e.IsRepeat)
                ToggleFullscreen();
            e.Handled = true;
        }
        else if (key == Key.Escape && modifiers == ModifierKeys.None)
        {
            if (_fullscreen)
                LeaveFullscreen();
            else
                Close();
            e.Handled = true;
        }
        else if (ClosesOn(key, modifiers, e.IsRepeat))
        {
            Close();
            e.Handled = true;
        }
        else if (key is Key.Up or Key.Down && modifiers == ModifierKeys.None)
        {
            StepIntensity(key == Key.Up ? 1 : -1);
            e.Handled = true;
        }
        else if (key is Key.Right or Key.Left && modifiers == ModifierKeys.None)
        {
            if (!e.IsRepeat)
                StepScene(key == Key.Right ? 1 : -1);
            e.Handled = true;
        }
        else if (_playbackShortcut(key, modifiers, e.IsRepeat))
        {
            e.Handled = true;
        }

        base.OnPreviewKeyDown(e);
    }

    /// <summary>
    /// [ and ] as typed, whatever the keyboard layout (AltGr+8 and 9 on a Swedish
    /// one): the timing nudge. Taken from the text rather than the key, as the
    /// window has no text boxes to type into.
    /// </summary>
    protected override void OnPreviewTextInput(TextCompositionEventArgs e)
    {
        if (e.Text is "[" or "]")
        {
            StepDelay(e.Text == "]" ? DelayStepMs : -DelayStepMs);
            e.Handled = true;
        }

        base.OnPreviewTextInput(e);
    }

    /// <summary>How far one press of [ or ] moves the picture.</summary>
    public const int DelayStepMs = 5;

    /// <summary>
    /// The picture <paramref name="milliseconds"/> later (below 0: earlier), for the
    /// way the DAC is open now (shared or Bit-Perfect, each kept), saved, and the
    /// new nudge shown for a moment with the mode it is for: "Bit-Perfect · -15 ms".
    /// </summary>
    public void StepDelay(int milliseconds)
    {
        var bitPerfect = _engine.HeardThroughExclusive;
        var kept = _viewModel.SetVisualizerDelayMs(bitPerfect, _viewModel.VisualizerDelayMs(bitPerfect) + milliseconds);
        if (bitPerfect)
            _host.DelayBitPerfectMs = kept;
        else
            _host.DelayMs = kept;
        ShowLevel($"{(bitPerfect ? "Bit-Perfect" : "Shared")} · {DelayText(kept)}");
    }

    /// <summary>"+15 ms", "-15 ms", "0 ms".</summary>
    private static string DelayText(int milliseconds) =>
        milliseconds.ToString("+0;-0;0", CultureInfo.InvariantCulture) + " ms";

    /// <summary>The beat a step harder or softer, saved, and the new level shown for a moment.</summary>
    public void StepIntensity(int step)
    {
        _host.Intensity += step;
        _viewModel.VisualizerIntensity = _host.Intensity;
        ShowLevel(_host.Intensity.ToString(CultureInfo.CurrentCulture));
    }

    /// <summary>Right: the next scene; Left: the one before. Nothing shown: the picture changes.</summary>
    public void StepScene(int step)
    {
        if (step > 0)
            _host.NextScene();
        else
            _host.PreviousScene();
    }

    /// <summary>
    /// Shows <paramref name="text"/> in the picture's bottom-right corner for a
    /// moment. WPF can't draw over the picture's own window, so it goes in a popup,
    /// its own little window, closed once the text has faded.
    /// </summary>
    private void ShowLevel(string text)
    {
        if (_levelPopup is null)
        {
            _levelText = new System.Windows.Controls.TextBlock { IsHitTestVisible = false };
            _levelText.SetResourceReference(StyleProperty, "type.status");
            _levelText.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, "color.visualizer.level");
            _levelPopup = new Popup
            {
                Child = _levelText,
                AllowsTransparency = true,
                PlacementTarget = Picture,
                Placement = PlacementMode.Relative,
                IsHitTestVisible = false,
                Focusable = false,
            };
        }

        _levelText!.Text = text;
        _levelText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        _levelPopup.HorizontalOffset = Picture.ActualWidth - _levelText.DesiredSize.Width - _levelMargin;
        _levelPopup.VerticalOffset = Picture.ActualHeight - _levelText.DesiredSize.Height - _levelMargin;
        _levelPopup.IsOpen = !_quiet;
        _levelShowing = true;

        var fade = new DoubleAnimation(1, 0, _levelFade) { BeginTime = _levelShow };
        _levelText.BeginAnimation(OpacityProperty, null);
        _levelText.Opacity = 1;
        var popup = _levelPopup;
        fade.Completed += (_, _) =>
        {
            if (!ReferenceEquals(_levelText?.Text, text))
                return;
            popup.IsOpen = false;
            _levelShowing = false;
        };
        _levelText.BeginAnimation(OpacityProperty, fade);
    }

    // ------------------------------------------------------------ Win32

    private const uint EsContinuous = 0x80000000;
    private const uint EsDisplayRequired = 0x00000002;
    private const int DwmwaBorderColour = 34;
    private const int DwmwaCloak = 13;
    private const int DwmwaCloaked = 14;
    private const uint DwmColourNone = 0xFFFFFFFE;
    private const uint DwmColourDefault = 0xFFFFFFFF;

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out System.Drawing.Point point);

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref uint value, int size);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out uint value, int size);
}
