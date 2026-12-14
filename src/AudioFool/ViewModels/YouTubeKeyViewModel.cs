using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using AudioFool.Core.Settings;
using AudioFool.Core.YouTube;

namespace AudioFool.ViewModels;

/// <summary>
/// Backs <see cref="YouTubeKeyWindow"/> (Settings › YouTube…, 2026-12-14): the user's
/// own YouTube Data API key, which the Genius window's YouTube comments need. Built
/// from History Sync's parts, worded as the phone's Settings › YouTube. The key is
/// checked by its shape, then with YouTube once (1 unit), and kept only once YouTube
/// took it; a key whose day is used up counts as working.
/// </summary>
public sealed partial class YouTubeKeyViewModel : ObservableObject
{
    public const string ApiUrl = "https://console.cloud.google.com/apis/library/youtube.googleapis.com";
    public const string NewKeyUrl = "https://console.cloud.google.com/apis/credentials";

    public const string Off = "Not set up: Genius shows no YouTube comments.";
    public const string On = "Set up: Genius shows YouTube comments.";
    public const string Checking = "Checking the key with YouTube…";

    private readonly AppSettings _settings;
    private readonly YouTubeClient _client;

    public YouTubeKeyViewModel(AppSettings settings, YouTubeClient client)
    {
        _settings = settings;
        _client = client;
        _key = settings.YouTubeApiKey ?? "";
        _isSetUp = settings.YouTubeApiKey is { Length: > 0 };
        _status = IsSetUp ? On : Off;
    }

    /// <summary>What the field holds. Shown as dots, never in the clear.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _key;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(RemoveKeyCommand))]
    private bool _isChecking;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveKeyCommand))]
    private bool _isSetUp;

    [ObservableProperty]
    private string _status;

    /// <summary>Why the key wasn't kept; null while nothing went wrong.</summary>
    [ObservableProperty]
    private string? _error;

    /// <summary>True once a key was saved or removed here, so the Genius window can load or hide its comments.</summary>
    public bool Changed { get; private set; }

    public string Api => ApiUrl;
    public string NewKey => NewKeyUrl;

    private bool CanSave() => !IsChecking && Key.Trim().Length > 0;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        var typed = Key.Trim();
        if (!YouTubeKey.LooksRight(typed))
        {
            Error = YouTubeKey.WrongShape;
            return;
        }

        Error = null;
        IsChecking = true;
        Status = Checking;
        YouTubeException? problem = null;
        try
        {
            await _client.CheckKeyAsync(typed, CancellationToken.None);
        }
        catch (YouTubeException ex) when (ex.Problem != YouTubeProblem.Quota)
        {
            problem = ex;
        }
        catch (YouTubeException)
        {
            // Used up for today: the key works, the comments come tomorrow.
        }
        finally
        {
            IsChecking = false;
        }

        if (problem is not null)
        {
            Error = problem.Problem == YouTubeProblem.Key ? problem.Message : $"Couldn't check the key. {problem.Message}";
            Status = IsSetUp ? On : Off;
            return;
        }

        _settings.YouTubeApiKey = typed;
        _settings.Save();
        Key = typed;
        IsSetUp = true;
        Changed = true;
        Status = On;
    }

    private bool CanRemove() => !IsChecking && IsSetUp;

    /// <summary>Forgets the key on this PC. The Genius window shows the line about adding one again.</summary>
    [RelayCommand(CanExecute = nameof(CanRemove))]
    private void RemoveKey()
    {
        _settings.YouTubeApiKey = null;
        _settings.Save();
        Key = "";
        Error = null;
        IsSetUp = false;
        Changed = true;
        Status = Off;
    }

    [RelayCommand]
    private static void OpenLink(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // No default browser: nothing to do.
        }
    }
}
