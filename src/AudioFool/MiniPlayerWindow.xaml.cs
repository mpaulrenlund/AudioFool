using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using AudioFool.Core.Settings;
using AudioFool.Theming;
using AudioFool.ViewModels;
using Wpf.Ui.Controls;

namespace AudioFool;

/// <summary>
/// The mini player (the user's request, 2026-12-07; spec 6.11). Shown in place of
/// the main window by Ctrl+U or the logo menu (<see cref="MainWindow.ToggleMiniPlayer"/>),
/// which hides the main window; closing this one, by Ctrl+U, a double-click or the
/// taskbar, brings it back. Its keys go to the main window's shortcuts, the
/// playback ones only (<see cref="MainWindow.HandleMiniPlayerKey"/>).
/// </summary>
public partial class MiniPlayerWindow : FluentWindow
{
    private readonly MainViewModel _viewModel;
    private readonly MainWindow _main;
    private bool _moved;

    public MiniPlayerWindow(MainViewModel viewModel, MainWindow main)
    {
        _viewModel = viewModel;
        _main = main;
        DataContext = viewModel;

        InitializeComponent();

        // Placed from its measured height now, and again each time its height
        // settles until it is dragged: the first sizes it is given are not yet
        // its own, so its bottom edge stays on the corner.
        Root.Measure(new Size(Width, double.PositiveInfinity));
        PlaceInCorner(Root.DesiredSize.Height);
        SizeChanged += (_, e) =>
        {
            if (!_moved && e.HeightChanged)
                PlaceInCorner(e.NewSize.Height);
        };

        _viewModel.PropertyChanged += OnViewModelChanged;
        Progress.SizeChanged += (_, _) => ShowProgress();
        Closed += (_, _) => _viewModel.PropertyChanged -= OnViewModelChanged;
        PreviewKeyDown += (_, e) =>
        {
            if (_main.HandleMiniPlayerKey(e.Key, Keyboard.Modifiers, e.IsRepeat))
                e.Handled = true;
        };

        ShowProgress();
    }

    /// <summary>The main display's bottom-right corner, every time (the user's call, 2026-12-07).</summary>
    private void PlaceInCorner(double height)
    {
        var work = SystemParameters.WorkArea;
        var margin = TokenResources.Current!.Numbers["miniPlayer.screenMargin"];
        (Left, Top) = MiniPlayerPlacement.BottomRight(work.Left, work.Top, work.Right, work.Bottom, Width, height, margin);
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.PositionSeconds) or nameof(MainViewModel.DurationSeconds)
            or nameof(MainViewModel.NowPlaying))
            ShowProgress();
    }

    private void ShowProgress()
    {
        var fraction = _viewModel.NowPlaying is null || _viewModel.DurationSeconds <= 0 ? 0
            : Math.Clamp(_viewModel.PositionSeconds / _viewModel.DurationSeconds, 0, 1);
        ProgressFill.Width = Progress.ActualWidth * fraction;
    }

    /// <summary>A drag moves the window; a double-click goes back to the main window.</summary>
    private void Root_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            e.Handled = true;
            Close();
            return;
        }

        if (e.ButtonState == MouseButtonState.Pressed)
        {
            _moved = true;
            DragMove();
        }
    }

    /// <summary>A click on the progress line plays from there.</summary>
    private void Progress_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (_viewModel.NowPlaying is null || Progress.ActualWidth <= 0)
            return;

        var fraction = Math.Clamp(e.GetPosition(Progress).X / Progress.ActualWidth, 0, 1);
        _viewModel.PositionSeconds = fraction * _viewModel.DurationSeconds;
        _viewModel.CommitSeek();
    }
}
