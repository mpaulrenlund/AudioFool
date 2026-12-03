using System.Windows;
using AudioFool.ViewModels;
using Wpf.Ui.Controls;

namespace AudioFool;

/// <summary>
/// Settings › Keyboard Shortcuts… (2026-12-03, the user's request; a section of
/// Statistics before): every shortcut, grouped, from <see cref="ShortcutGuide"/>.
/// Read-only and modal like the other dialogs; Escape or Close dismisses it.
/// </summary>
public partial class ShortcutsWindow : FluentWindow
{
    public ShortcutsWindow(IReadOnlyList<ShortcutGroup> groups, Window owner)
    {
        DataContext = groups;

        InitializeComponent();

        Owner = owner;

        // As tall as its content, never taller than the screen (past that it
        // scrolls); the cap is lifted once open, as in Statistics.
        MaxHeight = Services.DialogPlacement.WorkAreaOf(owner).Height;

        Loaded += (_, _) =>
        {
            Services.DialogPlacement.CentreOverOwner(this, owner, ActualWidth, ActualHeight);
            SizeToContent = SizeToContent.Manual;
            ClearValue(MaxHeightProperty);
        };
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
