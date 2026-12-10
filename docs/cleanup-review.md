# Cleanup and technical-debt review (2026-12-10)

A read-through of the whole codebase for cleanup and debt, not new features. Four
reviewers each took a slice (Core playback, the rest of Core, the WPF C#, the XAML /
tokens / tools / tests). The main claims were then re-checked against the code. Nothing
has been changed yet.

**Baseline, measured:** a clean Release build of all five projects gives one compiler
warning (CS8620, `src/AudioFool.Core/Lyrics/LocalLyrics.cs:129`, a tuple's nullability).
All 1,307 tests pass in about 1 s. The theme rules are fully kept: no hard-coded colours,
font sizes or radii in XAML, no `StaticResource` on `color.*`/`shadow.*`, the 511 token
keys match in both files with no non-colour differences, and every resource reference
resolves. There are no TODO/FIXME/HACK comments and very little dead code.

Effort: **S** about an hour, **M** about a session, **L** several sessions.

**The quick sweep, done on 2026-12-10 (session 91), installed and committed:**
- Dead code gone: `AppSettings.ScanOnStartup` (the user's call: delete) and ThemeLab's
  three settings of it, `BassRuntime.AvailableFormats` and `DsdConversionRate` (the
  `Bass.Configure` kept), `OutputChain.Channels`, `WindowPlacement.MoveTo`, the unbound
  `ScanCommand`; `BassRuntime.IsInitialised` is private. Kept: `OutputChain.Start()`'s
  bool, the test-only members, the visualizer groundwork, the unused tokens (§2: a
  token change touches both token files and the specs; not taken).
- Stale comments fixed: `AudioEngine.HoldsFile`, the `PlaybackDiagnostics` summary,
  `ApplyStatisticsChoice`, `TokenResources` (25 styles), ThemeLab's double `Dump`
  summary, `ThemeLab.csproj` → `docs/verifying.md`.
- The CS8620 warning: the build gives **0 warnings**.
- One HttpClient setup: `AudioFool.Core.AppHttp` (`Create(timeout)` and `UserAgent`),
  used by the five clients. The User-Agent now carries the running app's version,
  "AudioFool/0.14.1 (personal music player; Windows)", for all five (LRCLIB's had
  "; Windows" already). The "can't be reached" wrapping is unchanged.
- Failed saves logged: `AppSettings.Save`, `LibraryCache.Save`, `PlaylistStore.Save`
  and `CoverCache.Save` write one line to playback.log.
- The flaky tests: `<TieredCompilation>false</TieredCompilation>` in the test project,
  and `Allocations.Fewest` (warm-up, then the fewest bytes over 5 rounds) in all four
  "allocates nothing" tests. The tests now log to a temporary file
  (`TestSetup`, a module initializer), never the real playback.log.
- Verified: Release build of the solution and ThemeLab, 0 warnings; 1,310 tests pass
  three runs in a row; the four allocation tests pass 15 fresh runs in a row.

---

## 1. Real bugs found along the way (fix first)

**All three fixed on 2026-12-10, not yet committed.** The quitting latch: `Silence()`
sets `_silenced`, which `PlayCore`, `Reacquire`, `Resume` and `PrefetchAfter` check;
ThemeLab `--window quitsave` passes, and fails step 3 on the engine before the fix
(the device ran again once the save ended). The flush: `FileSwap.Replace` flushes the
copy for every caller (`TagWriter`'s own flush dropped), and the PNG converter writes
through the new `FileSwap.WriteNew`; 3 new `FileSwapTests`. The background errors:
`AudioEngine.RunLogged` logs the end-of-track and prefetch faults (the end of track
stops rather than show Playing over silence), `App` logs `UnobservedTaskException`, and
`AlbumArtService` uses one decoder catch list and turns any other load fault into a
logged "no cover", so a failure is never cached and re-thrown. 1,310 tests pass;
`--window queueend` still passes. The module Prescan below is still open.

**The suspected freeze was real, and fixed on 2026-12-10 (not yet committed).**
ThemeLab `--window gatefreeze` holds the engine's lock across a track's end: on the
engine before the fix, the real Pause, Next and Stop each froze for good, as did
`BassWasapi.Stop`, `MixerRemoveChannel` and `BassWasapi.GetData` under the lock. The
END sync now waits at most 50 ms for the lock and otherwise hands the end to the next
pull (*The END sync and the engine's lock* in `docs/architecture.md`). After the fix
every call returns in under 80 ms, Pause holds on the ended song and Resume moves on,
Next plays the next song, Stop stops; `--window splice` on two real FLACs still joins
gaplessly mid-block ("joined 164 frames into the block"); `queueend` and `quitsave`
pass. The Bit-Perfect probes, run with the user's OK, pass too: `ratechange` (waited
178 ms, 0 ms of the old track dropped), `ratechange --stopinwait 1` (stayed stopped),
`lend` and `playbackfixes` ("ALL OK").

1. **The music can come back while the app closes.** `AudioEngine.Silence()`
   (`AudioEngine.cs:993`, added in `4270b74`) stops the device but sets no flag.
   `MainWindow.OnClosing` (`MainWindow.xaml.cs:299-311`) then waits for a running tag save;
   when that save hands the playing file back, `Reacquire` (`AudioEngine.cs:499-505`)
   calls `_output.Start()` and the song plays again until `Dispose`. Only when closing
   during a save that touches the playing song. Fix: a `_quitting` latch that
   `PlayCore`, `Reacquire`, `Resume` and `PrefetchAfter` check. S. Found by reading,
   not reproduced.
2. **Cover rewrites aren't flushed to disk before they replace the song.**
   `FileSwap.Replace` (`FileSwap.cs:33`) swaps without flushing; `TagWriter` flushes its
   own copy first (`TagWriter.cs:481`), but `CoverCleaner.Clean` (`:206`) and
   `ReplaceCore` (`:273`) don't (Keep Best Cover, PNG conversion, the tidy-up after a
   cover change). `PngCoverConverter.ConvertFile` (`:134-138`) uses
   `File.WriteAllBytes` + `File.Move` instead of `FileSwap.WriteWhole`. With the library
   on a removable SSD, a pull or power cut just after could leave a damaged file. Fix:
   flush inside `FileSwap.Replace` so every caller gets it; use `WriteWhole` in the PNG
   converter. S.
3. **Errors on background work vanish.**
   - The end-of-track continuation (`AudioEngine.cs:1217`) and the prefetch (`:1443`)
     run as `Task.Run` with no catch, and the app has no `TaskScheduler.UnobservedTaskException`
     handler (`App.xaml.cs:23` covers only the UI thread). A throw leaves "Playing"
     over silence with nothing in playback.log.
   - `AlbumArtService.GetOrLoad` (`:360`) caches the decode *task*. `DecodeBytes`
     (`:421`) catches fewer exception types than `DecodeNative` (`:294`; missing
     `COMException`, `OutOfMemoryException`), so a cover that throws one of those
     stays cached as a failure, and `AlbumItemViewModel.LoadThumbnail` (`async void`,
     `:53`) re-raises it to the last-resort handler every time that row is built.
   - Other fire-and-forget calls (`_ = LoadAlbumHeaderArtAsync`, `_ = LoadNowPlayingArtAsync`,
     `_ = window.ShowSong`, `_ = ShowArtAsync`) lose their errors too.
   - Fix: one `Forget()`/`RunLogged()` helper that logs through `PlaybackDiagnostics.Note`;
     the same catch list in both decoders; never cache a failed task. S.

**Suspected, not verified (probe before changing):**
- (Confirmed and fixed, see above.) A possible lock-order freeze: the END sync takes `_gate` inside the mixer pull
  (`AudioEngine.cs:1134`), while UI paths hold `_gate` and call `BassWasapi.Stop(true)`
  / `MixerRemoveChannel` (`:438, 440, 883, 977, 1695`). If BASS waits for the pull,
  pressing Next exactly at a track's end could freeze. A ThemeLab stress probe (Next
  timed across the ends of 2 s files) would settle it. M.
- Tracker modules are opened for playback without `Prescan` (the analyzers use it).
  By the BASS docs that can mean no length and no seeking for modules. Unrelated to
  cleanup; ask before chasing.

---

## 2. Dead code and leftovers (S, low risk)

- `AppSettings.ScanOnStartup` (`AppSettings.cs:35`) has never been read by the app
  (`git log -S` finds no use in src/AudioFool); start-up always scans. ThemeLab sets it
  in three places as if it mattered (`Program.cs:179, 245`, `DrivesCase.cs:111`).
  Delete it (unknown keys in an old settings.json are ignored) or wire it up: your call.
- `BassRuntime.AvailableFormats` (`:75`, `:140-143`, `:175`) and
  `BassRuntime.DsdConversionRate` (`:312`; keep the `Bass.Configure`): set, never read.
- `OutputChain.Channels` (`:137`): set, never read. `OutputChain.Start()`'s bool is never
  read; `BassRuntime.IsInitialised` could be private.
- `WindowPlacement.MoveTo` (`Services/WindowPlacement.cs:127`): no callers.
- `[RelayCommand]` on `MainViewModel.ScanAsync` (`:1004`) generates a `ScanCommand`
  nothing binds (F5 uses `RefreshCommand`).
- Tokens used by nothing, in both files: `color.window.closeHover`,
  `color.status.lastFmDot` (Last.fm chip removed 2026-12-02), `color.panel.highlight`
  (only a test reads it). `color.status.lastFmOff` is now the generic "off" colour
  (9 uses) under an old name. Prose-only tokens published as resources nobody reads:
  `layout.designSize.*`, `playbackBar.nowPlayingZoneRule`, `titleBar.logoSlot.align`,
  `titleBar.search.rightEdge` (could become `$` notes). Both specs call
  `closeHoverIcon` unused, but `MainWindow.xaml.cs:554` sets it.
- Visualizer groundwork, **kept on purpose**, for the record: `VisualizerFeed`,
  `LiveSpectrum`, `TapConverter` are used only by tests; `AudioEngine.TapEnabled`,
  `TapFormat`, `TryReadHeard` have no app callers; `VisualizerFeed.Pcm`, `PcmRate`,
  `PcmChannels`, `PcmNow` have no references at all; `VisualizerFeed.cs:50` still
  names projectM.
- Used only by tests: `GitHubException.IsAuthFailure`/`IsConflict` (the latter's
  comment promises a retry nothing does), `ScanSummary.EntirelyCached`,
  `ScanResult.AnyFolderUnavailable`, `PlayOrder.IsShuffled`/`Order`,
  `QualityStatistics.Compute`'s two-argument overload, `AppSettings.BackupPathFor`.
- Stale comments: `AudioEngine.cs:225` ("TagWriter asks first"; it goes through
  `Saving`), `PlaybackDiagnostics` summary ("Three things are recorded"),
  `MainViewModel.ApplyStatisticsChoice` (`:1736`, says "go to an artist"; it filters),
  `TokenResources.cs:168` ("17 styles"; there are 25), two `<summary>` blocks on
  ThemeLab's `Dump` (`Program.cs:3130-3140`), `ThemeLab.csproj` pointing at HANDOFF.md
  instead of `docs/verifying.md`.
- The CS8620 warning in `LocalLyrics.cs:129`.

## 3. Copy-paste worth merging (Core; tests cover most of it)

- **`Track`'s seven copy methods** (`Models/Track.cs:121-328`: `Relocated`, `WithTags`,
  `WithAlbumTags`, `WithSelectedTags`, `WithAddedUtc`, `WithFolderArt`,
  `WithLeadingZeros`) each list all ~20 fields. A new field must be added in seven
  places, and a missed one is silently dropped on that path. Make `Track` a sealed
  record and use `with`, overriding `Equals`/`GetHashCode` to keep reference equality.
  S, medium risk (equality must not change).
- **Name folding for matching, written 3-4 times:** `ListeningMatch.Key` is the shared
  one; `LibraryStatistics.SpellingKey` (`:356`) equals
  `ListeningMatch.Key(SortRules.ArtistSortKey(x))`; `OnlineArtSearch.NormalizeName`
  (`:169`) differs (no "&" → "and"); `LrcLibMatch.TitleKeys` (`LrcLib.cs:188`) copies
  `GeniusMatch.TitleKeys` (`GeniusMatch.cs:137`). Lyrics depends on Genius, which
  depends on History, only for this. One `NameMatch` class. S-M.
- **Five identical HttpClient setups** (`OnlineArtSearch.cs:66`, `GeniusClient.cs:29`,
  `GitHubContents.cs:76`, `LrcLib.cs:39`, `UpdateCheck.cs:29`), with the User-Agent
  "AudioFool/1.0 (personal music player)" pasted five times (the app is 0.14.1), and
  the same "can't be reached / didn't answer in time" wrapping in three. One factory
  that builds the User-Agent from the assembly version. S.
- **Quality check vs cover check:** `QualityScanner.RunAsync` (`:35-116`) ≈
  `CoverScanner.RunAsync` (`CoverCache.cs:109-177`); `QualityCache` ≈ `CoverCache`,
  both hand-rolling a temp-file write instead of `SafeJsonFile` (`CoverCache.Save`
  leaves `covers.json.tmp` on failure). `QualityCache.KeyOf` has become the app-wide
  file key and belongs in Library. One keyed cache and one worker-pool runner. M.
- **Three cover-statistics classes** (`CoverStatistics.cs:32`,
  `CutOffCoverStatistics.cs:34`, `PngCoverStatistics.cs:34`) run the same loop; five
  places write `LibraryScanner.Build(x).Artists.Sum(a => a.Albums.Count)`, which is
  `MusicLibrary.AlbumCount`. S.
- **`AppSettings.Read`/`MoveAside`** (`:191-282`) re-implement `SafeJsonFile.Load`
  (`MoveAside` word for word). Add `attempts` and `isValid` to `SafeJsonFile.Load`. M,
  medium risk (this file protects the music folders; SettingsFileTests cover it).
- **CoverCleaner** repeats its copy → write → shrink → verify → swap sequence in `Clean`
  and `ReplaceCore`; `CoverCleaner.Describe` (`:470`) = `TagWriter.DescribeFailure`
  (`:552`). S.
- **Decode-stream open/free written three times** (`AudioEngine.cs:1604-1633`,
  `TrackAnalyzer.cs:115-132`, `Waveform.cs:74-90`), already drifted (the Prescan
  difference above). S-M.
- **"Is this file inside that folder?"** hand-written three times
  (`MainViewModel.cs:1260-1271`, `MainViewModel.FindReplace.cs:49-56`,
  `FindReplaceViewModel.cs:421`); Core has `LibraryRelocator.IsUnder`. S.
- **Version text worked out three ways:** `AppVersion.Text`, `IntroWindow.VersionLine`
  (`:70`), `MainViewModel.Updates.cs:22`. S.
- **Failed saves log nothing:** `AppSettings.Save` (`:299`), `LibraryCache.Save`
  (`:128`), `PlaylistStore.Save` (`:271`), `CoverCache.Save` (`:66`) swallow IO errors;
  a lost playlist change shows only after a restart. One line to playback.log each. S.

## 4. Logic that belongs in Core, where it can be tested

- **The tag window's "never write what the user didn't choose" rules**
  (`TagEditViewModel.cs:386-838`: `Shared`, `IfChanged`, `NumberIfChanged`, `Typed`,
  `HasChanges`, `Revalidate`, `ParsedDate`; `BuildAlbumEdit` `:807` and
  `BuildTracksEdit` `:824` are near-copies). It guards against data loss and has no
  tests, because the test project only sees Core. A Core `TagFormState`. M, medium risk.
- **Status-line wording** (`DescribeStatus` `:1420`, `DescribeLibrary` `:1401`,
  `DescribeQualityCheck` `:1723`, the save-report sentences `:2125-2129, 2304-2326`),
  like Core's `LibrarySummary` and `EmptyStateText` already are. S-M.
- `MainWindow.ApplyMinimumWidth`'s arithmetic, as `IntroTimeline.FromTokens` and
  `MiniPlayerPlacement` already are. S.

## 5. The big files (moving code only, low risk)

- **`MainViewModel.cs`, 2,919 lines**, on top of 15 partials. The largest block is tag
  saving (`:1753-2462`) → `MainViewModel.Writes.cs` (which exists). Then Library
  (`LoadLibraryAsync`, `RelocateMovedFoldersAsync`, `ScanAsync`, `ApplyLibrary`,
  `ApplyToView`, `Add/RemoveFolderAsync`, `ReclaimScanMemory`), Playback (play
  commands, shuffle/repeat, engine events, `OnPositionTick`, volume/output, restore),
  Windows (`ShowGenius`, `ShowLyrics`, `ShowStatistics`, `AnalyzeTrack`). The write
  loops in `ApplySelectedTracksEditAsync` (`:2095-2110`) and `ApplyAlbumEditAsync`
  (`:2248-2282`) are the same, as are `ShowGenius`/`ShowLyrics`' reuse-the-window code. M.
- **`MainWindow.xaml.cs`, 1,654 lines** → `InlineEdit` (`:1099-1605`), `TitleBar`
  (`:398-555`), `Lists` (`:566-957`), `SongTable` (`:355-396, 959-1097`); the tree
  helpers `FindAncestor`/`FindDescendant`/`IsWithin`/`IsInside` into one static class. M.
- **`AudioEngine.cs`, 1,758 lines, untested** (`OnCurrentStreamEnded` is 180 lines).
  Seams in the style of session 67's `TrackEnd`/`ReopenPoint`: **FileGate** (the
  `_writing`/`_opening` wait-and-pulse logic, `:108-112, 257-328`; it also removes a
  `Monitor.Wait` that releases `_gate` mid-`PlayCore` at `:312`), **PullClock**
  (`HeardFrame`, `Heard`, `WaitUntilHeardAsync`, `SpliceDelay`), **ReacquireDecision**
  (`:510-526`, folding the three `_released*` fields), **OutputPlan.Choose**
  (`:1497-1502`), and the END-sync continuation (`:1217-1298`) as a named method.
  `_output?.Dispose(); _output = null` is inline five times although
  `CloseOutputLocked` exists. Mixer rate vs device rate are mixed up in
  `FramesGivenThisPull` (`:1373`), the tap resets (`:1545`) and the device-reuse check
  (`:1504`); equal today, so latent. M each, medium risk.

## 6. Lifetimes and small runtime items

- `MainViewModel` subscribes to `_runtime.DefaultOutputChanged` (`:71`) and never
  unsubscribes; `_scanCts` is replaced (`:1010-1012`) without disposing the old one;
  `Dispose`'s `_qualityScan?.Wait` / `_coverScan?.Wait` (`:2861-2862`) are unguarded,
  unlike the waveform wait, so a failed scan throws at exit; `MainWindow` lines 91 and
  1058 add lambdas never removed. S.
- The diagnostics watcher (`PlaybackDiagnostics.cs:236-322`) wakes every 5 ms forever
  from the first `Note`, including the title-bar click log, even with nothing playing.
  Park it while no device is open. S.
- A drive pulled mid-quality-check: `TrackAnalyzer` (`:96-97`) reads any failure as end
  of file and `QualityScanner` (`:59-81`) caches the verdict. Check the file still
  exists before recording. S.
- `PlayRestoredTrack` (`MainViewModel.cs:1219`) scans the whole library per queued
  track (26k × 26k on a whole-library queue). A lookup by path. S.
- The Analysis legend brush is built once (`AnalysisWindow.xaml.cs:37`), and two theme
  brushes are read once in code (`AnalysisWindow.xaml.cs:143`, `MainWindow.Reorder.cs:171`).
  Harmless today (same colour in both themes) but against the live-switch rule;
  `SetResourceReference`. S.
- `{theme:Token}` reads shadow-derived numbers once at load (`Chrome.xaml:51, 460, 825,
  1417`, `ListeningHistoryWindow.xaml:105`, `StatisticsWindow.xaml:108`), and
  `shadow.*` may differ between themes; equal today by chance. Refuse `shadow.` keys in
  `TokenExtension` or add inset geometry to the parity test. S.
- Token reads in C# use four patterns; `LyricGrow.cs:71-72` falls back silently where
  `CoverAccent.cs:91-96` throws; `Frozen<T>` is copied three times; the scRGB glow
  trick is duplicated (`TokenResources.cs:222`, `CoverAccent.cs:127`). S.

## 7. Shared window pieces (visual; plan and approval first)

- Window-local styles copied across windows: `Body` ×7, `SectionHeader` ×5 (plus
  `MainWindow.xaml:256` `PanelHeaderLabel`), `Section` ×3, `StatRowButton` ×3 —
  Genius's (`GeniusWindow.xaml:47`) has lost the disabled-cursor trigger. Move to
  `Chrome.xaml` as `theme.*`, render both themes. S-M.
- Transport icons (Previous, Play/Pause, Next) copied between `MainWindow.xaml:1435-1480`
  and `MiniPlayerWindow.xaml:101-147`. `x:Shared="False"` resources. S.
- Placement and Esc code repeated in the secondary windows: the "cap height → fit →
  re-centre → lift cap" sequence (`StatisticsWindow.xaml.cs:34-50`,
  `ListeningHistoryWindow.xaml.cs:44-63`, `ShortcutsWindow.xaml.cs:26-31`); centring
  on `Width` in some, `ActualWidth` in others; Esc-to-close done four ways. One
  `DialogPlacement` helper and one Esc helper. S.
- `margin = 40` hard-coded in `MainWindow.xaml.cs:148`.

## 8. Tools, tests and the build

- **ThemeLab breaks silently.** It isn't in `AudioFool.slnx`, so `ship.ps1` never builds
  it, and it reaches into the app's private members by reflection about 215 times. A
  rename shows up only when that case runs. `InternalsVisibleTo("ThemeLab")` + build it
  in `ship.ps1`. M.
- **ThemeLab's `Main` is ~3,000 lines** (`Program.cs:49-3059`, 69 `if (which == …)`
  branches, ~100 `--flag` probes). Finish the existing `*Case.cs` split with a
  `which → handler` table. L, in steps.
- ThemeLab copies the real settings.json and library.json aside and restores them in
  `finally` (`Program.cs:163, 1913`); a killed run leaves them modified (from Claude's
  shell that is the private AppData copy). `LibraryCache.CachePath` and
  `AppSettings.SettingsPath` can't be redirected the way the other stores can. M.
- ThemeLab repeats helpers: seven tree walkers with two exact duplicate pairs
  (`Program.cs:3109/3859`, `4640/8067`); ~30 copies of the temp-folder pattern against
  ~17 deletes, so some runs leave temp folders. One `LabHelpers.cs`. S.
- **The flaky "allocates nothing" tests** (`VisualizerFeedTests.cs:145`,
  `SampleTapTests.cs:197`, and `TapConverterTests.cs:256` with the same risk;
  `LiveSpectrumTests.cs:223` already takes the best of 5). Likely cause: tiered JIT /
  on-stack replacement recompiling on the test thread mid-measurement, which
  `GC.GetAllocatedBytesForCurrentThread` counts. Try `<TieredCompilation>false</TieredCompilation>`
  in the test csproj, plus one warm-up-then-best-of-N helper. S, cause inferred, not
  reproduced.
- No guard against a mistyped resource key (a typo in a `DynamicResource` fails
  silently). A Core test that scans the XAML for keys against the token paths and
  `x:Key`s, and also flags `#hex`, `StaticResource color.|shadow.` and `ToolTip=`
  outside an allowlist. S.
- `ThemeTokensTests.cs:152-159` asserts fixed counts (69/28/9), so every new token
  means editing them. S.
- Build hygiene: no `Directory.Build.props` (TargetFramework, Nullable, ImplicitUsings
  repeated five times); `ship.ps1` never clears `publish\` or prunes the installed
  folder, so a removed file lingers (only `$expectedFiles = 19` warns, without failing);
  `.gitattributes` lacks `*.dsf binary` (git's sniffing saves `sample.dsf` today);
  `coverlet.collector` is referenced but nothing collects coverage. S each.

## 9. Wording (your call; not cleanup)

- About 14 user-visible strings join parts with " - " against the " · " rule:
  `MainViewModel.cs:664, 719, 868-869, 1438, 2128, 2306`; `LibraryStatistics.cs:227-228,
  272, 285`; `TagWriter.cs:431, 555`; `CoverCleaner.cs:473`.
- `VolumeTooltip` (`MainViewModel.cs:662`): the greyed-out explanation was kept on
  purpose in session 61, but when the slider is enabled it shows a plain "Volume".

## 10. Docs size (for sessions, not the app)

`HISTORY.md` 440 KB, `design/progress.md` 210 KB, `README.md` 80 KB; `HANDOFF.md` is at
14.3 KB of its 15 KB limit.
