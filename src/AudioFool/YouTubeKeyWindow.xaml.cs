using System.Windows;
using AudioFool.ViewModels;
using Wpf.Ui.Controls;

namespace AudioFool;

/// <summary>
/// Settings › YouTube… (2026-12-14): the user's own YouTube Data API key, for the
/// Genius window's YouTube comments. Modal, as History Sync; also opened from the
/// Genius window's line about adding a key.
/// </summary>
public partial class YouTubeKeyWindow : FluentWindow
{
    public YouTubeKeyWindow(YouTubeKeyViewModel viewModel, Window owner)
    {
        DataContext = viewModel;

        InitializeComponent();

        Owner = owner;

        // Height depends on SizeToContent, so position once layout has run.
        Loaded += (_, _) => Services.DialogPlacement.CentreOverOwner(this, owner, Width, ActualHeight);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
