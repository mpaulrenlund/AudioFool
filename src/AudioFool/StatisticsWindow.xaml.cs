using System.Windows;
using AudioFool.ViewModels;
using Wpf.Ui.Controls;

namespace AudioFool;

/// <summary>
/// Library statistics: headline totals, file types, audio quality,
/// missing tags, the tag and cover checks. Read-only - it opens a snapshot and writes nothing.
/// <para>
/// Modal like <see cref="TagEditWindow"/>, so the snapshot cannot drift out of
/// date behind it while a background rescan lands. Escape or Close dismisses it.
/// </para>
/// </summary>
public partial class StatisticsWindow : FluentWindow
{
    public StatisticsWindow(StatisticsViewModel viewModel, Window owner)
    {
        DataContext = viewModel;

        InitializeComponent();

        Owner = owner;

        // Opens as tall as its content, but never taller than the screen - past
        // that the content scrolls. The cap is lifted once open, so the window
        // can still be resized or maximised like any other.
        MaxHeight = Services.DialogPlacement.WorkAreaOf(owner).Height;

        // The first fit, as the window shows, counts a standard window frame that
        // the title bar then takes over as content (39 px at 100%), leaving that
        // much empty above Close. Fit again once it is on screen, then let it be
        // resized freely.
        Loaded += (_, _) =>
        {
            CenterOverOwner(owner);
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () =>
            {
                if (!IsVisible)
                    return;
                SizeToContent = SizeToContent.Manual;
                SizeToContent = SizeToContent.Height;
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () =>
                {
                    CenterOverOwner(owner);
                    SizeToContent = SizeToContent.Manual;
                    ClearValue(MaxHeightProperty);
                });
            });
        };
    }

    private void CenterOverOwner(Window owner) =>
        Services.DialogPlacement.CentreOverOwner(this, owner, ActualWidth, ActualHeight);

    /// <summary>
    /// Closes with the row as the answer. The window stays a modal snapshot, so
    /// the caller applies the choice once it is gone rather than the window
    /// reaching into the main view while it is still open.
    /// </summary>
    private void Row_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: BarRow { IsClickable: true } row }
            || DataContext is not StatisticsViewModel vm)
            return;

        vm.Chosen = row;
        DialogResult = true;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
