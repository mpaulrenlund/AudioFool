using System.Windows;
using AudioFool.Formatting;
using AudioFool.Services;
using AudioFool.ViewModels;
using Wpf.Ui.Controls;

using Track = AudioFool.Core.Models.Track;

namespace AudioFool;

/// <summary>
/// What Genius has on one song (right-click a song → Genius…, or Ctrl+G).
/// Not modal: it stays open while the player is used, and only one is open at
/// a time; asking for another song switches this one to it
/// (<see cref="ShowSong(Track)"/>). It stays on its song when the next one plays.
/// <para>
/// As tall as the screen allows from the start, as Listening History is: the
/// page arrives after the window opens, so it can't be sized to it. Escape or
/// Close closes it.
/// </para>
/// </summary>
public partial class GeniusWindow : FluentWindow
{
    private readonly GeniusViewModel _viewModel;
    private readonly Func<Window, bool>? _editYouTubeKey;

    /// <param name="editYouTubeKey">
    /// Opens Settings › YouTube… over the given window; true when a key was saved or
    /// removed there. Null: the YOUTUBE COMMENTS line's Settings link does nothing.
    /// </param>
    public GeniusWindow(GeniusViewModel viewModel, Window owner, Func<Window, bool>? editYouTubeKey = null)
    {
        _viewModel = viewModel;
        _editYouTubeKey = editYouTubeKey;
        DataContext = viewModel;

        InitializeComponent();
        OwnerActivation.Attach(this);

        Owner = owner;
        Height = DialogPlacement.WorkAreaOf(owner).Height;

        Loaded += (_, _) => DialogPlacement.CentreOverOwner(this, owner, ActualWidth, ActualHeight);
    }

    /// <summary>Switches the window to a song, from the top.</summary>
    public Task ShowSong(Track track)
    {
        Scroller.ScrollToTop();
        return _viewModel.ShowAsync(track);
    }

    /// <summary>The YouTube comments again, after a key was saved or removed in Settings › YouTube….</summary>
    public Task RefreshYouTubeAsync() => _viewModel.RefreshYouTubeAsync();

    protected override void OnClosed(EventArgs e)
    {
        _viewModel.Dispose();
        base.OnClosed(e);
    }

    private async void Choice_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: GeniusChoice choice })
        {
            Scroller.ScrollToTop();
            await _viewModel.ChooseAsync(choice);
        }
    }

    private async void MoreComments_Click(object sender, RoutedEventArgs e) => await _viewModel.ShowMoreCommentsAsync();

    private void OpenPage_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.PageUrl is { } url)
            LinkedText.Open(url);
    }

    private void OpenYouTube_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.YouTubeUrl is { } url)
            LinkedText.Open(url);
    }

    /// <summary>The link under YOUTUBE COMMENTS' line: Settings › YouTube…, then the comments again if the key changed; or Try again.</summary>
    private async void YouTubeAction_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.YouTubeActionOpensSettings)
        {
            if (_editYouTubeKey?.Invoke(this) == true)
                await _viewModel.RefreshYouTubeAsync();
        }
        else
        {
            await _viewModel.RefreshYouTubeAsync();
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
