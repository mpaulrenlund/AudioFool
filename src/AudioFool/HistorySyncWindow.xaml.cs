using System.Windows;
using AudioFool.ViewModels;
using Wpf.Ui.Controls;

namespace AudioFool;

/// <summary>
/// Settings › History Sync…: the GitHub repository and token Listening History
/// syncs the desktop's and the phone's listens through. Modal like the other
/// dialogs; the sync itself lives on in the main view model.
/// </summary>
public partial class HistorySyncWindow : FluentWindow
{
    public HistorySyncWindow(HistorySyncViewModel viewModel, Window owner)
    {
        DataContext = viewModel;

        InitializeComponent();

        Owner = owner;

        // Height depends on SizeToContent, so position once layout has run.
        Loaded += (_, _) => Services.DialogPlacement.CentreOverOwner(this, owner, Width, ActualHeight);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
