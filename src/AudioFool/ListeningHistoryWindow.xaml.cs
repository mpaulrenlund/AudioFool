using System.Windows;
using AudioFool.ViewModels;
using Wpf.Ui.Controls;

namespace AudioFool;

/// <summary>
/// Listening History (Ctrl+Y): plays and minutes for a chosen period, top lists
/// and recent plays, from AudioFool's own record of the desktop's and the
/// phone's listening, in Statistics' layout. Read-only.
/// <para>
/// Modal like <see cref="StatisticsWindow"/>, and as tall as the screen allows
/// from the start: the phone's plays can arrive after the window opens, so it
/// isn't sized to its content. Escape or Close dismisses it; a click on a row
/// the library holds closes it with that row as the answer.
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
        Closed += (_, _) => _viewModel.Dispose();
    }

    /// <summary>A song, album or artist row goes to it; a decade row narrows the library.</summary>
    private void Row_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: ListeningRow { IsClickable: true } row })
            return;

        _viewModel.Chosen = row;
        DialogResult = true;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
