using System.Collections.ObjectModel;
using System.IO;
using System.Runtime;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using AudioFool.Core.Analysis;
using AudioFool.Core.Art;
using AudioFool.Core.Genius;
using AudioFool.Core.Library;
using AudioFool.Core.Lyrics;
using AudioFool.Core.Models;
using AudioFool.Core.Playback;
using AudioFool.Core.Playlists;
using AudioFool.Core.Settings;
using AudioFool.Core.Theme;
using AudioFool.Core.YouTube;
using AudioFool.Formatting;
using AudioFool.Services;

namespace AudioFool.ViewModels;

public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private const int NowPlayingArtWidth = 128;
    private const int AlbumHeaderArtWidth = AlbumArtService.HeaderWidth;

    private readonly AudioEngine _engine;
    private readonly BassRuntime _runtime;
    private readonly AlbumArtService _artService;
    private readonly AppSettings _settings;
    private readonly DispatcherTimer _positionTimer;
    private readonly DispatcherTimer _searchDebounce;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;

    private MusicLibrary _library = MusicLibrary.Empty;
    private MusicLibrary _folderFilteredLibrary = MusicLibrary.Empty;
    private LibraryCache? _cache;
    private CancellationTokenSource? _scanCts;
    private double? _pendingSeek;
    private bool _updatingPositionFromTimer;

    // The engine's own copy of the track the bar shows (NowPlaying is the
    // library's), to match against what the speakers are playing.
    private Track? _shownEngineTrack;

    public MainViewModel(AudioEngine engine, BassRuntime runtime, AlbumArtService artService, AppSettings settings)
    {
        _engine = engine;
        _runtime = runtime;
        _artService = artService;
        _settings = settings;

        _engine.Volume = _volumeState.Effective;

        // Bit-perfect starts off every launch, like the volume above, rather than
        // being restored. Exclusive mode silences every other application on the
        // machine, so it is something to opt into for a listening session - not a
        // state to be surprised by because it was still on days ago.
        settings.OutputMode = OutputMode.Shared;
        _engine.OutputMode = OutputMode.Shared;

        _engine.Shuffle = settings.Shuffle;
        _engine.Repeat = settings.Repeat;

        _engine.TrackChanged += OnEngineTrackChanged;
        _engine.StateChanged += OnEngineStateChanged;
        _engine.PlaybackFinished += OnEnginePlaybackFinished;
        _engine.TracksSkipped += OnEngineTracksSkipped;
        _runtime.DefaultOutputChanged += OnDefaultOutputChanged;
        ThemeService.Switched += OnThemeSwitched;

        StartListeningHistory();
        RefreshEmptyState();

        _positionTimer =new DispatcherTimer(DispatcherPriority.Normal)
        {
            Interval = TimeSpan.FromMilliseconds(250),
        };
        _positionTimer.Tick += OnPositionTick;

        _searchDebounce = new DispatcherTimer(DispatcherPriority.Input)
        {
            Interval = TimeSpan.FromMilliseconds(180),
        };
        _searchDebounce.Tick += OnSearchDebounceTick;

        // Two entries for one folder each get a tick, and both must be ticked for
        // its tracks to show. Merge them; the folder stays ticked if any copy was.
        var folders = MusicFolderList.Distinct(settings.MusicFolders);
        MusicFolders = new ObservableCollection<string>(folders);

        foreach (var folder in folders)
        {
            var enabled = settings.MusicFolders.Any(f => MusicFolderList.SameFolder(f, folder)
                && !settings.DisabledFolders.Contains(f, StringComparer.OrdinalIgnoreCase));
            var item = new FolderFilterItem(folder, enabled);
            item.PropertyChanged += OnFolderFilterItemChanged;
            FolderFilters.Add(item);
        }

        if (!folders.SequenceEqual(settings.MusicFolders, StringComparer.Ordinal))
            SaveFolderSettings();

        InitialisePlaylists();
    }

    private void SaveFolderSettings()
    {
        _settings.MusicFolders = [.. MusicFolders];
        _settings.DisabledFolders = [.. FolderFilters
            .Where(f => !f.IsEnabled)
            .Select(f => f.FolderPath)];
        _settings.Save();
    }

    private void OnFolderFilterItemChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(FolderFilterItem.IsEnabled))
            return;

        SaveFolderSettings();

        ApplyToView(keepSelection: true);
        StatusText = DescribeStatus(default);
    }

    public ObservableCollection<ArtistGroup> Artists { get; } = [];
    public ObservableCollection<AlbumItemViewModel> Albums { get; } = [];
    public ObservableCollection<Track> Tracks { get; } = [];
    public ObservableCollection<string> MusicFolders { get; }
    public ObservableCollection<FolderFilterItem> FolderFilters { get; } = [];

    [ObservableProperty]
    private ArtistGroup? _selectedArtist;

    [ObservableProperty]
    private AlbumItemViewModel? _selectedAlbum;

    [ObservableProperty]
    private BitmapSource? _selectedAlbumArt;

    /// <summary>
    /// The album header's cover's main colour, which its artist name takes in place
    /// of the theme's playback colour (session 77, the user's request: as the playback
    /// bar's; fitted as the bar's name is since 2026-11-12;
    /// <see cref="Theming.CoverAccent"/>); a grey for a black and white cover
    /// (2026-11-12), null for no cover. Set with <see cref="SelectedAlbumArt"/>, so
    /// the two change together.
    /// </summary>
    [ObservableProperty]
    private System.Windows.Media.Color? _albumHeaderCoverColor;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WindowTitle))]
    [NotifyPropertyChangedFor(nameof(NowPlayingFormat))]
    [NotifyPropertyChangedFor(nameof(NowPlayingDetails))]
    private Track? _nowPlaying;

    /// <summary>
    /// The now-playing format line: the quality tier, "Hi-Res Lossless", "CD
    /// Quality Lossless", "Lossy" or "DSD" (the user's call, replacing spec 6.7's
    /// "MP3 · 320 kbps · 44.1 kHz"). Same rule as the Statistics Audio Quality rows.
    /// </summary>
    public string NowPlayingFormat => NowPlaying is { } track ? LibraryStatistics.Badge(track) : "";

    /// <summary>
    /// The line above it: "FLAC · 1,516 kbps · 24 bit · 96 kHz", leaving out
    /// whatever the file doesn't report, so a lossy file has no bit depth (the old
    /// format line plus the bit depth, back above the tier at the user's request,
    /// session 68). Worded as the grid's columns.
    /// </summary>
    public string NowPlayingDetails => NowPlaying is { } track
        ? string.Join(" · ", new[]
            {
                track.Kind,
                Display.Bitrate(track.Bitrate),
                track.BitDepth is > 0 ? Display.BitDepth(track.BitDepth) : "",
                Display.SampleRate(track.SampleRate),
            }.Where(part => part.Length > 0))
        : "";

    /// <summary>
    /// The window's own title, which the in-app title bar does not show. It is
    /// what the taskbar thumbnail, its tooltip and Alt-Tab read.
    /// </summary>
    public string WindowTitle => NowPlaying is { } track
        ? string.IsNullOrWhiteSpace(track.Artist)
            ? track.DisplayTitle
            : $"{track.Artist} · {track.DisplayTitle}"
        : "AudioFool";

    [ObservableProperty]
    private BitmapSource? _nowPlayingArt;

    /// <summary>
    /// The playing cover's main colour (session 77, the user's request), which the
    /// playback bar's artist name, Previous, Play/Pause, Next and seekbar take in
    /// place of the theme's (<see cref="Theming.CoverAccent"/>); a grey for a black
    /// and white cover (2026-11-12), null for no cover. Set with
    /// <see cref="NowPlayingArt"/>, so the two change together.
    /// </summary>
    [ObservableProperty]
    private System.Windows.Media.Color? _nowPlayingCoverColor;

    /// <summary>
    /// The now-playing track's loudness for the seekbar (the user's request,
    /// 2026-10-06), or null until it has been read, or when it can't be.
    /// </summary>
    [ObservableProperty]
    private float[]? _nowPlayingWaveform;

    private CancellationTokenSource? _waveformCts;
    private string? _waveformPath;
    private Task _waveformDecode = Task.CompletedTask;

    /// <summary>
    /// Reads the new track's waveform in the background, on its own decode
    /// stream. A rename by a tag save keeps the path, so it isn't read again.
    /// </summary>
    partial void OnNowPlayingChanged(Track? value)
    {
        var path = value?.FilePath;
        if (string.Equals(path, _waveformPath, StringComparison.OrdinalIgnoreCase))
            return;

        _waveformCts?.Cancel();
        _waveformCts = null;
        _waveformPath = path;
        NowPlayingWaveform = null;

        if (path is null || !_runtime.Initialise())
            return;

        var cts = new CancellationTokenSource();
        _waveformCts = cts;
        _ = LoadWaveformAsync(path, cts);
    }

    private async Task LoadWaveformAsync(string path, CancellationTokenSource cts)
    {
        float[]? levels;
        try
        {
            var decode = Task.Run(() => Waveform.Read(path, cts.Token), cts.Token);
            _waveformDecode = decode;
            levels = await decode;
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception)
        {
            // Unreadable is not worth a message: the seekbar just stays plain.
            levels = null;
        }
        finally
        {
            if (ReferenceEquals(_waveformCts, cts))
                _waveformCts = null;
            cts.Dispose();
        }

        if (string.Equals(path, _waveformPath, StringComparison.OrdinalIgnoreCase))
            NowPlayingWaveform = levels;
    }

    [ObservableProperty]
    private bool _isPlaying;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsProgress), nameof(ProgressFraction), nameof(CanDismissStatus))]
    private bool _isScanning;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressFraction))]
    private double _scanFraction;

    /// <summary>The status bar's progress bar: a library scan, else a quality check, a cover check, or Keep Best Cover.</summary>
    public bool ShowsProgress => IsScanning || IsCheckingQuality || IsCheckingCovers || IsKeepingCovers || IsConvertingPngs;

    public double ProgressFraction => IsScanning ? ScanFraction
        : IsCheckingQuality ? Fraction(QualityProgress.Done, QualityProgress.Total)
        : IsCheckingCovers ? Fraction(CoverProgress.Done, CoverProgress.Total)
        : IsConvertingPngs ? Fraction(PngProgress.Done, PngProgress.Total)
        : Fraction(KeepProgress.Done, KeepProgress.Total);

    private static double Fraction(int done, int total) => total == 0 ? 0 : (double)done / total;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDismissStatus))]
    private string _statusText = "Ready";

    /// <summary>
    /// The status line is a warning or an error, so the library dot takes the
    /// theme's "off" colour while it shows (spec §6.8; the UI/UX review,
    /// 2026-11-22: a green light beside "Can't open …" read as all fine). Set by
    /// <see cref="ReportProblem"/>, true for the standing warnings (they start
    /// with "⚠"), and cleared by any other line.
    /// </summary>
    public bool StatusIsProblem => _statusProblem || StatusText.StartsWith('⚠');

    private bool _statusProblem;

    partial void OnStatusTextChanged(string value)
    {
        _statusProblem = false;
        OnPropertyChanged(nameof(StatusIsProblem));
    }

    /// <summary>Puts a warning or an error on the status line (see <see cref="StatusIsProblem"/>).</summary>
    private void ReportProblem(string text)
    {
        StatusText = text;
        MarkStatusAsProblem();
    }

    /// <summary>The line just written is a warning or an error, for lines built in steps.</summary>
    private void MarkStatusAsProblem()
    {
        _statusProblem = true;
        OnPropertyChanged(nameof(StatusIsProblem));
    }

    [ObservableProperty]
    private double _durationSeconds = 1.0;

    [ObservableProperty]
    private string _positionDisplay = "0:00";

    [ObservableProperty]
    private string _durationDisplay = "0:00";

    /// <summary>True while the user has hold of the seek bar, so the timer stops fighting them.</summary>
    public bool IsSeeking { get; set; }

    private double _positionSeconds;
    public double PositionSeconds
    {
        get => _positionSeconds;
        set
        {
            if (!SetProperty(ref _positionSeconds, value))
                return;

            // A change the timer didn't make is the user moving the seek bar.
            if (!_updatingPositionFromTimer)
                _pendingSeek = value;

            PositionDisplay = Display.Time(TimeSpan.FromSeconds(value));
        }
    }

    private readonly VolumeState _volumeState = new(1.0);

    /// <summary>
    /// What the slider shows: zero while muted. Moving it unmutes at the new
    /// level (spec 6.7).
    /// </summary>
    public double Volume
    {
        get => _volumeState.Effective;
        set
        {
            var wasMuted = _volumeState.IsMuted;
            _volumeState.SetLevel(value);
            ApplyVolume(wasMuted);
        }
    }

    /// <summary>Muted from the speaker button. Not saved: every launch starts unmuted.</summary>
    public bool IsMuted => _volumeState.IsMuted;

    public string MuteLabel => IsMuted ? "Unmute" : "Mute";

    [RelayCommand]
    private void ToggleMute()
    {
        _volumeState.ToggleMute();
        ApplyVolume(!_volumeState.IsMuted);
    }

    /// <summary>
    /// Ctrl+Up / Ctrl+Down: the level moves by <paramref name="delta"/> from where
    /// it was before any mute, and unmutes, as moving the slider does. Nothing in
    /// exclusive mode, where the volume is fixed.
    /// </summary>
    public void StepVolume(double delta)
    {
        if (IsVolumeEnabled)
            Volume = Math.Clamp(_volumeState.Level + delta, 0, 1);
    }

    private void ApplyVolume(bool wasMuted)
    {
        _engine.Volume = _volumeState.Effective;
        _settings.Volume = _volumeState.Level;
        OnPropertyChanged(nameof(Volume));

        if (wasMuted != _volumeState.IsMuted)
        {
            OnPropertyChanged(nameof(IsMuted));
            OnPropertyChanged(nameof(MuteLabel));
        }
    }

    // ---------------------------------------------------------------- search

    private string _searchQuery = "";

    /// <summary>
    /// Bound to the search box. Applying the filter is deferred by a moment so a
    /// burst of keystrokes rebuilds the tree once rather than once per letter.
    /// </summary>
    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            if (!SetProperty(ref _searchQuery, value ?? ""))
                return;

            OnPropertyChanged(nameof(IsSearching));

            // Search is of the library, so typing goes back to Artists.
            if (IsSearching)
                IsPlaylistMode = false;

            _searchDebounce.Stop();
            _searchDebounce.Start();
        }
    }

    public bool IsSearching => LibrarySearch.Terms(SearchQuery).Length > 0;

    /// <summary>
    /// Configured folders that were unreachable at the last scan - an unplugged
    /// drive, usually. Their tracks stay listed but cannot be played.
    /// </summary>
    [ObservableProperty]
    private IReadOnlyList<string> _unavailableFolders = [];


    /// <summary>How many tracks the current search matched, for the summary line.</summary>
    [ObservableProperty]
    private int _matchedTrackCount;

    /// <summary>Distinguishes "no results" from "nothing scanned yet".</summary>
    public bool HasNoSearchResults => IsSearching && Artists.Count == 0;

    // --------------------------------------------------------- library filter

    /// <summary>
    /// A subset chosen from the Statistics window - "Missing Year", "FLAC" - that
    /// the browser is narrowed to. Search runs inside it rather than replacing it,
    /// so "Missing Year" plus a search for an artist finds that artist's untagged
    /// tracks. Session-only: never saved, so the app cannot open mysteriously
    /// showing a fraction of the library.
    /// <para>
    /// Re-applied on every rebuild, including the one after a tag edit, so a track
    /// fixed through the filtered view drops out of it and the count goes down.
    /// </para>
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFiltered), nameof(CanDismissStatus), nameof(StatusDismissName))]
    private TrackFilter? _libraryFilter;

    public bool IsFiltered => LibraryFilter is not null;

    /// <summary>Tracks passing the library filter, before any search narrows them further.</summary>
    private int _filteredTrackCount;

    partial void OnLibraryFilterChanged(TrackFilter? value)
    {
        if (value is not null)
            IsPlaylistMode = false;

        RaiseQualityMenuChanged();
        ApplyToView(keepSelection: true);
        StatusText = DescribeStatus(default);
    }

    [RelayCommand]
    private void ClearLibraryFilter() => LibraryFilter = null;

    /// <summary>
    /// The status bar's × (2026-10-23, the user's request): while a filter is on,
    /// and after any one-off message (a save, a check's result, new and removed
    /// tracks) once nothing is under way, so the line can go back to what it says
    /// at rest: the totals, a search's matches, or a warning that still holds,
    /// which gets no ×. None while the library is empty: its line is the help.
    /// </summary>
    public bool CanDismissStatus =>
        IsFiltered
        || (!ShowsProgress && !IsWriting && _folderFilteredLibrary.AllTracks.Count > 0
            && StatusText != DescribeStatus(default));

    public string StatusDismissName =>
        LibraryFilter is { } filter ? $"Clear filter: {filter.Description}" : "Dismiss message";

    /// <summary>Clears the filter while one is on, as its chip does; otherwise puts the line back at rest.</summary>
    [RelayCommand]
    private void DismissStatus()
    {
        if (IsFiltered)
            LibraryFilter = null;
        else
            StatusText = DescribeStatus(default);
    }

    private void OnSearchDebounceTick(object? sender, EventArgs e)
    {
        _searchDebounce.Stop();

        // Keep whatever is selected if it survives the new filter, and only fall
        // back to the first row when it doesn't. That covers both directions:
        // narrowing past the current artist moves you to a match, while clearing the
        // box leaves you exactly where you had navigated to.
        ApplyToView(keepSelection: true);
        StatusText = DescribeStatus(default);
    }

    // ------------------------------------------------------------- hotkeys

    /// <summary>
    /// Whether to claim the system-wide F9/F10/F11 keys. Read from settings only,
    /// with no UI: taking keys away from every other app is a decision worth making
    /// deliberately by editing settings.json rather than by a stray click.
    /// </summary>
    public bool GlobalHotkeysEnabled => _settings.GlobalHotkeys;

    /// <summary>
    /// Called once registration has been attempted. Keys another application already
    /// owns cannot be claimed, and saying so beats leaving the user pressing a key
    /// that silently does nothing.
    /// </summary>
    public void ReportHotkeys(IReadOnlyList<string> unavailable)
    {
        if (unavailable.Count == 0)
            return;

        ReportProblem(unavailable.Count == 1
            ? $"{unavailable[0]} is already in use by another app, so that shortcut won't work."
            : $"{string.Join(", ", unavailable)} are already in use by other apps, so those shortcuts won't work.");
    }

    // ----------------------------------------------------------------- theme

    /// <summary>
    /// Light or Dark (PS2 Dark spec 3). The status bar's Theme button and Ctrl+T
    /// switch it live, and it is saved at once, so the app opens in it next time.
    /// Read from what is on screen rather than the setting, which ThemeLab's
    /// throwaway settings don't match.
    /// </summary>
    public AppTheme Theme
    {
        get => ThemeService.Current;
        set
        {
            if (ThemeService.Current == value)
                return;

            ThemeService.Switch(value);
            _settings.Theme = value;
            _settings.Save();
        }
    }

    // Whoever switched: the button names the theme on screen.
    private void OnThemeSwitched(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(Theme));
        OnPropertyChanged(nameof(IsDarkTheme));
        OnPropertyChanged(nameof(ThemeLabel));
        OnPropertyChanged(nameof(ThemeAutomationName));
    }

    /// <summary>The button's moon; a sun when false.</summary>
    public bool IsDarkTheme => Theme == AppTheme.Dark;

    /// <summary>The theme on screen, "Dark" or "Light": the button names the current one.</summary>
    public string ThemeLabel => Theme.ToString();

    public string ThemeAutomationName => $"Theme: {ThemeLabel}";

    [RelayCommand]
    private void ToggleTheme() => Theme = Theme == AppTheme.Dark ? AppTheme.Light : AppTheme.Dark;

    // ---------------------------------------------------------------- output

    /// <summary>
    /// Bound to the toolbar toggle. Off = shared, on = exclusive. The setting is
    /// the user's choice; it only takes effect on a device that supports it, so
    /// it survives a switch to one that doesn't and comes back on the way back.
    /// </summary>
    public bool IsExclusiveOutput
    {
        get => _settings.OutputMode == OutputMode.Exclusive && _runtime.SupportsExclusive;
        set
        {
            var mode = value ? OutputMode.Exclusive : OutputMode.Shared;
            if (_settings.OutputMode == mode)
                return;

            _settings.OutputMode = mode;
            _settings.Save();
            _engine.OutputMode = mode;

            OnPropertyChanged();

            RefreshOutputState();
        }
    }

    private void OnDefaultOutputChanged(object? sender, EventArgs e) =>
        _dispatcher.BeginInvoke(() => _ = FollowDefaultDeviceAsync());

    /// <summary>
    /// The Windows default output device changed (the runtime has probed it):
    /// playback moves to it, and Bit-Perfect follows what it can do.
    /// </summary>
    private async Task FollowDefaultDeviceAsync()
    {
        var mode = IsExclusiveOutput ? OutputMode.Exclusive : OutputMode.Shared;
        await Task.Run(() => _engine.SwitchDevice(mode));

        OnPropertyChanged(nameof(CanUseExclusiveOutput));
        OnPropertyChanged(nameof(IsExclusiveOutput));
        OnPropertyChanged(nameof(OutputDeviceName));
        RefreshOutputState();

        if (_settings.OutputMode == OutputMode.Exclusive && !_runtime.SupportsExclusive)
            ReportProblem($"Sound output moved to {_runtime.OutputDeviceName}. It can't do Bit-Perfect, so that is off until a device that can is the default.");
        else
            StatusText = $"Sound output moved to {_runtime.OutputDeviceName}.";
    }

    /// <summary>Greyed out when the device can't do exclusive mode at all.</summary>
    public bool CanUseExclusiveOutput => _runtime.SupportsExclusive;

    public string OutputDeviceName => _runtime.OutputDeviceName;

    [ObservableProperty]
    private string _outputDescription = "";

    /// <summary>
    /// Whether the status bar shows the output readout. See <see cref="ShouldShowOutput"/>.
    /// </summary>
    [ObservableProperty]
    private bool _isOutputActive;

    /// <summary>
    /// Exclusive mode pins the mixer to unity gain, because attenuating in software
    /// would stop the output being bit-perfect. The slider goes dead rather than
    /// quietly lying about it.
    /// </summary>
    [ObservableProperty]
    private bool _isVolumeEnabled = true;

    public string VolumeTooltip => IsVolumeEnabled
        ? "Volume"
        : "Fixed at 100% in exclusive mode - software attenuation would break bit-perfect output. Use your DAC or Windows volume.";

    /// <summary>
    /// The readout describes a live device connection, so it is only meaningful
    /// while something is loaded. Paused counts: the device is still open and the
    /// description still true, and hiding it on every pause would just flicker.
    /// </summary>
    private bool ShouldShowOutput() =>
        _engine.HasOutput && _engine.State != PlaybackState.Stopped;

    private void RefreshOutputState()
    {
        OutputDescription = _engine.OutputDescription;
        IsOutputActive = ShouldShowOutput();
        IsVolumeEnabled = _engine.SupportsVolume;
        OnPropertyChanged(nameof(VolumeTooltip));

        if (_engine.OutputWarning is { } warning)
            ReportProblem(warning);
    }

    /// <summary>Header text over the track list.</summary>
    public string AlbumHeaderTitle => HeaderAlbum?.Album.Title ?? "";

    /// <summary>
    /// The four stacked lines under the header title (spec 6.5): artist, year,
    /// "N tracks" and the duration. No disc count (the user's call).
    /// </summary>
    public string AlbumHeaderArtist => HeaderAlbum?.Album.ArtistName ?? "";

    /// <summary>The full date (YYYY-MM-DD) when the files have one, else the year.</summary>
    public string AlbumHeaderYear => HeaderAlbum?.Album.DateDisplay ?? "";

    /// <summary>"13 tracks", or "9 of 13 tracks" while a search or filter shows part of it.</summary>
    public string AlbumHeaderTrackCount => HeaderAlbum is { } item
        ? item.Album.TrackCountDisplayWithin(_folderFilteredLibrary.WholeAlbumOf(item.Album))
        : "";

    /// <summary>
    /// "1:06:27", or "41:40" under an hour: the Time column's clock format, not
    /// the spec's "1 hr 6 min" (the user's call).
    /// </summary>
    public string AlbumHeaderDuration =>
        HeaderAlbum is { } album ? Display.Time(album.Album.TotalDuration) : "";

    // ---------------------------------------------------------------- startup

    public async Task InitialiseAsync()
    {
        if (!_runtime.Initialise())
        {
            ReportProblem(_runtime.InitError ?? "Audio engine unavailable.");
        }
        else if (_runtime.MissingFormats.Count > 0)
        {
            StatusText = $"Audio ready. {_runtime.MissingFormats.Count} optional add-on(s) not found - " +
                         "some formats won't play. See Help for the list.";
        }

        RestoreEqualizer();

        // The device is only interrogated inside Initialise, which runs after the
        // window has already bound. Without these the bit-perfect toggle stays
        // disabled for the whole session even on a device that supports it.
        OnPropertyChanged(nameof(CanUseExclusiveOutput));
        OnPropertyChanged(nameof(OutputDeviceName));
        OnPropertyChanged(nameof(IsExclusiveOutput));

        // A saved preference for exclusive output is meaningless if this machine's
        // device can't do it; fall back rather than silently failing on first play.
        if (_settings.OutputMode == OutputMode.Exclusive && !_runtime.SupportsExclusive)
        {
            _settings.OutputMode = OutputMode.Shared;
            _engine.OutputMode = OutputMode.Shared;
            OnPropertyChanged(nameof(IsExclusiveOutput));
            ReportProblem($"{_runtime.OutputDeviceName} does not support exclusive mode; using shared output.");
        }

        // A song opened from Explorer at startup can play now, unless it waits for the library.
        _engineReady = true;
        OpenPendingWhenReady();

        await LoadLibraryAsync();
    }

    /// <summary>
    /// Shows the cached library immediately, then checks the filesystem for changes
    /// in the background. Reading tags is the only slow part of a scan, so a start
    /// that reuses them is effectively instant; the change check that follows costs
    /// about a second whatever the library size.
    /// </summary>
    private async Task LoadLibraryAsync()
    {
        if (MusicFolders.Count == 0)
        {
            StatusText = "No music folders yet. Add one under Settings › Libraries in the logo menu.";
            return;
        }

        _loadingLibrary = true;
        try
        {
            _cache = await Task.Run(() => LibraryCache.Load());

            // A portable drive can come back under a different letter. Re-point the
            // folder and every cached path before scanning, so a letter change costs
            // nothing instead of a full re-read of every tag.
            await RelocateMovedFoldersAsync();

            // Only display the cache directly when it was built from the folders being
            // watched now - otherwise it could describe folders that have since been
            // removed. Its tags stay useful to the scan below either way.
            if (_cache is not null && _cache.CoversSameFolders(MusicFolders))
            {
                ApplyLibrary(await Task.Run(() => LibraryScanner.Build(_cache.Tracks)), keepSelection: false);
                StatusText = $"{DescribeLibrary()} · checking for changes…";
            }
        }
        finally
        {
            _loadingLibrary = false;
        }

        await ScanAsync();
    }

    /// <summary>
    /// Finds music folders that have changed drive letter and re-points them, along
    /// with the cached tags. A candidate drive is only accepted once files the cache
    /// knows about are confirmed present there, so this can't latch onto an
    /// unrelated drive that happens to have a folder of the same name.
    /// </summary>
    private async Task RelocateMovedFoldersAsync()
    {
        if (_cache is null || MusicFolders.Count == 0)
            return;

        var moves = await Task.Run(() =>
        {
            var found = new List<LibraryRelocator.Relocation>();
            foreach (var folder in MusicFolders)
            {
                if (LibraryRelocator.FindRelocation(folder, _cache.Tracks) is { } move)
                    found.Add(move);
            }

            return found;
        });

        if (moves.Count == 0)
            return;

        var tracks = _cache.Tracks;
        foreach (var move in moves)
        {
            var filterItem = FolderFilters.FirstOrDefault(f => MusicFolderList.SameFolder(f.FolderPath, move.OldFolder));

            // The new place may be listed already - added by hand while the drive
            // had its old letter. Re-pointing the old entry would list it twice, so
            // the old entry goes, and the listed one keeps its own tick.
            if (MusicFolders.Any(f => MusicFolderList.SameFolder(f, move.NewFolder)))
            {
                var index = MusicFolders.IndexOf(move.OldFolder);
                if (index >= 0)
                    MusicFolders.RemoveAt(index);

                if (filterItem is not null)
                {
                    filterItem.PropertyChanged -= OnFolderFilterItemChanged;
                    FolderFilters.Remove(filterItem);
                }
            }
            else
            {
                var index = MusicFolders.IndexOf(move.OldFolder);
                if (index >= 0)
                    MusicFolders[index] = move.NewFolder;

                if (filterItem is not null)
                    filterItem.FolderPath = move.NewFolder;
            }

            tracks = LibraryRelocator.Rebase(tracks, move.OldFolder, move.NewFolder);
        }

        // Two cached copies of a track can now share a path; keep one.
        tracks = [.. tracks.DistinctBy(t => t.FilePath, StringComparer.OrdinalIgnoreCase)];

        SaveFolderSettings();

        // Keeps the loaded version: relocating is not a re-read, and stamping an
        // older cache current here would stop the scan that follows from filling it.
        _cache = LibraryCache.From(MusicFolders, tracks, _cache.Version);
        await SaveCacheAsync();

        // Mid-session (F5, a drive plugged in) the lists, the play queue and the
        // now-playing song still hold the old paths, and the scan that follows
        // leaves the lists alone when it finds nothing changed. At startup
        // nothing is shown yet.
        if (_library.AllTracks.Count > 0)
            await RepointShownTracksAsync(moves, tracks);

        var first = moves[0];
        StatusText = _relocationNote = moves.Count == 1
            ? $"Music folder moved to {first.NewFolder} - re-pointed {tracks.Count:N0} tracks."
            : $"{moves.Count} music folders moved to new drive letters - re-pointed {tracks.Count:N0} tracks.";
    }

    private async Task RepointShownTracksAsync(IReadOnlyList<LibraryRelocator.Relocation> moves, IReadOnlyList<Track> tracks)
    {
        ApplyLibrary(await Task.Run(() => LibraryScanner.Build(tracks)), keepSelection: true);

        var byPath = new Dictionary<string, Track>(StringComparer.OrdinalIgnoreCase);
        foreach (var track in _library.AllTracks)
            byPath.TryAdd(track.FilePath, track);

        _engine.Repoint(track => LibraryRelocator.MovedCopy(track, moves, byPath));

        if (NowPlaying is { } playing && LibraryRelocator.MovedCopy(playing, moves, byPath) is { } moved)
            NowPlaying = moved;
    }


    // ------------------------------------------------------------- selection

    partial void OnSelectedArtistChanged(ArtistGroup? value)
    {
        Albums.Clear();

        if (value is not null)
        {
            foreach (var album in value.Albums)
                Albums.Add(new AlbumItemViewModel(album, _artService));
        }

        // The spec is artist -> albums -> songs, but landing on an empty track
        // pane feels broken, so open the oldest album straight away.
        SelectedAlbum = Albums.FirstOrDefault();
    }

    /// <summary>
    /// Raised just before the track list is replaced - another album, a scan, a
    /// save - so the window can end an in-place edit: the grid cannot keep one
    /// open while its rows are cleared.
    /// </summary>
    public event EventHandler? TracksChanging;

    partial void OnSelectedAlbumChanged(AlbumItemViewModel? value)
    {
        // While a playlist is shown the songs are the playlist's; the album
        // selection carries on underneath, for when the panel goes back to Artists.
        if (!IsPlaylistMode)
            FillAlbumTracks(value);

        RaiseAlbumHeaderChanged();
        _ = LoadAlbumHeaderArtAsync(value);
        QueueAlbumEditorSync();
    }

    /// <summary>The album header's lines, after <see cref="HeaderAlbum"/> may have changed.</summary>
    private void RaiseAlbumHeaderChanged()
    {
        OnPropertyChanged(nameof(HeaderAlbum));
        OnPropertyChanged(nameof(ShowsAlbumHeader));
        OnPropertyChanged(nameof(ShowsEmptyState));
        OnPropertyChanged(nameof(AlbumHeaderTitle));
        OnPropertyChanged(nameof(AlbumHeaderArtist));
        OnPropertyChanged(nameof(AlbumHeaderYear));
        OnPropertyChanged(nameof(AlbumHeaderTrackCount));
        OnPropertyChanged(nameof(AlbumHeaderDuration));
    }

    private void FillAlbumTracks(AlbumItemViewModel? album)
    {
        TracksChanging?.Invoke(this, EventArgs.Empty);
        Tracks.Clear();

        if (album is not null)
        {
            foreach (var track in album.Album.Tracks)
                Tracks.Add(track);
        }

        OnPropertyChanged(nameof(ShowsEmptyState));
    }

    // ------------------------------------------------------------- art viewer

    /// <summary>
    /// Full-resolution art for the selected album, for the enlarged view. Null when
    /// the album has no cover, in which case there's nothing to open.
    /// </summary>
    public Task<BitmapSource?> GetSelectedAlbumFullArtAsync() =>
        HeaderAlbum is { } item
            ? _artService.GetFullAlbumArtAsync(item.Album)
            : Task.FromResult<BitmapSource?>(null);

    public string SelectedAlbumCaption =>
        HeaderAlbum is { } item
            ? $"{item.Album.ArtistName} · {item.Album.Title}"
            : "Album Art";

    /// <summary>Full-resolution art for whatever is playing.</summary>
    public Task<BitmapSource?> GetNowPlayingFullArtAsync() =>
        NowPlaying is { } track
            ? _artService.GetFullTrackArtAsync(track)
            : Task.FromResult<BitmapSource?>(null);

    public string NowPlayingCaption =>
        NowPlaying is { } track
            ? $"{(string.IsNullOrWhiteSpace(track.AlbumArtist) ? track.Artist : track.AlbumArtist)} · {track.Album}"
            : "Album Art";

    private async Task LoadAlbumHeaderArtAsync(AlbumItemViewModel? item)
    {
        // Only for the album the header describes: the Albums list's selection
        // changes underneath while a playlist shows.
        if (item is null)
        {
            if (HeaderAlbum is null)
            {
                SelectedAlbumArt = null;
                AlbumHeaderCoverColor = null;
            }
            return;
        }

        var art = await _artService.GetAlbumArtAsync(item.Album, AlbumHeaderArtWidth);
        var colour = art is null ? null : await Task.Run(() => Theming.CoverAccent.MainColorOf(art));

        // The user may have clicked elsewhere while this was decoding.
        if (ReferenceEquals(HeaderAlbum, item))
        {
            SelectedAlbumArt = art;
            AlbumHeaderCoverColor = colour;
        }
    }

    // -------------------------------------------------------------- scanning

    private async Task ScanAsync()
    {
        if (IsScanning)
            return;

        _scanCts?.Cancel();
        StopArtPrefill();
        _scanCts = new CancellationTokenSource();
        var token = _scanCts.Token;

        IsScanning = true;
        ScanFraction = 0;

        // A library already on screen means this is a background refresh, and the
        // status shouldn't shout "Scanning…" over a perfectly usable view.
        var refreshing = Artists.Count > 0;
        if (!refreshing)
            StatusText = "Scanning…";

        // A cache from an older version is on screen but missing a field; every
        // tag is read again, once, behind the usable view.
        var reread = _cache?.NeedsReread == true;

        try
        {
            var progress = new Progress<ScanProgress>(p =>
            {
                ScanFraction = p.Fraction;
                StatusText = reread && refreshing
                    ? $"Updating the library for this version… {p.FilesRead:N0} of {p.FilesFound:N0} files"
                    : refreshing
                    ? $"Updating… {p.FilesRead:N0} of {p.FilesFound:N0} changed files"
                    : $"Scanning… {p.FilesRead:N0} of {p.FilesFound:N0} files";
            });

            var result = await LibraryScanner.ScanAsync(
                [.. MusicFolders], _cache?.ByPath(), progress, token, rereadTags: reread);

            UnavailableFolders = result.UnavailableFolders;
            var relocated = TakeRelocationNote();
            var leftoverNote = await ClearLeftoversAsync(result.Leftovers) ?? relocated;

            // Saved in the app while the scan ran: those copies win over the scan's.
            // On the UI thread, as the saves are, so none can land in between.
            var library = _editedDuringScan.Count == 0
                ? result.Library
                : LibraryScanner.Build(EditsDuringScan.Apply(result.Library.AllTracks, _editedDuringScan));
            _editedDuringScan.Clear();

            // Nothing changed on disk, so leave the view - and whatever the user has
            // selected in it - completely alone.
            if (refreshing && !result.Summary.AnyChanges)
            {
                _library = library;
                StatusText = leftoverNote ?? DescribeStatus(result.Summary);
                return;
            }

            ApplyLibrary(library, keepSelection: refreshing);
            StatusText = leftoverNote ?? DescribeStatus(result.Summary);

            // Safe to persist even with a drive missing: the scanner carries those
            // tracks over rather than reporting them gone, so the cache keeps them.
            // A re-read that could not reach a drive carried that drive's tracks
            // over without the new field, so the cache keeps its old version and
            // the next start reads again.
            // The same goes for a file that couldn't be opened to be re-read.
            var version = reread && (result.UnavailableFolders.Count > 0 || result.Summary.Unopened > 0)
                ? _cache!.Version
                : LibraryCache.CurrentVersion;
            _cache = LibraryCache.From(MusicFolders, _library.AllTracks, version);
            await SaveCacheAsync();
        }
        catch (OperationCanceledException)
        {
            // A cancelled refresh is routine - the user changed folders or quit.
        }
        catch (Exception ex)
        {
            ReportProblem($"Scan failed: {ex.Message}");
        }
        finally
        {
            // A cancelled or failed scan left the library as the saves made it.
            _editedDuringScan.Clear();
            _relocationNote = null;
            IsScanning = false;
            ScanFraction = 0;
            ReclaimScanMemory();

            // A newer scan cancelled this one and will start it when it ends.
            if (!token.IsCancellationRequested)
            {
                StartArtPrefill();
                _ = RunWaitingDriveChangeAsync();
            }
        }
    }

    /// <summary>
    /// Swaps in a new library. <paramref name="keepSelection"/> re-picks the same
    /// artist and album by name afterwards: a background refresh can land while the
    /// user is browsing, and yanking them back to the first artist would be worse
    /// than the stale row they were looking at.
    /// </summary>
    private void ApplyLibrary(MusicLibrary library, bool keepSelection)
    {
        _library = library;
        ApplyToView(keepSelection);

        // Once, on the first library with anything in it: the one shown at startup.
        // Songs opened from Explorer while it loaded take the place of last time's.
        if (_restoreLastPlayed && library.AllTracks.Count > 0)
        {
            _restoreLastPlayed = false;
            if (_pendingOpen is not null)
                OpenPendingWhenReady();
            else if (!_openedFiles)
                RestoreLastPlayed();
        }
    }

    private bool _restoreLastPlayed = true;

    /// <summary>
    /// Raised with a song for the window to select in the track grid and scroll
    /// to: at startup the one playing when the app last closed, and on Ctrl+J
    /// the one playing now.
    /// </summary>
    public event EventHandler<Track>? RevealTrackRequested;

    /// <summary>
    /// Opens on the artist and album of the track that was playing last time, with
    /// that song selected. It does not start playing. Quietly does nothing when
    /// the track is no longer in the view (album gone, folder unticked).
    /// </summary>
    private void RestoreLastPlayed()
    {
        if (_settings.LastPlayed is not { } last || _library.Locate(last) is not { } found)
            return;

        if (SelectInView(found) is { } shown)
            ShowRestoredTrack(shown);
    }

    /// <summary>
    /// Selects a found track's artist and album, and the track in the grid. The
    /// track as the grid shows it, or null when any of them isn't in the view.
    /// </summary>
    private Track? SelectInView((ArtistGroup Artist, Album Album, Track? Track) found)
    {
        var artist = Artists.FirstOrDefault(a => SortRules.NameComparer.Equals(a.Name, found.Artist.Name));
        if (artist is null)
            return null;

        SelectedArtist = artist;

        var album = Albums.FirstOrDefault(a => SortRules.NameComparer.Equals(a.Album.Title, found.Album.Title));
        if (album is null)
            return null;

        SelectedAlbum = album;

        if (found.Track is not { } track
            || Tracks.FirstOrDefault(t => string.Equals(t.FilePath, track.FilePath, StringComparison.OrdinalIgnoreCase)) is not { } shown)
            return null;

        RevealTrackRequested?.Invoke(this, shown);
        return shown;
    }

    /// <summary>
    /// The album the restored track was on, for Play to start from it. Null once
    /// anything has played, after which Play behaves as it always has.
    /// </summary>
    private List<Track>? _restoredQueue;

    /// <summary>
    /// Fills the now-playing bar with last time's track (the user's request), at
    /// 0:00 and stopped: nothing is loaded into the engine and nothing is recorded
    /// as a listen. Pressing Play starts this track, in its album, or in
    /// <paramref name="queue"/> when one is given.
    /// </summary>
    private void ShowRestoredTrack(Track track, IReadOnlyList<Track>? queue = null)
    {
        _restoredQueue = (queue ?? Tracks).ToList();

        NowPlaying = track;
        DurationSeconds = track.Duration.TotalSeconds;
        DurationDisplay = Display.Time(track.Duration);

        _ = LoadNowPlayingArtAsync(track);
    }

    /// <summary>
    /// The status line for a play of <paramref name="track"/> that didn't start:
    /// the drive, the file, the format or the device, as the engine found it
    /// (session 71; it always blamed the format before).
    /// </summary>
    private string DescribePlayFailure(Track track) =>
        (_engine.LastPlayFailure ?? new PlayFailure(PlayFailureKind.Format, track.FilePath)).Describe();

    /// <summary>
    /// Plays the restored track if Play is pressed before anything else has
    /// played. The queue is mapped to the library's current copies, so a tag save
    /// since startup is honoured.
    /// </summary>
    private bool PlayRestoredTrack()
    {
        if (_restoredQueue is not { } queue || NowPlaying is not { } shown)
            return false;

        _restoredQueue = null;

        var current = queue.Select(LibraryCopyOf).ToList();
        var index = current.FindIndex(t => string.Equals(t.FilePath, shown.FilePath, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
            return false;

        if (!_engine.Play(current, index))
            ReportProblem(DescribePlayFailure(shown));

        return true;
    }

    /// <summary>
    /// Remembers what is playing for the next launch. Re-reads settings from disk
    /// first and changes only this value, like <see cref="SaveVolumeOnly"/>.
    /// </summary>
    private void RememberLastPlayed(Track track)
    {
        if (_library.Remember(track) is not { } last || last == _settings.LastPlayed)
            return;

        _settings.LastPlayed = last;

        // Unreadable just now: skip it rather than write defaults over the file.
        if (!AppSettings.TryLoadCurrent(_settings, out var onDisk))
            return;

        onDisk.LastPlayed = last;
        onDisk.Save();
    }

    /// <summary>
    /// Rebuilds the visible tree from the full library, narrowed by the current
    /// search. Scanning and searching both come through here, so there's a single
    /// definition of what ends up on screen.
    /// </summary>
    private void ApplyToView(bool keepSelection)
    {
        var artistName = keepSelection ? SelectedArtist?.Name : null;
        var albumTitle = keepSelection ? SelectedAlbum?.Album.Title : null;

        // Build a list of path prefixes for disabled folders so we can exclude their tracks.
        var disabledPrefixes = FolderFilters
            .Where(f => !f.IsEnabled)
            .Select(f => f.FolderPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                         + Path.DirectorySeparatorChar)
            .ToList();

        IReadOnlyList<Track> visible = disabledPrefixes.Count == 0
            ? _library.AllTracks
            : _library.AllTracks
                .Where(t => !disabledPrefixes.Any(p =>
                    t.FilePath.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
                .ToList();

        // Keep a folder-filtered view for status bar counts, independent of any
        // active search query so the counts always reflect enabled libraries.
        _folderFilteredLibrary = ReferenceEquals(visible, _library.AllTracks)
            ? _library
            : LibraryScanner.Build(visible);

        // The statistics filter narrows what search sees; the status-bar library
        // above stays unfiltered, so its counts still describe the whole library.
        IReadOnlyList<Track> filtered = LibraryFilter is { } filter
            ? filter.Apply(visible)
            : visible;
        _filteredTrackCount = filtered.Count;

        var matched = LibrarySearch.Filter(filtered, SearchQuery);

        // Rebuilding from the filtered tracks means the grouping and the three sort
        // rules apply to search results exactly as they do to the whole library.
        var view = ReferenceEquals(matched, visible)
            ? _folderFilteredLibrary
            : LibraryScanner.Build(matched);

        Artists.Clear();
        foreach (var artist in SortRules.SortArtists(view.Artists, ArtistOrder))
            Artists.Add(artist);

        SelectedArtist = artistName is null
            ? Artists.FirstOrDefault()
            : Artists.FirstOrDefault(a => SortRules.NameComparer.Equals(a.Name, artistName))
              ?? Artists.FirstOrDefault();

        // Selecting the artist repopulates Albums, so the album match happens after.
        if (albumTitle is not null)
        {
            var album = Albums.FirstOrDefault(a => SortRules.NameComparer.Equals(a.Album.Title, albumTitle));
            if (album is not null)
                SelectedAlbum = album;
        }

        MatchedTrackCount = matched.Count;
        OnPropertyChanged(nameof(HasNoSearchResults));
        OnLibraryViewRebuilt();
        RefreshEmptyState();
    }

    /// <summary>The Songs panel's text while no album is selected.</summary>
    [ObservableProperty]
    private string _emptyStateTitle = "";

    [ObservableProperty]
    private string _emptyStateDetail = "";

    partial void OnIsScanningChanged(bool value) => RefreshEmptyState();

    private void RefreshEmptyState() =>
        (EmptyStateTitle, EmptyStateDetail) = IsPlaylistMode && SelectedPlaylist is { IsRecentlyAdded: true }
            ? RecentlyAdded.Empty
            : IsPlaylistMode
            ? PlaylistText.Empty(SelectedPlaylist?.IsLiked == true, _shownResolved?.Missing ?? 0)
            : EmptyStateText.Describe(
            hasAnyTracks: _library.AllTracks.Count > 0,
            hasTickedTracks: _folderFilteredLibrary.AllTracks.Count > 0,
            isNarrowed: IsSearching || LibraryFilter is not null,
            hasArtists: Artists.Count > 0,
            isScanning: IsScanning);


    /// <summary>
    /// Ctrl+J and a click on the now-playing title: the playing song's artist and
    /// album, with the song selected and scrolled to (session 71). Its album is
    /// the one holding its file, not the first of that name. A search or a
    /// Statistics filter that hides it is cleared first, only the one that does
    /// (the user's call, 2026-10-23). A song in an unticked folder, or not in the
    /// library at all, goes nowhere.
    /// </summary>
    public void NavigateToNowPlaying()
    {
        if (NowPlaying is { } playing)
            NavigateTo(playing, ListeningKind.Song);
    }

    /// <summary>
    /// Shows a song's artist, and as far as <paramref name="depth"/> asks its
    /// album and the song itself, as Ctrl+J does. Listening History's rows come
    /// here with a song of the artist or album they name.
    /// </summary>
    private void NavigateTo(Track target, ListeningKind depth)
    {
        IsPlaylistMode = false;

        var path = target.FilePath;
        bool IsIt(Track t) => string.Equals(t.FilePath, path, StringComparison.OrdinalIgnoreCase);

        var track = LibraryCopyOf(target);
        var searchHides = IsSearching && LibrarySearch.Filter([track], SearchQuery).Count == 0;
        var filterHides = LibraryFilter is { } filter && !filter.Apply(_folderFilteredLibrary.AllTracks).Any(IsIt);

        if (searchHides)
        {
            SearchQuery = "";
            _searchDebounce.Stop();
        }

        // Clearing the filter rebuilds the lists, with the search as it is now.
        if (filterHides)
        {
            LibraryFilter = null;
        }
        else if (searchHides)
        {
            ApplyToView(keepSelection: true);
            StatusText = DescribeStatus(default);
        }

        if (Artists.FirstOrDefault(a => a.Albums.Any(al => al.Tracks.Any(IsIt))) is not { } artist)
            return;

        SelectedArtist = artist;

        if (depth == ListeningKind.Artist
            || Albums.FirstOrDefault(a => a.Album.Tracks.Any(IsIt)) is not { } album)
            return;

        SelectedAlbum = album;

        if (depth == ListeningKind.Song && Tracks.FirstOrDefault(IsIt) is { } shown)
            RevealTrackRequested?.Invoke(this, shown);
    }

    private string DescribeLibrary()
    {
        // Found but hidden is not the same as not found: say which, or the user goes
        // looking for a problem with their files rather than a tick in the menu.
        if (_folderFilteredLibrary.AllTracks.Count == 0 && _library.AllTracks.Count > 0)
            return $"All {_library.AllTracks.Count:N0} tracks are in unticked folders. " +
                   "Tick a folder under Settings › Libraries in the logo menu to show it.";

        if (_folderFilteredLibrary.AllTracks.Count == 0)
            return "No audio files found. Add another folder under Settings › Libraries in the logo menu.";

        // Spec 6.8: the size is of the same tracks the counts describe, so it is
        // rebuilt with them, after every scan included.
        return LibrarySummary.Totals(
            _folderFilteredLibrary.Artists.Count,
            _folderFilteredLibrary.AlbumCount,
            _folderFilteredLibrary.AllTracks);
    }

    private string DescribeStatus(ScanSummary summary)
    {
        // Nothing this session changes will be kept, which outranks everything.
        if (_settings.IsReadOnly)
            return "⚠ The settings file couldn't be read, so nothing is saved this session. Restart AudioFool to try again.";

        // Playlists are the user's own work, which a scan can't bring back.
        if (PlaylistsWarning is { } playlists)
            return playlists;

        // A missing drive is the headline: the tracks are still listed but none of
        // them will play, and that needs saying before any counts.
        if (UnavailableFolders.Count > 0)
        {
            var where = UnavailableFolders.Count == 1
                ? UnavailableFolders[0]
                : $"{UnavailableFolders.Count} folders";

            return $"⚠ {where} is not available - reconnect the drive to play. " +
                   $"Showing {_folderFilteredLibrary.AllTracks.Count:N0} tracks from the last scan.";
        }

        if (_folderFilteredLibrary.AllTracks.Count == 0)
            return DescribeLibrary();

        if (LibraryFilter is { } filter)
        {
            if (IsSearching)
            {
                return $"{MatchedTrackCount:N0} of {_filteredTrackCount:N0} tracks match \"{SearchQuery}\"" +
                       $" · {filter.Description}";
            }

            // Reaching zero is the point of a "Missing ..." filter, so say so plainly.
            return _filteredTrackCount == 0
                ? $"{filter.Description}: no tracks left"
                : $"{_filteredTrackCount:N0} of {_folderFilteredLibrary.AllTracks.Count:N0} tracks · {filter.Description}";
        }

        // While searching, the counts that matter are the matches, not the library.
        if (IsSearching)
        {
            return MatchedTrackCount == 0
                ? $"No matches for \"{SearchQuery}\""
                : $"{MatchedTrackCount:N0} of {_folderFilteredLibrary.AllTracks.Count:N0} tracks match \"{SearchQuery}\"";
        }

        var changes = new List<string>();
        if (summary.Read > 0)
            changes.Add($"{summary.Read:N0} new or changed");
        if (summary.Removed > 0)
            changes.Add($"{summary.Removed:N0} removed");

        return changes.Count == 0
            ? DescribeLibrary()
            : $"{DescribeLibrary()} · {string.Join(", ", changes)}";
    }

    /// <summary>
    /// Reading tags from tens of thousands of files churns through a lot of
    /// short-lived buffers, and the app goes idle immediately afterwards. Handing
    /// that memory back stops a large library from parking on a half-gigabyte
    /// working set for the rest of the session.
    /// <para>
    /// Aggressive, not Forced: a forced compacting collection frees the objects
    /// but the GC keeps the emptied space committed. Measured after reading 293
    /// changed files: 23 MB live, 743 MB still committed after Forced, 22 MB
    /// after Aggressive.
    /// </para>
    /// <para>
    /// Never while music plays (session 48): the collection suspends every managed
    /// thread, the device's feed included, since its callback is managed code. On
    /// a 458 MB heap it froze the feed for 352 ms and left 20 ms of the 200 ms
    /// buffer; a freeze like it a minute after launch was a near-dropout the user
    /// heard. So it waits for a pause or stop (<see cref="OnEngineStateChanged"/>).
    /// </para>
    /// </summary>
    private void ReclaimScanMemory()
    {
        if (_engine.State == PlaybackState.Playing)
        {
            if (Interlocked.Exchange(ref _reclaimPending, 1) == 0)
                PlaybackDiagnostics.Note("memory clean-up postponed until playback pauses or stops");
            return;
        }

        Interlocked.Exchange(ref _reclaimPending, 0);
        RunReclaim();
    }

    // 1 while a clean-up waits for playback to pause or stop.
    private int _reclaimPending;

    private static void RunReclaim() => _ = Task.Run(() =>
    {
        var paused = GC.GetTotalPauseDuration();
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        PlaybackDiagnostics.Note($"memory clean-up ran, not playing: paused the app {(GC.GetTotalPauseDuration() - paused).TotalMilliseconds:0} ms, "
            + $"committed now {GC.GetGCMemoryInfo().TotalCommittedBytes / 1048576.0:0} MB");
    });

    [RelayCommand]
    private async Task AddFolderAsync()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "Add a music folder",
            Multiselect = true,
        };

        if (dialog.ShowDialog() != true)
            return;

        var added = false;
        foreach (var picked in dialog.FolderNames)
        {
            var folder = MusicFolderList.Normalize(picked);
            if (MusicFolders.Any(f => MusicFolderList.SameFolder(f, folder)))
                continue;

            MusicFolders.Add(folder);

            var filterItem = new FolderFilterItem(folder, enabled: true);
            filterItem.PropertyChanged += OnFolderFilterItemChanged;
            FolderFilters.Add(filterItem);

            added = true;
        }

        if (!added)
            return;

        SaveFolderSettings();
        await ScanAsync();
    }

    /// <summary>
    /// Stops watching a folder and takes its tracks out of the library. Nothing on
    /// disk is touched; Add Folder brings it back, at the cost of reading its tags
    /// again.
    /// </summary>
    [RelayCommand]
    private async Task RemoveFolderAsync(FolderFilterItem? item)
    {
        if (item is null)
            return;

        // A scan in flight would put the folder's tracks straight back.
        if (IsScanning)
        {
            StatusText = $"Wait for the scan to finish before removing {item.FolderPath}.";
            return;
        }

        item.PropertyChanged -= OnFolderFilterItemChanged;
        FolderFilters.Remove(item);

        var index = MusicFolders.ToList().FindIndex(f => MusicFolderList.SameFolder(f, item.FolderPath));
        if (index >= 0)
            MusicFolders.RemoveAt(index);

        SaveFolderSettings();

        var remaining = MusicFolderList.WithoutFolder(_library.AllTracks, item.FolderPath, MusicFolders);
        var removedCount = _library.AllTracks.Count - remaining.Count;
        UnavailableFolders = [.. UnavailableFolders.Where(f => !MusicFolderList.SameFolder(f, item.FolderPath))];

        ApplyLibrary(await Task.Run(() => LibraryScanner.Build(remaining)), keepSelection: true);
        await PersistLibraryAsync();

        StatusText = $"Removed {item.FolderPath} and its {removedCount:N0} tracks from the library. "
                   + "Nothing on disk was touched.";
    }

    // ------------------------------------------------------------ statistics

    /// <summary>
    /// Counts what the status bar counts: enabled folders only, and the whole of
    /// them regardless of any search in progress.
    /// </summary>
    [RelayCommand]
    private void ShowStatistics()
    {
        if (Application.Current.MainWindow is not { } owner)
            return;

        var stats = LibraryStatistics.Compute(_folderFilteredLibrary);
        var someHidden = FolderFilters.Any(f => !f.IsEnabled);

        // The quality and cover sections are live: a check running behind the window updates them.
        using var quality = new QualitySectionViewModel(this);
        using var covers = new CoverSectionViewModel(this);
        using var pngs = new PngSectionViewModel(this);
        using var cutOffs = new CutOffSectionViewModel(this);
        var statsVm = new StatisticsViewModel(stats, someHidden) { QualityCheck = quality, CoverCheck = covers, PngCovers = pngs, CutOffCovers = cutOffs };
        if (new StatisticsWindow(statsVm, owner).ShowDialog() == true && statsVm.Chosen is { } row)
            ApplyStatisticsChoice(row);
    }

    /// <summary>Settings › Keyboard Shortcuts…: F9–F11 listed only while the global hotkeys are on.</summary>
    [RelayCommand]
    private void ShowShortcuts()
    {
        if (Application.Current.MainWindow is not { } owner)
            return;

        new ShortcutsWindow(ShortcutGuide.For(_settings.GlobalHotkeys), owner).ShowDialog();
    }

    // ------------------------------------------------------------ quality check

    private QualityCache? _qualityCache;
    private CancellationTokenSource? _qualityCts;
    private Task<QualityScanSummary>? _qualityScan;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsProgress), nameof(ProgressFraction), nameof(CanDismissStatus))]
    private bool _isCheckingQuality;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressFraction))]
    private QualityScanProgress _qualityProgress;

    /// <summary>Raised on the UI thread whenever new results have been saved.</summary>
    public event EventHandler? QualityResultsChanged;

    /// <summary>The saved results, read from <c>quality.json</c> the first time they're needed.</summary>
    private QualityCache QualityResults => _qualityCache ??= QualityCache.Load(QualityCachePath);

    /// <summary>Where the results are kept; ThemeLab points it at a scratch file.</summary>
    public string QualityCachePath { get; set; } = QualityCache.DefaultPath;

    /// <summary>
    /// Counted over what Statistics counts: the ticked folders, ignoring any
    /// search. Less what the user has cleared, whose entries are first brought up
    /// to date with a drive that came back under another letter.
    /// </summary>
    public QualityStatistics ComputeQualityStatistics()
    {
        var tracks = _folderFilteredLibrary.AllTracks;
        Clearances.Repoint(tracks);
        return QualityStatistics.Compute(tracks, QualityResults, Clearances);
    }

    /// <summary>
    /// Checks every track in the ticked folders that hasn't been checked yet, in
    /// the background, with progress in the status bar. Stopping (or closing the
    /// app) keeps what was done; the next check carries on from there.
    /// </summary>
    public void StartQualityCheck()
    {
        if (IsCheckingQuality)
            return;

        _ = RunQualityCheckAsync();
    }

    public void StopQualityCheck() => _qualityCts?.Cancel();

    private async Task RunQualityCheckAsync()
    {
        _runtime.Initialise();
        var cache = QualityResults;
        var tracks = _folderFilteredLibrary.AllTracks;
        var dispatcher = Application.Current.Dispatcher;

        _qualityCts?.Dispose();
        _qualityCts = new CancellationTokenSource();
        QualityProgress = default;
        IsCheckingQuality = true;

        var progress = new Progress<QualityScanProgress>(p =>
        {
            QualityProgress = p;
            StatusText = $"Checking audio quality… {p.Done:N0} of {p.Total:N0} tracks"
                + (p.Flagged > 0 ? $" · {p.Flagged:N0} found" : "");
        });

        try
        {
            _qualityScan = QualityScanner.RunAsync(tracks, cache, progress, _qualityCts.Token,
                save: () =>
                {
                    cache.Save(QualityCachePath);
                    dispatcher.BeginInvoke(() => QualityResultsChanged?.Invoke(this, EventArgs.Empty));
                });

            // Kept, so closing the app can wait for the last save.
            var summary = await _qualityScan;
            StatusText = DescribeQualityCheck(summary);
        }
        catch (Exception ex)
        {
            ReportProblem($"Quality check failed: {ex.Message}");
        }
        finally
        {
            IsCheckingQuality = false;
            QualityResultsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private static string DescribeQualityCheck(QualityScanSummary s)
    {
        var found = s.Flagged == 1 ? "1 flagged" : $"{s.Flagged:N0} flagged";
        var message = s.Cancelled
            ? $"Quality check stopped after {s.Checked:N0} tracks · {found} · it carries on from there next time"
            : $"Quality check done: {s.Checked:N0} tracks checked · {found} · see Statistics";

        if (s.Missing > 0)
            message += $" · {s.Missing:N0} not found (is the drive connected?)";

        return message;
    }

    /// <summary>What clicking a Statistics row does: filters the library to that row's songs.</summary>
    public void ApplyStatisticsChoice(BarRow row)
    {
        if (row.Filter is { } filter)
            LibraryFilter = filter;
    }

    /// <summary>
    /// "Saved tags for 12 track(s). · 58 left: Missing Year" - while a filter is
    /// on, a save reports how much of it remains, since fixing it is usually why
    /// the filter is on.
    /// </summary>
    private string WithFilterProgress(string message) =>
        LibraryFilter is { } filter
            ? $"{message} · {_filteredTrackCount:N0} left: {filter.Description}"
            : message;

    // ----------------------------------------------------------- tag editing

    /// <summary>
    /// The rows selected in the track grid, kept in step by the window - a
    /// DataGrid's SelectedItems cannot be bound. "Edit Tags…" edits all of them
    /// when the row it was opened on is one of several selected.
    /// </summary>
    public IReadOnlyList<Track> SelectedTracks
    {
        get;
        set
        {
            field = value;
            QueueTrackEditorSync();
        }
    } = [];

    [RelayCommand]
    private void EditTrackTags(Track? track)
    {
        if (track is null || Application.Current.MainWindow is not { } owner)
            return;

        if (SelectedTracks.Count > 1 && SelectedTracks.Contains(track))
        {
            EditSelectedTracksTags(SelectedTracks.ToList(), owner);
            return;
        }

        // Not modal: the window stays open and follows the Songs table
        // (MainViewModel.TrackEditor.cs).
        ShowTrackEditor(track, owner);
    }

    /// <summary>
    /// Opens a spectrogram and quality opinion for one track. Not modal, so
    /// several can be open to compare; each reads its file on its own.
    /// </summary>
    [RelayCommand]
    private void AnalyzeTrack(Track? track)
    {
        if (track is null || Application.Current.MainWindow is not { } owner)
            return;

        // Done at startup already; the decoders it loads are what the analysis reads with.
        _runtime.Initialise();

        new AnalysisWindow(new AnalysisViewModel(track, this), owner).Show();
    }

    /// <summary>
    /// Asks Genius; kept for the whole run, so a song opened again is instant.
    /// ThemeLab swaps in one over a made-up Genius.
    /// </summary>
    public GeniusLookup Genius { get; set; } = new(new GeniusClient());

    /// <summary>
    /// Asks YouTube for the comments on the video Genius links (2026-12-14); kept for
    /// the whole run. ThemeLab swaps in one over a made-up YouTube.
    /// </summary>
    public YouTubeLookup YouTube { get; set; } = new(new YouTubeClient());

    private GeniusWindow? _geniusWindow;

    /// <summary>
    /// What Genius has on one song (right-click → Genius…, Ctrl+G). Not modal,
    /// and only one at a time: with the window open, another song switches it
    /// (the user's call, 2026-11-04).
    /// </summary>
    [RelayCommand]
    private void ShowGenius(Track? track)
    {
        if (track is null || Application.Current.MainWindow is not { } owner)
            return;

        if (_geniusWindow is not { } window)
        {
            var model = new GeniusViewModel(Genius, t => _artService.GetTrackArtAsync(t, AlbumHeaderArtWidth),
                YouTube, () => _settings.YouTubeApiKey);
            window = _geniusWindow = new GeniusWindow(model, owner, EditYouTubeKey);
            window.Closed += (_, _) => _geniusWindow = null;
            window.Show();
        }
        else
        {
            if (window.WindowState == WindowState.Minimized)
                window.WindowState = WindowState.Normal;
            window.Activate();
        }

        _ = window.ShowSong(track);
    }

    /// <summary>
    /// Asks LRCLIB when a song's own files have no lyrics; kept for the whole run.
    /// ThemeLab swaps in one over a made-up LRCLIB.
    /// </summary>
    public OnlineLyrics OnlineLyrics { get; set; } = new(new LrcLibClient());

    private LyricsWindow? _lyricsWindow;

    /// <summary>
    /// One song's lyrics (right-click → Lyrics…, Ctrl+K; the user's request,
    /// 2026-11-30). Not modal, one at a time, as Genius: with the window open,
    /// another song switches it.
    /// </summary>
    [RelayCommand]
    private void ShowLyrics(Track? track)
    {
        if (track is null || Application.Current.MainWindow is not { } owner)
            return;

        if (_lyricsWindow is not { } window)
        {
            var model = new LyricsViewModel(OnlineLyrics, t => _artService.GetTrackArtAsync(t, AlbumHeaderArtWidth));
            window = _lyricsWindow = new LyricsWindow(model, owner, this, () => _engine.Heard, PlayLyricAt);
            window.Closed += (_, _) => _lyricsWindow = null;
            window.Show();
        }
        else
        {
            if (window.WindowState == WindowState.Minimized)
                window.WindowState = WindowState.Normal;
            window.Activate();
        }

        _ = window.ShowSong(track);
    }

    /// <summary>
    /// A click on a timed lyric line: the song from that line. A seek when it is the
    /// song loaded, playing or paused; otherwise it starts as a double-click would
    /// (with the shown list after it) and then jumps (the user's call, 2026-11-30).
    /// </summary>
    private void PlayLyricAt(Track track, TimeSpan at)
    {
        static bool Same(Track? a, Track b) =>
            a is not null && string.Equals(a.FilePath, b.FilePath, StringComparison.OrdinalIgnoreCase);

        if (!Same(_engine.CurrentTrack, track))
        {
            var shown = Tracks.FirstOrDefault(t => Same(t, track)) ?? track;
            PlayTrack(shown);
            if (!Same(_engine.CurrentTrack, track))
                return;
        }

        _engine.Seek(at);
    }

    /// <summary>
    /// Shows one track's file in Windows Explorer, selected in its folder; the
    /// nearest folder still there if the file has moved.
    /// </summary>
    [RelayCommand]
    private void OpenInExplorer(Track? track)
    {
        if (track is null)
            return;

        if (ExplorerTarget.ArgumentsFor(track.FilePath) is not { } arguments)
        {
            ReportProblem($"Can't open {track.FilePath}: the drive isn't connected.");
            return;
        }

        try
        {
            System.Diagnostics.Process.Start("explorer.exe", arguments);
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            ReportProblem($"Couldn't open Windows Explorer: {ex.Message}");
        }
    }

    [RelayCommand]
    private void EditAlbumTags(AlbumItemViewModel? item)
    {
        if (item is null || Application.Current.MainWindow is not { } owner)
            return;

        // Always the whole album, never the part a search or Statistics filter
        // shows: its fields are album-wide, and writing them to some tracks splits
        // the album. A filtered album once had "of 9" written over 13 tracks.
        // Editing just the shown tracks is a grid selection plus Edit Tags.
        var album = _folderFilteredLibrary.WholeAlbumOf(item.Album);

        // Not modal: the window stays open and follows the Albums list
        // (MainViewModel.AlbumEditor.cs).
        ShowAlbumEditor(album, owner);
    }

    /// <summary>
    /// Leaves an album's tag window behind, saved or not. "Save Embedded Art"
    /// writes its files at once, so this runs without a save too.
    /// <para>
    /// Its callers don't wait on it, so nothing may escape: an error is named in
    /// the status bar. Until session 69 one stopped the save without a word.
    /// </para>
    /// </summary>
    private async Task FinishAlbumDialogAsync(Album album, TagEditViewModel editVm, bool saved,
        bool followTracks = false)
    {
        try
        {
            await editVm.ArtExtraction;

            if (editVm.SavedCovers.Count > 0)
                await AdoptFolderCoversAsync(album, editVm.SavedCovers);

            // Save works from the album's tracks as they are now. Covers adopted just
            // above, or a save or rescan while the window was open, would otherwise
            // be written back over with the copies the window was opened with.
            album = _folderFilteredLibrary.WholeAlbumOf(album);

            if (saved)
                await ApplyAlbumEditAsync(album, editVm.BuildAlbumEdit(), editVm.PickedArtPayload(), followTracks);
        }
        catch (Exception ex)
        {
            ReportProblem($"Couldn't save the tags for {album.Title}: {ex.Message}");
        }
    }

    /// <summary>
    /// Records the cover.jpg files "Save Embedded Art" wrote (or found already
    /// there) as the folder art of the tracks beside them, as a rescan would, and
    /// drops the album's cached pictures so a track with no embedded art shows it.
    /// The audio files are untouched, so nothing needs re-reading.
    /// </summary>
    private async Task AdoptFolderCoversAsync(Album album, IReadOnlyDictionary<string, string> coverByDirectory)
    {
        var updated = new Dictionary<string, Track>(StringComparer.OrdinalIgnoreCase);
        foreach (var track in album.Tracks)
        {
            var directory = Path.GetDirectoryName(track.FilePath) ?? "";
            if (coverByDirectory.TryGetValue(directory, out var cover)
                && !string.Equals(track.FolderArtPath, cover, StringComparison.OrdinalIgnoreCase))
                updated[track.FilePath] = track.WithFolderArt(cover);
        }

        InvalidateAlbumArt(album);
        if (updated.Count == 0)
            return;

        ReplaceTracksInLibrary(updated);
        await PersistLibraryAsync();
    }

    /// <summary>
    /// The rows selected in the Artists and Albums lists, kept in step by the
    /// window as <see cref="SelectedTracks"/> is. Their first is
    /// <see cref="SelectedArtist"/> / <see cref="SelectedAlbum"/>, which is what
    /// the panels to the right show.
    /// </summary>
    public IReadOnlyList<ArtistGroup> SelectedArtists { get; set; } = [];
    public IReadOnlyList<AlbumItemViewModel> SelectedAlbums { get; set; } = [];

    /// <summary>
    /// An artist row's "Edit Artist Tags…": every track of that artist, or of
    /// every selected artist when it is one of several. The tracks' own fields
    /// are kept unless changed, as for songs picked in the grid.
    /// </summary>
    [RelayCommand]
    private void EditArtistTags(ArtistGroup? artist)
    {
        if (artist is null || Application.Current.MainWindow is not { } owner)
            return;

        var selection = ArtistsSelection(artist);
        EditSelectedTracksTags(selection.Tracks, owner, selection.Description, followTracks: true);
    }

    /// <summary>The tracks "Edit Artist Tags…" on <paramref name="artist"/>'s row edits.</summary>
    private TagSelection ArtistsSelection(ArtistGroup artist)
    {
        IReadOnlyList<ArtistGroup> picked = SelectedArtists.Count > 1 && SelectedArtists.Contains(artist)
            ? SelectedArtists.ToList()
            : [artist];
        return TagSelection.ForArtists(_folderFilteredLibrary, picked);
    }

    /// <summary>
    /// The tracks "Edit Album Tags…" on <paramref name="item"/>'s row edits when
    /// it is one of several selected albums; null for the one-album dialog.
    /// </summary>
    private TagSelection? AlbumsSelection(AlbumItemViewModel item) =>
        SelectedAlbums.Count > 1 && SelectedAlbums.Contains(item)
            ? TagSelection.ForAlbums(_folderFilteredLibrary, SelectedAlbums.Select(a => a.Album).ToList())
            : null;

    /// <summary>
    /// An album row's "Edit Album Tags…": the album dialog for one album, or
    /// the several-tracks dialog over every selected album when the row is one
    /// of several. A right-click on the header art always edits just its own album.
    /// </summary>
    [RelayCommand]
    private void EditSelectedAlbumsTags(AlbumItemViewModel? item)
    {
        if (item is null || Application.Current.MainWindow is not { } owner)
            return;

        if (AlbumsSelection(item) is not { } selection)
        {
            EditAlbumTags(item);
            return;
        }

        EditSelectedTracksTags(selection.Tracks, owner, selection.Description, followTracks: true);
    }

    private void EditSelectedTracksTags(IReadOnlyList<Track> tracks, Window owner,
        string? scope = null, bool followTracks = false)
    {
        var editVm = new TagEditViewModel(tracks, scope);
        var window = new TagEditWindow(editVm, owner);

        if (window.ShowDialog() != true)
            return;

        _ = SaveSelectedTracksAsync();

        // Not waited on, so nothing may escape: an error is named in the status bar.
        async Task SaveSelectedTracksAsync()
        {
            try
            {
                await ApplySelectedTracksEditAsync(tracks, editVm.BuildTracksEdit(), followTracks);
            }
            catch (Exception ex)
            {
                ReportProblem($"Couldn't save the tags for {tracks.Count} track(s): {ex.Message}");
            }
        }
    }

    /// <summary>
    /// As <see cref="ApplyAlbumEditAsync"/>, less the art: every successful write
    /// is kept, and the failures are named. With <paramref name="followTracks"/>,
    /// a save that renames the selected artist or album selects wherever the
    /// tracks went (<see cref="FollowEditedTracks"/>).
    /// </summary>
    private async Task ApplySelectedTracksEditAsync(IReadOnlyList<Track> tracks, TracksTagEdit edit,
        bool followTracks = false)
    {
        using var writing = BeginWrite();
        StatusText = $"Saving tags for {tracks.Count} track(s)…";

        var (updated, failed) = await Task.Run(() =>
        {
            var okTracks = new List<Track>();
            var badTracks = new List<(string FileName, string Error)>();

            foreach (var track in tracks)
            {
                var writeResult = TagWriter.WriteSelectedTrackTags(track, edit, _engine);
                if (writeResult.Success)
                    okTracks.Add(writeResult.UpdatedTrack!);
                else
                    badTracks.Add((Path.GetFileName(track.FilePath), writeResult.ErrorMessage ?? "unknown error"));
            }

            return (okTracks, badTracks);
        });

        if (updated.Count > 0)
        {
            var artistBefore = SelectedArtist?.Name;
            var albumBefore = SelectedAlbum?.Album.Title;

            ReplaceTracksInLibrary(updated.ToDictionary(t => t.FilePath, StringComparer.OrdinalIgnoreCase));

            if (followTracks)
                FollowEditedTracks(updated[0], artistBefore, albumBefore);

            await PersistLibraryAsync();
        }

        if (failed.Count == 0)
            StatusText = WithFilterProgress($"Saved tags for {updated.Count} track(s).");
        else
            ReportProblem($"Saved tags for {updated.Count} of {tracks.Count} track(s) - " +
                          $"{failed.Count} failed ({string.Join(", ", failed.Select(f => f.FileName))}: {failed[0].Error}).");
    }

    /// <summary>
    /// After an edit from the Artists or Albums list. The rebuild keeps the
    /// selection by name, so renaming the selected artist or album (the point
    /// of merging them) would drop it back to the top of the list. Then this
    /// selects the artist and album <paramref name="first"/>, the first edited
    /// track, now files under. A selection that survived is left alone, and so
    /// is one a search now hides.
    /// </summary>
    private void FollowEditedTracks(Track first, string? artistBefore, string? albumBefore)
    {
        var artistKept = artistBefore is not null && SelectedArtist is { } artist
                         && SortRules.NameComparer.Equals(artist.Name, artistBefore);
        var albumKept = albumBefore is not null && SelectedAlbum is { } album
                        && SortRules.NameComparer.Equals(album.Album.Title, albumBefore);
        if (!(artistKept && albumKept))
            SelectWhereTrackFiles(first);
    }

    /// <summary>Selects the artist and album <paramref name="track"/> files under, when the lists show them.</summary>
    private void SelectWhereTrackFiles(Track track)
    {
        if (Artists.FirstOrDefault(a => SortRules.NameComparer.Equals(a.Name, track.GroupingArtist)) is not { } target)
            return;

        SelectedArtist = target;
        if (Albums.FirstOrDefault(a => SortRules.NameComparer.Equals(a.Album.Title, track.Album)) is { } targetAlbum)
            SelectedAlbum = targetAlbum;
    }

    /// <param name="art">
    /// A new cover for this one file, from the song window: it becomes the file's
    /// only picture. The folder's cover file and the album's other songs are left
    /// as they are (2026-12-08).
    /// </param>
    private async Task ApplyTrackEditAsync(Track track, TrackTagEdit edit, ArtPayload? art = null)
    {
        // The song window may have been open across a grid edit or a rescan; the
        // library's copy carries anything (the folder art path) the edit doesn't set.
        track = LibraryCopyOf(track);
        using var writing = BeginWrite();
        StatusText = "Saving tags…";

        var result = await Task.Run(() =>
        {
            var written = TagWriter.WriteTrackTags(track, edit, art, folderArtPath: track.FolderArtPath, _engine);

            // As the album save: recorded, so the Extra covers row needn't read it again.
            if (art is not null && written.Success && CoverCleaner.Survey(track.FilePath) is { } finding)
            {
                CoverResults.Set(written.UpdatedTrack!, finding);
                CoverResults.Save(CoverCachePath);
            }

            return written;
        });

        if (!result.Success)
        {
            ReportProblem($"Couldn't save tags for {Path.GetFileName(track.FilePath)}: {result.ErrorMessage}");
            return;
        }

        // Its album's pictures too: the album's own is read from its first tracks.
        if (art is not null)
        {
            foreach (var album in _library.Artists.SelectMany(a => a.Albums)
                         .Where(a => a.Tracks.Any(t => SamePath(t.FilePath, track.FilePath))))
                InvalidateAlbumArt(album);
        }

        ReplaceTracksInLibrary(new Dictionary<string, Track>(StringComparer.OrdinalIgnoreCase)
        {
            [track.FilePath] = result.UpdatedTrack!,
        });

        StatusText = WithFilterProgress($"Saved tags for {result.UpdatedTrack!.DisplayTitle}.");
        if (result.CoverWarning is { } warning)
            StatusText += $"  It kept an older cover copy, left as saved ({warning}).";
        await PersistLibraryAsync();
    }

    /// <summary>
    /// 9 of 11 tracks succeeding is not a failure - every successful write is
    /// folded into the library and persisted regardless of how many others failed,
    /// and the failures are named individually rather than reported as one opaque
    /// "batch failed" message.
    /// </summary>
    private async Task ApplyAlbumEditAsync(Album album, AlbumTagEdit edit, ArtPayload? art, bool followTracks = false)
    {
        using var writing = BeginWrite();
        StatusText = $"Saving tags for {album.Tracks.Count} track(s)…";

        var folderArtByDirectory = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var folderArtFailed = false;
        var folderArtWarning = (string?)null;
        var sharedFolders = new List<string>();

        if (art is not null)
        {
            foreach (var directory in AlbumDirectories(album))
            {
                if (FolderArtTargets.HoldsOtherAlbums(album, directory, _library.AllTracks))
                {
                    sharedFolders.Add(directory);
                    continue;
                }

                var existing = ExistingCoverIn(album, directory);
                var folderResult = TagWriter.WriteFolderArt(directory, art, existing, RecycleBin.Send);
                folderArtByDirectory[directory] = folderResult.Success ? folderResult.FolderArtPath : existing;
                folderArtFailed |= !folderResult.Success;
                folderArtWarning ??= folderResult.Warning;
            }
        }

        var coverWarnings = new List<(string FileName, string Warning)>();
        var (updated, failed) = await Task.Run(() =>
        {
            var okTracks = new List<Track>();
            var badTracks = new List<(string FileName, string Error)>();

            foreach (var track in album.Tracks)
            {
                var directory = Path.GetDirectoryName(track.FilePath) ?? "";
                var folderArtPath = art is not null && folderArtByDirectory.TryGetValue(directory, out var mapped)
                    ? mapped
                    : track.FolderArtPath;

                var writeResult = TagWriter.WriteAlbumTrackTags(track, edit, art, folderArtPath, _engine);
                if (writeResult.Success)
                    okTracks.Add(writeResult.UpdatedTrack!);
                else
                    badTracks.Add((Path.GetFileName(track.FilePath), writeResult.ErrorMessage ?? "unknown error"));
                if (writeResult.CoverWarning is { } warning)
                    coverWarnings.Add((Path.GetFileName(track.FilePath), warning));
            }

            // A new cover leaves each song with that one picture; recorded, so the
            // Extra covers row needn't read them again.
            if (art is not null && okTracks.Count > 0)
            {
                foreach (var track in okTracks)
                {
                    if (CoverCleaner.Survey(track.FilePath) is { } finding)
                        CoverResults.Set(track, finding);
                }
                CoverResults.Save(CoverCachePath);
            }

            return (okTracks, badTracks);
        });

        // Bust the art cache even on partial failure - the tracks that DID write
        // still need their stale thumbnail/header/Now-Playing entries dropped.
        if (art is not null)
            InvalidateAlbumArt(album);

        if (updated.Count > 0)
        {
            var artistBefore = SelectedArtist?.Name;
            var albumBefore = SelectedAlbum?.Album.Title;

            ReplaceTracksInLibrary(updated.ToDictionary(t => t.FilePath, StringComparer.OrdinalIgnoreCase));

            // The album tag window's own Save: a rename moves the lists with it,
            // or they would land elsewhere and take the open window along.
            if (followTracks)
                FollowEditedTracks(updated[0], artistBefore, albumBefore);

            await PersistLibraryAsync();
        }

        StatusText = failed.Count == 0
            ? WithFilterProgress($"Saved tags for {updated.Count} track(s).")
            : $"Saved tags for {updated.Count} of {album.Tracks.Count} track(s) - " +
              $"{failed.Count} failed ({string.Join(", ", failed.Select(f => f.FileName))}: {failed[0].Error}).";

        if (folderArtFailed)
            StatusText += "  Folder cover file couldn't be updated.";
        else if (folderArtWarning is not null)
            StatusText += $"  Folder cover file updated, but {folderArtWarning}.";

        if (sharedFolders.Count > 0)
        {
            var more = sharedFolders.Count > 1 ? $" (and {sharedFolders.Count - 1} more)" : "";
            StatusText += $"  No folder cover file in {Path.GetFileName(sharedFolders[0])}{more}: other albums' songs are there too.";
        }

        if (coverWarnings.Count > 0)
            StatusText += $"  {Songs(coverWarnings.Count)} kept an older cover copy, left as saved "
                + $"({coverWarnings[0].FileName}: {coverWarnings[0].Warning}).";

        // Built in steps, each of which clears the mark: set it once the line is whole.
        if (failed.Count > 0 || folderArtFailed)
            MarkStatusAsProblem();
    }


    private void ReplaceTracksInLibrary(IReadOnlyDictionary<string, Track> updatedByPath)
    {
        var newAll = _library.AllTracks
            .Select(t => updatedByPath.TryGetValue(t.FilePath, out var updated) ? updated : t)
            .ToList();

        ApplyLibrary(LibraryScanner.Build(newAll), keepSelection: true);

        // A scan running now started from the library before this, and its result
        // would put the old copies back; it takes these instead when it lands.
        if (IsScanning)
        {
            foreach (var (path, track) in updatedByPath)
                _editedDuringScan[path] = track;
        }

        // The now-playing note and the window title compare by reference, so
        // they would lose the playing track once its old copy left the library.
        // The listen recorder holds its own copy, which would record the old tags.
        if (NowPlaying is { } playing && updatedByPath.TryGetValue(playing.FilePath, out var renamed))
        {
            NowPlaying = renamed;
            _recorder.TrackRetagged(renamed);
        }
    }

    /// <summary>
    /// The library's current copy of a track, matched by path, or the track itself
    /// when the library no longer holds it (a rescan dropped it).
    /// </summary>
    private Track LibraryCopyOf(Track track) =>
        _library.AllTracks.FirstOrDefault(t =>
            string.Equals(t.FilePath, track.FilePath, StringComparison.OrdinalIgnoreCase)) ?? track;

    /// <summary>
    /// Saves one cell edited in place in the track grid. Unchanged text writes
    /// nothing; text the field cannot take is reported and not saved.
    /// </summary>
    public async Task ApplyInlineEditAsync(Track track, InlineField field, string text)
    {
        var (edit, error) = InlineTagEdit.Build(track, field, text);
        if (error is not null)
        {
            ReportProblem($"Not saved: {error}");
            return;
        }

        if (edit is null)
            return;

        using var writing = BeginWrite();

        // One at a time: two quick edits to the same row would otherwise both
        // start from the copy the grid held, and the second would put the
        // first's field back in memory (the file itself would be right).
        await _inlineSave.WaitAsync();
        try
        {
            var current = LibraryCopyOf(track);

            StatusText = "Saving tags…";

            var result = await Task.Run(() => TagWriter.WriteSelectedTrackTags(current, edit, _engine));

            if (!result.Success)
            {
                ReportProblem($"Couldn't save tags for {Path.GetFileName(track.FilePath)}: {result.ErrorMessage}");
                return;
            }

            ReplaceTracksInLibrary(new Dictionary<string, Track>(StringComparer.OrdinalIgnoreCase)
            {
                [track.FilePath] = result.UpdatedTrack!,
            });

            StatusText = WithFilterProgress($"Saved tags for {result.UpdatedTrack!.DisplayTitle}.");
            await PersistLibraryAsync();
        }
        finally
        {
            _inlineSave.Release();
        }
    }

    private readonly SemaphoreSlim _inlineSave = new(1, 1);

    /// <summary>Songs saved while a scan runs, by path: see <see cref="EditsDuringScan"/>.</summary>
    private readonly Dictionary<string, Track> _editedDuringScan = new(StringComparer.OrdinalIgnoreCase);

    private async Task PersistLibraryAsync()
    {
        // A tag edit made while an older cache is still being re-read must not
        // mark it current; the re-read saves the new version when it finishes.
        _cache = LibraryCache.From(MusicFolders, _library.AllTracks, _cache?.Version ?? LibraryCache.CurrentVersion);
        await SaveCacheAsync();
    }

    /// <summary>
    /// Writes library.json, unless settings.json couldn't be read this session:
    /// the music folders may then be defaults, and a cache of those would drop
    /// every track the real folders hold.
    /// </summary>
    private async Task SaveCacheAsync()
    {
        if (_cache is not { } cache || _settings.IsReadOnly)
            return;

        await Task.Run(() => cache.Save(), CancellationToken.None);
    }

    private static IEnumerable<string> AlbumDirectories(Album album) =>
        album.Tracks
            .Select(t => Path.GetDirectoryName(t.FilePath))
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The cover file already sitting in one of an album's directories - not just
    /// <see cref="Album.FolderArtPath"/>, which is only the first one found across
    /// the whole album and may belong to a different directory than this one for a
    /// multi-folder album (a multi-disc set kept as "Disc 1/", "Disc 2/" and the like).
    /// </summary>
    private static string? ExistingCoverIn(Album album, string directory)
    {
        if (album.FolderArtPath is not null &&
            string.Equals(Path.GetDirectoryName(album.FolderArtPath), directory, StringComparison.OrdinalIgnoreCase))
            return album.FolderArtPath;

        var trackInDirectory = album.Tracks.FirstOrDefault(t =>
            string.Equals(Path.GetDirectoryName(t.FilePath), directory, StringComparison.OrdinalIgnoreCase));

        return trackInDirectory is null ? null : TagReader.FindFolderArt(trackInDirectory.FilePath);
    }

    // -------------------------------------------------------------- playback

    /// <summary>
    /// Plays a track with the rest of its album queued behind it - which is what
    /// makes gapless matter, since album transitions are where the gaps show.
    /// </summary>
    [RelayCommand]
    private void PlayTrack(Track? track)
    {
        if (track is null)
            return;

        var queue = Tracks.ToList();
        var index = queue.IndexOf(track);
        if (index < 0)
        {
            queue = [track];
            index = 0;
        }

        if (!_engine.Play(queue, index))
            ReportProblem(DescribePlayFailure(track));
    }

    [RelayCommand]
    private void PlayAlbum(AlbumItemViewModel? album)
    {
        if (album is null)
            return;

        // Both populate Tracks synchronously.
        if (ShowsRecentAlbums && RecentAlbums.Contains(album))
            SelectedRecentAlbum = album;
        else
            SelectedAlbum = album;

        PlayTrack(Tracks.FirstOrDefault());
    }

    /// <summary>
    /// The Artists header's shuffle button (session 80, the user's request): every
    /// song in the ticked folders, from a random one, with Shuffle turned on. A
    /// search or a Statistics filter doesn't narrow it; the lists stay where they are.
    /// </summary>
    [RelayCommand]
    private void ShuffleLibrary() => PlayShuffled(_folderFilteredLibrary.AllTracks);

    /// <summary>
    /// The Albums header's shuffle button (session 80, the user's request): every
    /// song of the selected artist, or of every selected artist, from a random one,
    /// with Shuffle turned on.
    /// </summary>
    [RelayCommand]
    private void ShuffleArtist()
    {
        IReadOnlyList<ArtistGroup> picked = SelectedArtists.Count > 0 ? SelectedArtists
            : SelectedArtist is { } artist ? [artist]
            : [];
        PlayShuffled(ShufflePlay.ArtistsQueue(picked));
    }

    private void PlayShuffled(IReadOnlyList<Track> queue)
    {
        if (ShufflePlay.StartIndex(queue.Count, Random.Shared) is not { } index)
            return;

        // On before the queue is handed over, so its order is shuffled from the
        // start with the random song pinned first.
        IsShuffle = true;
        if (!_engine.Play(queue, index))
            ReportProblem(DescribePlayFailure(queue[index]));
    }

    [RelayCommand]
    private void PlayArtist(ArtistGroup? artist)
    {
        if (artist is null)
            return;

        SelectedArtist = artist;   // populates Albums, which sets SelectedAlbum to the first
        PlayTrack(Tracks.FirstOrDefault());
    }

    [RelayCommand]
    private void TogglePlay()
    {
        if (_engine.State == PlaybackState.Stopped)
        {
            if (PlayRestoredTrack())
                return;

            PlayTrack(Tracks.FirstOrDefault());
            return;
        }

        _engine.TogglePause();
    }

    [RelayCommand]
    private void Next() => _engine.Next();

    [RelayCommand]
    private void Previous() => _engine.Previous();

    /// <summary>
    /// Shuffle plays the queue in a random order. Turning it on leaves the current
    /// track playing and shuffles what follows; turning it off puts the queue back
    /// in album order. The engine owns that logic - this just persists the choice.
    /// </summary>
    public bool IsShuffle
    {
        get => _settings.Shuffle;
        set
        {
            if (_settings.Shuffle == value)
                return;

            _settings.Shuffle = value;
            _settings.Save();
            _engine.Shuffle = value;

            OnPropertyChanged();
        }
    }

    /// <summary>
    /// The Artists list's order: A-Z, most recently added first, or largest first.
    /// Clicking the pane header moves to the next and starts again at the top of
    /// the new order, as startup does. Keeping the selection would scroll to
    /// wherever the old artist landed, which is usually just the first A-Z artist
    /// the app opened on. For this session only: the app always opens A-Z, at the
    /// user's request.
    /// </summary>
    public ArtistOrder ArtistOrder
    {
        get => _artistOrder;
        set
        {
            if (_artistOrder == value)
                return;

            _artistOrder = value;

            OnPropertyChanged();
            OnPropertyChanged(nameof(ArtistsByRecent));
            OnPropertyChanged(nameof(ArtistsBySize));
            ApplyToView(keepSelection: false);
        }
    }

    private ArtistOrder _artistOrder;

    /// <summary>The header shows ARTISTS · RECENT.</summary>
    public bool ArtistsByRecent => ArtistOrder == ArtistOrder.Recent;

    /// <summary>The header shows ARTISTS · SIZE.</summary>
    public bool ArtistsBySize => ArtistOrder == ArtistOrder.Size;

    [RelayCommand]
    private void ToggleArtistSort() => ArtistOrder = SortRules.Next(ArtistOrder);

    /// <summary>Where the window was when it last closed, if it has been closed before.</summary>
    public WindowBounds? SavedWindowBounds => _settings.Window;

    public void SaveWindowBounds(WindowBounds bounds)
    {
        _settings.Window = bounds;
        _settings.Save();
    }

    /// <summary>The engine, for the visualizer's tap and feed.</summary>
    internal AudioEngine Engine => _engine;

    /// <summary>Where the visualizer window was when it last closed, if it has been opened before.</summary>
    public WindowBounds? SavedVisualizerBounds => _settings.VisualizerWindow;

    public void SaveVisualizerBounds(WindowBounds bounds)
    {
        _settings.VisualizerWindow = bounds;
        _settings.Save();
    }

    /// <summary>How hard the beat hits in the visualizer, 1 to 10, saved when it changes.</summary>
    public int VisualizerIntensity
    {
        get => _settings.VisualizerIntensity;
        set
        {
            if (_settings.VisualizerIntensity == value)
                return;
            _settings.VisualizerIntensity = value;
            _settings.Save();
        }
    }

    /// <summary>The visualizer's timing nudge in ms for Bit-Perfect or shared output (above 0: the picture later).</summary>
    public int VisualizerDelayMs(bool bitPerfect) =>
        bitPerfect ? _settings.VisualizerDelayBitPerfectMs : _settings.VisualizerDelayMs;

    /// <summary>Sets one mode's nudge, saved when it changes; returns it as kept (within ±90 ms).</summary>
    public int SetVisualizerDelayMs(bool bitPerfect, int milliseconds)
    {
        if (VisualizerDelayMs(bitPerfect) != milliseconds)
        {
            if (bitPerfect)
                _settings.VisualizerDelayBitPerfectMs = milliseconds;
            else
                _settings.VisualizerDelayMs = milliseconds;
            _settings.Save();
        }
        return VisualizerDelayMs(bitPerfect);
    }

    /// <summary>
    /// Off, All or One. A three-way cycle rather than a checkbox, which is what
    /// the single button in the transport row can express.
    /// </summary>
    public RepeatMode Repeat
    {
        get => _settings.Repeat;
        private set
        {
            if (_settings.Repeat == value)
                return;

            _settings.Repeat = value;
            _settings.Save();
            _engine.Repeat = value;

            OnPropertyChanged();
            OnPropertyChanged(nameof(IsRepeatAll));
            OnPropertyChanged(nameof(IsRepeatOne));
        }
    }

    /// <summary>
    /// These two drive the glyph swap in the transport button. Off needs no flag
    /// of its own: it is the button's default state.
    /// </summary>
    public bool IsRepeatAll => Repeat == RepeatMode.All;

    public bool IsRepeatOne => Repeat == RepeatMode.One;

    [RelayCommand]
    private void ToggleShuffle() => IsShuffle = !IsShuffle;

    [RelayCommand]
    private void CycleRepeat() => Repeat = Repeat switch
    {
        RepeatMode.Off => RepeatMode.All,
        RepeatMode.All => RepeatMode.One,
        _ => RepeatMode.Off,
    };

    [RelayCommand]
    private void Stop() => _engine.Stop();

    /// <summary>Called when the user lets go of the seek bar.</summary>
    public void CommitSeek()
    {
        if (_pendingSeek is not { } seconds)
            return;

        _pendingSeek = null;
        _engine.Seek(TimeSpan.FromSeconds(seconds));
    }

    // ---------------------------------------------------------- engine events

    private void OnEngineTrackChanged(object? sender, Track engineTrack)
    {
        // The engine plays the Track objects its queue was built from. A tag save
        // since then replaced them in the library, so the engine's copy of a
        // queued track can carry the old title and artist - and, being a
        // different object, would lose the grid's now-playing note too.
        var track = LibraryCopyOf(engineTrack);

        _restoredQueue = null;
        _shownEngineTrack = engineTrack;
        NowPlaying = track;
        RememberLastPlayed(track);

        DurationSeconds = track.Duration.TotalSeconds > 0
            ? track.Duration.TotalSeconds
            : _engine.Duration.TotalSeconds;
        DurationDisplay = Display.Time(TimeSpan.FromSeconds(DurationSeconds));

        // The output chain is opened lazily on the first Play, and reopened
        // whenever an exclusive-mode track arrives at a new sample rate - so the
        // description is only accurate once a track is actually running.
        RefreshOutputState();

        _recorder.TrackStarted(track, TimeSpan.FromSeconds(DurationSeconds));

        _ = LoadNowPlayingArtAsync(track);
    }

    /// <summary>
    /// Drops an album's cached pictures after its cover changed, and reloads the
    /// now-playing picture when the playing track is on it: that picture is
    /// otherwise only loaded when a track starts. Yields first, so the reload sees
    /// the saved tracks the caller swaps in before its next await.
    /// </summary>
    private void InvalidateAlbumArt(Album album)
    {
        _artService.InvalidateAlbum(album);

        if (NowPlaying is { } playing
            && album.Tracks.Any(t => string.Equals(t.FilePath, playing.FilePath, StringComparison.OrdinalIgnoreCase)))
            _ = ReloadNowPlayingArtAsync(playing.FilePath);
    }

    private async Task ReloadNowPlayingArtAsync(string path)
    {
        await Task.Yield();

        if (NowPlaying is { } current && string.Equals(current.FilePath, path, StringComparison.OrdinalIgnoreCase))
            await LoadNowPlayingArtAsync(current);
    }

    private async Task LoadNowPlayingArtAsync(Track track)
    {
        var art = await _artService.GetTrackArtAsync(track, NowPlayingArtWidth);
        var colour = art is null ? null : await Task.Run(() => Theming.CoverAccent.MainColorOf(art));

        if (ReferenceEquals(NowPlaying, track))
        {
            NowPlayingArt = art;
            NowPlayingCoverColor = colour;
        }
    }

    private void OnEngineStateChanged(object? sender, PlaybackState state)
    {
        IsPlaying = state == PlaybackState.Playing;
        IsOutputActive = ShouldShowOutput();

        // While music plays, the GC avoids full blocking collections of its own
        // (background ones instead), and a clean-up that waited runs once it stops.
        GCSettings.LatencyMode = IsPlaying ? GCLatencyMode.SustainedLowLatency : GCLatencyMode.Interactive;
        if (!IsPlaying && Interlocked.Exchange(ref _reclaimPending, 0) == 1)
            RunReclaim();

        if (state == PlaybackState.Playing)
            _positionTimer.Start();
        else
            _positionTimer.Stop();

        if (state == PlaybackState.Stopped)
        {
            _recorder.Stopped();

            _updatingPositionFromTimer = true;
            PositionSeconds = 0;
            _updatingPositionFromTimer = false;
        }
    }

    /// <summary>
    /// The end of the queue: back to its first song (the user's request, session
    /// 72), shown as at startup: 0:00, stopped, its cover. Play starts the queue
    /// again from there; the lists aren't moved.
    /// </summary>
    private void OnEnginePlaybackFinished(object? sender, EventArgs e)
    {
        var queue = _engine.Queue;
        if (queue.Count == 0)
        {
            NowPlaying = null;
            NowPlayingArt = null;
            NowPlayingCoverColor = null;
            return;
        }

        var first = LibraryCopyOf(queue[0]);
        RememberLastPlayed(first);
        ShowRestoredTrack(first, queue);
    }

    /// <summary>Next, Previous or the queue moving on passed over songs that wouldn't open (session 67).</summary>
    private void OnEngineTracksSkipped(object? sender, IReadOnlyList<Track> skipped) =>
        ReportProblem(skipped is [var one]
            ? $"Skipped {Path.GetFileName(one.FilePath)}: it couldn't be opened (moved, deleted or damaged)."
            : $"Skipped {skipped.Count:N0} songs that couldn't be opened (moved, deleted or damaged), from {Path.GetFileName(skipped[0].FilePath)}.");

    private void OnPositionTick(object? sender, EventArgs e)
    {
        // What the speakers are playing, not where the decoder is (~200 ms ahead).
        var heard = _engine.Heard;

        // Before the seeking check: the tracker wants the position the audio is
        // really at, whatever the slider is doing.
        if (heard.Track is not null)
            _recorder.Advance(heard.Position, heard.Track);

        if (IsSeeking)
            return;

        // Just after a skip the speakers can still be on the old track for a
        // moment; the bar waits for the new one rather than show the old spot.
        if (!ReferenceEquals(heard.Track, _shownEngineTrack))
            return;

        var duration = _engine.Duration.TotalSeconds;
        if (duration > 0 && Math.Abs(duration - DurationSeconds) > 0.5 && ReferenceEquals(heard.Track, _engine.CurrentTrack))
        {
            DurationSeconds = duration;
            DurationDisplay = Display.Time(TimeSpan.FromSeconds(duration));
        }

        _updatingPositionFromTimer = true;
        PositionSeconds = heard.Position.TotalSeconds;
        _updatingPositionFromTimer = false;
    }

    public void Dispose()
    {
        _positionTimer.Stop();
        _positionTimer.Tick -= OnPositionTick;

        _searchDebounce.Stop();
        _searchDebounce.Tick -= OnSearchDebounceTick;

        _engine.TrackChanged -= OnEngineTrackChanged;
        _engine.StateChanged -= OnEngineStateChanged;
        _engine.PlaybackFinished -= OnEnginePlaybackFinished;
        _engine.TracksSkipped -= OnEngineTracksSkipped;

        ThemeService.Switched -= OnThemeSwitched;

        StopListeningHistory();

        _scanCts?.Cancel();
        _scanCts?.Dispose();
        StopArtPrefill();

        // Each thread finishes the file it's on (well under a second), then the
        // results are saved; wait for that rather than lose the last 30 seconds.
        _qualityCts?.Cancel();
        _coverCts?.Cancel();
        _qualityScan?.Wait(TimeSpan.FromSeconds(3));
        _coverScan?.Wait(TimeSpan.FromSeconds(3));

        // Keep Best Cover finishes the song in hand (each is checked and swapped
        // in whole, so stopping mid-song can't damage it). The library is read
        // again at the next start for any song done since its last save.
        _keepCts?.Cancel();
        _pngCts?.Cancel();

        // BASS is shut down after this, so a waveform read mustn't be mid-file.
        // It stops within one 16k-sample read of being cancelled.
        _waveformCts?.Cancel();
        try
        {
            _waveformDecode.Wait(TimeSpan.FromSeconds(1));
        }
        catch (AggregateException)
        {
            // Cancelled or failed: either way it has stopped.
        }

        SaveVolumeOnly();
    }

    /// <summary>The window is closing: the music stops now, before the saves at exit.</summary>
    public void SilenceForExit() => _engine.Silence();

    /// <summary>
    /// Persists just the volume, which is the only setting not written the moment
    /// it changes.
    /// <para>
    /// Deliberately re-reads from disk first and copies one value across, rather
    /// than saving this instance's whole settings object. Writing the whole thing
    /// meant a long-running window would overwrite the music folders with the list
    /// it happened to load at startup - clobbering any change made since, whether
    /// by a second instance or from outside the app.
    /// </para>
    /// </summary>
    private void SaveVolumeOnly()
    {
        // Unreadable just now: losing the volume is better than writing defaults
        // over the music folders and the sync token.
        if (!AppSettings.TryLoadCurrent(_settings, out var onDisk))
            return;

        // With no file yet, onDisk is _settings itself, which already has the volume.
        if (ReferenceEquals(onDisk, _settings))
        {
            _settings.Save();
            return;
        }

        if (Math.Abs(onDisk.Volume - _settings.Volume) < 0.0001)
            return;

        onDisk.Volume = _settings.Volume;
        onDisk.Save();
    }
}
