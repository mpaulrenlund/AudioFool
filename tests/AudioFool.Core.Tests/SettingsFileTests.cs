using System.Text.Json;
using AudioFool.Core.Settings;

namespace AudioFool.Core.Tests;

/// <summary>
/// settings.json holds the music folders and the Last.fm login. Losing it starts
/// the app on defaults, and the next scan then drops every track in the real
/// folders, so a save must never leave it half-written and a failed read must
/// never be saved back over it.
/// </summary>
public sealed class SettingsFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "audiofool-settings-" + Guid.NewGuid().ToString("N"));
    private readonly string _path;
    private static readonly DateTime Now = new(2026, 10, 20, 12, 0, 0, DateTimeKind.Utc);

    public SettingsFileTests()
    {
        Directory.CreateDirectory(_folder);
        _path = Path.Combine(_folder, "settings.json");
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static string Json(string folder, double volume = 0.5) =>
        JsonSerializer.Serialize(new AppSettings { MusicFolders = [folder], Volume = volume, HistoryRepo = "someone/listens" });

    [Fact]
    public void A_save_reads_back_and_keeps_the_one_before_as_the_backup()
    {
        var settings = AppSettings.Load(_path, Now);
        settings.MusicFolders = [@"D:\Music"];
        settings.Save();

        settings.MusicFolders = [@"E:\Music"];
        settings.Save();

        Assert.Equal([@"E:\Music"], AppSettings.Load(_path, Now).MusicFolders);
        Assert.Contains(@"D:\\Music", File.ReadAllText(AppSettings.BackupPathFor(_path)));
        Assert.False(File.Exists(_path + ".tmp"));
    }

    [Fact]
    public void A_first_run_has_no_file_and_saves_normally()
    {
        var settings = AppSettings.Load(_path, Now);

        Assert.False(settings.IsReadOnly);
        settings.Volume = 0.25;
        settings.Save();

        Assert.Equal(0.25, AppSettings.Load(_path, Now).Volume);
    }

    [Fact]
    public void The_equalizer_choice_is_remembered()
    {
        var settings = AppSettings.Load(_path, Now);
        Assert.Null(settings.EqualizerPreset);

        settings.EqualizerPreset = "IER-M9 ChatGPT";
        settings.EqualizerFolder = AppSettings.EqualizerInPeace;
        settings.Save();

        var loaded = AppSettings.Load(_path, Now);
        Assert.Equal("IER-M9 ChatGPT", loaded.EqualizerPreset);
        Assert.Equal(AppSettings.EqualizerInPeace, loaded.EqualizerFolder);
    }

    [Fact]
    public void Turning_the_equalizer_off_keeps_the_last_preset_across_launches()
    {
        var settings = AppSettings.Load(_path, Now);
        Assert.Null(settings.LastEqualizer);

        settings.SetEqualizer("IER-M9 ChatGPT", AppSettings.EqualizerInPeace);
        settings.SetEqualizer("oratory1990 HD650", AppSettings.EqualizerInOwnFolder);
        settings.SetEqualizer(null, null);
        settings.Save();

        var loaded = AppSettings.Load(_path, Now);
        Assert.Null(loaded.EqualizerPreset);
        Assert.Null(loaded.EqualizerFolder);
        Assert.Equal(("oratory1990 HD650", AppSettings.EqualizerInOwnFolder), loaded.LastEqualizer);
        Assert.DoesNotContain("LastEqualizer\"", File.ReadAllText(_path)); // worked out, not saved
    }

    [Fact]
    public void A_settings_file_from_before_the_last_preset_falls_back_on_the_one_in_use()
    {
        File.WriteAllText(_path, """{ "EqualizerPreset": "Tin P1's", "EqualizerFolder": "Peace" }""");

        var loaded = AppSettings.Load(_path, Now);

        Assert.Null(loaded.EqualizerLastPreset);
        Assert.Equal(("Tin P1's", AppSettings.EqualizerInPeace), loaded.LastEqualizer);
    }

    [Theory]
    [InlineData("{ \"MusicFolders\": [\"D:\\\\Mu")]   // cut off mid-write
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{ \"MusicFolders\": null }")]
    public void A_damaged_file_falls_back_to_the_backup_and_is_kept_aside(string damaged)
    {
        File.WriteAllText(AppSettings.BackupPathFor(_path), Json(@"D:\Music"));
        File.WriteAllText(_path, damaged);

        var settings = AppSettings.Load(_path, Now);

        Assert.Equal([@"D:\Music"], settings.MusicFolders);
        Assert.Equal("someone/listens", settings.HistoryRepo);
        Assert.False(settings.IsReadOnly);
        Assert.Single(Directory.GetFiles(_folder, "settings.unreadable-*.json"));
    }

    [Fact]
    public void A_locked_file_is_never_written_over_with_defaults()
    {
        File.WriteAllText(_path, Json(@"D:\Music"));

        AppSettings settings;
        using (new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            settings = AppSettings.Load(_path, Now);
            Assert.True(settings.IsReadOnly);
            Assert.DoesNotContain(@"D:\Music", settings.MusicFolders);
        }

        settings.Volume = 0.9;
        settings.Save();

        var after = AppSettings.Load(_path, Now);
        Assert.Equal([@"D:\Music"], after.MusicFolders);
        Assert.Equal(0.5, after.Volume);
        Assert.Equal("someone/listens", after.HistoryRepo);
    }

    [Fact]
    public void A_locked_file_with_a_backup_runs_on_the_backup_without_saving()
    {
        File.WriteAllText(_path, Json(@"E:\Music"));
        File.WriteAllText(AppSettings.BackupPathFor(_path), Json(@"D:\Music"));

        using (new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var settings = AppSettings.Load(_path, Now);

            Assert.Equal([@"D:\Music"], settings.MusicFolders);
            Assert.True(settings.IsReadOnly);
        }

        Assert.Equal([@"E:\Music"], AppSettings.Load(_path, Now).MusicFolders);
    }

    [Fact]
    public void Changing_one_value_skips_the_write_when_the_file_cant_be_read_just_then()
    {
        File.WriteAllText(_path, Json(@"D:\Music"));

        var inUse = AppSettings.Load(_path, Now);

        using (new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.False(AppSettings.TryLoadCurrent(_path, inUse, out var unread));
            unread.Volume = 0.1;
            unread.Save();
        }

        Assert.Equal(0.5, AppSettings.Load(_path, Now).Volume);

        Assert.True(AppSettings.TryLoadCurrent(_path, inUse, out var current));
        Assert.NotSame(inUse, current);
        current.Volume = 0.1;
        current.Save();

        var after = AppSettings.Load(_path, Now);
        Assert.Equal(0.1, after.Volume);
        Assert.Equal([@"D:\Music"], after.MusicFolders);
    }

    [Fact]
    public void With_no_file_yet_changing_one_value_saves_the_settings_in_use()
    {
        var inUse = AppSettings.Load(_path, Now);
        inUse.MusicFolders = [@"D:\Music"];

        Assert.True(AppSettings.TryLoadCurrent(_path, inUse, out var current));
        Assert.Same(inUse, current);
        current.Volume = 0.1;
        current.Save();

        var after = AppSettings.Load(_path, Now);
        Assert.Equal([@"D:\Music"], after.MusicFolders);
        Assert.Equal(0.1, after.Volume);
    }

    [Fact]
    public void Changing_one_value_skips_the_write_when_the_file_is_damaged()
    {
        File.WriteAllText(_path, "{ \"MusicFolders\": [");
        var inUse = new AppSettings { MusicFolders = [@"D:\Music"] };

        Assert.False(AppSettings.TryLoadCurrent(_path, inUse, out var unread));
        unread.Save();

        Assert.Equal("{ \"MusicFolders\": [", File.ReadAllText(_path));
    }

    // ------------- secrets (session 71, for Last.fm; the GitHub token since 2026-12-02)

    [Fact]
    public void The_history_token_is_kept_encrypted_and_read_back()
    {
        var settings = AppSettings.Load(_path, Now);
        settings.HistoryRepo = "me/listens";
        settings.HistoryToken = "github_pat_abc123";
        settings.Save();

        var file = File.ReadAllText(_path);
        Assert.DoesNotContain("github_pat_abc123", file);
        Assert.Contains("\"dpapi:", file);
        Assert.Contains("me/listens", file);

        var reloaded = AppSettings.Load(_path, Now);
        Assert.Equal("me/listens", reloaded.HistoryRepo);
        Assert.Equal("github_pat_abc123", reloaded.HistoryToken);
    }

    [Fact]
    public void A_plain_secret_is_read_and_encrypted_on_the_next_save()
    {
        File.WriteAllText(_path, """{"MusicFolders":["D:\\Music"],"HistoryToken":"old-plain"}""");

        var settings = AppSettings.Load(_path, Now);
        Assert.Equal("old-plain", settings.HistoryToken);

        settings.Save();
        Assert.DoesNotContain("old-plain", File.ReadAllText(_path));
        Assert.Equal("old-plain", AppSettings.Load(_path, Now).HistoryToken);
    }

    [Theory]
    [InlineData("dpapi:AAAAAAAA")]
    [InlineData("dpapi:not base64!")]
    public void A_secret_that_cant_be_decrypted_reads_as_missing_and_keeps_the_rest(string token)
    {
        // As on another PC, or with the bytes damaged: History Sync asks for the token again.
        File.WriteAllText(_path, $$"""{"MusicFolders":["D:\\Music"],"HistoryToken":"{{token}}"}""");

        var settings = AppSettings.Load(_path, Now);
        Assert.Null(settings.HistoryToken);
        Assert.Equal([@"D:\Music"], settings.MusicFolders);
    }

    [Fact]
    public void Last_fm_settings_from_before_are_ignored_and_dropped_on_the_next_save()
    {
        // Last.fm was removed on 2026-12-02; its keys stay in the file until a save.
        File.WriteAllText(_path, """{"MusicFolders":["D:\\Music"],"LastFmApiKey":"k","LastFmSessionKey":"dpapi:AAAA","LastFmUserName":"someone"}""");

        var settings = AppSettings.Load(_path, Now);
        Assert.Equal([@"D:\Music"], settings.MusicFolders);

        settings.Save();
        Assert.DoesNotContain("LastFm", File.ReadAllText(_path));
    }
}
