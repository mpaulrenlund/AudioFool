using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using AudioFool.Core.Playback;
using AudioFool.Services;
using AudioFool.Theming;
using AudioFool.ViewModels;
using Wpf.Ui.Controls;

using Track = AudioFool.Core.Models.Track;

namespace AudioFool;

/// <summary>
/// One song's lyrics (right-click a song → Lyrics…, or Ctrl+K; the user's request,
/// 2026-11-30, as the phone's Lyrics screen). Not modal, and only one at a time:
/// asking for another song switches this one to it (<see cref="ShowSong(Track)"/>).
/// It stays on its song when the next one plays.
/// <para>
/// While its song is the one playing, the line being sung is lit and kept
/// <c>lyrics.anchor</c> of the way down, gliding to each next line; the wheel or
/// the keys stop that for <c>lyrics.followAgainMs</c>. A click on a timed line
/// plays the song from there, starting it when another song (or none) is playing.
/// </para>
/// </summary>
public partial class LyricsWindow : FluentWindow
{
    private readonly LyricsViewModel _viewModel;
    private readonly Func<HeardPoint> _heard;
    private readonly Action<Track, TimeSpan> _playAt;
    private readonly DispatcherTimer _tick;
    private readonly DispatcherTimer _glide;
    private DateTime _userScrolledAt = DateTime.MinValue;
    private double? _glideTo;

    /// <param name="playback">Holds <c>NowPlayingCoverColor</c>: the lit line takes the seekbar's colour.</param>
    /// <param name="heard">What the speakers are playing, and where.</param>
    /// <param name="playAt">Plays a song from a place: a seek when it is the song playing.</param>
    public LyricsWindow(LyricsViewModel viewModel, Window owner, object playback,
        Func<HeardPoint> heard, Action<Track, TimeSpan> playAt)
    {
        _viewModel = viewModel;
        _heard = heard;
        _playAt = playAt;
        DataContext = viewModel;

        InitializeComponent();
        OwnerActivation.Attach(this);

        Owner = owner;
        Height = DialogPlacement.WorkAreaOf(owner).Height;
        BindingOperations.SetBinding(Root, CoverAccent.ColorProperty,
            new Binding("NowPlayingCoverColor") { Source = playback });

        _tick = new DispatcherTimer(DispatcherPriority.Normal)
        {
            Interval = TimeSpan.FromMilliseconds(Token("lyrics.tickMs")),
        };
        _tick.Tick += (_, _) => _viewModel.Follow(_heard());
        _tick.Start();

        // About a frame a step: a fifth of the way left each time, so it eases in.
        _glide = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(15) };
        _glide.Tick += Glide;

        _viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(LyricsViewModel.CurrentIndex))
                FollowLine(_viewModel.CurrentIndex);
        };

        Loaded += (_, _) => DialogPlacement.CentreOverOwner(this, owner, ActualWidth, ActualHeight);
    }

    private static double Token(string key) =>
        Application.Current.TryFindResource(key) is double value
            ? value
            : throw new InvalidOperationException($"{key} is missing from the token set.");

    /// <summary>Switches the window to a song, from the top.</summary>
    public Task ShowSong(Track track)
    {
        StopGlide();
        Scroller.ScrollToTop();
        _userScrolledAt = DateTime.MinValue;
        return _viewModel.ShowAsync(track);
    }

    /// <summary>Keeps the lit line <c>lyrics.anchor</c> of the way down, unless the user scrolled lately.</summary>
    private void FollowLine(int index)
    {
        if (index < 0 || DateTime.UtcNow - _userScrolledAt < TimeSpan.FromMilliseconds(Token("lyrics.followAgainMs")))
            return;
        if (LineList.ItemContainerGenerator.ContainerFromIndex(index) is not FrameworkElement line
            || Scroller.Content is not Visual content || !line.IsDescendantOf(content))
            return;

        var top = line.TransformToAncestor(content).Transform(default).Y;
        var target = Math.Clamp(top - Scroller.ViewportHeight * Token("lyrics.anchor"), 0, Scroller.ScrollableHeight);
        _glideTo = target;
        _glide.Start();
    }

    private void Glide(object? sender, EventArgs e)
    {
        if (_glideTo is not { } target)
            return;
        var offset = Scroller.VerticalOffset;
        if (Math.Abs(target - offset) < 0.5)
        {
            Scroller.ScrollToVerticalOffset(target);
            StopGlide();
            return;
        }
        Scroller.ScrollToVerticalOffset(offset + (target - offset) * 0.2);
    }

    private void StopGlide()
    {
        _glideTo = null;
        _glide.Stop();
    }

    private void Scroller_UserScrolled(object sender, RoutedEventArgs e)
    {
        _userScrolledAt = DateTime.UtcNow;
        StopGlide();
    }

    private void Line_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: LyricRow { IsTimedWords: true } row } && _viewModel.Track is { } track)
        {
            _userScrolledAt = DateTime.MinValue;
            _playAt(track, TimeSpan.FromMilliseconds(row.StartMs));
        }
    }

    private async void Retry_Click(object sender, RoutedEventArgs e) => await _viewModel.RetryAsync();

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosed(EventArgs e)
    {
        _tick.Stop();
        StopGlide();
        _viewModel.Dispose();
        base.OnClosed(e);
    }
}
