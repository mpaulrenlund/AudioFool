using System.Windows;
using AudioFool.ViewModels;
using Wpf.Ui.Controls;

namespace AudioFool;

/// <summary>
/// Listening History (Ctrl+Y): plays and minutes for a chosen period, top lists
/// and recent plays, from AudioFool's own record of the desktop's and the
/// phone's listening, in Statistics' layout. Read-only.
/// <para>
/// Modal like <see cref="StatisticsWindow"/>. Opens as tall as the screen while
/// the cards load, then fits them, capped at the screen (the user's call,
/// 2026-12-03): RECENTLY PLAYED's 20 rows set the height, so the phone's plays
/// arriving later barely move it. Escape or Close (under Recently Played)
/// dismisses it; a click on a row the library holds closes it with that row as
/// the answer.
/// </para>
/// </summary>
public partial class ListeningHistoryWindow : FluentWindow
{
    private readonly ListeningHistoryViewModel _viewModel;

    public ListeningHistoryWindow(ListeningHistoryViewModel viewModel, Window owner)
    {
        _viewModel = viewModel;
        DataContext = viewModel;

        InitializeComponent();

        Owner = owner;
        Height = Services.DialogPlacement.WorkAreaOf(owner).Height;

        Loaded += async (_, _) =>
        {
            Services.DialogPlacement.CentreOverOwner(this, owner, ActualWidth, ActualHeight);
            await _viewModel.LoadAsync();
        };

        // Once the cards are in, fit them, as Statistics opens: never taller
        // than the screen, and the cap lifted afterwards so the window can still
        // be resized or maximised.
        viewModel.PropertyChanged += FitOnceLoaded;
        void FitOnceLoaded(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(ListeningHistoryViewModel.IsLoaded) || !viewModel.IsLoaded)
                return;

            viewModel.PropertyChanged -= FitOnceLoaded;
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () =>
            {
                if (!IsVisible)
                    return;
                MaxHeight = Services.DialogPlacement.WorkAreaOf(owner).Height;
                SizeToContent = SizeToContent.Height;
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () =>
                {
                    Services.DialogPlacement.CentreOverOwner(this, owner, ActualWidth, ActualHeight);
                    SizeToContent = SizeToContent.Manual;
                    ClearValue(MaxHeightProperty);
                });
            });
        }
        Closed += (_, _) => _viewModel.Dispose();

        // Close sits with the cards, hidden until they load, and a hidden
        // Cancel button doesn't answer Escape: the window does it instead.
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Escape)
            {
                e.Handled = true;
                Close();
            }
        };
    }

    /// <summary>A song, album or artist row goes to it.</summary>
    private void Row_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: ListeningRow { IsClickable: true } row })
            return;

        _viewModel.Chosen = row;
        DialogResult = true;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
