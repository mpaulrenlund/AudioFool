# AudioFool — session history

What each session changed, oldest first, moved out of `HANDOFF.md` in session 47
(2026-10-12) so the handoff stays short. **This is a record, not instructions**:
later sessions often changed or removed what an early one describes, and file names,
counts and keys here may be long gone. `HANDOFF.md` and `README.md` describe the app
as it is; check the code before trusting anything below. The handoff as it stood
before the split is in git at commit `a1547e0`.

Sessions 1–24 kept their notes under "State at handoff"; from session 25 each has its
own section. Session 7's and 16's changes are described inside the neighbouring
sessions' notes.

---

## Session log

### Core features (from session 1)
- Artist → Album → Song browsing. Leading "The" ignored when sorting artists, albums
  oldest-first, tracks by disc then track number.
- 11-column track grid (see below), sortable by header click.
- Album art: embedded, falling back to a cover file beside the audio. Click the
  large header art or the now-playing art for a full-size viewer; right-click the
  header art for Edit Album Tags (session 40).
- Search across artists / albums / songs from one box, 180 ms debounce. Search bar
  widened to 406 px, aligned with the Albums panel right edge.
- Gapless playback (BASSmix mixer plus a mixtime sync).
- Bit-perfect exclusive WASAPI with per-track sample-rate following.
- DSD: PCM conversion at up to DSD-rate ÷ 8, or DoP passthrough at DSD-rate ÷ 16.
- Library cache — **0.3 s startup** instead of 18 s, plus a ~1 s background change check.
- Portable-drive handling: drive-letter relocation, and an unreachable folder is never
  mistaken for a deleted library.
- Global hotkeys: **F9** play/pause, **F10** previous-or-restart, **F11** next.
- App icon built from `logo.png` (the 1994 PlayStation mark) by `tools/make-icon.ps1`.
  The same image is the title-bar identity at 30 px.
- **Type-ahead scroll** on Artists and Albums panes — hover and type to jump to a match.

### UI changes from session 2
- **Library folder checkboxes.** Logo menu → Libraries submenu → one checkable item
  per configured folder. Unchecking a folder hides its tracks instantly (no rescan);
  the enabled/disabled state is persisted to `settings.json` as `DisabledFolders`.
  Filtering happens in `MainViewModel.ApplyToView` before the search filter is applied.
- **Folder-aware status counts.** The status bar ("484 artists · ...") counts only tracks
  from checked folders, tracked in `_folderFilteredLibrary`. Search counts ("X of Y
  tracks match") use the same filtered denominator.
- **Rescan button** — a small `↻` icon button sits to the left of the status text. Greys
  out while a scan is running. Replaces the Rescan item that was previously in the menu.
- **Search box in title bar.** `TitleBar.Header` alongside the AudioFool menu, saving
  vertical space for the browser panes. Width 333 px (session 4), 406 px from session 8.
- **Bit-Perfect toggle in status bar** (session 4). Moved from the title bar to the
  bottom-right corner of the status bar, `FontSize="11"` matching the info text.
- **Libraries submenu** consolidates Add folder and folder checkboxes. Add folder sits
  below the folder list (separated by a rule). Rescan was moved to the status bar.
- **Now-playing indicator.** A small music note icon column (22 px, leftmost) in the
  track grid lights up on whichever row is currently playing. Uses `IsCurrentTrackConverter`
  (a `MultiBinding` comparing the row's `Track` to `NowPlaying`).
- **Volume defaults to 100%** on every launch instead of restoring the saved level.
  **Bit-Perfect does the same** from session 5: it starts off every launch regardless of
  what was saved, since exclusive mode silences every other app on the machine.

### UI changes from session 3
- **Theme system.** *(Removed in session 18: PS1 is the only theme.)* Logo menu → Themes submenu → checkable items (radio-button
  behaviour — only one can be active). The active theme is persisted to `settings.json`
  as `Theme` (string, default `"Dark"`). Panels, borders and backdrop switch instantly;
  the accent colour does not (see *The accent* under *The theme*, below).
- **"Dark" theme** — the existing look. WPF-UI dark base, Mica backdrop.
- **"Vista" theme** — Windows Vista Aero Glass aesthetic. Switches the window backdrop
  from Mica to Acrylic (blur-through transparency), then merges a resource dictionary
  (`Themes/VistaTheme.xaml`) that overrides panel backgrounds with a blue-tinted glass
  gradient, borders with a glass-edge highlight, and slider brushes to match.

### Changes from session 4
- **Type-ahead scroll on Artists and Albums panes.** Hover the mouse over either list
  and start typing — the list selects and scrolls to the first match. Artists match
  against `SortKey` (leading articles stripped, matching the sort order); Albums match
  against `Title`. The keystroke buffer resets after 800 ms of inactivity. Backspace
  removes the last character; Escape clears immediately. Moving the mouse between panes
  resets the buffer. Typing is ignored when a text box has keyboard focus (e.g. the
  search box). Implementation is in `MainWindow.xaml.cs`: window-level `PreviewTextInput`
  and `PreviewKeyDown` handlers, with `GetTypeAheadTarget()` checking `IsMouseOver` on
  each list.
- **New app logo.** `logo.jpg` (abstract flower) replaces the cat icon. *(Superseded in
  session 8 by the PlayStation mark — see below.)* The .ico is
  generated from a letterboxed square (`Resources/logo_square.png`, dark background
  padding) via `tools/make-icon.ps1` with `Left=0 Top=0 Size=1.0`. The full rectangular
  logo is displayed as a 30 px-tall `Image` in the title bar header (not via
  `TitleBar.Icon`, which is too small for this image).
- **Search bar widened to 333 px.** Fixed width, aligned to end at roughly the right
  edge of the Albums panel.
- **Bit-Perfect toggle moved to the status bar** (bottom-right corner), `FontSize="11"`
  matching the status text. Capitalized as "Bit-Perfect".

### Changes from session 5
- **Version control.** See the Version control section above.
- **Shuffle and repeat**, as two buttons flanking the transport controls. Shuffle is a
  toggle; repeat cycles off → whole queue → this track. Both persist to `settings.json`.
  Architecture in the section below; the play order lives in a new `PlayOrder` class,
  deliberately kept free of BASS so it can be tested without a sound device.
- **Teal accent for the Dark theme** *(Dark removed in session 18)* — `#14B8A6`. Vista keeps Windows blue `#0078D4`.
  See *The accent* under *The theme*, below; there are two WPF-UI traps in there.
- **Bit-Perfect starts off** on every launch, no longer restored from settings.
- **The "Nothing playing" placeholder is gone.** The now-playing title is blank when
  nothing is loaded, leaving just the placeholder art tile.
- **The Year column was removed** from the track grid, taking it from 12 columns to 11.
  Every `DisplayIndex` after it was renumbered — leaving a gap there would let the
  width-distribution pass reorder the grid. The album pane still shows its year.
- **Column auto-fit** on double-clicking the divider between # and Song. See the
  section below. Every column now has an `x:Name`.

**93 tests pass** in `AudioFool.Core.Tests` — the original 73 plus 20 over `PlayOrder`.

### Changes from session 6

- **Diacritic-insensitive search.** "Bjork" now finds Björk, "Bela" finds Béla Fleck, etc.
  Uses `CompareInfo.IndexOf` with `CompareOptions.IgnoreNonSpace | IgnoreCase` (InvariantCulture)
  in `LibrarySearch.cs`. 9 new theory tests cover the affected artists and symmetry (accented
  query finds unaccented value). 11 artists and 238 tracks in the user's library were affected.
- **Double-click album plays first track.** `PlayAlbumCommand` on `AlbumList` —
  sets `SelectedAlbum` synchronously (which populates `Tracks`), then calls
  `PlayTrack(Tracks.FirstOrDefault())`.
- **Phantom horizontal scrollbar hidden.** WPF's star-column layout leaves ~0.25% rounding
  overflow. A `ScrollChanged` handler in `MainWindow.xaml.cs` (`HookTrackGridScrollBar`) hides
  the bar when `ScrollableWidth <= 4` px, toggling `HorizontalScrollBarVisibility` between
  `Hidden` and `Auto`.
- **Album header subtitle: one attribute per line.** The "Artist · Year · N tracks · Duration"
  single-line was replaced with an `ItemsControl` bound to `AlbumHeaderSubtitleLines` — one
  `TextBlock` per line. Track count removed. Font and size unchanged.
- **Tag and album art editing** (major new feature). Right-click a track → "Edit Tags…"
  (Title / Artist / AlbumArtist / Album / Year / Track # of total / Disc # of total). Right-click an album →
  "Edit Album Tags…" (Artist / AlbumArtist / Album / Year + art replacement). Art is always
  written both into every track's embedded tags AND as a folder `cover.jpg`/`cover.png`.
  Multi-disc albums (multiple sub-folders) get a cover file in every sub-folder.
  Partial batch failures (e.g. 9 of 11 files) commit all successful writes and name the
  failures in `StatusText`; nothing is rolled back. See new source files below.
- **Art picker opens in the album's own folder.** `InitialDirectory` set from
  `Path.GetDirectoryName(firstTrack.FilePath)`.
- **Auto-fit columns on album selection.** `AutoFitColumns()` is called automatically when
  `SelectedAlbum` changes (in the `BrowserList_SelectionChanged` deferred callback).
- **Track row selection highlight.** The `DataGrid.RowStyle` now uses the flat WinUI accent
  `AccentFillColorSelectedTextBackgroundBrush`. A Vista Aero Glass gradient was tried and
  reverted at user request. Critical constraint: `RowStyle` must NOT use `BasedOn` on the
  WPF-UI base — that base has an unconditional white `Background` setter that overrides
  every row, making the grid look broken. See the Gotchas section.

**113 tests pass** — the 93 from session 5 plus 9 diacritic search tests and 11 tag-writer tests.

Shuffle was also verified end-to-end against the real engine with real FLAC files, by a
headless probe driving `AudioEngine` in shared mode at zero gain — silent, and without
taking the device from the running app. Fourteen checks, including the one that matters
most: that the shuffled order is *stable across skips* rather than regenerated on every
track change.

### Changes from session 8

- **New logo: the 1994 PlayStation mark.** `PlayStation-Logo-1994.png` at the repo root
  is the source. It is copied to `src/AudioFool/Resources/logo.png` and embedded as a WPF
  `Resource`. The old `logo.jpg` — the root copy and the one under `Resources/` — and its
  `.csproj` `Resource` entry are gone.
- **One brand mark for every theme.** PS1 used to fill the `AfBrandMark` slot with its own
  moulded badge of the four face-button shapes, and override `AfSizeBrandMark` to 22 px to
  suit it. Both overrides were removed, so all three themes now render the shared
  `Components.xaml` template — the logo image at 30 px. The four face-button geometries
  stay in `Ps1Theme.xaml`; the status lamp and the bit-perfect key still use them.
- **PS1 keeps its entrance animation on the logo.** The animated style was
  `Ps1BrandShapes` (a `StackPanel` style) and is now `AfBrandMarkImage` (an `Image`
  style), empty by default in `Components.xaml` and filled by `Ps1Motion.xaml`. The
  `ScaleTransform` it animates is declared *in* the template, which is the only place a
  storyboard in a style can reach one (see the motion note under the design system).
- **App icon regenerated.** `logo_square.png` is now a 1280×1280 transparent square — the
  logo trimmed to its alpha bounds (19,15 → 1259,956) and fitted to 92% of the width,
  centred. `tools/make-icon.ps1 -Left 0 -Top 0 -Size 1.0` turns that into the 9-frame
  `AudioFool.ico`. Transparent padding rather than the old dark letterbox, so the icon
  sits on any background.
- **Verified**, not assumed: all three title bars rendered off-screen with ThemeLab, and
  every .ico frame decoded through WIC (`IconBitmapDecoder` — 9 frames, 16→256, Bgra32)
  and eyeballed at 16/20/24/32/48/64 px on both dark and white. Note that
  `System.Drawing`'s `Icon.ToBitmap()` throws on the 128 and 256 px frames because they
  are PNG-compressed; that is a GDI+ limitation, not a bad file. Use WIC to check an icon.
- **The logo is now the menu.** The `MenuItem` that was labelled "AudioFool" is now the
  click target for the mark, which is drawn over it, so clicking the mark drops the same
  File-style menu. The word is gone. It is deliberately *not* the item's `Header` - that
  crops it to 20 px; see *Title bar layout* below for that and the width numbers.
- **Search box widened to 406 px**, spending the width the name freed while keeping its
  right edge level with the Albums panel, where it has always been.
- **ThemeLab gained `--menu` and `--menutree`.** `--menu` checks the logo actually opens
  the menu without a mouse: it hit-tests the centre of the mark and walks up the tree to
  confirm the hit lands inside the `MenuItem`, then expands through the automation peer
  and lists the submenu. `--menutree` prints every element under the item with its size,
  height limits and clip — which is what found the 20 px header cap. Popups render in
  their own window, so a screenshot could never have shown either.

### Changes from session 9

- **Track and disc totals.** `Track` gained `TrackCount` and `DiscCount`, read from
  TagLib's `Tag.TrackCount` / `Tag.DiscCount` in `TagReader.Read` and written back by
  `TagWriter.WriteTrackTags`. The tag dialog edits them on two separate rows — Track
  *n* of *total*, Disc *n* of *total* — replacing the single "Track / Disc" row.
- **The # and Disc columns show "3/12" and "1/2".** *(Reverted in session 12: the
  user wants the bare number. The counts are still read, cached and edited.)* A bare number when the file names
  no total, blank when it names no number at all. `Display.NumberOfTotal` does the
  formatting; `NumberOfTotalConverter` is an `IMultiValueConverter` so the column can
  keep `SortMemberPath` on the raw number and still sort numerically. Both columns
  widened from 44/46 px to 56 px, and both are already in the auto-fit `mustFit` set,
  so they size themselves to the realised rows.
- **`LibraryCache.CurrentVersion` is 2.** This is the part worth understanding: adding
  a nullable field to `Track` does *not* normally need a bump, because it deserialises
  as null. Here null is the whole problem — every cached track still matches its file
  on size and write time, so the incremental scan would never re-read a tag and the two
  columns would stay blank permanently. The bump forces one full scan and is the only
  thing that fills them. **Measured on the real library, that scan took 56 s** from
  launch to `library.json` being rewritten — not the 17.6 s the tag-read row of the
  README's table would suggest. That figure is one phase of a warm run; a cold rebuild
  of 26,747 files off the USB SSD is three times it. The window is up and usable at
  3 s throughout, since the scan is background work.
- **Measured before designing.** A probe over the real library (1,500-file sample of
  26,747) found `TrackCount` on **74.7%** of files, `DiscCount` on **72.5%**, neither on
  19%, and only **12.2%** in multi-disc sets. That is what settled "show the total when
  it exists, bare number otherwise" over inventing a total from the album's track count.
  The finished rescan bears the sample out: of 26,747 tracks, 20,063 (**75.0%**) carry
  `TrackCount` and 20,044 (**74.9%**) carry `DiscCount`.
- **ThemeLab sample tracks carry counts now**, including one row with neither, so a
  render actually exercises both branches of the formatting.

### Changes from session 10

- **Library statistics window.** Logo menu → **Statistics…** (last item, below Themes)
  opens a modal `StatisticsWindow`: five headline tiles (tracks, albums, artists, play
  time, size on disk), then top 5 artists by track count, file types, audio quality,
  missing tags and tracks by decade, each as labelled bars.
- **All the arithmetic is in `AudioFool.Core`** — `Library/LibraryStatistics.cs`, pure
  and BASS-free, covered by 25 tests in `LibraryStatisticsTests.cs`. It opens no file,
  so it is recomputed every time the window opens: **48 ms over the real 26,747
  tracks**. The window is a snapshot and modal, so a rescan cannot change it underneath.
- **It counts what the status bar counts**: `_folderFilteredLibrary`, i.e. enabled
  folders only and ignoring any active search. When a folder is unchecked, a caution
  line at the top says so.
- ~~Top artists~~ (section removed in session 46) **Top artists came from the artist tree**, not a fresh grouping, so names and counts
  are exactly the sidebar's (album artist, falling back to track artist). Bars are
  drawn against the leader rather than the whole library — five artists holding 1–2%
  each would otherwise all be slivers.
- **Quality tiers** (`LibraryStatistics.Classify`): DSD; tracker module; lossy split at
  256 kbps; lossless is hi-res when over 16 bit *or* over 48 kHz, CD quality otherwise.
  `.m4a` is lossy by extension, so `Kind == "ALAC"` overrides it, the same way
  `TagReader` decides.
- **Missing tags** checks every field the tag editor wrote as of session 10, plus the
  folder cover file. It does not count the five detail fields added in session 11
  (publisher, composer, conductor, genre, comment): they are not cached, and the user
  wants them gone anyway, so "missing" would be the goal rather than a gap.
  **Embedded artwork is not counted** and the row says so: pictures are never cached,
  so knowing would mean opening all 26,747 files. The disc rows carry a note that
  they are mostly single-disc albums. The summary line counts *essential* tags only
  (title, artist, album, year, track #): 99.4% on the real library, where "every tag"
  would read 66.7%, dragged down by disc fields nobody needs on a one-disc album.
- **Bars are two star columns** (`BarRow.Fill` / `Rest` are `GridLength`s), not a scaled
  rectangle, so they stay crisp and keep their end shape. The track is
  `AfStrokeDivider`, **not `AfSurfaceWell`** — PS1's panes are already wells, and a
  well-coloured track vanished into them. Corners use `AfRadiusWell` (square in PS1).
  Bar colour is the WPF-UI accent, or `AfStatusCaution` for missing tags, passed in
  through each `ItemsControl`'s `Tag` so one `DataTemplate` serves every section.
- **Sizing**: `SizeToContent="Height"` with `MaxHeight` capped at the work area, both
  released on `Loaded` so the window can still be resized and maximised. At 900 px
  wide the content is about 1,060 px tall; shorter screens scroll.
- **`Display` gained `Percent`** (with a `<0.1%` floor, so ten WAV files do not read as
  "0%"), **`Size`** (binary units, Explorer-style) and **`LongDuration`** ("81 d 0 h").
- **ThemeLab `--window stats`** renders the window from the real `library.json`
  (read-only via `LibraryCache.Load`, sample tracks if there is none) and prints
  every figure to the console. That is how it was verified: the printed totals match
  the session 9 measurements exactly (26,747 tracks, 25.0% without a track total,
  25.1% without a disc total), and all three themes were rendered and reviewed.

**Clickable rows** (later in session 10). Every Statistics row except a tag no track
is missing is a button:

- **An artist row selects that artist** (`MainViewModel.ShowArtist`), first clearing a
  library filter, and a search too if the search would hide them — applied at once
  rather than after the debounce, so the artist is there to select.
- **Every other row sets `MainViewModel.LibraryFilter`**, a `TrackFilter` (name plus
  predicate) the row carries from `LibraryStatistics`. Each filter is built from the
  same key its row was grouped on, and a test asserts, for every row of every
  section, that the filter matches exactly the count the row shows.
- **The filter sits under search, not instead of it**: `ApplyToView` applies folder
  checkboxes, then the filter, then the search query. "Missing Year" plus a search for
  an artist finds that artist's undated tracks. `_folderFilteredLibrary` stays
  unfiltered, so the status-bar denominator is still the whole library.
- **A chip beside the search box** (`LibraryFilterChip`) names the filter; clicking it
  clears it. It sits *after* the box so the box keeps its right edge. The status bar
  reads "70 of 26,747 tracks · Missing Year", or "Missing Year: no tracks left".
- **Fixing tags burns the filter down.** A save rebuilds through `ApplyToView`, so a
  fixed track leaves the filter; the save message gains "· 64 left: Missing Year"
  (`WithFilterProgress`). Session-only: never persisted, so the app cannot open showing
  a fraction of the library.
- **The window closes with the answer**: `Row_Click` sets `StatisticsViewModel.Chosen`
  and `DialogResult`, and `MainViewModel.ApplyStatisticsChoice` acts on it after the
  modal returns. Rows are real `Button`s with a full template of their own (hover
  wash, pressed state, the two-ring focus outline) — not `BasedOn` WPF-UI's button,
  which would fill every row. Disabled rows lose hover, cursor and tab stop together.
  Close is no longer `IsDefault`: Enter belongs to the focused row.
- **Verified with ThemeLab `--window click`** against the real library (below), not in
  the running app: 34 rows, 31 clickable (Title/Artist/Album inert). Year → 70 tracks
  over 5 artists; the chip's automation peer clears it and keeps the selection. Rush
  while searching "Buckethead" → search cleared, Rush selected. FLAC while searching
  "Rush" → 538 of 18,987, and clearing the chip leaves the search's 626. A simulated
  album fix under Missing Year → 64 left, view moves to the next artist, and
  `library.json`'s timestamp unchanged. The keyboard focus ring on a row was **not**
  rendered — an unshown dialog has no focus — it is the browser row's two-ring pattern.

**143 tests pass** — the 116 from session 9 plus 27 over `LibraryStatistics`.

### Changes from session 11

- **More fields in the tag dialogs.** Both gained **Publisher, Composer, Conductor,
  Genre and Comments** (multi-line). The album dialog also gained **Track Count** and
  **Disc *n* of *total***. Composer and Genre are multi-valued in TagLib, so they are
  edited as one string separated by semicolons (`TagDetails.Join` / `Split`).
- **The five detail fields are not cached.** Nothing else in the app shows them, so
  `Track` and `LibraryCache` are unchanged. That means no version bump and no
  56-second full rescan. `TagReader.ReadDetails` reads them when the dialog opens:
  21–87 ms for 7–26-track albums off the USB SSD. It returns null for an unreadable
  file, which the album dialog leaves out instead of treating as "all empty".
- **The album dialog writes only the fields you change.** These are the fields
  tracks legitimately disagree on: disc numbers in a multi-disc set, per-track
  comments. So each field is pre-filled only when every track agrees; otherwise it
  starts empty with a "Varies" placeholder. `AlbumTagEdit`'s optional members
  (`NumberEdit?` counts, `TagDetailsEdit` strings) are null for "keep", and the view
  model sets one only when its text differs from what it was pre-filled with.
  `NumberEdit(null)` means clear, which is how that differs from keep. The track dialog
  uses the same keep-unless-changed rule for the five detail fields. Artist / Album
  Artist / Album / Year keep their old behaviour: always written album-wide.
- **Each detail field has a clear (✕) button**, and it is the point of the feature:
  the user wants these fields mostly so they can strip them from the library. In the
  album dialog the button is the *only* way to clear a field whose tracks disagree,
  because its box already starts empty and an empty box means "keep". It adds the
  field to `_cleared` and changes the placeholder to "Will be cleared on every
  track". Typing into the box afterwards writes the typed text instead. The number
  fields deliberately have no clear button: the user likes track and disc counts
  and declined one.
- **Year is now validated as you type.** `OnYearChanged` was missing, so "abc"
  saved as a cleared year.
- **The library is sparse on these tags.** In a 400-file sample: genre 3.5%,
  comment 1.3%, publisher 0.5%, composer 0.25%, conductor 0%. Empty boxes are
  normal. The Statistics *Missing tags* section does not count these fields; it
  would need them cached.
- **ThemeLab `--window tags --album "<title>"`** (or `--track "<title>"`) opens the
  dialog on real library entries and prints every prefill and placeholder.
  `--set "Genre=Rock;DiscNumber=2"` types into the boxes and prints what Save would
  write, `(keep)` for untouched. Nothing is saved.

**153 tests pass**: the 143 from session 10 plus 10 in `TagDetailsTests`
(round-trips on FLAC and MP3, null keeps, empty clears, album optional fields).

### Changes from session 12

- **The # and Disc columns show the bare number again** ("3", not "3/3"), at the
  user's request. Both bind `TrackNumber` / `DiscNumber` through the existing
  `NumberConverter`; `NumberOfTotalConverter` and `Display.NumberOfTotal` are gone,
  and the widths are back to 44 / 46 px. `TrackCount` / `DiscCount` are unchanged —
  still read, cached, edited in the tag dialogs and counted by Statistics. Only the
  grid stopped showing them. Verified with a ThemeLab render.
- **Right-clicking the album header art offers "Edit Album Tags…"**, the same command
  as the album row's menu, with `SelectedAlbum` as the parameter (both bound through
  the `Proxy`). Left-click still opens the art viewer. ThemeLab gained `--artmenu 1`,
  which opens that menu off-screen and prints each item's command, `CanExecute` and
  parameter; Dark and PS1 both resolve to the selected album.
- **Search Internet for cover art** (album tag dialog, beside Choose Image). Opens
  `ArtSearchWindow`, which shows covers from the iTunes Store, the Cover Art Archive
  and (with a key) fanart.tv. The user's rules: **JPEG only, at least 600 × 600** (lowered from 1,000 on 2026-10-06).
  - **Everything is in `AudioFool.Core/Art/`.** `OnlineArtSearch` does the HTTP and
    the parsing. `JpegSize` reads a JPEG's frame header. Both are covered by 27 tests
    in `OnlineArtSearchTests`, all offline.
  - **Every candidate is measured before it is shown.** The app fetches the first
    64 KB with a range request (512 KB if the frame header lies further in) and reads
    the size from the bytes. Format is judged by magic bytes, not the URL. The chosen
    cover is downloaded in full and checked again before `UseDownloadedArt` takes it.
    All three hosts were probed and answer range requests with 206.
  - **iTunes**: `artworkUrl100` is rewritten to `/10000x10000bb.jpg`. The store never
    upscales, so that returns the original size (1400–5000 px measured). The `.jpg`
    suffix makes it serve a JPEG even when the label uploaded a PNG. The old
    `100000x100000-999` trick now returns 400. If "artist album" finds nothing (a
    title the store spells differently), the search falls back to the artist alone.
  - **MusicBrainz**: one release-group search, score ≥ 90, at most 3. It feeds both the
    Cover Art Archive (front covers only) and fanart.tv
    (`/v3/music/albums/{rgid}`). It returns 503 when rate-limiting, which happened
    once in testing, so the app retries once after 1.2 s. The User-Agent is
    `AudioFool/1.0 (personal music player)`, with no email address in it.
  - **fanart.tv needs `FanartTvApiKey` in settings.json** and returns 401 without
    one; with no key, the status line says it was skipped. The user added a key in
    session 13 and **confirmed it in the running app**: *A Perfect Circle – Mer de
    noms* returned three fanart.tv covers, each measured at 1,000 × 1,000, beside
    iTunes and the Cover Art Archive. ThemeLab cannot check this — see the
    packaged-AppData gotcha below.
  - **Bandcamp is not searched.** Its search page returns a JavaScript "Client
    Challenge" to non-browsers. That is a bot check, and getting around it is not
    something to build.
  - **Relevance** (`OnlineArtSearch.Relevance`): the artist match counts 2 and the
    album match 1. Names are compared letters and digits only, ignoring case,
    accents and a leading "The", and either name may contain the other. With an
    artist to go on, a cover must match the artist, which drops karaoke versions
    and other artists' records that share a title (150cc's *Live Recordings* had
    returned Bob Dylan). The grid keeps itself sorted by relevance, then by pixel
    count.
  - **Non-square covers pass** if both sides are at least 600. The Cover Art
    Archive's *Goodbye Yellow Brick Road* includes a 1514 × 2140 DVD sleeve.
  - **The final status goes through the dispatcher.** ThemeLab pumps the dispatcher
    by hand, with no synchronization context, so code after `await` ran on the
    thread pool, and queued result callbacks overwrote the summary. The real app is
    unaffected, but the summary is now queued behind them either way.
  - **ThemeLab `--window artsearch --artist X --album Y [--use 1]`** runs a live
    search, renders the window and prints every result. `--use 1` downloads the top
    cover and passes it through `UseDownloadedArt` / `PickedArtPayload`. Verified:
    Rush *Moving Pictures* gives 3000 × 3000, `image/jpeg`, 922,550 B.
    **Pipe ThemeLab's output** (`| Out-File`): with `>` PowerShell does not wait
    for the process to exit, and with `| Select-Object -First` the process dies
    before it saves the PNG.

**Release dates in the Year box** (later in session 12). The box accepts `2026`,
`2026-10` or `2026-10-02` and is 140 px wide, to fit a full date plus WPF-UI's clear
button.

- **The old code destroyed dates.** `tag.Year = 2014` rewrites a FLAC's
  `DATE=2014-05-01` as `2014`, so every save cut a full date down to its year. A
  600-file sample found full dates on **36% of FLACs** (154 of 427). Any album saved
  in the dialog since session 6 has lost them.
- **For the dialog, the date is read from the file when it opens**, like the detail
  fields. (The album sort that came after it caches the date too; see below.)
  `Track.Year` stays an int. `TagDetails.Date` is an
  init-only member, `ReleaseDate` does the parsing, and `TagReader.ReadDate` reads
  each format's own field (Xiph `DATE`, ID3v2.4 `TDRC`, MP4 `©day`, APE `Year`,
  ASF `WM/Year`). The edit records gained `Date`, and `TagWriter.WriteDate` sets
  `Tag.Year` first, then writes the full date over it in those same fields.
- **The album dialog prefills a date only when every track has the same one.**
  Otherwise it shows the album's year. Year is still written album-wide.
- **TagLib bug: ID3v2.3 `TDAT` is written month-first** (`1025` for 25 October),
  although the spec says DDMM, and it is read back the same way. A correct `2510`
  written by hand came back as `2026-25-10`. TagLib's own round trip hides this, so
  it was found by reading raw frames. The workaround: a file given a full date is
  upgraded to ID3v2.4, which stores `TDRC` whole, and dates are read from v2.4
  only; v2.3 files show the year. `Mp3_full_date_is_stored_as_id3v24_tdrc` checks
  the bytes on disk. Verified on copies of a real MP3 and a real DSF, the DSF by
  following the metadata pointer at header offset 20.
- **The library now holds only FLAC, MP3 and DSF.** `library.json` still lists 2
  m4a and 10 wav files that are no longer on the drive. The MP4, APE and ASF date
  paths compile but have never met a real file.

**Albums sort by release date** (later still in session 12). The user noticed that
*Ephemeral Dance* (2026-10-02) sorted above *Remixes + More* (2026), alphabetically
within the year.

- **`Track.ReleaseDate`** is cached: the normalised date when the file names more
  than a year, null otherwise, and omitted from JSON when null. `Track.SortDate` is
  `ReleaseDate ?? "yyyy"`. `Album.SortDate` is the earliest across the album's
  tracks, matching how `Album.Year` takes the earliest year. `SortRules.SortAlbums`
  orders on it as ordinal text: ISO dates of mixed precision sort correctly that
  way, and a bare `2026` comes before `2026-10-02`. `WithTags`, `WithAlbumTags` and
  `Relocated` carry the date, so a save re-sorts the album list at once.
- **`LibraryCache.CurrentVersion` is 3, but a version 2 cache is still loaded.**
  Unlike the session 9 bump, it is shown straight away. `NeedsReread` passes
  `rereadTags: true` to `LibraryScanner.ScanAsync`, which re-reads every reachable
  file even when it matches, while still counting known files as seen, not
  removed. The window is never empty. The status line reads "Updating the library
  for this version... n of m files".
- **Three rules keep the re-read from being skipped.** Drive relocation (which runs
  *before* the scan) and `PersistLibraryAsync` (after a tag save) keep the loaded
  cache's version rather than stamping it current. A re-read that finds a folder
  unreachable also saves the old version, because the tracks carried over from
  that drive still lack the date.
- **Measured headless on the real library**, read-only: the re-read took **51.2 s**
  and read 26,694 files. 6,934 tracks carry a full date, and the album order
  changes for 63 of 494 artists. It also dropped 124 cache entries for files no
  longer on the drive (the m4a and wav files above among them). Cartoon Theory now
  ends `… FEEL [2022] | Remixes + More [2026] | EPHEMERAL DANCE [2026-10-02]`.
  **Not yet seen in the running app**: the first launch of this build does the
  re-read for real.

**218 tests pass**: 153 before session 12, 27 in `OnlineArtSearchTests`, 29 in
`ReleaseDateTests` and 9 in `ReleaseDateSortTests`.

### Changes from session 13

- **Taskbar thumbnail buttons**, as MusicBee has: hover the taskbar icon for
  **Previous, Play/Pause, Next, Stop**. `Services/TaskbarControls.cs` builds a
  `TaskbarItemInfo` with four `ThumbButtonInfo`s bound straight to the view model's
  existing commands, so they behave exactly like the window's transport (Previous
  restarts after 3 s; Play with nothing loaded starts the selected album). Created in
  the `MainWindow` constructor, disposed in `OnClosed`.
- **Play/Pause swaps glyph on `IsPlaying`**, through the view model's
  `PropertyChanged` in code, not a binding. `ThumbButtonInfo` is a `Freezable` hung
  off the window, and code-behind is simpler than relying on its inheritance context.
- **The glyphs are `DrawingImage`s on a 16-unit canvas**, not WPF-UI symbols: a thumb
  button wants an `ImageSource`, and WPF renders a `DrawingImage` at the system
  small-icon size for the current DPI, so they stay sharp. Each carries a transparent
  16×16 square, because a `DrawingImage` is sized to its content's bounds and would
  otherwise stretch every glyph to the edges.
- **Glyph colour follows the taskbar, not the app theme** — the flyout is drawn by the
  shell. `SystemUsesLightTheme` under `HKCU\...\Themes\Personalize` picks black or
  white (missing means dark), re-read on `SystemEvents.UserPreferenceChanged`
  (`General`).
- **The window title follows the track.** `MainViewModel.WindowTitle` is "Artist –
  Title" (just the title with no artist tag), "AudioFool" when nothing is loaded;
  `Title="{Binding WindowTitle}"`. The in-app `TitleBar` never displayed the window
  title, so the app looks the same; it is what the thumbnail heading, the taskbar
  tooltip and Alt-Tab read. Nothing else keyed on the fixed title — but a UIA script
  that finds the window **by name** would now miss it; find it by process id, as the
  snippets here already do.
- **Verified**: the glyphs rendered off-screen at 24 px and reviewed; the relaunched
  app read "AudioFool" through UIA with nothing loaded. The flyout itself cannot be
  seen without hovering the taskbar, which is off limits, so **the user confirmed**
  the buttons, the Play/Pause swap and the track title in the running app.
- **A selected track row no longer shifts right.** PS1's 3 px selection bar was a
  row `BorderThickness`, set only on selection, so it took layout space and pushed
  every cell of that row right by 3 px. The bar is now drawn by `IndicatorColumn`'s
  own cell style, a `Border` overlaid on the cell (focus still brightens it). Dark
  and Vista are unaffected (thickness 0). Verified with ThemeLab: the same row
  selected and unselected has identical glyph start positions, to ±1 px of
  anti-aliasing.
- **Edit tags on several selected tracks.** The track grid is
  `SelectionMode="Extended"` (Ctrl/Shift-click, Ctrl+A). "Edit Tags…" on a row
  that is one of several selected opens the dialog for all of them; a right-click
  on an unselected row replaces the selection first, as Explorer does. The window
  mirrors `TrackGrid.SelectedItems` into `MainViewModel.SelectedTracks` on
  `SelectionChanged`, since a DataGrid's `SelectedItems` cannot be bound.
  - **Every field is keep-unless-changed**, Artist / Album Artist / Album / Year
    included (the album dialog always writes those four). A hand-picked set has no
    reason to agree on them. Each pre-fills only when every selected track agrees,
    else "Varies". Album may stay empty when it varies; emptying one that was there
    is refused.
  - **No art** (`TagEditViewModel.ShowsArt` is album-only): it rewrites the folder
    cover, which is the whole album's.
  - **Core**: `TracksTagEdit` (all optional; `DateEdit` carries year plus date),
    `TagWriter.WriteSelectedTrackTags`, `Track.WithSelectedTags`. 7 tests in
    `SelectedTracksTagTests`. `TagEditViewModel(IReadOnlyList<Track>)` sets
    `IsAlbumMode` *and* `IsSelectionMode`; `IsAlbumMode` now means "several tracks".
  - **Verified** with ThemeLab: `--window tags --album "Goodbye Yellow Brick Road"
    --pick 1-20` opens it on 20 real tracks across both discs (disc # and track
    count "Varies", art hidden, an untouched Save writes nothing, `DiscNumber=1`
    writes only that). `--rows 1,2,3,4` selects four grid rows, and all four reach
    `SelectedTracks`. The right-click in the running app was **not** exercised
    (it needs the mouse).
- **The old track no longer plays on under a new one.** Starting a track directly
  (a new album, Next/Previous, a double-click) went through `PlayCore`, which
  unplugged the old stream from the mixer but left the WASAPI buffer
  (`BufferSeconds`, 0.2 s) full of audio already pulled from it. `PlayCore` now
  flushes the device (`OutputChain.Stop`, i.e. `BassWasapi.Stop(true)`) before the
  teardown. **A paused device cannot be flushed**: `Stop(true)` on a stopped
  device returns false and discards nothing, so when paused `PlayCore` disposes
  the chain and `EnsureOutput` reopens it. The gapless handover
  (`OnCurrentStreamEnded`) does not go through `PlayCore` and is unchanged.
  - **Measured with a headless probe** (`scratchpad/stale`), not reasoned. The
    probe mutes its own Windows audio session (`BassWasapi.SetMute(Session)`)
    but keeps the engine volume at 1, so BASSWASAPI's buffer holds real samples
    while nothing reaches the speakers. Track B is the silent test fixture, so
    any `BassWasapi.GetLevel` after B starts is track A. Before: A audible for
    **~205 ms** after B, playing or paused. After: **none** in either case;
    `Play` returns in 7 ms, or 28 ms from pause (the reopen). This is the
    technique for any "what is actually coming out" question: zero gain would
    make silence and stale audio indistinguishable.
  - Shared mode only. Exclusive mode uses the same flush but was not probed,
    because it would take the DAC.
- ~~**Relaunch minimised** after installing~~. **Wrong, corrected in session 15:
  never launch AudioFool for the user from the shell.** A process started from
  Claude's shell runs inside the Claude app's package container, so it reads the
  stale private `settings.json` copy (see the packaged-AppData gotcha). In session
  15 a relaunched app came up with the Vista theme and no Last.fm session, and
  had to be closed. Minimised was fine; the settings were not. After installing,
  ask the user to open it from their shortcut. A launch purely as a smoke test
  (does it start?) is still fine, provided it is closed straight after.

### Changes from session 14

- **In-place editing of #, Song, Artist and Album in the track grid.** Opened as
  a rename is in Explorer: **F2**, or a **second single click** on the one row
  already selected (after the double-click time, so a double-click still just
  plays). **Enter** saves and moves down a row, keeping the column, so F2, Enter,
  F2 walks an album's track numbers. **Esc** cancels. Clicking elsewhere in the
  window saves; switching to another app leaves the edit open.
  - **Nothing else opens an edit.** The grid's own "click a selected cell" would
    open one on the first half of every play double-click, and typing would start
    rewriting a tag on what looks like a list. `TrackGrid_BeginningEdit` cancels
    every edit except the slow click's (`_openingEdit`) and F2 with one row
    selected. F2 is recognised by having **no** `EditingEventArgs`: DataGrid
    routes it through `BeginEditCommand`, while its click and typing paths each
    pass their input event.
  - **`InlineEditColumn`** (`src/AudioFool/InlineEditColumn.cs`) is a
    `DataGridTextColumn` for the four columns. **`DataGridBoundColumn` coerces any
    column with a one-way binding to read-only**, and these must be one-way:
    `Track` is immutable and Song shows `DisplayTitle`, which has no setter. The
    subclass drops that coercion. The typed text never goes back through the
    binding: `TrackGrid_CellEditEnding` takes it from the edit box and calls
    `MainViewModel.ApplyInlineEditAsync`.
  - **Core**: `InlineTagEdit.Build(track, field, text)` turns the text into a
    `TracksTagEdit` for that one field, or nothing when it is unchanged, or an
    error. `TracksTagEdit` gained `Title` and `TrackNumber`, which only this path
    sets. The rules: trimmed; a title-less row starts with its file name and is
    not written unless changed; an empty # clears it (the count stays); # must be
    a whole number ≥ 1; Album cannot be emptied. Errors show as "Not saved: …".
  - **The grid cannot keep an edit open while its rows are cleared.**
    `MainViewModel.TracksChanging` is raised in `OnSelectedAlbumChanged`, the one
    place `Tracks` is cleared (album change, scan, save), and the window cancels
    any open edit. Inline saves are queued one at a time (`_inlineSave`), each
    applied to the library's current copy of the track, so two quick edits to one
    row don't undo each other in memory.
  - **`NowPlaying` is swapped for the updated track** in `ReplaceTracksInLibrary`.
    The now-playing note and the window title compare by reference, so the note
    had been disappearing after *any* tag save of the playing track, the dialogs
    included.
  - **The edit box is `AfCellEditBox`** in `Components.xaml` (right-aligned
    `AfNumericCellEditBox` for #): a template of its own, since WPF-UI's text box
    doesn't fit in a row and a bare style falls back to Aero's white box.
  - **Verified with ThemeLab `--window edit`** (below) in all three themes, on
    FLAC and MP3. The gates hold (click, typing, read-only column, two rows). F2
    and the slow click open an edit. Enter saves without playing. `abc` and an
    empty album are refused. Leaving the grid saves. A rebuild mid-edit cancels
    without throwing. Re-reading the file shows only the edited field changed, and
    a new album moves the track. **Not exercised in the running app**: the real
    mouse (the slow click was driven through `ArmSlowClick`) and a real keyboard.

**243 tests pass**: the 225 from session 13 plus 18 in `InlineTagEditTests`.

### Changes from session 15

- **Last.fm scrobbling.** Logo menu → **Last.fm…** (below Statistics). The user
  chose: an in-app dialog for the key, scrobbles plus now playing, and track artist
  with album artist sent separately. User-facing behaviour is in the README.
  - **Everything but the dialog is in `AudioFool.Core/Scrobbling/`**, BASS-free.
    `LastFmApi` signs calls: sort the parameters ordinally, concatenate each name
    and value, append the secret, MD5 of the UTF-8, excluding `format`. `PlayTracker`
    applies the rules. `ScrobbleQueue` is the offline file. `LastFmScrobbler` joins
    them.
  - **Auth is the desktop flow.** auth.getToken, then the browser opens
    `last.fm/api/auth`, then the view model polls auth.getSession every 3 s for
    5 min. Error 14 means not approved yet. The user's own API account is needed,
    since Last.fm issues keys per application. Key, secret, session key and user name
    go in `settings.json` (`LastFm*`). **My shell can't see that file** (the
    packaged-AppData gotcha), so ask the user whether they're connected.
  - **Listening time comes from the audio position, not a clock.** `MainViewModel`'s
    250 ms position tick calls `Advance(engine.Position, engine.CurrentTrack)`. Only
    forward steps ≤ 3 s count, so seeks, pauses and sleep add nothing. A jump back
    to under 3 s from past 3 s is a new play, because **the engine raises no event
    for a Repeat-One loop or a Previous that restarts**. The same file raising
    `TrackChanged` before it has scrobbled continues its play: an output-mode switch
    goes through `JumpTo` and would otherwise throw the time away.
  - **Ticks whose `CurrentTrack` isn't the tracker's are skipped.** A gapless
    handover swaps streams on the mixer thread, then posts `TrackChanged`. The tick
    in between reads the new track's ~0 s against the old one, which looked like a
    restart.
  - **Scrobbled at the threshold, not at track end**, so closing the app during
    the second half doesn't lose the play. Each is queued to disk first, then sent
    in batches of up to 50.
    - A failure backs off from 1 min, doubling to 30 min. The next tick after that
      retries, and so does a new scrobble.
    - Error codes 4/9/10/13/26 set `NeedsReconnect`. That stops sending, keeps the
      queue, and puts a status-bar message up once.
    - Per-scrobble ignored code 5 (daily limit) stays queued. Other ignored codes
      are dropped.
    - Entries older than 14 days are dropped on load, because Last.fm refuses them.
  - **Verified**:
    - 33 unit tests (`ScrobblingTests`), including the fake-HTTP scrobbler paths.
    - The live endpoint with a fake key: error 10 comes back as an auth failure.
    - A headless probe (`scratchpad/scrobprobe`) driving the real `AudioEngine`
      silently (shared mode, volume 0) over two real 41–44 s FLACs. Repeat One for
      100 s gave now playing ×3 at 44 s intervals and scrobbles ×2, each at 22 s
      with that loop's start time. A → B gapless gave exactly one now playing and
      one scrobble per track.
    - ThemeLab `--window lastfm` rendered all five states in Dark, plus PS1 and
      Vista.
    - The installed build launched minimised with no errors (a smoke test, closed straight after).
  - **Confirmed by the user in the running app**: connected with their own API
    account, and scrobbles appear on their Last.fm profile. `scrobbles.json` then
    held 0 pending, rewritten at 08:06, so each play went to disk and was removed
    once sent.
  - **Caught by ThemeLab**: the menu icon was first `Broadcast24`, which doesn't
    exist in WPF-UI 4.3. It compiled, but `MainWindow` threw at load, so the app
    would not start. `SymbolIcon` names are only checked at runtime. Render
    (or launch) after touching one. It is `Live24` now.

**A Last.fm indicator in the status bar** (later in session 15), left of
Bit-Perfect, as the user asked.
- It is a small `ui:Button` with a dot and a word, and the word changes with the
  state, so colour is never the only signal:
  - "Last.fm" (green)
  - "Last.fm: off" (idle grey)
  - "Last.fm: 3 waiting" (caution)
  - "Last.fm: reconnect" (danger)
- It is hidden until connected, and clicking it opens the Last.fm window.
- The state is `LastFmScrobbler.State` (`ScrobblerState`) in Core. **"Waiting"
  needs a failed send**, not just a non-empty queue: every scrobble sits in the
  queue for a moment before it goes, and that would flicker after every track.
  `Enabled` now raises `StatusChanged`.
- Visibility binds a plain bool (`IsLastFmShown`), not a `Style` on the button.
  A local style would need `BasedOn` WPF-UI's, the trap in the gotchas.
- **Verified** with ThemeLab `--lastfm scrobbling|off|failing|reconnect` (plus
  none), in all three themes, cropped and reviewed. It swaps the view model's
  scrobbler by reflection for one with a scratch queue: **the view model's own
  scrobbler reads the real `scrobbles.json`**, so a ThemeLab mode must never add to
  it.
- **Confirmed by the user** in the running app (PS1 theme): green dot and
  "Last.fm" beside Bit-Perfect. The other states have only been seen in ThemeLab.

**277 tests pass**: the 243 from session 14 plus 34 in `ScrobblingTests`.

**Cover size and format in the album dialog** (session 16). Under the 72 px art:
"1200 × 1200" and "JPG" or "PNG".
- **Read from the bytes, not a name.** `AudioFool.Core/Art/ImageInfo.cs` uses
  `JpegSize` for JPEG and the IHDR chunk for PNG. Anything else shows "Unknown
  format".
- **It describes the cover the preview shows.** That is embedded art in the first
  of five tracks that has it, else the folder file, which is the order
  `AlbumArtService` uses. The tooltip says which ("Embedded in the tracks" /
  "Folder file: cover.jpg").
- **A picked or downloaded cover replaces the text** with the new image's figures,
  and the tooltip then says it is written on Save.
- The buttons sit in a 72 px `Grid`, so they stay centred on the art rather than
  on the art plus its two lines.
- **Verified** with ThemeLab `--window tags --album`: *Saturn Return* reads
  1200 × 1200 JPG, and *Goodbye Yellow Brick Road* reads 1000 × 1000 JPG.
  `--useart <file>` (new) with the 1280 × 974 PlayStation logo gave "1280 × 974
  PNG". 7 tests in `ImageInfoTests`, 284 in total (**299** after the
  leading-zeros changes below).

**The art viewer's caption adds the format too**: "150cc - Live Recordings · 1500 ×
1500 · JPG".
- **This also fixes a size bug.** The caption used to print the decoded bitmap's
  size, and the full-size decode is capped at 2,000 px wide (`MaxViewerWidth`). So a
  3000 × 3000 cover read as 2000 × 2000.
- `AlbumArtService` now reads `ImageInfo` from the same bytes it decodes.
  `DecodeFileFull` reads the file whole and goes through `DecodeBytesFull`.
- It keeps the result in a `ConditionalWeakTable` keyed on the bitmap, and
  `InfoFor(bitmap)` returns it. The cache and its signatures are unchanged.
- **Verified** with the new ThemeLab `--window artview --album X` (or `--artfile
  <image>`), which prints the real viewer's caption:
  - *Saturn Return* reads 1200 × 1200 JPG, and *Live Recordings* 1500 × 1500 JPG.
  - Scratch 3000 × 2400 JPEG and PNG covers decode at 2000 × 1600 but are
    captioned 3000 × 2400 JPG and PNG.

**Leading zeros in the tag dialogs** (session 16). The user fixes "01" to "1" by
hand, so the dialogs must show the zero. The grid still shows the bare number.
- **The dialogs show numbers as the file spells them.** `TagReader.ReadDetails`
  gained `Numbers` (`NumberTexts`: track #, track total, disc #, disc total). They come
  from Xiph `TRACKNUMBER` / `TRACKTOTAL` / `DISCNUMBER` / `DISCTOTAL`, ID3v2 `TRCK` /
  `TPOS` ("01/12"), or APE `Track` / `Disc`. A spelling is used only when it is plain
  digits naming the number TagLib parsed; otherwise the number is shown. The cache
  still holds ints, so nothing changed there and no version bump was needed.
- In the album and selection dialogs, a mix of "01" and "1" reads as "Varies". Typing
  "1" over "01" counts as a change, because keep-unless-changed compares text.
- **TagLib pads every track number it writes**, and has no switch to stop it. Setting
  `Tag.Track = 1` writes `TRACKNUMBER=01` (FLAC) and `TRCK=01/12` (MP3). Setting only
  `TrackCount` rewrites an MP3's `TRCK` padded too. Before this change, every save
  from AudioFool padded track numbers. Disc numbers TagLib writes plainly.
  `TagWriter.WriteNumbers` is now the one place numbers are set. It respells Xiph
  `TRACKNUMBER` (when the number was set) and ID3v2 `TRCK` (when the number or total
  was) plainly afterwards.
- **The track dialog writes every number on Save**, as it always has. So saving any
  change there also unpads that track's "01" track or disc. The album dialog touches
  only the fields you change.
- **Measured** on an 800-file sample of the real library: 9 of 216 MP3s have a padded
  track number, and 6 of 584 FLACs a padded disc number. Examples: Lotus *Hammerstrike*
  (MP3, `02/10`), Magdalena Bay *A Little Rhythm and a Wicked Feeling* and Röyksopp
  *The Inevitable End* (FLAC, disc `01`).
- **Verified**: 11 tests in `NumberSpellingTests` read raw fields back from the files
  on disk. ThemeLab `--window tags` on those three real releases shows "02" of 10,
  "08" / "01", and "01" of "01". `--set "DiscNumber=1;DiscCount=1"` on *The Inevitable
  End* would write only those two. **Not changed:** F2 on the grid's # column starts
  from the cached number, so "01" shows as "1" there, and typing "1" counts as
  unchanged. Use the track dialog to fix those.

**Remove Leading Zeros in Edit Album** (session 16, at the user's request). A
"Numbers" row under Disc, in the album dialog only (`ShowsRemoveLeadingZeros`; not
in the several-tracks dialog).
- **It is enabled only when the album has a padded number.** Beside it: "45 of 89
  tracks", "None found", or "Removed on Save" once pressed. The count is made from the
  same `NumberTexts` the boxes are filled from.
- **Pressing it strips the zero from the three boxes** (track count, disc, disc
  total). A box is filled only when every track agrees, so saving that text to all
  of them is safe. It also sets `AlbumTagEdit.RemoveLeadingZeros`.
- **The writer handles the rest of each track.** It re-sets each number the file
  already has to the same value through `WriteNumbers`, which spells it plainly.
  That covers track numbers, which the album dialog has no box for, and fields
  shown as "Varies". A number the file lacks stays missing. A count or disc edit in
  the same save wins for its field.
- **Verified**: 4 tests in `NumberSpellingTests` (299 in total). ThemeLab's `--set`
  gained `^Zeros` to press the button. *Donkey Kong Country: Tropical Freeze* (MP3,
  89 tracks) reads 45 of 89. *The Inevitable End* goes to disc "1" of "1" with
  `remove zeros=True`. *Saturn Return* is disabled, and pressing it anyway writes
  nothing. Rendered with the album title at full length; the row fits 460 px.
- **The label first sat beside Track Count** and was cut off at 460 px, which is
  why it has a row of its own.
- **Lotus *Hammerstrike* is no longer padded.** The user fixed tracks 1–9 in Mp3tag
  on 2026-09-28, 13:13 to 13:16. That is why `library.json` was not rewritten then.
  The user tags with Mp3tag as well as AudioFool, so a file on the drive can change
  without the app knowing. The next scan's size and time check picks it up.

### Changes from session 17

**PS1 was replaced with a grey-console theme**, at the user's request, from a
written brief: the original grey PlayStation hardware, not a dark games UI. The
rule the user set is that the grey is the main surface and the controller colours
are sparse punctuation, each with one meaning. It keeps the name "PS1", so the
saved setting and the Themes menu are unchanged. It was done in rounds: the user
approved a plan, a first pass shipped, and they sent a screenshot of it running,
with critique. Two revisions followed.

**Where it ended up** (commit `eea12aa`, pushed and installed, 2026-09-29):
- Warm greys, about 15% darker than the brief: shell `#A7A4A3`, surface `#B6B3B1`.
- **Play/Pause is the only coloured key**: green while it shows Play, red while it
  shows Pause.
- Controller-shape labels (removed in session 18): a blue ✕ on ARTISTS, a red ○ on ALBUMS, a green △ on
  the album title.
- The playing row and the seek bar are green, and a library scan fills a yellow bar.
- The grid has no focus bar. There is no pink, and the logo keeps its colours.

The design-system section's *PS1* entry below is the current reference,
including the full list of accent uses. The notes that follow are the history.
**Earlier values in them are superseded**: the first pass's lighter greys, a blue
Pause key, and yellow Previous/Next keys.

- **The palette was given, not chosen**: shell `#C5C1C0`, surface `#D6D2D0`,
  recessed `#AAA6A4`, shadow `#777473`, ink `#242424`. Green `#00AC9F` means
  playing, blue `#2E6DB4` the selected artist and album, red `#DF0024` errors and
  Last.fm "reconnect", yellow `#F3C300` only while scanning. **The user ruled out
  pink** (`#D15A9C` in the brief) entirely. The multi-colour logo is kept as an
  agreed exception.
- **Green, yellow and the greys are close in brightness** (green 1.9:1 on the
  surface, yellow 1.3:1). The user accepted drawing those marks with a 1 px ink
  keyline (`AfStatusKeyline`). Accent-coloured text uses darkened variants that
  clear 4.5:1 (`#245A96` links, `#A3001C` errors).
- **PS1 runs on WPF-UI's Light base.** `ThemeService.SetBase` swaps the
  `ThemesDictionary` instance in `Application.Resources` (Dark for the other two
  themes). *(`SetBase` went in session 18: `App.xaml` now starts on Light.)* Any WPF-UI key the overlay misses then falls back to a light value, not
  white text on grey. The overlay restates both levels of WPF-UI keys: the shared
  palette (`ControlFillColorDefaultBrush`...) and the per-control keys
  (`ButtonBackground`, `TextControlBackground`, `ContextMenuBackground`,
  `ToggleSwitchFillOn`...).
- **WPF-UI's accent is a dark-grey key in PS1** (`#4A4746`, light text). Play,
  Save, Connect, check boxes, switches and the Statistics bars carry no controller
  colour.
- **New tokens**, whose defaults are the old values, so Dark and Vista did not
  change:
  - `AfStrokeTrackSelectionBar`: the track grid's own selection marker, clear in
    PS1 so a selected, playing row shows only green.
  - `AfStateQueue`: shuffle and repeat when on. Ink in PS1.
  - `AfSliderSeekFill`: the seek bar's travelled part.
  - `AfStatBarCaution`: the Statistics missing-tag bars.
  - `AfStatusKeyline` and `AfStatusKeylineThickness`.
- **New slot `AfNowPlayingGlyph`.** The track grid's now-playing mark is a
  template now. Dark and Vista keep the blue note; PS1 draws a green ▶ with a
  keyline.
- **The dialogs paint `AfSurfaceShell` on their root grid.** They had no shell of
  their own, so under PS1 the window behind them was transparent. The old dark PS1
  hid this. The token is transparent in Dark and Vista.
- **Removed from PS1**: the scanlines, the dither, the low-poly line art, the
  Consolas numerals (Segoe UI with `Typography.NumeralAlignment="Tabular"` now),
  and the logo's entrance animation. The row hover fade and the selection marker
  animation remain in `Ps1Motion.xaml` (the marker went in session 18).
- **Fixed on the way: the PS1 slider never drew its travelled part.** WPF-UI's
  implicit `RepeatButton` style still applies with `OverridesDefaultStyle="True"`,
  and it collapsed the segment to 0 px wide. The old blue fill had never shown.
  `Style="{x:Null}"` on the two repeat buttons fixes it.
- **Not done: the tag dialog's ✕ buttons stay ink.** The plan was red when armed,
  but "armed" is the view model's private `_cleared` set, which nothing binds to.
  Showing it would be a functional change.
- **Verified**, with no window on the desktop:
  - ThemeLab renders of the main window, the tag editor, Statistics, Last.fm (setup
    and failing), the Last.fm indicator states, and the logo menu (`--menushot`).
    All used a magenta `--bg` so an unpainted gap would show. There were 0 magenta
    pixels.
  - A pixel count of the main window, logo excluded: 99.9% neutral. Saturated
    pixels are 0.11% (green 0.09%, blue 0.02%, no red, yellow or pink).
  - **Dark and Vista are pixel-identical to the previous commit.** Six renders from
    a build of `129a715` in a scratch worktree were compared: 0 differing pixels.
  - Runtime switching Dark ↔ PS1 works. It has the existing limitation that the grid
    headers keep the previous theme's style until restart, and the accent too (see
    below). The pre-change build does the same.
  - 299 tests pass. The installed build starts (smoke test, closed at once).
  - The user then saw it in the running app and sent a screenshot with
    critique, which led to the revisions below.

**Revised after the user's first look** (same session):
- **About 15% darker, at the user's request** ("a little too light"). Shell
  `#A7A4A3`, surface `#B6B3B1`, shadow `#656362`. The recess `#999593` is only 10%
  darker, so ink on it still clears 4.5:1. Every derived grey moved with them.
  Secondary text went to `#353332` and tertiary to `#3B3938` to keep 4.5:1 on the
  shell. The darkened accent text moved too: links `#143860`, errors `#7A0015`,
  caution `#463700`. The contrast table is in the header comment of
  `Ps1Theme.xaml`, measured, not estimated.
- **Coloured transport keys**, as the user specified at that point. Both of these
  choices were later changed, see below:
  - Play/Pause is green while it shows Play and blue while it shows Pause.
  - Previous and Next are yellow.
  - All three have an ink outline. Glyphs are ink, except a light glyph on blue.
  - These are the one place accents are fills.
  - Implemented as `AfPlayKey` / `AfSkipKey` styles. The defaults in
    `Components.xaml` are WPF-UI's button plus the old `Appearance`, so Dark and
    Vista are unchanged (0-pixel diff again).
- **`Appearance` moved from `MainWindow.xaml` into those styles.** WPF-UI colours
  a *Primary* button in its **template's** triggers, and those outrank every style.
  PS1's Play key is therefore `Secondary` plus its own colours.
- **The grid's keyboard-focus bar is gone** (`AfStrokeSelectionBarThickness` 0).
  The user found the black bar on a selected row distracting. Selection is still
  the grey row.
- ThemeLab gained `--paused 1` (the transport key shows Play).
- Accent share of the window is now 0.35%, up from 0.11%.

**Second round of feedback** (same session):
- **The Pause key is red** (`#DF0024`) instead of blue. It has a light glyph at
  4.2:1, where ink would only reach 3.1:1. Blue is no longer used on the keys.
- **Controller-shape labels** (removed in session 18): an outlined blue ✕ before ARTISTS, a red ○ before
  ALBUMS, and a green △ before the album title over the tracks. The track pane has
  no text label of its own. Each shape is an ink stroke with the colour stroked on
  top, which is the keyline. They use three new slots, `AfPaneMarkArtists` /
  `AfPaneMarkAlbums` / `AfPaneMarkTracks`, which are empty in `Components.xaml`, so
  Dark and Vista are unchanged. Each pane label in `MainWindow.xaml` is now a
  horizontal `StackPanel` of the mark plus the text. The album title is a
  `DockPanel`, so its trimming still works.
- **The scan progress bar is yellow** with an ink outline, matching the scanning
  lamp.
- **Previous and Next went back to plain grey keys** (2026-09-29, the user's
  call). PS1 no longer restates `AfSkipKey`, so they use the neutral default from
  `Components.xaml`. Play/Pause is now the only coloured key. The
  `Style="{DynamicResource AfSkipKey}"` hooks in `MainWindow.xaml` stay, so a theme
  can still colour them.
- ThemeLab gained `--scanning 0.4`.
- Verified: renders of playing, paused and scanning. Dark and Vista are still a
  0-pixel diff against `129a715`. Accents are 0.37% of the window. 299 tests pass.
  The installed build starts.

### Changes from session 18

- **The blue selection bar on Artists and Albums is gone** (PS1), at the user's
  request: the dark-grey row highlight is enough. See the design-system *PS1*
  entry. Verified with a ThemeLab render: 0 blue pixels at the selected rows'
  left edges. 299 tests pass. Installed.
- **The controller-shape pane marks are gone too** (the blue ✕, red ○ and green
  △ before ARTISTS, ALBUMS and the album title), at the user's request. PS1 no
  longer fills `AfPaneMarkArtists` / `AfPaneMarkAlbums` / `AfPaneMarkTracks`, so
  they fall back to the empty templates in `Components.xaml` and take no space;
  the labels now line up with the row text, as in Dark. The slots stay in
  `MainWindow.xaml`. Blue is now used only for links. Verified with a ThemeLab
  render; installed.
- **No focus ring on a focused artist or album row** (PS1), at the user's
  request: the ink outline a click leaves on the row. New token
  `AfBrowserRowFocusInset` (default 1, the old `AfFocusRingInset`; PS1 0) drives
  only the two rings in `AfBrowserRowTemplate`, so buttons, Statistics rows and
  the other controls keep their focus rings. The arrow keys move the selection
  in these lists, so the grey row still shows where the keyboard is.
  - ThemeLab gained **`--focusrow ArtistList|AlbumList`**, which focuses the
    selected row. `--focus` focuses the `ListBox`, which draws no row ring, so it
    could not show this state.
  - Verified: in PS1 a focused row renders pixel-identical to an unfocused one,
    for both lists. Dark still draws its ring (1,144 px differ between the two
    focus renders). 299 tests pass. Installed.

**Dark and Vista were removed; PS1 is the only theme** (at the user's request, to
stop spending effort maintaining themes they don't use).
- **Gone**: `Themes/VistaTheme.xaml`, `ViewModels/ThemeItem.cs`, the Themes menu,
  `MainViewModel.ThemeItems` and its handler, `AppSettings.Theme`,
  `ThemeService.Names` / `Backdrop` / `SetBase`, and runtime switching. ThemeLab
  lost `--theme`, `--switch` and `--from`.
- **Changed**: `ThemeService.Apply()` takes no argument and always applies PS1.
  `App.xaml` (and ThemeLab's `LabApp.xaml`) start on WPF-UI's Light base. Every
  window says `WindowBackdropType="None"` in XAML rather than setting it in code.
- **Kept**: `DesignTokens.xaml` and `Components.xaml` as the base layer under PS1.
  See the design-system section for why they weren't folded together.
- **Verified**: ten ThemeLab cases rendered before and after on magenta. All are
  0 pixels different with 0 magenta, except the logo menu, which is 80 px shorter
  with Themes gone. 299 tests pass. The installed build starts under the shell's
  stale settings, which still say `"Theme": "Vista"`, and shows the main window.

**The title-strip seam is gone** (the user's request). A 1 px warm-grey line
(`AfStrokeWarm`, `#8F8B8A`) ran the full width under the title bar and showed in
the gaps between and beside the panes. The `Border` in `MainWindow.xaml` and the
token (in both `DesignTokens.xaml` and `Ps1Theme.xaml`) were deleted outright
rather than made transparent, now that there is only one theme. Verified: the
render differs from the previous one in exactly one row, 1,300 px, and nowhere
else. Installed.

**The output readout moved from the status bar to under the volume slider**
("Shared 96 kHz/32-bit", "Exclusive 192 kHz/24-bit (bit-perfect)"), at the user's
request. It is right-aligned to the slider, in the small type size, with the
device name still in its tooltip.
- **It takes no layout space.** The volume group is now a `Grid` holding the old
  slider `StackPanel` and a zero-height `Canvas` at its bottom, with the readout
  at `Canvas.Right="0"`, `Canvas.Top="6"`. A Canvas neither measures nor clips
  its children. So the slider stays level with the seek bar, and the long
  exclusive readout runs left under the duration rather than widening the column
  and resizing the seek bar whenever the mode changes.
- **It sits outside the dimmed volume group**, so it stays at full strength in
  exclusive mode, which is when it matters.
- ThemeLab's sample readout now uses the real format, and **`--output "<text>"`**
  overrides it.
- **Verified**: shared and exclusive renders both fit inside the deck with no
  overlap. A pixel diff against the previous render changed only the two
  readout regions: the new one under the slider and the old one in the status
  bar. 299 tests pass. Installed.

### Changes from session 19

- **A queued track now shows its new tags when it comes up.** Before this, a track
  edited (in the grid or a dialog) while it waited in the queue came up with its old
  title and artist in the now-playing bar and window title. It was also scrobbled
  under them, and the grid's now-playing note didn't show on its row. The cause:
  `AudioEngine` plays the `Track` objects its queue was built from, and a save
  replaces them in the library with new ones.
  - **The fix is in the view model, not the engine.** `OnEngineTrackChanged` looks
    the engine's track up by path (`MainViewModel.LibraryCopyOf`) and uses the
    library's copy for `NowPlaying`, the scrobbler's `TrackStarted` and the art. It
    falls back to the engine's copy if a rescan dropped the file. The engine's queue
    is untouched, so `engine.CurrentTrack` can still be stale. Anything new that
    reads it for tags should go through `LibraryCopyOf` too. The scrobbler's
    `Advance` compares by path, so it is unaffected. `ApplyInlineEditAsync` uses the
    same helper for the lookup it already did.
  - **Verified** with the new ThemeLab **`--window queue`**, which runs the real
    engine silently (shared mode, volume 0, silent fixtures) over the four scratch
    tracks of `--window edit`. It starts One, pauses, edits Three's title and Four's
    artist, and resumes. It then checks the now-playing title and artist, the window
    title, the scrobbler's track and the note for three hand-overs: a gapless one
    into the unedited Two (the control), Next into Three, and gapless into Four.
    Before the fix, Three and Four were stale on every check, and Two passed. After
    it, all three pass, with `engine.CurrentTrack` still showing the old title.
    `library.json` hash unchanged, and the scratch folder deleted. 299 tests pass.
    Installed; the installed build starts.
- **A retag of the playing track reaches the scrobbler** (later in session 19).
  `ReplaceTracksInLibrary` swapped `NowPlaying` but not the tracker's `Track`, so
  that play would have scrobbled under the old tags. It now calls
  `LastFmScrobbler.TrackRetagged`, which calls `PlayTracker.Retag`. That swaps the
  track when the path matches and leaves the play itself alone: time heard, start
  time and whether it has scrobbled. "Now playing" is re-sent only if the
  `ScrobbleEntry` it would show changed, so a comment or cover save sends nothing.
  4 new tests in `ScrobblingTests` (303 at that point). It only became reachable
  with the next change: until then, the playing track could not be saved at all.
- **The playing track and the next one can be saved now.** Until this change, any
  save to a file the engine had open failed with "the file may be open in another
  program". That was the playing track (paused included) and the next one, opened
  ahead for the gapless handover (`_prefetchedStream`). It failed from the grid
  and the dialogs, for FLAC and MP3 alike.
  - **The cause, measured** against a paused stream: opening for writing with
    `FileShare.None` is refused, and with `FileShare.ReadWrite` it is allowed.
    BASS (`Bass.CreateStream(path, ...)`) shares its handle. TagLib's default
    `LocalFileAbstraction` opens for writing unshared, and that was what failed.
  - **The fix**: `TagWriter` opens files through its own `SharedFile`
    `IFileAbstraction`, which shares reads and writes. Every save goes through
    it. Reads (`TagReader`) are unchanged.
  - **Measured before building** (scratch probe, no sound device, on copies of a
    real FLAC, MP3 and DSF). Each copy was decoded while being saved, then
    compared sample by sample with an untouched copy:
    - A small edit (title) is written in place. The size doesn't change, and the
      open stream's output is **bit-identical**, for all three formats.
    - A save that grows the tag (a 300 KB comment) moved the MP3's audio by
      599 KB, and grew the FLAC by 286 KB. The open stream then read the wrong
      bytes: nearly every sample in the next 6 s differed, up to full scale. It
      would audibly jump back and lose its end.
    - In every case, a fresh stream on the written file matched the original
      exactly. Only a stream already decoding the file is hurt.
  - **So a resizing save is refused for a file playback holds.** This was the
    user's choice, over reopening the stream or accepting the jump. The engine's
    new `HoldsFile(path)` answers under its lock. The view model passes it to
    `WriteTrackTags` / `WriteAlbumTrackTags` / `WriteSelectedTrackTags` as
    `holdsFile`. For a held file, `SaveTags` makes the save on a scratch copy in
    `%TEMP%` (`AudioFool-trial-*`, same extension, deleted afterwards). If the
    copy changed size, it refuses with "it is playing or up next, and this change
    would rewrite the whole file. Save it again when it isn't loaded" (**superseded in
    session 37**: such a save is now made while the engine lets go of the file). Otherwise
    it makes the real save.
    - The usual trigger is **Edit Album Tags with a new cover while the album
      plays**. The other tracks and the folder `cover.jpg` are written; the
      playing and next tracks are named as failed, and re-saving the album later
      fills them in.
    - A held DSF costs a full copy (about 330 MB) per save.
    - Not handled: a stream opened *during* a resizing save, if the track changes
      at that moment. The window is the length of one save.
  - **Verified**:
    - 8 tests in `TagWriteSharingTests` (**311** in total). They cover: a save
      against a BASS-style open handle; a held file taking a same-size save; a
      held file refusing a resizing one and staying byte-identical, with no trial
      file left; and the same resizing save succeeding when nothing holds the
      file. The MP3 fixture has no tag, so any title grows it. The same-size test
      seeds it with one save first, which gives it the padding real files have.
    - ThemeLab `--window queue` against the real engine. `HoldsFile` is true for
      the playing and prefetched tracks and false beyond them. The prefetched
      track saves, then plays through the gapless handover with its new title.
      The playing track saves, and the now-playing bar and scrobbler follow. A
      300,000-character title on the playing track is refused and leaves the file
      byte-identical. Playback then resumes.
    - Installed; the installed build starts.
  - Session 14's note that the now-playing note "had been disappearing after any
    tag save of the playing track" can't have been observed: that save always
    failed before this change.
- **Darker banding in the track grid** (PS1), at the user's request. The
  alternate row (`AfSurfaceRowAlternate`) went from `#B2AEAD` to `#AEABA9`: 8
  levels under the panel `#B6B3B1` instead of 4. That is where the shared hover
  grey sat, so hover on a banded row would have vanished. The grid now has its own
  hover, **`AfSurfaceTrackHover`** `#A8A5A3`, between the band and selection
  (`#A19D9C`, unchanged). This mirrors `AfSurfaceTrackSelected`. The browser
  lists keep `AfSurfaceRowHover`, unchanged, since they have no banding.
  Verified with a ThemeLab render: the banded rows sample at `#AEABA9`, and a
  pixel diff against the previous render changes only those rows. The hover
  state can't be rendered without a mouse, so it is unseen. Installed.
- **The search box is lighter than the other text boxes** (PS1), at the user's
  request. They thought it had changed colour; it hadn't since `eea12aa`, and it
  was the shared recess `#999593`. They chose to take it back to the first grey
  pass's recess, **`#AAA6A4`**, for the search box alone. Hover `#AEAAA8` and
  focus `#B1ADAB` keep the old +4 / +7 steps. It has a style of its own,
  `AfSearchBox`. That is a plain `BasedOn` WPF-UI's `TextBox` in
  `Components.xaml`; the PS1 version restates the three `TextControlBackground*`
  keys in its `Style.Resources`. So the dialogs' text boxes, the slider tracks
  and the art mats keep `#999593`.
  - At this shade the box is only 3 levels off the title strip (`#A7A4A3`). It
    reads as outlined and flat rather than recessed. The user was shown this.
  - Verified with ThemeLab: rest `#AAA6A4`, focused (`--focus SearchBox`)
    `#B1ADAB`. The main window's diff is confined to the box (x 76–479, y 7–40),
    and the tag dialog is 0 px different. Installed.

### Changes from session 20

The user reported that in-place editing in the track grid didn't work well: the slow
click didn't open an edit, and Enter didn't carry on to the same field on the next row.

- **The slow click never worked with a real mouse.** When the second click lands on the
  cell that already has focus, the grid tries to open an edit of its own on mouse-down.
  `TrackGrid_BeginningEdit` refuses that attempt, which is right, but it also stopped the
  slow-click timer that the same click had just started. Session 14 missed this because
  it called `ArmSlowClick` directly. Now the timer is stopped only when an edit really
  opens.
- **Enter now opens the same field on the next row**, so a column can be typed straight
  down (`SaveAndEditNextRow`). Esc stops. On the last row, Enter just saves. The "next"
  row is chosen before the save, so a renumbered row that re-sorts doesn't change it.
- **A save no longer loses the grid's place.** Every save rebuilds the track list
  (`OnSelectedAlbumChanged` clears `Tracks`), which emptied the grid's selection and its
  current column. `OnTracksChanging` now records the selection (by path, because the
  save replaces the `Track` objects), the current cell and whether the grid had focus.
  `RestoreGridPosition` puts them back at `Loaded` priority. Another album's rows match
  nothing, so choosing a different album behaves as before.
- **The next row's edit opens after the rebuild**, since opening it earlier would be
  cancelled by the rebuild. `PendingEdit` is the target:
  - `RestoreGridPosition` opens it once the rows are back.
  - A save that writes nothing, or fails, never rebuilds, so the save's completion opens
    it instead.
  - Each Enter gets its own `PendingEdit`, so an earlier save that finishes late can't
    open a later target.
  - `OpenPendingEdit` selects the row again rather than trusting the current selection.
    After a commit, WPF sometimes moves focus, and with it the selection, back to the row
    just edited, and that can happen before the rebuild records the selection. It
    focuses the edit box at `ContextIdle`, after the grid has settled its own focus.
- **A rebuild in the middle of an edit keeps the edit.** Before, the edit was cancelled
  and the half-typed text was lost. Now its text and cursor position are kept, and it
  reopens once the rows are back. This covers a scan, or an earlier save, landing while
  you type.
- **Verified** with ThemeLab `--window edit`, which gained three checks:
  - **Real click**: routes mouse down and up through the grid's own handlers onto the
    focused cell. It failed on the old code and passes now.
  - **Enter walk**: after the save's rebuild, # is open and focused on the next row. An
    unchanged Enter also moves on, Esc stops, and the last row just saves.
  - **Rebuild mid-edit**: the edit comes back with "Half typed" still in it.
  - All three passed in 8 of 8 runs. Before the last two fixes, the Enter walk failed
    about one run in four, which is how the focus race was found.
  - `library.json` hash unchanged, 311 tests pass, `--window queue` still passes, and
    the installed build starts.
  - **Not yet tried by the user** with a real mouse and keyboard.
- **Known gap**: while the save before an Enter is still running (the tag write plus
  the rebuild, and behind the previous save's `library.json` write), no edit is open, so
  anything typed in that moment is lost.

### Changes from session 21

**Clicking the ARTISTS header toggles the artist order** between A–Z and most recently
added first, at the user's request. The header reads "ARTISTS · RECENT" in that mode.
**The app always opens A–Z** (the user's request). The toggle lasts for the session only
(`MainViewModel._artistsByRecent`). It was first saved as `AppSettings.ArtistsByRecent`,
which has been removed; a leftover key in `settings.json` is ignored on load and dropped
on the next save.

- **"Added" is the file's creation time, not its modified time.** The user asked for
  "most recently updated", and that was built first, from `ModifiedUtc`. The real
  library showed why it doesn't work: about 10,400 files were rewritten on 24–25
  September, most likely a bulk retag, so the list was a big tie, and any tag edit would
  jump an artist to the top. Creation time is when the file arrived on the drive. A
  copy sets it, and tag saves leave it alone: TagLib writes in place, and a test checks
  this. In a 400-file sample, 85% were created in July (the initial copy), with a
  steady trickle since. The user chose "recently added".
- **`Track.AddedUtc`** is cached, and omitted from JSON while null. `ArtistGroup.LastAddedUtc`
  is the newest across the artist's tracks. `SortRules.SortArtistsByRecent` orders
  newest first, and ties fall back to A–Z.
- **No cache version bump and no re-read.** The creation time comes free with the stat
  the scan already makes (`FileStamp.CreatedUtc`, an init-only member, not part of the
  stale check). A reused track that lacks it gets it there. `ScanSummary.Backfilled`
  counts these and makes `AnyChanges` true, so the cache is saved and the view rebuilt.
  Measured read-only on the real library: 0.5 s, all 26,795 tracks. Top of the list:
  Connor Kaminski, Keyan, Loam, Ro1 (all 28 September). 75 artists have additions since
  August; the 424 from the July copy tie and fall back to A–Z. The installed build's
  smoke-test launch did this for real, and `library.json` now carries the dates.
- **A toggle starts again at the top** of the new order and selects its first artist
  (`ApplyToView(keepSelection: false)`), as startup does. It first kept the selection.
  The user found that dragged them down to wherever 150cc, the A–Z first artist the
  app opens on, landed in the recent order. Verified with `--clickartists 1
  --clickfrom 250` in both directions: the first artist is selected and the scroll
  offset is 0.
- **Caveat:** copying the library to a new drive resets every creation time, which
  would make the whole library one tie again.
- **The header is a `Button` with `Style="{x:Null}"` and a bare template**, so the A–Z
  state renders pixel-identical to before (0 px diff on magenta). Hover and keyboard
  focus underline the label. A focus-ring border was tried first, but it added 2 px of
  height and pushed the list down. There are two fixed labels, not one bound label,
  because `LetterSpacing` applies once and doesn't follow text changes.
  `BoolToVisibilityConverter` gained `ConverterParameter=Inverse`.
- **Verified**: 7 new tests (318 in total). ThemeLab renders of both states. ThemeLab
  `--window click --clickartists 1` clicks the header through its automation peer on the
  real library: the selection is kept, the tooltip flips, and `settings.json` is
  restored byte for byte. ThemeLab loads the cache without scanning, so every date
  there reads as unknown. The real order was checked by a headless probe instead. New
  ThemeLab switch: `--artistsort recent`.

**Also: the Enter walk from session 20 still has a timing gap.** Re-running `--window
edit` found the next row's edit box sometimes opens *without keyboard focus*, about 1 run
in 10 to 15. Session 20's "8 of 8" was luck. `OpenPendingEdit` now looks the cell up
again when it focuses the box, and retries once at `ApplicationIdle`; straight after a
rebuild, the row may not be realised yet. That brought it to 1 failure in 16, and not
to zero. When it fails, focus sits outside any cell, and adding tracing hides the
failure. The harness now logs the focused element's visual chain at that point, to
find it next time. **Ask the user** whether, in the running app, the next row's box
ever opens without taking their typing.

**The window opens where it was last closed** (later in session 21, the user's request).
- **Saved on `Closing`** as `AppSettings.Window`, a `WindowBounds`: the normal
  rectangle in physical pixels, plus whether the window was maximised. **Applied in
  `SourceInitialized`**, before the window is first shown, so it never appears anywhere
  else first. With nothing saved, or a spot that's no longer reachable, it keeps
  `FitToWorkArea`'s centred size, as before.
- **Win32, not WPF's Left/Top/Width/Height** (`Services/WindowPlacement.cs`). The app
  is PerMonitorV2, where a DIP is a different number of pixels on each monitor, and WPF
  doesn't see Aero Snap. Capture uses `GetWindowRect` for a normal window, so a snapped
  window keeps its snapped spot. For a maximised or minimised window it uses
  `GetWindowPlacement`'s normal rectangle, converted from workspace to screen
  coordinates (they differ when the taskbar is on the top or left). Minimised-while-
  maximised comes back maximised. Apply uses `SetWindowPos`, twice if needed, because
  arriving on a monitor with a different DPI rescales the window once. It then sets
  `WindowState = Maximized` if saved that way.
- **Reachability** (`WindowBounds.IsReachableOn`, in Core, 9 tests): at least 120 px of
  a 32 px title band must land on one monitor's current work area. This rejects an
  unplugged monitor, a smaller remote-desktop screen, and a title strip off the top or
  behind the taskbar.
- **ThemeLab closes the real MainWindow**, which now saves settings. It restores
  `settings.json` byte for byte around that `Close()`, so a render can't store its
  -20000 position.
- **Verified**: ThemeLab **`--window placement`** runs apply-then-capture on a window
  that gets a handle and is never shown (`IsWindowVisible` false throughout). It passes
  for the primary, a window hanging off an edge, maximised, and one spot on each of the
  three monitors: (0,0)–(3440,1392) primary, (3440,11)–(6880,1403) and
  (-1920,10)–(0,1042). A spot 50,000 px off is refused. **All three monitors are
  96 dpi, so the DPI-rescale retry has not been exercised.** 327 tests pass. Not
  launched from the shell: that instance would save into the stale container
  settings.

### Changes from session 22

The user pointed AudioFool at a copy of the library on a micro SD card (`E:\Music`,
exFAT, label "M", 26,795 tracks; the SSD `D:` was not plugged in). The app said "No
audio files found". The files were fine: the scanner's own walk found all 26,795 in
0.4 s. The folder list was the problem. Libraries showed `C:\Users\MarcusRenlund\Music`,
`E:\Music` and **`E:\Music` again**, all unticked.

- **How the duplicate happened.** `E:\Music` had been added by hand while the list
  still had `D:\Music`. The next start found `D:\Music` missing, confirmed the same
  files on `E:` and re-pointed that entry to `E:\Music`. Nothing checked whether it
  was already listed. Each entry has its own tick, and a track is hidden if *any*
  entry covering it is unticked. The menu closes after every click, so ticking "both"
  easily ticks one twice. `C:\Users\...\Music` is `AppSettings.WithDefaults`, which
  adds the Windows Music folder when the list is empty, so the list was empty at
  some point.
- **Fixes**, in the new `AudioFool.Core/Library/MusicFolderList.cs` (`Normalize`,
  `SameFolder`, `Distinct`, `WithoutFolder`) and `MainViewModel`:
  - Duplicates (ignoring case and a trailing separator) are merged at startup. The
    merged entry is ticked if any copy was, and the settings are re-saved.
  - A relocation onto a folder that is already listed drops the old entry, which
    keeps the listed one's tick, and de-duplicates the rebased cache by path.
  - Add folder uses the same comparison, and stores the normalised path.
  - **"All N tracks are in unticked folders. Tick a folder under Libraries…"**
    when tracks exist but every one is hidden. "No audio files found" is now shown
    only when there really are none.
  - **"Add folder…" is no longer a checkable item.** A `MenuItem` that is its own
    container is given the parent's `ItemContainerStyle`, which made it checkable and
    bound its tick to nothing. It and the new item set
    `Style="{DynamicResource {x:Type MenuItem}}"` locally, which WPF leaves alone.
- **Remove folder** (at the user's request): Libraries → Remove folder ▸ lists every
  folder. Clicking one stops watching it and takes its tracks out of the library and
  `library.json`. Tracks that another folder still covers (a parent or child) stay.
  Nothing on disk is touched; Add folder brings it back at the cost of a tag read.
  It refuses while a scan runs, since the scan would put the tracks back. There is
  no confirmation. `RemoveFolderCommand` takes the `FolderFilterItem`, bound through
  the `Proxy` from a second `CollectionViewSource` (`RemoveFoldersSource`).
- **Verified**:
  - 9 tests in `MusicFolderListTests` (**336** in total).
  - ThemeLab **`--window folders`** (new) against the real card: `[E:\Music,
    e:\music\, E:\Music]` merges to one; the user's case (`D:\Music` plus a
    hand-added `E:\Music`, only the card in) starts with one ticked `E:\Music` and
    26,795 tracks; the unticked message; Remove leaves 0 tracks and an empty cache.
    Settings and `library.json` restored byte for byte.
  - ThemeLab **`--libshot <png>`** (new) renders the Libraries submenu and prints each
    item's check state. It confirms Add folder is no longer checkable and that each
    Remove row carries `RemoveFolderCommand` with its folder.
  - Installed. **Confirmed by the user** in the running app: one ticked `E:\Music`,
    the `C:\Users\...\Music` entry removed with Remove folder, library showing.
- **Known, not fixed: the card's files all look changed.** exFAT stores write
  times to the second (the card's read `…:52.0000000Z` where NTFS on the SSD has
  `…:50.5608732Z`), so `Track.MatchesFile` fails for nearly every file, and the first
  start off the card re-reads every tag: **6 minutes** from the SD card, with the
  cached library on screen throughout. Later starts off the card are quick, because
  the cache then holds the card's times. Switching between the SSD and the card
  pays it each time. A ≤ 2 s tolerance when the size matches would avoid it. **The
  user declined it for now** (2026-09-30); don't build it unasked.
- **The card is a near-exact copy.** Checked against the cache as saved on 29
  September, 15:04 (the SSD itself wasn't plugged in): all 26,795 tracks are on the
  card with matching sizes, and it has no audio the cache lacks. **One file is
  older**: `150cc\[2016] Show Recordings\Show 1.flac`, modified on the SSD 28
  September 13:02, on the card 24 September 08:48, the same size. Every cached tag
  matches, and the card's copy has no genre, comment, publisher or composer. So the
  edit was to something the cache doesn't record: a detail field, embedded art, or a
  number's spelling. Comparing the two files needs the SSD. The user was told to copy
  it over.

### Changes from session 23

- **A broad PS1 "hardware" restyle was built and reverted** at the user's request
  (lighter raised headers and deck, darker recessed lists, bevels everywhere, darker
  text). Never committed. The user now points out specific fixes one at a time; make
  the targeted change asked for rather than proposing another sweeping restyle.
- **Album header art is 135 px** (`AfSizeArtHeader`, was 104). The user tried 150 in the
  running app, after ThemeLab mockups at 104, 156 and 208, then settled on 135. The header art already decodes at 320 px
  (`AlbumHeaderArtWidth`), so it stays sharp up to about 200% scaling. The header grows by 31 px, about
  one fewer track row at 900 px tall.
- **The album facts (title, artist, year, duration) sit at the top** beside the art,
  not centred on it: `VerticalAlignment="Top"` on the header's text `StackPanel` in
  `MainWindow.xaml`.
- **The search box has no placeholder text** (`PlaceholderText=""`, was "Search"), the
  user's own edit. The magnifier icon still marks it, and its automation name is still
  "Search".
- Verified with a ThemeLab render: the frame measures 135 px and the title starts
  level with the art's top. 336 tests pass. Installed.

### Changes from session 24

- **An album row shows its full title as a tooltip** after 1 s of hover, only when
  the title is trimmed. The tooltip sits on the row's `Grid` in the Albums
  `DataTemplate` (`ToolTipService.InitialShowDelay="1000"`), and
  `AlbumRow_ToolTipOpening` cancels it when the title fits. It measures the title
  with `FormattedText` against the `TextBlock`'s `ActualWidth` at hover time, so a
  resized pane needs nothing. The `Grid`'s `Tag` carries the title `TextBlock`.
- **Verified** with the new ThemeLab **`--albumtips 1`**, which raises
  `ToolTipOpening` on each realised album row and prints shown or hidden. Run it
  with `--window click --click FLAC --search "Metal Gear"` to get long titles: the
  two that fit are hidden and the seven trimmed ones shown, matching the user's
  screenshot. 336 tests pass. Installed; **confirmed by the user** in the running app.
- **Bit-Perfect greyed out on another computer** (question only, nothing changed).
  The v0.1.0 release zip carries all 13 BASS DLLs. The button is disabled when
  `BassRuntime.ProbeOutputDevice` finds no exclusive-mode rate on the default device
  at startup: Windows' "Allow applications to take exclusive control" unticked,
  Bluetooth/virtual devices, or the device changed after launch (it probes once).
  ~~Offered: re-probing when the default device changes~~ Done in session 37, with
  output following the device. (A tooltip saying why it is disabled was turned down
  in session 37, along with the chip's tooltip.)

### Changes from session 25 (2026-10-01): new PS1 theme, foundation

The user has a full design for a new, lighter PS1 theme in `design/`: `theme-spec.md`
(source of truth), `theme-tokens.json`, `progress.md` (the five-session plan, with
notes and decisions) and `screenshots/`. **Read `design/progress.md` before any theme
work**; it supersedes the design-system notes below for anything the new theme
covers. Work is on `main`, no branch, at the user's request.

- **One central theme from `theme-tokens.json`**, embedded in the exe and loaded first
  in `ThemeService.Apply()`. Resources are named by JSON path (`color.panel.bg`,
  `type.albumTitle`, `albums.rowHeight`). XAML reaches them with `{DynamicResource}`,
  `{theme:Token}` (converts a number to the property's type) and `{theme:Thickness}`.
  The full mapping and its one limit (style setters) are in `design/progress.md`.
- **No screen changed yet.** The old `Af*` / `Ps1Theme.xaml` resources still drive
  every window. Seven ThemeLab renders are 0 px different from before.
- **ThemeLab `--window tokens`** checks all 332 resources from the real MainWindow,
  the XAML usages, and the font files, and draws a specimen sheet. It exits 1 on a
  problem.
- **Fonts**: WPF resolves "Segoe UI Variable Text" to the real variable font, with
  real 400 and 600 faces.
- `CLAUDE.md` was UTF-16, which git treats as binary; it is UTF-8 now.
- 27 tests in `ThemeTokensTests`, **363** in total.

### Changes from session 26 (2026-10-01): new PS1 theme, title bar and panels

Step 2 of `design/progress.md`, which has the details, measurements and decisions.

- Title bar, the three panel shells, and the Artists and Albums rows are on the central
  theme. The new components are in `src/AudioFool/Theming/Chrome.xaml` (keys `theme.*`).
- **No horizontal scrolling anywhere**, and vertical scrollbars are hidden (the user's
  call). The window's minimum width is calculated from the tokens so the song table fits:
  1,277 px today (was 900).
- `LetterSpacing.Em` spaces labels by em. `MainWindow.IsTrimmed` handles the album
  title's two-line clamp.
- ThemeLab: `--winhover Minimize|Maximize|Close` (WPF-UI's own hover on one window
  button) and `--type "<text>"` (text in the search box).

### Changes from session 27 (2026-10-01): new PS1 theme, album header and song table

Step 3 of `design/progress.md`, which has the details, measurements and decisions.

- The album header and song table are on the central theme (`theme.song*` in
  `Theming/Chrome.xaml`). Column widths, alignments and text styles come from
  `songTable.columns` through `MainWindow.ApplySongTableLayout`. The 22 px music-note
  column is gone; the now-playing triangle sits in the # cell, flagged by the inherited
  `TrackRow.IsNowPlaying`.
- **Column auto-fit is removed** (the user's call). Columns can still be resized and
  reordered by dragging, and headers still sort, with no arrow. The header lost its
  disc-count line. Duration reads "1:06:27" (the clock format; the user overrode the spec).
- ThemeLab: `--songprobe 1` prints the header and table geometry and each row's colours.
  `--longalbum N` gives a 100+ track album, `--longtitle "<t>"` a long header title,
  and `--window clicks` checks that a double-click plays the clicked row (silent,
  scratch tracks).
- **Two-line title clamp fixed**: layout rounding broke WPF's trimming, so long album
  titles showed one line and "…". Clamped type styles now turn layout rounding off
  (`TokenResources`). ThemeLab `--albumprobe 1` prints each album title's clamp;
  `--clampprobe "36,44,53"` renders the longest at each MaxHeight (`--clampstack`,
  `--clampround 0` to experiment).
- 366 tests. Installed.

### Changes from session 28 (2026-10-01): new PS1 theme, playback bar and status bar

Step 4 of `design/progress.md`, which has the details, measurements and decisions.

- The playback and status bars are on the central theme (`theme.transportButton`,
  `theme.slider`, `theme.chip` and friends in `Theming/Chrome.xaml`; the molded
  button face is `Theming/MoldedFace.cs`). The Shuffle button lines up with the start
  of the song list, measured live by `MainWindow.AlignPlaybackBar`, so it follows
  the splitters.
- **New behaviour:** the speaker mutes and unmutes (restoring the level;
  `Core/Playback/VolumeState`), and the status bar shows the library size in whole GB
  (`Core/Library/LibrarySummary`). The output readout reads "Shared · 96 kHz / 32-bit
  (resampled)" / "Exclusive · 44.1 kHz" (`Core/Playback/OutputReadout`).
- **Minimum window width is now 1,422 px**, so the seek track keeps at least 120 px.
- ThemeLab: `--playprobe 1` measures both bars; `--shuffle 1`, `--repeat all|one`,
  `--muted 1`, `--exclusive 1` (settings file restored afterwards) and
  `--albumswidth N` set up states for it.
- 384 tests. Installed.

### Changes from session 29 (2026-10-01): new PS1 theme, polish (step 5)

Step 5 of `design/progress.md` (parts 1–3), which has the details, measurements and decisions.

- Focus outlines, accessible names, a working Tab order, Escape clears search (parts 1–2).
- Part 3: header title box matches the mockup (39 px); the Last.fm chip shows **only
  while disconnected or needing reconnect**; the empty state, the in-place edit box,
  tooltips, context menus and the logo drop-down are on the central theme (tooltips
  and menus app-wide, dialogs included). Empty-state wording is
  `Core/Library/EmptyStateText` (tested).
- ThemeLab: `--empty library|search`, `--popupshot <png>` (menus and a tooltip drawn
  without opening a popup), `--dpi`, `--focusvisual`, `--peers`, `--tabwalk`. The
  `--window edit` mode must run from ThemeLab's default `bin\Release\...` folder: it
  finds the test fixtures relative to its own exe.
- 394 tests. Installed.

### Changes from session 30 (2026-10-01): new PS1 theme, dialogs (step 6)

Step 6 of `design/progress.md`, which has the details, measurements and decisions.
The spec doesn't cover the dialogs; the user chose to match the main window using
the existing tokens, one dialog at a time.

- All five dialogs (art viewer, Last.fm, Statistics, cover art search, Edit Tags) are
  on the central theme and use **no `Af*` resource**. Shared pieces in
  `Theming/Chrome.xaml`: `theme.dialogTitleBar` + `theme.dialogTitle` (set
  `Header="{DynamicResource theme.dialogTitle}"` on the bar itself: WPF-UI sets
  `Header` locally), `theme.dialogButton` (`.primary` is semibold), `theme.dialogTextBox`
  (`.multiline`), `theme:Placeholder.Text` (`Theming/Placeholder.cs`),
  `theme.dialogIconButton` + `theme.clearGlyph`, `theme.checkBox`, `theme.link`.
- The user's calls: light buttons, primary told apart by weight only; coloured window
  buttons on dialogs; errors and cautions in `text.heading` semibold, no colour;
  Statistics' missing-tags bars yellow; no focus outline on Statistics rows.
- **Selection grey only reads on panel grey** (`#BAB7B2` against the window's
  `#BAB7B3`), so lists in dialogs sit in a `theme.panel`.
- ThemeLab: `--window artview` renders (`--artfile` for any image); the dialog modes
  raise `Loaded` on the title bar (`RaiseLoaded`) so WPF-UI colours the window buttons,
  and print title bar, fields and buttons. A dialog's last bitmap row can show magenta
  when its content height isn't whole: ThemeLab rounding, not a gap.
- ~~**Still to do:** delete the old theme files.~~ Done in session 31.
- 394 tests. Installed.

### Changes from session 31 (2026-10-01): new PS1 theme, old theme files removed (step 6, done)

The last item of `design/progress.md`, which has the decisions. **The new theme is now
the only one**: the app's look comes from `theme-tokens.json` (via `TokenResources`)
and `Theming/Chrome.xaml`, over WPF-UI's Light base, and nothing else.

- **Deleted**: `Themes/DesignTokens.xaml`, `Components.xaml`, `Ps1Theme.xaml`,
  `Ps1Motion.xaml` (the whole `Themes/` folder), every `Af*` resource, and
  `ThemeService`'s accent pinning. `MainWindow` lost the `AfWindowDecor` slot (the
  `color.window.bg` border already covered it).
- **No WPF-UI key overrides were needed in their place.** With `Ps1Theme.xaml` gone, 154
  of the 161 WPF-UI keys it restated fall back to WPF-UI's Light values, and none of them
  shows: every visible piece has a template of its own or reads tokens. The one
  exception was the filter chip's hover and press (a stock `ui:Button`), which now set
  `control.faceHover` / `status.chipBorder` / `text.primary` like `theme.chip`.
- **WPF-UI's accent** is now `color.control.iconNeutral` (was a hard-coded `#4A4746`).
  Nothing visible reads it; it keeps the Windows accent out of any stock state.
- **The logo menu's items are regular weight** (the user's call), like the context menus.
- **Verified**, against a ThemeLab build of HEAD in a scratch worktree, on 35 renders on
  magenta: the main window in eleven states (including 125%), the menus, tooltip and
  context menu, and every dialog in every mode. All 0 px different, apart from the three
  logo drop-down renders, which are 5–10 px narrower for the regular weight, and 0 px
  different from an intermediate build that changed only the weight. New ThemeLab **`--brushdump 1`** writes every
  brush and corner radius held by every element beside each PNG, including the hover,
  press and disabled brushes a stock control holds ready, which a render can't show. That
  is what found the chip. **`--dumpkeys <file>`** gives `--dump` a key list. Also: the
  token check, `--tabwalk 18`, the in-place edit suite (with `library.json` and
  `settings.json` byte-identical afterwards) and 394 tests. Installed; the installed
  build starts.
- **Found, not fixed**: ThemeLab draws the main window at 1554 × 978 inside a 1720 × 1080
  bitmap, so the main renders have magenta outside the window, at HEAD as well. Probably
  the saved window placement in the shell's container `settings.json` (session 21).
  `--artmenu` had found no menu since session 27, because it looked the art up by the old
  `AfArtFrameLarge` style; fixed.

### Changes from session 32 (2026-10-02): a filtered album is no longer taken for the whole

The user noticed that the Statistics **Track total** and **Disc total** filters showed
almost every album with exactly 9 tracks.

- **What it was.** A search or Statistics filter builds its albums from the tracks it
  matched, so an album there can be a part of one. The header counted only that part.
  In 55 of the 68 albums missing a track total, the tracks missing it are exactly 1–9.
  All 570 were last written on 25 September, before AudioFool rewrote numbers at all
  (28 September), one file a minute or so apart. That looks like "01/13" being fixed
  to "1" by hand, which drops the total, and only 1–9 have a zero to fix. The cause
  is a guess; the dates are measured.
- **The trap was real.** On 2 October, 07:44–07:52, tracks 1–9 of four Andy Timmons
  albums (*Ear X-Tacy*, *Pawn Kings*, *Orange Swirl*, 13 tracks each, and *Ear X-Tacy 2*,
  10) were written as "1/9" … "9/9" on `D:\Music`, read from the raw `TRCK` frames.
  AudioFool never fills a total in by itself, so 9 was typed, presumably from the
  header, and Edit Album Tags opened from a filtered album wrote only those 9 tracks.
  **Repaired by the user** (confirmed 2026-10-05); nothing more to do or report
  on it.
- **The header says "9 of 13 tracks"** while a search or filter shows part of an
  album (`Album.TrackCountDisplayWithin`), "13 tracks" otherwise. The duration and
  the track list still cover only the shown tracks.
- **Edit Album Tags always edits the whole album** (the user's call), from the album
  row and the header art alike: `EditAlbumTags` looks the album up with
  `MusicLibrary.WholeAlbumOf` in `_folderFilteredLibrary`, by the first track's
  path, since the two builds can settle on different spellings of a name. Ticked
  folders only, as before. To edit just the shown tracks: select them in the grid,
  then Edit Tags.
- **Verified**: 6 new tests in `AlbumHeaderTextTests` (**400** in total). ThemeLab
  `--window click --click "Track total" --search "Andy Timmons"`, which now prints the
  header and the album the dialog would get, on the real cache: *Ear X-Tacy* shows 9
  tracks, header "9 of 13 tracks", the dialog would edit all 13; unfiltered it reads
  "13 tracks". Render checked. Installed; the installed build starts.

**Albums that disagree** (later in session 32, the user's request: "where the Track
Count or Disc # Varies", for the cleanup ahead). A new Statistics section under
Missing tags, yellow like it, with three rows:

- **Track total varies**: tracks *on the same disc* name different totals, or some
  name one and some don't. A set whose discs each carry their own total (79 albums
  today) is fine. **60 albums, 831 tracks.**
- **Disc total varies**: the tracks name different disc totals, or some have none.
  **30 albums, 600 tracks.**
- **Disc # doesn't fit** (the user's choice over "every album whose disc # varies",
  which would be 123 ordinary multi-disc sets of 126): some tracks have a disc number
  and some don't, or a disc number is past its own total. **4 albums, 76 tracks**:
  both Wipeout soundtracks, *And-Thology 2*, and Boys Noize *Mayday* ("disc 2 of 1" on
  every track).
- **Clicking a row shows whole albums**, header "13 tracks", so Edit Album Tags fixes
  it, and a fixed album leaves the filter. `TrackFilter` gained
  `TrackFilter.ForAlbums(name, Func<Album,bool>)`, which groups the tracks it's
  given with `LibraryScanner.Build` (the sidebar's own grouping) and keeps every track
  of a matching album. `Matches(track)` became `Apply(tracks)`, since an album filter
  can't judge one track. `ApplyToView` calls it on every rebuild (one more `Build`,
  ~40 ms, only while such a filter is on).
- **Built from cached ints**, so "01" against "1" isn't caught, though the album
  dialog says "Varies" for it. That needs the spellings, which aren't cached.
- The checks are public (`LibraryStatistics.TrackTotalVaries`, `DiscTotalVaries`,
  `DiscNumberDoesNotFit`). 8 new tests, and the every-row test now covers these rows
  (**408** in total).
- **Statistics is about 215 px taller**: content 1,294 px at 900 wide (was 1,079).
  On 1080p it caps at the work area and scrolls, with no bar.
- **Verified** on the real cache with ThemeLab: `--window stats` (now prints the
  section; 0 magenta, render checked) and `--window click --click "<row>"` for each
  row: whole albums shown, Edit Album Tags would get every track. Installed; the
  installed build starts.
- **Tab in an in-place edit walks the column** (later in session 32, the user's
  report: Tab while editing # jumped to the Previous button). The table is one Tab
  stop (session 29), so Tab left it. Now `TrackGrid_PreviewKeyDown` sends Tab in an
  edit box to `SaveAndEditNextRow(1)`, as Enter does, and Shift+Tab to `(-1)`, the row
  above. On the last row (or first, going up) it saves and stays in the table. Tab
  outside an edit is unchanged. ThemeLab `--window edit` gained a Tab walk: after a
  save, unchanged, up a row (called directly: WPF reads the real Shift key, so
  Shift+Tab itself is untested), and the last row, all OK; `library.json` and
  `settings.json` unchanged. Not yet tried with the real keyboard. Installed.
- **The arrow keys carry on from a type-ahead match** (later in session 32, the
  user's request: type "King" over Artists, then Down to Kingdom Hearts). Type-ahead
  selected the row but left keyboard focus where it was, so the arrows went
  elsewhere. `SelectTypeAheadMatch` now also calls `FocusSelectedRow`, which focuses
  the selected `ListBoxItem` at `ContextIdle`, after the selection's own scroll
  (scrolling it in first if it has no container yet). The list's own arrow keys
  then move the selection. Artists and Albums both; no match leaves focus alone.
  Rows still draw no focus outline (session 26's decision). ThemeLab **`--typeahead
  <text> [--typeaheadlist AlbumList] [--tabfrom X] [--keys "Down,Up"]`** sets the
  hover target directly (hover can't be faked), types, then sends real key presses:
  "King" → King Gizzard, Down → Kingdom Hearts, Down → Koan Sound, Up → Kingdom
  Hearts, with focus on each row. Installed.
- **A long dialog title no longer pushes Close off the window** (later in session 32,
  the user's screenshot: *Andy Timmons Band Plays Sgt. Pepper*'s album dialog, Close
  half cut off and clicking it unreliable). The window was the right size; WPF-UI's
  TitleBar puts its header in an **Auto** column (`[Auto, *, Auto, Auto=buttons]`), so
  the title was offered unlimited width, never trimmed, and the row came to 473 px in
  a 460 px window. `theme.dialogTitle` is now a DockPanel whose `MaxWidth` is the
  bar's width less the three window buttons and the left margin
  (`Theming/TitleRoomConverter.cs`, from the tokens), so a long title ends in "…".
  ThemeLab's dialog title-bar printout now walks the header's ancestors with their
  widths and column definitions, which is how the Auto column was found. Verified:
  that album's Close at x 414–460 (was 427–473); all five dialogs' Close ends at
  the window's edge; a short-title dialog 0 px different, 0 magenta. Installed.
- **Close hovers grey, its X staying red** (later in session 32, the user's call,
  overriding spec 6.1's red fill with a white X), on the main window and every
  dialog, matching Minimize and Maximize. `PaletteRedBrush` (the key WPF-UI's title
  bar reads for close's hover) now points at `color.window.buttonHover` in
  `MainWindow.xaml` and `theme.dialogTitleBar`. The red X is set on the Path in
  `theme.windowButton`'s Close trigger: WPF-UI sets close's
  `MouseOverButtonsForeground` to white itself, which a style setter can't beat.
  Verified: ThemeLab `--winhover Close` at 1720 wide (at 1300 the window is wider
  than the bitmap and the buttons fall outside it): close's background `#AFACA8`, the
  same as Maximize's hover, the X still 52 red pixels, none white; a dialog's brush
  dump gives close `MouseOverBackground` `#0F000000` (Maximize's) and the Path red.
  Recorded under Decisions in `design/progress.md`. Installed.
- **Two-digit track numbers are no longer cut off while edited in place** (later in
  session 32, the user's screenshot). The edit box filled only the # cell's 16 px
  number column; it now spans the whole cell while editing (details in
  `design/progress.md`). ThemeLab `--window edit` gained a step that types "12" and
  "123" (the latter on the widened column) and reports `OK` / `CLIPPED` from the text
  box's extent against its viewport. Installed.
- **The speaker and volume fill are a lighter grey** (later in session 32, the user's
  call), `#75726E`, the colour of Shuffle and Repeat when off. The Statistics bars share
  `slider.volumeFill` and lightened with it, as the user asked. Details in
  `design/progress.md`.
- **The status line's tooltip is gone** (the user's call): it repeated the text.
- **Clicking a playback control no longer leaves the teal focus ring on it** (the
  user's call). `Theming/ClickFocus.cs` (`theme:ClickFocus.Skip`) keeps keyboard focus
  where it was during a click; Tab still shows the ring. ThemeLab `--clickfocus 1`
  checks it. Details in `design/progress.md`. Installed.
- **Menu corners match the spec** (later in session 32, from the open item in
  `design/progress.md`): the logo drop-down and submenus are 4 px (`radius.surface`), item
  highlights 3 px (`radius.row`), context-menu items too. WPF-UI's templates hard-code
  8 and 4, so `Theming/MenuCorners.cs` sets the named template parts (`SubmenuBorder`,
  `Border`) when a menu opens, from `ThemeService.Apply()`. **A class handler on
  `Loaded` never fires for a `MenuItem`** (traced, not guessed), hence `SubmenuOpened`
  and `ContextMenu.Opened`; the items wait for `DispatcherPriority.Loaded` because
  data-bound rows get containers only once the open menu is laid out. Verified with
  ThemeLab `--window main --menu 1 --menucorners 1` (every submenu opened, two sample
  folder rows added; `--menucorners <png>` renders the drop-down) and `--artmenu 1`.
  The shadow and slide-in WPF-UI gives the drop-down are unchanged. Installed; the
  installed build starts. Not seen in the running app with a real pointer.
- **Save Embedded Art** (later in session 32, the user's request). A third button in
  *Edit Album Tags…*, under Choose Image / Search Internet: it writes the art embedded
  in the album's files to `cover.jpg` beside them, **at once** (not on Save, and the
  files are written even if the dialog is then cancelled).
  - **Core**: `AudioFool.Core/Art/EmbeddedArtExtractor.cs`, BASS-free, 15 tests in
    `EmbeddedArtExtractorTests` on real FLAC and MP3 fixtures (one asserts a JPEG comes
    out **byte for byte**). Per folder (a "Disc 1/" + "Disc 2/" set gets one each) the
    picture with the most pixels wins, the larger file on a tie; `TagReader.ReadEmbeddedArt`
    picks front cover else first within a file. **An existing `cover.jpg` is replaced
    only by more pixels** (the user's choice; an unreadable one is replaced). Other
    cover files are left alone. `Describe` writes the message; outcomes are Saved /
    KeptExisting / NoArt / Unsupported (a GIF, say: 2 of the library's 2,398 folders) /
    Failed.
  - **PNG becomes JPEG** (the user's choice, over keeping `cover.png`; it is the one place
    anything is re-encoded). `Services/CoverJpeg.cs`, passed in as a delegate because Core
    has no codec. **Both Windows encoders halve the colour (4:2:0) even at quality 100**
    (WPF's `JpegBitmapEncoder` and GDI+, measured from the SOF header, and they produce
    the same file size), so it uses the new package **BitMiracle.LibJpeg.NET 1.5.324**
    (BSD-style, managed, netstandard2.0): quality 100, 4:4:4, optimised Huffman tables.
    GDI+ only decodes; transparency is composited onto white by hand, pixel for pixel.
    Checked on a 1200 × 1200 PNG with semi-transparent edges: over 64,800 pixels incl. all
    four edges, mean difference 0.95 of 765, worst 7. ImageSharp was ruled out for its
    split (commercial) licence. About 4.5% of the library's albums (109 of 2,398) have
    PNG art.
  - **Wiring**: `TagEditViewModel.SaveEmbeddedArtCommand` (album dialog only); the result
    goes to `ArtMessage`, shown on the footer line when there is no validation error
    (`FooterMessage`). The cover paths go to `SavedCovers`; `MainViewModel`
    `FinishAlbumDialogAsync` waits for the extraction, then `AdoptFolderCoversAsync` sets
    the tracks' `FolderArtPath` (`Track.WithFolderArt`, tested to copy every field) and
    drops the album's cached pictures, **before** Save runs: Save writes
    `track.FolderArtPath` back, and a stale null would have undone it.
  - **Layout**: the right-hand column is top-aligned and no longer pinned to the art's
    72 px, to fit the second button row; it is about as tall as the art column, so the
    dialog is no taller.
  - **Verified** with ThemeLab **`--window tags --album x --scratch <folder>
    --saveembedded 1`**, which builds the album from *copies* in a temp folder and presses
    the button: *The Advantage* (26 MP3s): `cover.jpg` 76,161 B, 576 × 576, identical to the
    embedded picture; *Unity*, likewise; a PNG scratch album as above. The real
    `D:\Music` folders were not written to. **Not exercised in the running app**: the
    real button press, `AdoptFolderCoversAsync` (it persists `library.json`) and the
    cancelled-dialog path. Installed; the installed build starts.
- **The playback controls moved left, and Repeat/Shuffle became a small stack** (later
  in session 32, the user's call, in two steps). First the divider was centred in the
  Shuffle–Previous gap (since replaced). Then, after a ThemeLab render comparing 28,
  30 and 32 px: the transport is **Previous, Play/Pause, Next, then Repeat over
  Shuffle** as 32 px buttons (`theme.modeButton`, tokens `modeButtonSize` /
  `modeButtonGap`), and **Previous's left edge is on the Songs panel's outer edge**
  (x 528 at the default widths; it follows the splitters; `--playprobe 1` prints
  `off by 0 px`). The now-playing zone is 451 px, the minimum window width **1,333 px**
  (was 1,422 this morning), and the Tab order is Previous → Play/Pause → Next → Repeat
  → Shuffle. **Repeat-one's "1" moved out of the icon onto a 13 px red disc on the
  button's top-right corner**: inside the 16 px icon it was a smudge at 6.5, 9 and 11 px.
  Details, numbers and the spec rewording in `design/progress.md`. Checked: probe at
  three Albums widths and at the minimum width, the Tab walk, `--window tokens`, focus
  rings on the stack (`--focus X --focusvisual 1`), the badge at 4x, 425 tests.
  **Seen in the running app** (the user's screenshot, 2026-10-05: Previous on the
  panel edge, the Repeat/Shuffle stack, the 4 px menu corners).
- **The shell's `library.json` is current as of 2 October, 08:03**: the installed
  build's smoke test rescanned `D:\Music` into the container copy. The figures above
  include this morning's "of 9" edits.

### Changes from session 33 (2026-10-05): full release date in the header, reopen where you left off

Commits `49e04de` and `b9fa5b2`, pushed to `origin/main`. **436 tests pass** (425 + 5
for the header date + 6 in `LastPlayedTests`). Both installed.

- **The album header's year line shows the full date** (the user's request), "2022-05-13"
  when the files carry one, "2022-05" for a month, else the year, else "Year unknown":
  `Album.DateDisplay` = `SortDate ?? YearDisplay`, bound through `AlbumHeaderYear`. It is
  the date the album *sorts* by, the earliest across its tracks, so a year-only track in
  an otherwise dated set makes the header show the bare year. The Albums list subtitle
  still shows only the year (not asked for). This closes "Show the full date in the album
  header?" in *Suggested next steps*. Seen in the running app only as far as the install
  went; the user has not commented on it.
- **The app reopens on the song that was playing** (the user's request: "open it at the
  position of the last Artist/Album/Song"). It selects; it does **not** play or load the
  engine (offered: resume playback too; not picked).
  - **Saved**: `AppSettings.LastPlayed` (`LastPlayedTrack(FilePath, Artist, Album)`, the
    artist and album as the sidebar names them), written from `OnEngineTrackChanged` →
    `RememberLastPlayed`, so each *started* track, not a clicked row, and a crash keeps
    it. Like `SaveVolumeOnly`, it re-reads settings from disk and changes only this field,
    so it can't clobber folders edited elsewhere. Skipped when unchanged.
  - **Restored**: `ApplyLibrary` calls `RestoreLastPlayed` once, on the first library with
    tracks in it (the cached one at startup, or the scan's if there is no cache).
    `MusicLibrary.Locate` finds it by path; failing that (a drive that changed letter) by
    artist and album name, then the file name within that album; an album with no file
    match opens the album with no song selected. If the artist or album isn't in the view
    (gone, or its folder unticked) nothing happens and the first artist opens as before.
    The song is highlighted through `RevealTrackRequested`, which `MainWindow` answers
    by selecting and scrolling the grid at `Background` priority (the rows bind after the
    album selection that raised it). The Artists and Albums lists scroll through their
    existing `BrowserList_SelectionChanged`.
  - **Known gap**: the background scan that follows startup calls `ApplyLibrary` with
    `keepSelection: true` when it finds changes. That keeps the artist and album but
    clears the song highlight (the track list is rebuilt). Not handled; the restore
    runs only once.
  - **Verified** with a new ThemeLab option, **`--lastplayed "Artist|Album|path"`** (with
    `--window click` or `--window main --typeahead zzzz`), against the cached library
    with a throwaway settings object: the exact path, an `E:` path (drive changed) and a
    missing album each give the expected artist, album and song row, with nothing
    playing and the selection stable after 800 ms. **ThemeLab always selects row index 4
    before it renders (`grid.SelectedIndex = --row`, default 4), so a render shows row 5
    highlighted whatever was restored.** Trust the printed "opened on:" line, which is taken
    before that. The real app's first-launch behaviour (no saved song yet, so it opens on
    the first artist) and the real restore on a relaunch **have not been seen**.
  - The shell's `settings.json` is the packaged-AppData copy, so it never shows what the
    real app saved; ask the user whether it worked.
- **Andy Timmons albums are repaired** (the user's note, 2026-10-05); the "not repaired"
  line in session 32's section is corrected. Not to be raised again.
- **The Statistics quality tiers were explained, not changed** (the user: "keep it as it
  is"): lossless is *Hi-res* when over 16 bit or over 48 kHz, else *CD quality*;
  `LibraryStatistics.Classify`. A track with no bit depth or sample rate lands in CD
  quality.
- **The user's screenshot confirms** the session 32 playback bar (Previous on the Songs
  panel edge, Repeat over Shuffle) and the 4 px menu corners in the running app.

### Changes from session 34 (2026-10-05): Analyze, a spectrogram and a quality opinion

Right-click a song → **Analyze…** (the user's request). User-facing behaviour is in the
README's *Analyzing a track*. **479 tests pass** (436 + 15 in `SpectrumAnalysisTests` +
28 in `QualityOpinionTests`). Installed; the installed build starts. Committed with part 2 as `5b71b19`, pushed.

- **The user's choices**: a spectrogram (over an average-spectrum curve or both), a
  heat-map colour scale (over greyscale or teal; it adds colours outside the spec's
  roles, kept to the picture and defined as tokens), and a separate, non-modal window.
- **Core, `AudioFool.Core/Analysis/`**:
  - `Fft` (radix-2, tables built once) and `SpectrumAccumulator` (pure, no BASS): Hann
    windows of about 11 Hz per bin at any rate (4,096 at 44.1/48 kHz, doubling with the
    rate), channels averaged by power so out-of-phase content can't cancel, a full-scale
    sine at 0 dB. It keeps the mean and peak spectrum per bin and an 800 × 512 picture
    (mean power per band per time slice). For a lossless source over 16 bits it ORs
    every sample on the 24-bit grid to count the bits used.
  - `TrackAnalyzer`: its own decode-only float stream (never the engine's or the
    device), MP3s prescanned, **DSD converted at 176.4 kHz** through BassDsd's
    `CreateStream` frequency argument rather than the global `DSDFrequency`, which
    playback owns. About 400× real time off the USB SSD: 0.2–0.9 s for a CD-rate track,
    1.3–2 s for 96/192 kHz and DSD128.
  - `QualityOpinion`: pure, tested on synthetic spectra. The rules and why are in its
    doc comment. A **cliff** is ≥ 20 dB lost within 0.5 kHz against the median of the
    kilohertz below (so one loud FM-synth partial can't fake one), never coming back
    within 15 dB. Lossless: cliff < 19 kHz → *Made from a lossy file*; 19–20.6 kHz →
    *Possibly from a lossy file*; 21 kHz+ is a converter's filter. Lossy: a cutoff under
    LAME's usual one for the stated bitrate → *Re-encoded from a lower bitrate*. Hi-res
    and DSD: a cliff under 24.5 kHz, a notch at 22.05 or 24 kHz with louder content
    both sides (imaging), or 25–32 kHz at decoder silence → *Not true hi-res*; 25–32 kHz
    ≥ 35 dB under the 14–19 kHz treble → *Possibly not*. 24-bit using ≤ 16 bits → *Not
    true 24-bit*. Too quiet, too short, or no treble → *Can't tell*. The worst finding
    sets the verdict; findings are listed worst first.
- **Measured on the real library before setting the thresholds** (headless probe in
  the session scratchpad, `aprobe`): 25 real files and five fakes made from them (an MP3
  decoded to a 16-bit WAV, twice; a CD track and an MP3 upsampled to 96 kHz through
  BASSmix; 16-bit padded to 24). Every genuine CD-rate file reads Consistent, including
  Bring Me the Horizon and James Taylor, whose converter walls are at 21.1–21.3 kHz;
  every fake is caught. MP3 cutoffs: 320 kbps 20.3 kHz (ELO's 21.6), 198 kbps 18.8, a
  48 kHz 128 kbps 16.8. Two real hi-res files are flagged: **Metallica's 96 kHz *My
  Friend of Misery*** (a gap at 22.05 kHz with the treble mirrored above it, plainly
  visible in the picture) and, as *possibly*, **Evangelion's 192 kHz *Interference of
  Others*** (only noise above 25 kHz, 43 dB down). BBNG, Daft Punk, RHCP, Muse, Pet
  Sounds, the 16/96 MMW and the Pink Floyd DSD128 read Consistent.
- **Not decided by the data**: the 19–20.6 kHz band. A 320 kbps MP3 decoded to FLAC
  cuts at 20.2 kHz and reads *Possibly*, not *Made from*; no honest master in the sample
  had a wall that low, but the line was drawn conservatively. **Bit counting needs BASS
  to hand back exact 24-bit values as float**; it does (real 24-bit FLACs read 24, the
  padded fake 16).
- **App**: `AnalysisViewModel` runs it on `Task.Run` and builds the frozen bitmap there
  (`Services/SpectrogramImage`, the six `color.spectrogram.level*` tokens between
  `analysis.floorDb` −120 and `analysis.topDb` −20). `AnalysisWindow` draws the axes,
  colour legend and the dashed cutoff marker (`color.spectrogram.marker`, the slider
  thumb's off-white) in code from the picture's size; the picture is an `ImageBrush`
  so the row, not the 512 px bitmap, sets its height (min `analysis.pictureHeight`
  300, growing with the window). Placed over the main window, each further one stepped
  down a title bar's height; kept on screen as the opinion makes it taller. Escape or
  Close closes it and cancels. `MainViewModel.AnalyzeTrackCommand`; the row's menu
  item sits under Edit Tags….
- **Verified** with ThemeLab **`--window analysis --file <audio> [--state
  working|error]`** (runs the analysis with the dispatcher pumped, then renders and
  prints the opinion, the picture frame, every axis label and the marker) on Metallica,
  the upsampled-MP3 fake, a 320 kbps MP3, the DSD and the two states: renders checked,
  0 magenta on `--bg "#FF00FF"`. **`--trackmenu 1`** opens a song row's menu off-screen:
  Edit Tags… and Analyze… both bound, enabled, parameter the row's track.
  `--window tokens` passes; `ThemeTokensTests` counts 59 colours.
- **Not exercised in the running app**: the real right-click, the window shown on
  screen (placement, cascading, resizing, Escape), and cancelling by closing mid-read.
  The user should try it.

### Changes from session 34, part 2 (2026-10-05): the quality check in Statistics

The user asked for the Analyze findings across the library in Statistics ("Likely
Transcoded or fake Flac, Upscaled mp3, etc."). **Their choices**: a sampled check, started
by a button; all four kinds of problem; the *possibly* cases as separate rows.
**497 tests pass** (479 + 18). Commit `5b71b19`, pushed, with part 1.

- **Statistics → QUALITY CHECK** (left column, under Audio Quality), seven rows, yellow
  like Missing tags, each clickable to filter the library: Likely / Possibly transcoded
  lossless, Upscaled / Possibly upscaled MP3, Fake / Possibly fake hi-res, Fake 24-bit
  (`QualityStatistics.Rows`). A summary line ("982 of 26,861 tracks checked...") and one
  button: Check quality / Check the rest / Stop checking / All checked. **The section is
  live** (`QualitySectionViewModel`), unlike the rest of Statistics: the check runs in
  `MainViewModel` and carries on after the window closes; its progress and each saved
  batch update the open window. Progress also shows in the status bar (text and the
  scan bar: `ShowsProgress` / `ProgressFraction` now cover both a scan and a check).
- **Sampled reads** (`AnalysisSampling.Library`: three 10 s slices at ¼, ½, ¾; a track
  under a minute is read whole). `SpectrumAccumulator.Restart()` between slices so no
  transform spans a join; tested (a join heard as a click fills in the empty band).
  MP3s skip Prescan when sampled. **Measured**: the 30 test files gave the same verdict
  sampled as whole, 6-10× faster. Throughput is linear in threads: 13/s on 1, 42/s on
  4, 74-83/s on 8. `QualityScanner` uses a quarter of the cores, at most 4, at
  BelowNormal priority: about 11 minutes for the library.
- **The run over 1,200 random tracks changed three rules** (the flagged files were read
  through one by one):
  - **A cutoff under 11 kHz is the music, not an encoder** (`LowestEncoderCutoffHz`):
    *Father* (Aphex Twin, 2.2 kHz), an N64 Zelda track (6.4 kHz) and a Liquid Tension
    Experiment track (6.7 kHz) had been called lossy. Now *Can't tell*.
  - **MP3s less than 2 kHz short of their bitrate's cutoff are only *possibly*
    re-encoded** (new flag `PossiblyReEncodedLossy`): many 192 kbps files stop at 16 kHz,
    which older iTunes and Xing encoders do at any bitrate.
  - **Fake 24-bit counts samples, not bits** (`SpectrumAnalysis.ExtraBitsShare`): Bit
    Brigade's *Batman* is 16-bit music with 24-bit fades, so any-sample-uses-24-bits said
    "real" while the music isn't. Under half the non-silent samples using more than 16
    bits is now *Not true 24-bit*. Real 24-bit measured 99.4-99.6%.
- **The noisiest row is Possibly transcoded lossless** (19-20.6 kHz): ~2% of tracks,
  many of them early digital masters filtered at 20 kHz (*Brothers in Arms*, Doobie
  Brothers compilations, live Ozric Tentacles). That's why it's a separate row. A known
  way to separate those from LAME (LAME's patchy content above 16 kHz over time) was not
  built.
- **Results**: `%LOCALAPPDATA%\AudioFool\quality.json` (`QualityCache`), saved every
  30 s, at the end and on Stop; closing the app waits up to 3 s for the last save.
  Keyed by **file name + size + write time**, not path, so results follow a drive-letter
  change and a retagged file is checked again; `QualityCache.CurrentVersion` (1) must be
  bumped whenever the rules change, which makes the next check re-read everything. A
  file that's missing (drive out) isn't recorded; one that can't be decoded is, as
  *Can't tell*. The rows' filters match by key too, so a fixed (retagged) file drops out.
- **`Finding.Flag` / `Opinion.Flags`** (`QualityFlag`) are what's counted; the Analyze
  window is unchanged apart from the three rules above.
- **Verified** with ThemeLab **`--window stats --qualitycache <scratch file>
  [--qualitycheck 1] [--qualitystop <s>]`**, which loads the real library, runs the
  real check (reading `D:\Music`, results only in the scratch file) and prints the
  section. Stopped at 20 s: 982 tracks, 53 flagged, the section and button right; then
  resumed, which skipped those 982 and checked the other **25,879 in 9 min 26 s** with
  no failures. Whole library: likely transcoded lossless 135, possibly 519; upscaled MP3
  154, possibly 346; fake hi-res 75, possibly 52; fake 24-bit 123 (1,404 flags). The
  biggest albums per row are believable: stream-captured live sets (Justice at the Accor
  Arena as FLAC, Justice's Coachella as MP3), game rips (Wipeout Omega), live discs sold
  as hi-res (Rush's *Grace Under Pressure* Super Deluxe, Bring Me the Horizon's Royal
  Albert Hall), and 24-bit releases of 16-bit masters (Howard Shore's *The Two Towers*,
  *Sempiternal*). Render checked, 0 magenta. **The real app hasn't run a check**: those
  results are in a scratch file, so the user's first press of Check quality reads the
  whole library (about 10 minutes).

### Changes from session 35 (2026-10-05): last track on reopen, quality tier in the bar, Statistics tweaks

Four small requests from the user, one commit: **`309fb20`**, pushed to `origin/main`.
**503 tests pass.** All installed; the installed build starts. **Ask the user** to try
the three things only the real app can show: double-clicking the status line, a real
close-and-reopen (the bar should show the last track, and Play should start it), and the
quality label on a few kinds of file.

- **Double-clicking the status bar's dot or text opens Statistics** (the user's request,
  no tooltip). A `MouseBinding` (`LeftDoubleClick` → `ShowStatisticsCommand`) on
  `LibraryDot` and `StatusLine` in `MainWindow.xaml`. The text block is now left-aligned
  with a transparent background, so the target is the text itself, not the empty space to
  its right. It works whatever the line says (counts, scan or save messages).
- Verified: build clean, ThemeLab render of the status bar unchanged, 497 tests pass, and
  the installed build starts (UIA found `SearchBox`). **The double-click itself has not
  been exercised**: it needs the real mouse. One test run had a single failure that
  didn't repeat in seven more runs; the change is XAML only, so it is an existing flaky
  test, not yet identified.
- **QUALITY CHECK rows run from the highest claimed quality to the lowest** (the user's
  order): Fake 24-bit, Fake hi-res, Possibly fake hi-res, Likely / Possibly transcoded
  lossless, Upscaled / Possibly upscaled MP3. Only `QualityStatistics.Rows` changed; the
  saved results are keyed by flag, so `quality.json` needs no version bump. A new test
  pins the order (**498** tests). ThemeLab `--window stats` with a 20 s sample check
  prints the rows in that order. Installed; the installed build starts.
- **The now-playing bar shows last session's track at launch** (the user's request), instead
  of the blank art tile: art, title, artist, format line and duration, at 0:00, stopped.
  `RestoreLastPlayed` → `ShowRestoredTrack`, only when the song itself was found and shown
  (not for an album-only match). Nothing is loaded into the engine and nothing goes to
  Last.fm. **Play starts that track** within its album (`_restoredQueue`, captured at restore
  and mapped through `LibraryCopyOf` at play time), even after browsing elsewhere; the
  first track the engine reports clears it, and Play then behaves as before. This is not
  "resume on launch" (still not picked): nothing plays until Play is pressed, and it starts
  from 0:00. Since the bar is filled by `NowPlaying`, the window title and the row's
  now-playing triangle also show the track, just as they do after Stop.
  - Verified with ThemeLab `--window click --lastplayed "Ihlo|Union|D:\...\05. Triumph.flac"`
    (render and printout of the bar: art 128 px, "FLAC · 1,516 kbps · 44.1 kHz" before the
    next change made it "Hi-Res Lossless", 4:54) and
    the new **`--restoreplay 1 [--restoreplayfrom <artist>]`**, which presses Play at engine
    volume 0: Triumph starts, Next goes to Parhelion; the same after moving to Rush first.
    The shell's settings copy was backed up and restored (hash equal). 498 tests.
    Installed; the installed build starts. **Not seen on a real relaunch yet.**
  - Known gap: a background scan that changes the library rebuilds `Track` objects, so the
    row triangle can drop off until playback starts (the bar keeps its track).
- **The now-playing format line is the quality tier** (the user's call): "Hi-Res
  Lossless", "CD Quality Lossless", "Lossy" or "DSD", from `LibraryStatistics.Badge`
  (`Classify`, so it always agrees with Statistics; both lossy tiers read "Lossy"). The
  kind, bitrate and sample rate are no longer in the bar; they remain in the grid's
  columns. **Statistics' Audio Quality rows are renamed** to "Hi-Res Lossless", "CD Quality
  Lossless", "Lossy - Over 256 kbps" (256 itself included, as before), "Lossy - Under 256
  kbps", "Tracker Module", and **DSD is last** (`QualityTier` reordered). 5 new tests
  (**503**). ThemeLab: the bar reads "Hi-Res Lossless" for Ihlo's *Triumph* (24-bit), and
  `--window stats` shows the five rows in order; both rendered, looked at. Installed. Also
  recorded under Decisions in `design/progress.md`.

### Changes from session 36 (2026-10-06): a waveform in the seekbar

The user asked to see the track's quiet and loud parts behind the seekbar. One commit:
**`676ec97`**, pushed to `origin/main`. **512 tests pass** (503 + 9). Installed. The user
has used it in the real app and says it moves smoothly on their 144 Hz monitor.

**What it looks like now** (each point is the user's call, in the order they were made):

1. Four mockups (mirrored outline, thin bars, waveform replacing the track, rising above
   the track); the user picked **the waveform replaces the track**.
2. **28 px tall** (`playbackBar.waveformHeight`). It was 22 px, the slider's click strip;
   the user asked for 30% bigger. 29 would put the 14 px handle on a half pixel. `SeekBar`'s
   own Height is set to the token, so its click strip is 28 px; the volume slider's stays
   22, and both stay centred on the same line (measured).
3. **No handle** on the waveform: teal meeting grey is the only marker. The `Handle`
   thumb is at Opacity 0, not removed, so dragging it still works.
4. A **2 px teal playhead line** was added for quiet passages, then **removed** at the
   user's request. Its property and token are gone. Accepted trade-off: in a near-silent
   stretch the split sits only on the 2 px floor (`playbackBar.waveformFloor`).
5. The split **glides** instead of stepping 4 times a second.

The plain groove with its handle still shows until a track's levels are read, and when
they can't be (drive out, undecodable file). The volume slider never shows a waveform.
No new colours: `slider.seekFill` played, `slider.track` the rest. Spec 6.7 Zone 3
describes all of this. `design/progress.md` records where it departs from the spec: the
volume slider no longer matches the seekbar's style, and there's no 14 px handle.

**How it works**

- **`Waveform` / `WaveformLevels`** (`AudioFool.Core/Analysis/Waveform.cs`). A
  decode-only float stream, like `TrackAnalyzer` and never the engine's, so it runs beside
  playback. 600 RMS columns, linear, scaled so the loudest is 1. RMS rather than peak,
  because a loud master's peaks draw a solid brick. Samples go into small blocks (4 per
  column when the length is known, 2,048 frames when it isn't), and the blocks are shared
  out among the columns at the end, so a VBR MP3's estimated length still fills evenly.
  DSD is read at 44.1 kHz, falling back to `DsdAnalysisRate` if that's refused. Returns
  null for a missing or undecodable file, with no message.
- **`MainViewModel.NowPlayingWaveform`**. `OnNowPlayingChanged` cancels any read in
  progress and starts a new one on the thread pool, and drops a result for a track that's
  no longer playing. A tag-save rename keeps the same path, so the file isn't read again.
  It also runs for the restored track at launch, so the stopped bar shows the waveform.
  `Dispose` cancels the read and waits up to 1 s for the decode (`_waveformDecode`, not
  the async method, whose continuation needs the UI thread) before BASS shuts down.
- **`theme.slider`** (Chrome.xaml) has a `theme:WaveformView` behind its `Track`. Only
  `SeekBar` sets `theme:SeekWaveform.Levels` and `.IsPlaying`. A trigger on
  `SeekWaveform.IsShown` hides the groove, makes the fill and the handle see-through
  (they still take clicks and drags), and shows the waveform.
- **`WaveformView`** (Theming/WaveformView.cs) builds one frozen `StreamGeometry` per
  size and set of levels, then draws it twice, clipped at the split.
  - The glide: while `IsPlaying`, the split runs on from the last real value at one
    second per second, capped at `MaxLeadSeconds` (0.4). A late tick therefore stalls it
    briefly instead of letting it run on, and each new value restarts the clock.
  - It redraws on every `CompositionTarget.Rendering` frame, only while playing, visible
    and showing a waveform. A split that hasn't moved at all is skipped.
  - `Levels` is `IReadOnlyList<float>`, because an array-typed property inside a
    template is a XAML compile error (MC4102).

**Verified**

- Timing, from a headless probe on files not read recently: FLAC 112–404 ms, DSD64
  ~1.2–1.3 s, a 35-minute MP3 2 s. ThemeLab: FLAC 428 ms, DSD64 513 ms.
- ThemeLab **`--window waveform --file <audio> [--at 0.4] [--noglide 1]`** (new). It
  plays at volume 0 and prints when the levels arrive and that the volume slider stays
  plain. It samples the drawn split for 2 s, then renders the window and a 3× crop of the
  seekbar (`*.seekbar.png`).
  - Glide on *On The Run* at 507 px: 8 moves of up to 0.62 px before, 64–69 of at most
    0.18 px after, none backwards.
  - Renders looked at: Ihlo *Union* at 2:27 and 4:50 (a quiet stretch), *Speak To Me*
    (DSD) and the live MP3.
- `--window click --lastplayed` now prints the waveform's column count (600 for the
  restored, stopped track).
- **Not measured: the real frame rate on the user's monitor.** The user says it's smooth.
  See the trap below.

**Traps found this session**

- **Probe windows from the sandboxed shell render at ~32 fps**, whether off-screen or a
  1 px window on the 144 Hz primary. `Timeline.DesiredFrameRate` (60 or 144) and
  `timeBeginPeriod(1)` made no difference. A frame rate measured that way says nothing
  about the real app. Monitors: `DISPLAY3` 3440×1440 at 144 Hz (primary), `DISPLAY2`
  3440×1440 at 100 Hz on its right, `DISPLAY4` 1920×1080 at 60 Hz on its left.
- **A `VisualBrush` crop of the seekbar is shifted about 7 px.** It aligns to the
  visual's content bounds, and the `Track` overhangs by half a handle. Crop the
  full-window render instead, as `--window waveform`'s numbers do; the 3× `.seekbar.png`
  shows the shift.
- **ThemeLab's `--window waveform` and `seek` start real playback**, which can save
  settings. The writes re-read `settings.json` and change one value, and this session's
  file was byte-identical to the 10/5 backup afterwards. Still, back it up before a run
  that plays, as the feedback memory says.
- **No Python on this machine.** Use the Edit tool or perl for multi-line edits.

**Not done**: no disk cache (each track is read on every play, which is fine at these
timings), no fade-in (the spec has no motion tokens).

### Changes from session 37 (2026-10-06): saving to the playing track, 600 px covers, darker now-playing row

- **Cover search shows covers from 600 × 600** (was 1,000). `OnlineArtSearch.MinimumSize`;
  the status line reads the constant instead of repeating it.
- **Now-playing row `#B4C6BF`** (was `#C3CDC9`), the user's pick. Text contrast about 4.5:1.
- **The Bit-Perfect chip has no tooltip** (the user's call: not necessary). Its accessible
  name is unchanged. This also settles session 24's offer of a tooltip saying why it is
  disabled: don't add one.
- **Output follows the Windows default device** (the user's call: playback follows,
  and Bit-Perfect is remembered). Before, the device was probed once at startup and the
  shared chain built once, so a device switched to mid-session was ignored until restart
  (not tested before the change; that is what the code did).
  - `BassRuntime` registers `BassWasapi.SetNotify`; on `DefaultOutput` (2) it waits
    500 ms for the other roles' notices, then `ReprobeDefaultDevice()`: the device is
    compared by WASAPI ID, and the same device is **not** probed again (one held in
    exclusive mode refuses format checks, which would grey the button). A new device
    gets the full probe (rates, mix rate, DSD conversion rate, which now falls back to
    88.2 kHz when it has no exclusive rates) and raises `DefaultOutputChanged` (worker
    thread).
  - `MainViewModel.FollowDefaultDeviceAsync` (on the UI thread) calls
    `AudioEngine.SwitchDevice(mode)` off it. **`IsExclusiveOutput` is now the setting
    *and* `SupportsExclusive`**: the setting is the user's choice for the session (still
    reset to Shared each launch), so it survives a device that can't do it.
  - `SwitchDevice` reuses the save release: `Release(_ => true, closeDevice: true)` frees
    the current and next streams and the device connection, then `Reacquire` reopens on
    the new default at the same position. Stopped: only the connection is closed.
  - **Verified**: ThemeLab **`--window device --long "a.flac;b.flac"`** calls
    `SwitchDevice` directly on copies of real tracks (shared, silent): playing 27 ms,
    same position, plays on; the next track opened ahead again; paused stays paused at
    the same position and resumes; stopped closes the connection and the next play
    works; the view model's handler reports the device. `ReprobeDefaultDevice()` on an
    unchanged device returns false and leaves the rates alone. **Confirmed by the user
    (2026-10-07)** in Bit-Perfect (exclusive) mode in the running app. Not yet reported:
    a switch in shared mode, Bluetooth (Bit-Perfect should grey out).
- **The flaky test, found: two, one a real bug.** 60 sequential runs: 0 failures. 64 runs
  8 at a time (load, as when the quality check runs): 3 failures.
  - **`QualityScanner` could throw at the end of a check**: the loop checked
    `threads.Any(IsAlive)`, then `threads.First(IsAlive)`; the last worker finishing
    in between made `First` throw, losing the final save and the summary. Now
    `FirstOrDefault(...)?.Join`. Caught as `QualityCheckTests.The_scanner_checks_each_track_once...`.
  - **`TagWriteSharingTests` checked all of %TEMP% for trial copies**, so another run's
    (the app's, ThemeLab's, a parallel test run's) failed it. Trial copies are now
    named `TagWriter.TrialPrefix` + GUID + the file's own name, and the test looks only
    for its own file's.
  - After both: 64 parallel runs, 0 failures. **515 tests.**
- **ThemeLab's intermittent Tab walk no longer reproduces**: 24 of 24 complete cycles
  (8 idle, 16 under the parallel test load), against about 1 in 4 turning back after
  Mute in session 5. Not bisected; some later change (Repeat/Shuffle moved after Next,
  `ClickFocus`, the slider work) presumably fixed it. Treat it as closed; if it comes
  back, note the run.
- **The D: drive was unplugged mid-session** (the default output also moved from the
  Topping DAC to "Realtek XU", so probably a dock). The `--long` checks were rerun on a
  60 s generated WAV in the session scratchpad: released for 5 ms, back at the same
  position; `--window device` all OK (switch 273 ms on the Realtek device).
- **A save that resizes the playing or next track goes through now** (the user's call,
  reversing session 19's refusal). The usual trigger is a new cover in Edit Album Tags
  while the album plays: before, those two tracks were named as failed.
  - `TagWriter` takes an **`IFileHolder`** (`HoldsFile`, `WhileReleased`) instead of
    `Func<string, bool> holdsFile`; `AudioEngine` implements it. The trial save on a
    scratch copy stays: a same-size save is still made with the stream reading (no gap),
    and only a resizing one calls `WhileReleased(path, save)`.
  - **Playing track**: the device is flushed (as `PlayCore` does), the stream freed, the
    save made, a new stream opened on the rewritten file, set to the old position, and
    started with a 5 ms fade-in (`OutputChain.FadeInNextBlock`; not for DoP). **Paused**:
    the chain is closed (it can't be flushed) and reopened, still paused. `Position`
    returns the held position during the save so the seekbar stays still. No
    `TrackChanged` is raised, so the scrobbler, waveform and now-playing bar carry on.
  - **Next track**: its prefetched stream is dropped and opened again after the save.
    If the playing track ends during the save, the end sync sets `_advanceAfterRelease`
    instead of stopping, and the release moves on to the next track when the save is done.
  - Anything that starts playing during the save wins (`PlayCore` clears the release
    state; `Reacquire` checks the queue reference and index). If the rewritten file won't
    open, playback stops.
  - ~~Still not handled: a stream opened *during* a resizing save~~ Fixed later in
    session 37: `IFileHolder` is now one call, **`Saving(path, needsRelease, save)`**, and
    `TagWriter` makes *every* save through it, held or not. The engine marks the path
    as being written (`_writing`), and `OpenStream` (used by `PlayCore`, `PrefetchAfter`
    and `Reacquire` instead of `CreateDecodeStream`) waits on `_gate` until it's done.
    The other way round, a save waits for an open already under way (`_opening`)
    before asking `HoldsFile`, so that answer is true. The release path ends the
    writing mark before `Reacquire`, which opens the same file. All saves are
    serialised by `_releaseGate`. `WhileReleased(path, write)` stays as
    `Saving(path, () => true, write)` for ThemeLab. Verified with ThemeLab
    `--window queue`: a save stretched to 600 ms on a worker, and Next from the UI
    thread onto that track (once not held, once the opened-ahead track while let go):
    the jump returns at 603–605 ms, after the save (600–601 ms), and plays the track.
    A UI-thread Next can therefore block for as long as a save takes (34–66 ms
    measured above); only if it lands on the track being saved.
  - **Verified**: `TagWriteSharingTests` reworked (a resizing save to a held file is made
    inside the release; a same-size one isn't released; a failed trial isn't released).
    **514 tests**. ThemeLab `--window queue` against the real engine: paused resize keeps
    position (60 → 60 ms) and state; the next track grows and is reopened ahead; a track
    ending during the next one's save hands over to it. New `--long "a;b"` (copies real
    tracks into the scratch folder, saves a big comment while playing at 0:30;
    `--longcomment N` sets its length): FLAC released for 34–39 ms, MP3 66 ms, DSF 37 ms
    (with a 3 MB comment; 300 KB fitted the DSF in place), each back at the same position
    and playing on. Shared mode only: exclusive mode can't be silenced, so it wasn't run.
  - **Confirmed by the user (2026-10-07)**: a new cover saved while the album plays works
    in the running app, the gap is fine to listen to, and it works in Bit-Perfect
    (exclusive) mode too. Not yet tried: DoP.

### Changes from session 38 (2026-10-07): likes and playlists

The user asked for a Like column and playlists, and approved a plan first (their calls
are in `design/progress.md` under Decisions; spec 6.6 and the new 6.9 describe the
result). **529 tests pass** (515 + 14 in `PlaylistTests`). Installed; the installed build
starts. Committed and pushed to `origin/main` as "Likes and playlists".

**What the user sees**

- An 11th song-table column, **Like**: a heart per row, no header label. Click to like
  (adds to the end of **Liked**) or unlike. Liked hearts are `color.accent.like`
  `#A8327F`, PlayStation Square pink deepened to about 3:1 on the row greys: the one
  pink in the app, by the user's choice.
- A small **playlists button** at the right end of the ARTISTS header. It turns the
  Artists panel into PLAYLISTS (most recently modified first, name over "N tracks");
  Albums goes blank; the Songs panel shows the playlist under a header like the
  album's: picture, name, "Modified 2026-10-07", "N tracks", "42:36". **The user wants
  to judge the button's place in the running app** ("We'll see after it's installed"); **settled 2026-10-07: "playlists button is great".** After trying it they had
  its tooltip ("Show artists" / "Show playlists") removed; don't add one back. They also
  asked for the PLAYLISTS label itself to go back to Artists (`PlaylistsHeader`,
  `ShowArtistsCommand`), underlined on hover like ARTISTS.
- Song right-click: **Add to Playlist ▸** (every playlist, then New Playlist…) and, in a
  playlist, **Remove from Playlist**. Playlist right-click: New Playlist…, Rename…,
  Delete… (Liked can't be renamed or deleted), Set Picture…, Use Automatic Picture. The
  header picture has the last two as well, and opens in the art viewer on click.
  Double-click a playlist to play it from the top.
- In a playlist, # is the song's place there (not editable; clicking # restores the
  playlist's order). Unliking while Liked shows leaves the row (empty heart, no place)
  until Liked is shown again. Typing a search goes back to Artists, as do a Statistics
  filter and clicking the now-playing text.

**How it works**

- **`AudioFool.Core/Playlists/`**: `Playlist` and `PlaylistEntry` (path, artist,
  album); `PlaylistStore` saves `%LOCALAPPDATA%\AudioFool\playlists.json` on every
  change (temp file then move, like the scrobble queue), copies chosen pictures into
  `playlist-pictures\`, and moves an unreadable file aside as
  `playlists.unreadable-<time>.json` rather than saving over it. `PlaylistResolver`
  finds entries in a library by path, then (after a drive-letter change) by file name
  within the same artist and album, as `MusicLibrary.Locate` does for the last-played
  song, and re-points the entry. **An entry whose file isn't found is never removed**;
  only Remove or an unlike takes a song out. `PlaylistText` has the header wording.
- **Nothing is written to the music files** (the user's tag minimalism).
- Songs are found in the **whole library, ticked folders or not**: a playlist is an
  explicit choice.
- **`MainViewModel.Playlists.cs`** (a new partial file): `IsPlaylistMode`,
  `Playlists`, `SelectedPlaylist`, `LikedPaths` (a new set on each change, so every
  heart's binding re-reads it), `PlaylistPositions` (the # column's MultiBinding,
  `TrackNumberOrPositionConverter`), the commands, and the header. The album
  selection carries on underneath while a playlist shows: `OnSelectedAlbumChanged`
  doesn't touch `Tracks` in playlist mode, and leaving puts the album's songs back.
  `ApplyToView` ends with `OnLibraryViewRebuilt`, which resolves every playlist again
  (a scan or a tag save makes new `Track` objects).
- **The heart isn't a button.** `LikeToggle` is a bare control;
  `TrackGrid_PreviewMouseLeftButtonDown` toggles the like and marks the press handled.
  A button wouldn't do: `DataGridCell` selects its row on any `MouseLeftButtonDown`,
  handled or not (its class handler has `handledEventsToo` and only checks `Handled` on
  its already-selected branch). Handling the *preview* works because WPF's
  `MouseDevice` doesn't raise `MouseDown` at all after a handled `PreviewMouseDown`
  (both read in the dotnet/wpf source this session). A double-click on a heart is two
  toggles and doesn't play.
- **`PromptWindow`** names a playlist or confirms a delete, from the Last.fm dialog's
  parts. It needs `MinWidth`/`MinHeight` set: WPF-UI's window style otherwise pads it
  to 460 × 320.
- `BoolToVisibilityConverter` gained `ConverterParameter=InverseHidden`: the ARTISTS
  sort header is *hidden*, not collapsed, in playlist mode, because the logo centres on
  its label (measured: logo x 31 in both modes).

**Verified**

- ThemeLab **`--window playlists`** (playlists in a scratch file: ThemeLab now always
  sets `MainViewModel.PlaylistsPath` before building a view model, so no mode touches the
  real `playlists.json`). See the session note in `design/progress.md` for the numbers.
- **Trap: a synthetic `PreviewMouseLeftButtonDown` never reaches an ancestor.** WPF
  raises the Left/Right button events as *direct* events, element by element, from the
  tunnelling `Mouse.PreviewMouseDownEvent`. Raised on the heart, it hit only the heart.
  Raise `Mouse.PreviewMouseDownEvent` instead to get what real input does.
- **Not verified**: a real click leaving the selection alone, hover, the menus opened,
  the picture picker, and anything in the user's real `playlists.json`. **Ask the user**
  to try them, and what they think of the button's place.

### Changes from session 39 (2026-10-07): drag to reorder in a playlist

The step offered at the end of session 38. Planned, and the user picked the recommended
option on all four questions (recorded in `design/progress.md` under Decisions; spec 6.9
describes the result). **539 tests pass** (529 + 10 in `PlaylistTests`). Installed; the
installed build starts (UIA found `SearchBox`, closed at once).

- **What the user sees**: in a playlist, press a song row and drag. The selected songs
  (or the pressed one) move together, in playlist order, to where a 2 px `text.primary`
  line shows between rows. Holding within a row height of the list's top or bottom edge
  scrolls a row every 50 ms; Esc cancels. No drag in the album view, or while the table
  is sorted by another column (click # first). A reorder updates the Modified date, so
  the playlist goes to the top of the list. The play queue isn't touched.
- **Core**: `PlaylistStore.Move(playlist, paths, beforePath, now)`. The block goes before
  `beforePath`, or before the first entry after it that isn't moving (so dropping on the
  block itself keeps a not-found song that followed it in place), or to the end when
  null. Every other entry, not-found ones included, keeps its place among the rest.
- **View model**: `CanReorder(track)` (in a playlist and still in it, so an unliked
  Liked row can't be dragged) and `MovePlaylistSongs(songs, dropIndex)`. **A drop that
  leaves the table's order unchanged does nothing.** Without that check, a song dropped
  just under itself moved a not-found song past it in the file and changed the date,
  although the table looked the same (ThemeLab caught it). Then `AfterPlaylistChange`
  rebuilds the rows, and `OnTracksChanging` / `RestoreGridPosition` put the selection
  back by path.
- **Window** (`MainWindow.Reorder.cs`, `DropLineAdorner.cs`): the press is caught in
  `TrackGrid_PreviewMouseLeftButtonDown`, after the heart. **A plain press on a row of a
  multiple selection collapses the selection at once**: `DataGridCell.OnAnyMouseLeftButtonDown`
  passes `allowsMinimalSelect: false` (read in the dotnet/wpf source). So that press is
  handled and the mouse captured, and a release without a drag collapses the selection
  itself. A press on any other row goes to the grid as before (it selects, arms the slow
  click, and the grid starts its drag-select capture). Once the drag starts, every
  `PreviewMouseMove` is handled, which keeps `DataGrid.OnMouseMove` from drag-selecting.
  The grid ends its own drag on any mouse up (a class handler with `handledEventsToo`).
  After Esc the rest of the press is swallowed for the same reason. The line is an
  adorner, clipped to `PART_ScrollContentPresenter`, so it never draws over the headers.
- **Verified** with ThemeLab **`--window reorder`** (real library read-only, a scratch
  playlist of eight songs plus one not found). Synthetic mouse events read the real
  pointer, and taking capture raises a move with the real (released) button, so the lab
  detaches the window's three mouse handlers and calls `BeginReorderPress(source, point)`,
  `ReorderMoveTo(point)` and `ReorderRelease()` with points from the rows. Checked: one
  song up; two selected songs to the end (the press was kept from the grid); a 1 px wobble
  doesn't start a drag; a click on a row of a selection collapses to it; Esc; a drop on
  itself and just under itself change nothing, not even the date; sorted and album view
  don't drag; the not-found entry keeps its place; the file on disk matches; # renumbers;
  the moved songs stay selected and focused. Measured the line: pixel rows 303–304 of the
  render, exactly `#22211F`, 1,168 px across the row fill, on the boundary between rows
  1 and 2.
- **Not verified**: a real mouse drag in the running app (the feel, the threshold, the
  capture), and edge scrolling, which needs the real pointer. **Ask the user** to try
  both.
- **Trap: scratch file names are case-insensitive.** `h.md` and `H.md` in the scratchpad
  are one file; a splice through both wrote HANDOFF into itself (restored from git).

### Changes from session 40 (2026-10-07): tag edits over several artists or albums

The user's request: select the artist rows an album is split across and set Artist and
Album Artist to the same thing, or select albums with stray names and give them one.
Planned and approved; their one call was that **with several artists selected, Albums
shows the first one picked**, not every selected artist's albums. **545 tests pass**
(539 + 6 in `TagSelectionTests`). Installed; the installed build starts (UIA found
`SearchBox`, closed at once). User-facing behaviour is in the README under *Editing
several artists or albums at once*.

- **No new dialog.** It is session 13's several-tracks dialog (`TagEditViewModel(IReadOnlyList<Track>, scope)`,
  keep-unless-changed on every field, no art), fed every track of the picked rows. The
  title names the scope: "Edit Tags - 3 artists, 214 tracks".
- **Core**: `TagSelection.ForArtists` / `ForAlbums` (`AudioFool.Core/Library/TagSelection.cs`)
  turn shown rows into whole artists and albums (`MusicLibrary.WholeArtistOf`, new, by
  path like `WholeAlbumOf`), each track once, in row order, plus the title's wording.
  Looked up in `_folderFilteredLibrary`, so a search never narrows the edit (session 32's
  rule) but unticked folders still do.
- **Lists**: `ArtistList` and `AlbumList` are `SelectionMode="Extended"`. `SelectedItem`
  stays two-way bound and is the *first* selected row, which is what drives the panels
  to the right; a Ctrl-click leaves it alone. Any programmatic `SelectedItem` set (type-ahead,
  a rebuild, `ShowArtist`) collapses to one row. `BrowserList_SelectionChanged` mirrors
  `SelectedItems` into `MainViewModel.SelectedArtists` / `SelectedAlbums` (as
  `SelectedTracks`), and **no longer scrolls unless `SelectedItem` is among the added
  items**: a Ctrl-click otherwise fired its scroll-to-the-first-row, pulling the list away
  from the row just clicked. Right-click on an unselected row selects only it: that is
  ListBox's own Extended-mode behaviour (`NotifyListItemClicked`), no handler needed.
- **Menus**: artist rows gained **Edit Artist Tags…** (`EditArtistTagsCommand`; one
  artist or all selected). The album row's item now runs `EditSelectedAlbumsTagsCommand`,
  which opens the album dialog for one album and the several-tracks dialog for several;
  **a right-click on the header art (a menu until later in session 40) runs `EditAlbumTagsCommand`**, always its own album. The
  gathering is in `ArtistsSelection` / `AlbumsSelection` so ThemeLab can call it without
  the modal.
- **The selection follows the tracks** (`FollowEditedTracks`, only for these two paths).
  The rebuild keeps the selection by name, so merging away the selected artist or album
  used to land on the top of the list. If the selected artist or album name is gone
  after the save, it selects the artist and album the first edited track now files
  under. A surviving selection is left alone, and so is one a search hides.
- **Verified** with ThemeLab **`--window multiedit`** (new): scratch copies of the
  fixtures with "Lab Album" split across *Lab Band*, *Lab Band feat. Guest* and *Lab
  Band & Friend*, plus *Lab Album (Disc 2)* and *Lab Album [Bonus]*. Selects three
  artists through `SelectedItems` (as Ctrl-click), checks the mirror and that Albums shows
  the first, opens the view model ("3 artists, 6 tracks"; Artist and Album "Varies"),
  saves Artist and Album Artist through the app's own `ApplySelectedTracksEditAsync`:
  one artist with 3 albums, selection followed to *Lab Band / Lab Album*. Then two albums
  ("2 albums, 2 tracks"), Album "Lab Album": one 6-track album, followed. The menu on an
  unselected row (or with one album selected) gives one artist / the album dialog. Every
  file re-read: only the typed fields changed; *Other Band* untouched. Renders of both
  selections checked, 0 magenta. `library.json` restored, settings hash unchanged.
- **Confirmed by the user (2026-10-07)**: selecting several artists or albums works in
  the running app.
- **Not verified**: how long the dialog takes to open for a big artist. It reads every file's detail fields on
  the UI thread, as the album dialog does (about 3 ms a track off the SSD, so roughly 1.5 s
  for 500 tracks). **Ctrl+A in Artists selects every artist**, and Edit Artist Tags… would
  then read the whole library before the dialog appears; nothing guards against that.

### Changes from session 40, part 2 (2026-10-07): the album tag window follows the Albums list

The user's request: with Edit Album Tags open, click another album and have the window
switch to it. Their calls: **unsaved changes are asked about** (Save / Don't Save /
Cancel), and **Save keeps the window open**. **546 tests pass** (+1, `AlbumHolding`).
Installed; the installed build starts. README: *Walking through albums*.

- **The album window is no longer modal** (`MainViewModel.AlbumEditor.cs`, new). The
  track and several-tracks dialogs still are. `TagEditWindow.FollowsSelection` makes Save
  raise `SaveRequested` instead of setting `DialogResult` (which throws on a non-modal
  window), and turns Cancel into **Close**. `SetViewModel` swaps in a fresh
  `TagEditViewModel` per album; the window keeps its place. One window at most: Edit
  Album Tags while it is open activates it and moves it to that album.
- **Following**: `OnSelectedAlbumChanged` and `OnLibraryViewRebuilt` queue
  `SyncAlbumEditorAsync` at Background priority, coalesced, because a rebuild passes
  through the artist's first album before the kept one. It moves to the whole album of
  `SelectedAlbum` (not in playlist mode); "same album" is "holds the shown album's first
  file". On the same album whose tracks changed underneath (a grid edit, a rescan) it
  reloads, unless something is typed.
- **Asking**: `TagEditViewModel.HasChanges` (album mode: any of the four always-written
  fields differ from their prefill, a detail/number change or clear, Remove Leading Zeros,
  or a new cover; Save Embedded Art doesn't count, it already wrote). `PromptWindow.AskSaveChanges`
  adds a **Don't Save** button. Save with invalid boxes counts as Cancel (the footer
  shows why). Cancel puts the list back on the shown album (`SelectWhereTrackFiles`); if
  it can't (a search hides it), that target is remembered (`_albumEditorDeclined`) so the
  question doesn't loop.
- **Saving** goes through `FinishAlbumDialogAsync`, which now **always re-fetches the
  album by path before writing**: the window may have been open across other saves or a
  rescan, and the album dialog writes Artist / Album Artist / Album / Year album-wide, so
  stale copies would undo them. The window's own Save passes `followTracks`
  (`ApplyAlbumEditAsync` → `FollowEditedTracks`), so a renamed album keeps the list (and
  the window) on it; a save on leaving does not follow, so the list stays on the album
  clicked. While saving or asking, `_albumEditorBusy` stops the window following.
- **Seams for ThemeLab**: `MainViewModel.ShowAlbumEditorWindow` and `AskSaveChanges`
  (static delegates, real behaviour by default).
- **Verified** with ThemeLab **`--window albumeditor`** (new; `--window multiedit`'s
  scratch library; the window shown off-screen and unactivated, answers scripted): open;
  move with nothing typed (no question); Genre typed + Cancel (stays, list back, text
  kept); Don't Save (file untouched); Save (file written, window on the new album);
  rename through the window's Save (stays open, list follows to the new name); another
  artist (its first album); Edit Album Tags again (still one window); a grid title edit
  underneath (window reloads); playlist mode (window stays); Close. Every file re-read.
  Renders of the window ("Close" / "Save") and the three-button prompt checked.
  `--window multiedit` still gives the same results.
- **Not verified**: real clicks with the window open, its focus and Z-order beside the
  main window, and Escape (the window has no Escape binding; Close or ✕).
- **The album header's art: left-click views, right-click edits** (later the same day,
  the user's final call, after briefly having left-click open the editor). Left-click
  opens the full-size viewer as before (`AlbumArt_MouseLeftButtonDown`). **Right-click
  opens Edit Album Tags straight away, with no menu**: the art's `ContextMenu` is gone,
  and `AlbumArt_MouseRightButtonUp` (on release, only with the pointer still over the
  art) runs `EditAlbumTagsCommand` for `SelectedAlbum`. The album row's menu is
  unchanged. ThemeLab `--artmenu 1` now finds the playlist header picture's menu, the
  only art with one. Not exercised: the right-click needs the real pointer over the art
  (`IsMouseOver`). 546 tests; installed; the installed build starts.

### Changes from session 40, part 3 (2026-10-07): the song tag window follows the Songs table

The user's request, the album window's twin: with Edit Tags open on a song, click
another song and the window switches to it. The album window's rules were reused
(Save / Don't Save / Cancel, Save stays open, Close). 546 tests; installed; the
installed build starts.

- **`MainViewModel.TrackEditor.cs`** (new), shaped like `AlbumEditor.cs`. The one-song
  window is no longer modal; **the several-tracks dialog still is.** `EditTrackTags` on
  a row of a multiple selection opens that, as before.
- **It moves only when exactly one row is selected** and it is another song.
  `SelectedTracks`' setter (fed by the grid's `SelectionChanged`) and
  `OnLibraryViewRebuilt` queue `SyncTrackEditorAsync`. A Ctrl-click to a second row, a
  new album with nothing selected yet, or a save that moves the song off the table leaves
  the window where it is. Same song retagged underneath (an F2 edit, a rescan) reloads
  unless something is typed. Cancel re-selects the shown song via `RevealTrackRequested`.
- **`ApplyTrackEditAsync` now writes from `LibraryCopyOf(track)`**, for the same reason
  the album save re-fetches.
- `TagEditViewModel.HasChanges` covers Title and Track # too, and the track constructor
  records its starting values.
- **Verified** with ThemeLab **`--window trackeditor`** (new; the scratch library; the
  real grid's selection drives it): open; move with nothing typed; Cancel (table goes
  back, text kept); Don't Save; Save (file written); the window's Save on a title (stays
  open, row kept); a second row Ctrl-selected (stays); an F2 retitle underneath (reloads);
  a Save that moves the song to another album (window stays on it); another album with
  nothing selected (stays); Edit Tags on a row (same window moves); Close. Files re-read.
  `--window albumeditor` still passes.
- **The title names the song**: "Edit Track Tags - <DisplayTitle>" (the user's request),
  so the file name for an untitled song; long ones end in "…" (`theme.dialogTitle`).
  `--window trackeditor` prints it following each move and save.
- **Not verified**: real clicks.

### Session 40 at a glance (2026-10-07)

Four requests, one commit: **`0f04c9c`** "Multi-select tag edits; tag windows follow
the selection", **pushed to `origin/main`**. **546 tests pass.** Installed; the installed
build starts. The parts below are newest first.

| Part | What | Seen in the running app? |
|---|---|---|
| 1 | Artists and Albums multi-select; Edit Artist Tags / Edit Album Tags over several rows | **Yes**, the user confirmed selection and editing work |
| 2 | Edit Album Tags is non-modal and follows the Albums list (Save / Don't Save / Cancel; Save stays open; Close) | **Yes**: the user confirmed it follows their clicks (2026-10-07) |
| 2b | Album header art: **left-click = full-size viewer, right-click = Edit Album Tags** (no menu) | **Yes**: the user confirmed the right-click opens Edit Album Tags (2026-10-07) |
| 3 | The one-song Edit Tags window follows the Songs table the same way; its title names the song | **Yes**: the user confirmed it follows their clicks (2026-10-07) |

The user's calls, so they aren't re-asked: with several artists selected, Albums shows
the first one picked; unsaved changes are asked about, not saved or dropped silently;
Save keeps the window open; the header art's left-click stays the viewer (an interim
build had it open the editor, and the user reversed that); the song name goes in the
song window's title.

**Confirmed by the user (2026-10-07)**: both tag windows follow their clicks, the
Save / Don't Save / Cancel prompt works, and right-click on the header art opens Edit Album Tags.
Not reported: how the window sits beside the main window (focus, staying on top); no complaints.

**Known, not built**: Ctrl+A in Artists selects every artist, and Edit Artist Tags…
would then read every file's detail fields on the UI thread before the dialog appears
(about 3 ms a track). No guard. The tag windows have no Escape binding.

**Trap: a push can fail with `remote rejected ... (Internal Server Error)` on
GitHub's side** while githubstatus.com says everything is operational. It happened
three times in a row here (16:53–16:56 UTC), with no rulesets or branch protection on
the repo; a later retry went through unchanged. The commit is safe locally ("ahead 1");
wait and push again rather than changing anything.

### Changes from session 41 (2026-10-07): Recently Added

The user's request: a permanent playlist of what arrived in the last 30 days, using the
Albums panel again, newest first in Albums and Songs. Planned and approved; their calls:
**every recent song shows, and picking an album narrows to it**; **only the new songs** of
a partly new album; **ticked folders only**; **Liked pinned first, Recently Added second**,
the rest by Modified. **556 tests pass** (+10, `RecentlyAddedTests`). Installed; the
installed build starts. Committed and pushed to `origin/main` as "Recently Added playlist". User-facing behaviour is
in the README under *Likes and playlists*; spec 6.9.

- **Core**: `AudioFool.Core/Playlists/RecentlyAdded.cs`, pure. `Albums(library, nowUtc)`
  takes each album's tracks with `AddedUtc` ≥ now − 30 days (creation time, as session
  21's sort; undated tracks are out), cut to those tracks (the library's own `Album` when
  all are new, so `WholeAlbumOf` and "9 of 13" work), ordered by newest arrival, then
  artist sort key, then title. Tracks keep disc/track order: a copy stamps files
  milliseconds apart in its own order, so a time sort scrambles albums.
- **Not in `playlists.json`.** `MainViewModel._recentlyAdded` is one
  `PlaylistItemViewModel` for the session, around a stand-in `Playlist` that only
  carries the name (`IsRecentlyAdded`, `IsEditable` false). `RefreshPlaylists` puts
  Liked, it, then `ByRecent()` minus Liked. `RefreshRecentAlbums` recomputes from
  `_folderFilteredLibrary` only when that is a new object (scan, save, folder tick) or
  the Playlists panel opens (`force`), so a like doesn't rebuild the Albums panel; the
  pick is kept by artist + title.
- **Albums panel**: a second list, `RecentAlbumList` (`RecentAlbums` /
  `SelectedRecentAlbum`, single select), visible on `ShowsRecentAlbums`. The album row's
  `DataTemplate` moved to a window resource (`AlbumItemTemplate`), unchanged, so both
  lists share it. `AlbumList`'s `SelectedAlbum` carries on underneath as before.
- **Header**: `HeaderAlbum` (public) is `SelectedRecentAlbum` in playlist mode, else
  `SelectedAlbum`. Every `AlbumHeader*`, `ShowsAlbumHeader`, the header art (loaded only
  for `HeaderAlbum`), the full-size viewer and the art's right-click edit use it.
  `ShowsPlaylistHeader` is off while an album is picked. `RaiseAlbumHeaderChanged` is
  the one place the header's properties are raised.
- **Read-only**: `PlaylistPositions` is null for it, so # shows (and edits) the track
  number and `CanReorder` is false; `CanRemoveFromShownPlaylist` hides Remove from
  Playlist; `PlaylistsMenuSource_Filter` keeps it out of Add to Playlist; Set Picture is
  disabled and the commands refuse it. Double-click on it plays every recent song;
  `PlayAlbum` on a recent album selects it there, not in `AlbumList`.
- **Clicking Recently Added's row again** shows every song:
  `PlaylistList_PreviewMouseLeftButtonDown` (not handled) calls `ShowAllRecentlyAdded`
  when the row pressed is already the selected one.
- **Verified** with ThemeLab **`--window recent`** (see `design/progress.md`, session
  41): 1,204 songs in 106 albums on the shell's cache copy. **The user confirmed real clicks feel good (2026-10-07).** Not verified:
  the counts against the user's real `library.json` (the container gotcha).
- **Album rows in Recently Added name the artist on their own line** (the user's two
  requests: first the artist, then the year · tracks on a line below it). Title, artist,
  "2026 · 12 tracks". `AlbumItemViewModel`'s `namesArtist` sets `ArtistLine`, a
  `TextBlock` (`AlbumArtistText`, `AlbumMetaText` style, collapsed when null) in the shared
  template. Three lines don't fit 64 px under a two-line title, so the user chose **taller
  rows in this list only**: `RecentAlbumRow` with the new token `albums.recentRowHeight`.
  The user picked 80 px; **measured** (ThemeLab `--window recent` prints each row's
  `fit:`), a two-line title needs 73 px of a row's 72 px content box, so it is **82** (74
  px room). The thumbnail stays 56, centred. The main window's normal render is **0 pixels
  different**; `--window tokens` passes. No blue: the header has the artist line.
- **Trap: `Set-Content -Encoding utf8` in Windows PowerShell 5.1 writes a BOM.** It did on
  `theme-tokens.json`; stripped with `sed -i '1s/^\xEF\xBB\xBF//'`. Edit the JSON with the
  Edit tool or sed instead.
- **Fixed after the user found it: double-clicking an album in Recently Added didn't
  play.** `AlbumList_MouseDoubleClick` is shared by both album lists but looked the row up
  in `AlbumList` only, so a recent row was never found. It now looks in the `sender` list;
  `PlayAlbum` already picked the recent album. Verified with `--window recent`, silently
  (volume 0): double-clicking *Back to the Future* picks it (9 rows) and plays its first
  song, "Intro". The same run against the old handler picked nothing and played nothing,
  matching the user's report. **Confirmed by the user in the running app (2026-10-07).**
- **Trap: `Control.MouseDoubleClickEvent` is a direct event.** Raised on a row it never
  reaches the list's handler, so a lab test "passes" by doing nothing. Raise it on the
  `ListBox` with `Source` set to the row's text, as WPF does.

### Changes from session 42 (2026-10-07): clearing songs from Quality Check rows

The user's request: say a flagged song is genuine (real 24-bit, real FLAC, real 320 kbps)
so it leaves the Statistics Quality Check. Planned and approved; their calls: **clearing
takes the song out of that row only**, an **Analyze button** as well as the menus, and a
**grey** bar for the new row. **569 tests pass** (+13, `QualityClearanceTests`). Built and
installed; the installed build starts (UIA found `SearchBox`, closed at once). Committed as "Clear
songs from Quality Check rows" and pushed. User-facing behaviour is in the README under *Clearing a song you know
is genuine*.

The session started with two questions that ended in **no code**: a built-in converter
(hi-res to 16-bit FLAC) was discussed, measured and **declined by the user**; don't
suggest it again. The measurement: 199 GB of the 665 GB of FLAC on `D:\Music` is above
CD quality, and converting it within its rate family would free about 98 GB. Padded fake
24-bit files gain nothing, because FLAC already drops zero low bits.

- **Core**: `AudioFool.Core/Analysis/QualityClearances.cs`. One `QualityClearance` per song
  and row: path, grouping artist, album, the row's flag, and the format vouched for (kind,
  bit depth, sample rate, plus bitrate for lossy files only, since a FLAC's bitrate moves
  with its tags and art). `quality-cleared.json` beside `quality.json`, saved on every
  change through a temp file; unreadable → moved aside, as playlists.json is.
  - **Not in `QualityCache`, on purpose**: that is keyed by name + size + write time, so
    any retag (AudioFool or Mp3tag) would lose a clearance, and it is discarded when
    `CurrentVersion` is bumped. A clearance outlives both.
  - **Found by path, else file name + artist + album** (as `PlaylistResolver`).
    `Repoint(tracks)` rewrites entries whose own file isn't in the library to the copy
    found under a new letter; an entry whose file is still there never moves, so the same
    album on two ticked drives keeps both. `ComputeQualityStatistics` calls it.
  - **A row and its "possibly" twin are one row** (`RowOf`): Analyze reads the whole file,
    the check three slices, so the same song can be Upsampled in one and
    PossiblyUpsampled in the other. Clearing either clears both. Fake 24-bit and Fake
    hi-res stay separate, which was the point of "that row only".
  - A format change voids a clearance (it's another file); `Clear` replaces such an entry.
- **`QualityStatistics.Compute(tracks, cache, clearances)`**: each row leaves cleared
  songs out, and its `TrackFilter` asks the clearances **again on every apply**, so a song
  cleared while the row's filter is on leaves the view at once. `TrackFilter` gained
  `QualityFlag` (which row it is) and `ShowsQualityClearances` ("Cleared by you"). New
  `Cleared` count and `ClearedFilter`.
- **Main window** (`MainViewModel.QualityClearances.cs`): `QualityClearHeader` ("Not Fake
  24-bit", null when no quality row's filter is on or in playlist mode), `CanClearQuality`,
  `CanPutBackQuality`, raised from `OnLibraryFilterChanged` and `OnIsPlaylistModeChanged`.
  Song menu (after Analyze…) and album menu items bound to them; songs are `MenuTracks()`,
  albums the right-clicked row or every selected one, **only the songs the filter shows**.
  `AfterClearancesChanged` rebuilds the view and reports "Cleared 3 songs from Fake
  24-bit. · 9 left: Fake 24-bit" (`WithFilterProgress`), then raises
  `QualityClearancesChanged`. `CurrentCopyOf` swaps a stale `Track` (an Analyze window's,
  after a retag) for the library's by path.
- **Statistics**: `QualitySectionViewModel.ClearedRows`, one row or none, in its own
  `ItemsControl` under the seven with the default `SectionList` bar (`color.slider.volumeFill`,
  as File Types). Clicking it filters to the cleared songs; there the menus offer **Put
  Back in Quality Check** (every row the song was cleared from).
- **Analyze**: `AnalysisViewModel(track, main)` builds `ClearActions` from the window's
  own flags, the check's saved flags and existing clearances, one button per row, left of
  Close (`theme.dialogButton`, `dialog.buttonGap`): "Not Fake 24-bit" or "Put Back: Fake
  24-bit". `ClearedNote` under the findings. It follows `QualityClearancesChanged` and
  `QualityResultsChanged`; `Detach()` on close. No new tokens or colours anywhere.
- **Verified** with ThemeLab's new **`--window clear --qualitycache <file> [--clearances
  <file>]`** (real library read-only; check results from a 75 s real check in a scratch
  file, 1,460 tracks, 55 flagged; clearances in scratch). It printed: the menu items hidden
  with no filter; on "Likely transcoded lossless" (2 songs) both menus show "Not
  Transcoded"; clearing *I Care Because You Do* (1 shown) then a song → 1, then 0 left,
  the row "None" and "Cleared by you 2 tracks"; that row's filter shows Put Back and hides
  Not…; Put Back → the row back to 1; playlist mode hides both; the Analyze window on *The
  Waxen Pith* goes Not Transcoded → Put Back: Transcoded lossless with the note, and back.
  Renders: Analyze (880 × 639, button 201 × 30 beside Close) and Statistics on magenta, 0
  magenta. `--window tokens` passes. ThemeLab now always points `QualityClearancesPath` at
  a scratch file. **Not verified**: real right-clicks, and the user's own `quality.json`
  (the container gotcha), so the first real check of the rows is theirs.

### Changes from session 43 (2026-10-08): scan memory

The user picked "profile the post-scan memory" from the suggested next steps. **571 tests
pass** (+2). Built and installed; the user opened it from their shortcut. Committed as
"Reduce memory after a library scan" (`8a609fb`) and pushed.

- **Measured, not guessed.** Headless probes against `AudioFool.Core` (scratchpad
  `memprobe`), `dotnet-gcdump` on the running app (installed as a global tool with the
  user's OK; it forces one full GC), and a `VirtualQueryEx` walk of the running app's
  address space (scratchpad `vmprobe`; the 64 GB reservation is the GC heap).
  - **The library is small**: 26,861 tracks are ~20 MB loaded, the artist tree 0.8 MB,
    the folder-filtered second tree 0.8 MB. About 8 MB of that is duplicate strings
    (Kind, Artist, Album, FolderArtPath); not worth interning.
  - **The tag reads were the cost.** TagLib's default read loads the cover: about 6×
    its size in buffers per FLAC and 4× per MP3. Reading 293 changed files allocated
    2.4 GB, and the GC kept 281–743 MB committed afterwards with 23 MB live.
    `GC.Collect(..., Forced, compacting: true)` freed the objects but did not hand the
    space back.
- **Fix 1**: `TagReader.Read` opens with `ReadStyle.Average | ReadStyle.PictureLazy`.
  An MP3 with a 2 MB cover: 8.2 MB allocated → 29 KB. **TagLib ignores it for FLAC**
  (12.3 MB per file either way), and FLAC is 72% of the library. New test
  `Read_with_embedded_art_reads_every_field` (FLAC and MP3).
- **Fix 2**: `ReclaimScanMemory` uses `GCCollectionMode.Aggressive`. Headless: 743 MB
  committed → 22 MB; process private 772 → 38 MB.
- **In the running app**, four to five minutes after launch, playing: before, 868 MB
  working set / 782 MB private, GC committed 425 MB; after, 608 / ~490 MB, GC committed
  227 MB. The rest is steady state, not scan leftovers: the GC's working budget,
  ~260 MB mapped and ~440 MB image (DLLs, fonts) that every WPF app has, and ~220 MB
  of other native memory (WPF, BASS, decoded art; the art cache is capped at 64 MB).
  Peak working set during the startup check was still 978 MB: the FLAC cover churn.
- **Not done** (see *Suggested next steps*): a FLAC reader that skips PICTURE blocks,
  and GC tuning. The `dotnet-gcdump` report's "GC Heap bytes" header (184–210 MB) is
  larger than its listed objects (38–43 MB) because on .NET 10 it uses lossy buffering
  and drops objects; trust the listed types for shape, not the total.
- **The user wants plain explanations of findings like this** (they asked what the
  issue was after the first technical summary). Lead with what the app needs versus
  what it held, an everyday analogy, then the fix; keep GC terms out of the answer.

**How to measure the running app's memory next time.** `dotnet-gcdump` stays installed
(the user's call, 2026-10-08). None of this touches the window, the mouse or focus.

- Totals: `Get-Process AudioFool` (`WorkingSet64`, `PrivateMemorySize64`,
  `PeakWorkingSet64`). Note the uptime and whether a scan read files: right after
  launch the peak includes the startup change check.
- Global .NET tools are not on PATH in a fresh shell. Prefix with
  `$env:PATH = "C:\Program Files\dotnet;$env:USERPROFILE\.dotnet\tools;$env:PATH"`.
- Snapshot: `dotnet-gcdump collect -p <pid> -o <scratchpad>\x.gcdump`, then
  `dotnet-gcdump report <file>`. It forces one full blocking GC; playback carried on
  both times. **In the report, the first column is one object's size, not the type's
  total**: multiply by the count, except for the "(Bytes > N)" bucket rows, which are
  totals already. Ask the user before attaching: it pauses their app briefly.
- GC committed versus native: the scratchpad `vmprobe` (a `VirtualQueryEx` walk; the
  64 GB private reservation is the GC heap, its committed size is the GC's). It is in
  the session scratchpad, so it won't survive; it is ~50 lines to rewrite.
- Headless: a console app referencing `AudioFool.Core`, calling `LibraryCache.Load`,
  `LibraryScanner.Build` and `LibraryScanner.ScanAsync` against the real folders
  (read-only; it never saves), printing `GC.GetGCMemoryInfo().TotalCommittedBytes`.
  This is how the 293-file churn and the Forced-versus-Aggressive difference were found.

### Changes from session 44 (2026-10-08): the best of several embedded covers

The user noticed files with duplicate embedded art, some showing the worse copy. The
session ran in four parts, each installed, confirmed by the user in the running app,
committed and pushed; **613 tests pass** at the end. **At a glance**:

| Part | Commit | What |
|---|---|---|
| 1 | `e11c97c` | The best of several embedded covers is shown (`TagReader.BestCover`). |
| 2 | `6b1172f` | Statistics → EXTRA COVERS check; album menu **Keep Best Cover**. |
| 3 | `8a6249f` | Artist menu (Ctrl+A = whole library), stop, byte-level rewrite; run over D:\Music. |
| 4 | `5bfdc6b` | A new cover saved in Edit Album Tags is the file's only cover, padding cut. |

The library state after part 3: every FLAC and MP3 on D:\Music holds exactly one
embedded cover (swept read-only); only 9 DSF files (Pink Floyd R2R) keep extras, since
DSF isn't handled. About 9 GB freed. A backup of D:\Music was made by the user before
anything was written.

**Part 1** (`e11c97c`): **583 tests pass** (+12, `BestCoverTests`). The user checked
Arch Echo and Banjo-Kazooie in the running app.

- **Measured first** (read-only probe over every 20th track of `D:\Music`, 1,343 files,
  27 s): 45% of files carry more than one picture (598; byte-identical copies in 311),
  nearly all typed FrontCover, FLAC and MP3 alike. Embedded art is ~23.7 GB library-wide;
  the copies beyond the best one ~4.6 GB (under 1% of the library).
- **The old rule** in `TagReader.ReadEmbeddedArt` took the first FrontCover, whatever its
  size. **Now `TagReader.BestCover(pictures)`**: front covers if any (else all), then most
  pixels (`ImageInfo.Read`; unreadable = 0), then **JPEG over PNG at the same pixels**
  (the user's call: they had saved JPEG copies of PNG covers to save space; Banjo-Kazooie
  2017 Remaster holds an 800×800 JPEG at 142 KB and the same as PNG at 1,030 KB), then
  more bytes, then the first. Every embedded-art reader goes through `ReadEmbeddedArt`
  (`AlbumArtService`, `EmbeddedArtExtractor`, `TagEditViewModel`), so one change covers
  header, viewer, editor and Save Embedded Art.
- **Verified on the real sample**: 59 files show a different cover (~1,200 library-wide),
  e.g. Arch Echo (2017) 1000² → 1280², Astrix *Eye to Eye* 1,933 KB PNG → 1,040 KB JPEG of
  the same size. None shows less than the largest except Sithu Aye *10 Years – Remixes*,
  whose 3000² pictures are typed LeadArtist/Artist (band photos), correctly passed over.
- **Part 2 is built: see *Part 2* below.** The plan as it stood (the user backed up `D:\Music` first): a
  "Duplicate covers" check in Statistics, like the Quality Check, listing albums with extra
  covers and a per-album **Keep the best cover** (BestCover's rule) that rewrites the files
  through `TagWriter`. No whole-library button. Open questions put to the user: the rule
  (settled now: BestCover's) and whether a cleaned album also gets a `cover.jpg`.
  **Check before building**: whether TagLib shrinks a FLAC when a picture is removed or
  leaves the space as padding (then no space comes back without trimming it); and, for
  FLAC, whether the duplicates are two PICTURE blocks or one block plus a Vorbis
  `METADATA_BLOCK_PICTURE`, and that setting `Tag.Pictures` removes both. Test on copies.
  - **Checked (scratch copies, `TagWriter.WriteTrackTags` with the best cover)**: the
    FLAC duplicates are separate PICTURE blocks, and the save leaves one. But **no file
    got smaller**: two FLACs and an MP3 kept their exact size; the freed space became
    PADDING (Bad Omens: 98 → 155 KB, its 57 KB copy; Segovia: 344 → 685 KB, its 341 KB copy) or ID3v2
    padding. Space comes back only by also shrinking the padding, which means rewriting
    the whole file. The user decided on a `cover.jpg` for each cleaned album (yes).

**Part 2: Extra covers and Keep Best Cover** (`6b1172f`). The user's calls: shrink the
files too (option 2 of two), **5 KB** of padding left, a `cover.jpg` per cleaned folder
(an existing one replaced only by a bigger picture), no whole-library button (I said
Ctrl+A in Albums would do it; it can't, see part 3). The `TagPadding` and `Verify`
details below were superseded in part 3. **604 tests pass**
(+21: `CoverCleanerTests`, `CoverCheckTests`). Installed; **the user ran it on Arch Echo
(2017) and on Final Pitch while a Final Pitch song played**: small audio gap, playback
carried on, covers look right. Both albums checked on D: afterwards (read-only probe):
one picture, 5,124 B padding, creation dates unchanged, tags and durations as before,
no working files left. Committed as "Keep Best Cover: remove extra embedded covers".
User-facing behaviour is in the README under *Extra covers*.

- **Core**:
  - `Library/TagPadding.cs`: `Read(path)` → `TagLayout(AudioStart, Padding)` for FLAC
    (metadata blocks after "fLaC") and ID3v2.2–2.4 (frames walked to the padding, which
    must be all zeros). `TryShrink(source, target)` writes the tags byte for byte less
    the padding, `Reserve` (5,120 B) of new padding, then the rest of the file byte for
    byte. Refuses (null / false) a FLAC with ID3 in front, an ID3v2 tag that is
    unsynchronised or has an extended header, footer or experimental flag, frames that
    don't walk, or padding already ≤ the reserve.
  - `Art/CoverCleaner.cs`: `Survey(path)` → `CoverFinding(Pictures, Freeable)` (extra
    picture bytes + padding − reserve). `Clean(path, holder)`: copy to
    `.audiofool-cover-<guid>.part` beside the file (not an audio extension, so a scan
    never picks one up; TagLib is told the format with `"taglib/" + ext`), set `Pictures`
    to the best (type, MIME and description kept), `TryShrink` to `.shrunk.part`,
    **`Verify`**, then `File.Replace` (keeps the creation date; checked on D:'s NTFS).
    Always through `holder.Saving(path, needsRelease: () => true, ...)`: the file is
    replaced, so playback must let go. `Verify`: audio hashed from each file's
    `AudioStart` to the end less a trailing ID3v1 (that is compared as a tag, since TagLib
    re-renders it); one picture equal to the best; Xiph fields, ID3v2 frames other than
    APIC (rendered bytes), ID3v1 and the main fields equal, same duration.
  - `Art/CoverCache.cs`: `CoverCache` (`covers.json`, keyed by `QualityCache.KeyOf`),
    `CoverScanner` (as `QualityScanner`: 4 below-normal threads, saved every 30 s, a
    missing file not recorded). `Art/CoverStatistics.cs`: the one row and its filter
    (`TrackFilter.ShowsExtraCovers`).
  - `EmbeddedArtExtractor.Better` now matches `BestCover` (JPEG over PNG at equal pixels).
- **App**: `MainViewModel.Covers.cs` (check start/stop, `CoverResultsChanged`,
  `CanKeepBestCover`, `KeepBestCoverForAlbumsCommand`: cleans `AlbumMenuTracks`, then
  `ExtractToFolders` on the cleaned paths, re-reads them with `TagReader.Read`, records
  their new survey so they stay checked, invalidates the albums' art, persists).
  `CoverSectionViewModel`; the EXTRA COVERS section in `StatisticsWindow.xaml` under
  QUALITY CHECK (yellow bar, `theme.dialogButton`, no new tokens); the album row menu's
  **Keep Best Cover** (album list only: the header art's right-click opens Edit Album
  Tags directly, which the user tried first). Status bar progress covers the check;
  shutdown waits for its last save.
- **Measured**: the whole library, read-only, in 68 s (393 tracks/s, 4 threads):
  11,785 tracks, ~980 albums, **8.96 GB** freeable, more than the 4.6 GB sampled earlier
  because many files already carried large padding. Arch Echo (2017): 1.4 s, 8.8 MB, as
  estimated. The section's estimate uses 300 tracks/s.
- **Verified**: unit tests (including copies broken on purpose: one audio byte, a tag,
  the wrong cover kept), five real songs as scratch copies, and ThemeLab's new
  **`--window covers [--album <folder>]`** (a scratch copy of a real album, read only;
  check → row → filter → album menu → Keep Best Cover → files before and after;
  library.json backed up and restored). `--window stats --covercache <file>` renders
  the section. ThemeLab always points `CoverCachePath` at a scratch file.

**Part 3: the whole library, and what it found** (`8a6249f`). 608 tests pass (+4).

- **Artist menu + stop.** Albums shows one artist at a time, so Ctrl+A there was never
  the whole library (I had told the user it was; wrong). `KeepBestCoverForArtistsCommand`
  on the artist row (Ctrl+A in Artists under the filter = everything). One run at a
  time, folder by folder (`CleanFolder` then that folder's cover.jpg), progress in the
  status bar and its bar (`IsKeepingCovers`, `KeepProgress`), and every 30 s
  (`KeepCommitEvery`) the songs done are re-read, put into the library, covers.json and
  library.json saved. While a run goes, both menus' item reads **Stop Keeping Best
  Covers** (`KeepBestCoverHeader`; no status-bar button, to add no new UI element).
  Closing the app cancels; the song in hand finishes (each is swapped in whole).
- **The user's run**: 11,407 songs, 8.4 GB freed, 145 cover.jpg saved, **329 skipped**
  by the check (originals untouched). A read-only sweep sorted them:
  - Buckethead, Van Halen MP3s: **two ID3v2 tags back to back**. TagLib reads and
    rewrites only the first; a scratch test grew a file by 316 KB, a copy of the cover
    left in the second tag, and the old check (TagLib's pictures) missed it.
  - The Advantage, Metallica Woodstock, James Egbert, Black Mages MP3s: an **APE tag
    at the end**, re-rendered by TagLib; the audio hash counted it as audio.
  - Shpongle, Tesseract, John Connearn FLACs: two 8–10 MB covers plus ~9 MB padding.
    Dropping one wants a PADDING block over FLAC's 24-bit (16 MB) length; **TagLib
    writes it wrapped**, leaving zeros before the audio. The check caught it.
  - Rush *Snakes & Arrows Live*: FLACs with an **ID3v2 tag before "fLaC"**.
  - Pink Floyd R2R: 9 DSF. Now out of the row (`CoverCleaner.CanClean`: FLAC, MP3).
- **The fix: no TagLib writes.** `TagPadding.TryShrink(source, target, keepOnlyPicture)`
  walks every ID3v2 tag at the front (records each frame) and a FLAC's blocks after
  them, keeps the first APIC/PIC frame or PICTURE block whose image bytes equal the best
  cover and drops every other picture, copies everything else byte for byte, and cuts
  padding to the reserve (a tag's padding never grows). A picture frame with format
  flags (compressed, encrypted...) makes it refuse. TagLib remains only as the fallback
  when covers sit in a Xiph comment or APE tag (it clears the APE tag's). `TagLayout`
  now also gives `Pictures` (counted in the bytes, every tag) and `Id3Tags`.
  **`Verify`** now requires exactly one picture across the bytes plus Xiph and APE,
  hashes the audio less a trailing ID3v1 and APEv2 tag, and compares those as tags
  (APE items other than cover art, rendered).
- **Verified**: copies of 2 songs from each of the 21 remaining folders, 42 of 42
  cleaned and checked (114 MB); the user's second run: 320 songs, 564 MB, 0 left.
  **Final sweep of D:\Music (read-only)**: 26,860 songs, every FLAC and MP3 has one
  picture, only the 9 DSF have more, 0 working files, 0 unreadable; 724.38 → 723.82 GB.
  About **9 GB freed in all**.

**Part 4: a new cover is the only cover** (`5bfdc6b`). The user asked whether Edit Album Tags'
three buttons should leave one embedded cover. Measured on copies first: Save Embedded
Art never touches embedded art (cover.jpg only), so it is unchanged. Choose Image /
Search Internet → Save (`TagWriter.Save` setting `Tag.Pictures`) leaves one cover on a
plain file but **two** on an MP3 with an APE tag (TagLib fills the APE tag too) and on
one with two ID3v2 tags (the old cover stays in the second), and always leaves the old
cover's room as padding. The user's call: tidy after the save, **with** the padding cut.
613 tests pass (+5).

- `CoverCleaner.KeepOnly(path, cover, holder)`: NothingToDo unless the file holds that
  cover and has more than one picture (bytes + Xiph + APE) or spare room
  (`TagLayout.HasSpareRoom`); otherwise `CleanCore` keeping that picture.
- `TagWriter.WriteTrackTags` / `WriteAlbumTrackTags`: after a save with art,
  `TidyCover` runs it before the file is stamped, so the track's size and write time are
  the tidied file's. A tidy that fails leaves the save as written and comes back as
  `TagWriteResult.CoverWarning`; `ApplyAlbumEditAsync` reports "N songs kept an older
  cover copy" and records the saved songs' survey in covers.json.
- A playing song is let go twice (the save, then the tidy): two short gaps.
- Verified on copies of real files (plain FLAC and MP3, The Advantage's APE MP3,
  Buckethead's two-tag MP3, Rush's FLAC with an ID3 tag in front): one picture, the new
  one, padding within the reserve, smaller files, creation dates kept, no warnings.
- **Confirmed by the user**: a new cover (1400×1400 JPEG) saved to The Advantage (26
  MP3s with APE tags). Checked on D: afterwards: one cover in every song, none in the APE
  tags, the same cover in all 26, no spare room, creation dates and titles unchanged,
  `Cover.jpg` updated, no working files.

**How to check the library's covers again** (the probes were in the session scratchpad
and won't survive; each is ~30 lines). A console app referencing `AudioFool.Core`,
read-only: for every `AudioFormats.IsSupported` file under `D:\Music`, `CoverCleaner.Survey`
(TagLib's view) and `TagPadding.Read` (`Pictures` counts every tag in the bytes,
`HasSpareRoom`); list folders still with `HasExtras`, and count files starting
`CoverCleaner.TempPrefix` (leftover working files; there should be none). 4 threads
read the library in about a minute. To diagnose a song the cleaner skips, clean a copy
in scratch and print `CoverCleanResult.Error`, then compare the original's and the
result's bytes from `AudioStart`.

### Session 45 (2026-10-09): release 0.3.0

No code changed apart from the version number. Four commits, all pushed.

- **The user confirmed session 42's Quality Check clearing** works well (`9ee8efc`,
  the next-steps item crossed off).
- **The seek bar's ~200 ms lead was discussed and left alone** (the user asked whether
  to fix it, then moved on to the release; not declined outright). Cause, in plain
  terms: the bar reads the decode position (`BassMix.ChannelGetPosition`,
  `AudioEngine.Position`), which runs ahead of the audio still waiting in the device's
  buffer. The fix would subtract what the WASAPI device still holds, but has to be right
  across the gapless handover (the old song still audible while the new one is counted),
  seeking, pause, exclusive mode and DoP. My recommendation, given to the user: not worth
  it while the bar ticks every 250 ms and nothing depends on it; build it with a feature
  that needs exact timing (synced lyrics, a beat-reactive visualiser, projectM).
- **AudioFool 0.3.0 released**: version bump `9c17008`, tag `v0.3.0` on it, zip
  `AudioFool-0.3.0-win-x64.zip` (19 files, 60 MB, the same list as 0.2.0). Notes
  approved by the user first: likes and playlists, Recently Added, the seekbar waveform,
  Analyze, Quality Check, extra covers, multi-select tag edits, reopen where you left
  off, full release dates, the quality tier; plus the improvements and fixes since
  0.2.0. 613 tests passed before the bump. Installed (the app wasn't running); the
  installed exe reports `0.3.0+9c17008`. The process is now under *Version control →
  Releases*.

### Changes from session 46 (2026-10-12): Bit-Perfect never starts playback

- **The user's ask:** clicking Bit-Perfect must never start music (stopping is fine).
  Before, `AudioEngine.OutputMode`'s setter reopened the device with `JumpTo(index)`
  whenever the state wasn't Stopped, so a **paused** track started playing.
- Now the setter calls `SwitchDevice(mode)`, the release-and-reacquire path the
  default-device change uses: playing carries on **at the same position** (before,
  `JumpTo` reopened the track), paused stays paused, stopped stays stopped and the
  device connection is closed (so turning Bit-Perfect off while stopped frees the
  DAC for other apps at once).
- **Verified**: ThemeLab `--window device` now also sets `engine.OutputMode` to Exclusive
  then Shared while paused (stays Paused, same position, resumes) and while stopped
  (stays Stopped); all lines OK on the Topping DAC. The engine is set directly, not the
  view model, so `settings.json` isn't written. Playing isn't toggled into exclusive
  in the probe: exclusive is fixed at 100% volume and would be audible.
- **Trap:** the probe can't play anything while the installed AudioFool is running
  with Bit-Perfect on (it holds the DAC). Every line reads WRONG, with the original code too.
  Ask the user to close the app first.

### Changes from session 46, part 2 (2026-10-12): keyboard shortcuts

- **The user's list**: Space play/pause, Ctrl+W Statistics, Ctrl+Q Analyze (the selected
  song, the focused one of several, else the playing one), Ctrl+D art viewer (the playing
  album, else the selected album: the user's call), Ctrl+S Shuffle, Ctrl+R rescan (F5
  stays), Ctrl+E next Repeat, Ctrl+B Bit-Perfect. **Plus the ones I suggested, all
  accepted**: Ctrl+F search box, Ctrl+L like the playing song, Ctrl+M mute,
  Ctrl+Left/Right previous/next, Ctrl+Up/Down volume ±5% (unmutes, as the slider does;
  nothing in exclusive mode; `MainViewModel.StepVolume`), Ctrl+J jump to the playing song.
- `MainWindow.Shortcuts.cs`: one window `PreviewKeyDown`. `ResolveShortcut(key, modifiers,
  focused)` decides, `HandleShortcut` runs it; modifiers and focus are parameters so
  ThemeLab can drive it. Rules, discussed with the user first:
  - Space: not in a text box, not in an open menu, not while a type-ahead is under way
    (`_typeAheadBuffer` non-empty, so "pink floyd" still works). Otherwise always
    play/pause, **even on a focused button**, which Space would otherwise click.
  - Ctrl shortcuts: **off while a song-table cell is edited** (Ctrl+S there out of habit
    must not toggle Shuffle); Ctrl+arrows off in any text box (word moves). Exactly Ctrl:
    Ctrl+Shift and Ctrl+Alt (AltGr) pass through.
  - A held key acts once, except the volume. Statistics, Analyze, the art viewer and
    Ctrl+F run after the key event (`BeginInvoke`): Statistics is modal.
  - Window-level, so they override the song table's own Ctrl+arrows (first/last row or
    column). Main window only; Statistics, tag and Analyze windows are untouched.
- **Verified**: ThemeLab **`--shortcuts 1`**: every key resolved with focus on the window,
  song table, Artists, the Shuffle button, the search box, a menu item, an open cell
  edit (F2's command, then cancelled) and during a type-ahead; Ctrl+Q's and Ctrl+D's
  choices; Shuffle, Repeat, volume, mute, Bit-Perfect (stopped stays stopped), like, Ctrl+J
  and Ctrl+F run and checked. All OK; `settings.json` and `library.json` byte-identical
  afterwards. **Not run** (they open windows, play or scan; each just calls the existing
  command): Space, Ctrl+W/Q/D/R, Ctrl+Left/Right. Ctrl+J's check passes but the playing
  album was already the selected one. **Confirmed by the user (2026-10-12)** on the real keyboard: "shortcuts feel good".
  README's shortcut table updated. Installed.

### Changes from session 46, part 3 (2026-10-12): leaving the search box

- **The user's ask**: Escape, or a click outside the search box, takes the cursor out.
  Asked what Escape should do with the text (it used to clear it): **leave the box and
  keep the search** (the user's pick). The × still clears; Ctrl+F then Delete does too.
  The old `KeyBinding` and `ClearSearchCommand` are gone.
- `MainWindow.SearchFocus.cs`: focus goes back to where it was before the box (recorded
  on `GotKeyboardFocus`), else the selected song's cell (so Space, arrows and F2 carry
  on), else the song table. A click: a window `PreviewMouseDown` outside the box checks
  after the click is handled (`BeginInvoke`) and moves focus out only if the box still
  has it, so a click on a list or the table focuses that as normal, and a click on a
  header, the art or a transport button (which skip focus) leaves too.
- **Verified** in ThemeLab `--shortcuts 1`, section 4: Escape back to a song cell and to
  the Shuffle button, with nothing recorded to the selected song; search text and query
  kept; a click in the box stays, a click on the ARTISTS label or Shuffle leaves. All OK.
  Not tried with the real keyboard and mouse. Installed.

### Changes from session 46, part 4 (2026-10-12): Ctrl+D closes the art viewer

- **The user's ask**: with the viewer open, Ctrl+D closes it. The viewer takes focus
  when it opens, so both ends handle it: `ArtWindow.ClosesOn` (Escape, or Ctrl+D that is
  not a repeat, so a held Ctrl+D only opens it), and the main window's `Shortcut.Art`
  closes `_artWindow` when one is open instead of replacing it.
- **Verified** in ThemeLab `--shortcuts 1`, section 3b: Ctrl+D from the main window
  closes a viewer that is never shown (nothing appears on screen); `ClosesOn` for Ctrl+D,
  held Ctrl+D, Escape, plain D and Ctrl+Shift+D. All OK. Opening a viewer in the probe
  was not done (it would show a window). Not tried with the real keyboard. Installed.

### Changes from session 46, part 5 (2026-10-12): Statistics, Top Artists out, a shortcut guide in

- **TOP ARTISTS BY TRACKS removed** (the user's ask), with everything only it used:
  `LibraryStatistics.TopArtists` and `ArtistStat`, `Compute`'s `topArtistCount`, two tests
  (**611 tests now**), `BarRow.ArtistName`, `MainViewModel.ShowArtist`, the artist branch
  of `ApplyStatisticsChoice`. The footer no longer mentions artists.
- **KEYBOARD SHORTCUTS** section under TRACKS BY DECADE (the user's ask; layout and content
  were the user's picks: key column plus description, every shortcut, grouped). The list
  is `ViewModels/ShortcutGuide.cs`, **the one place to update** alongside
  `MainWindow.Shortcuts.cs` and README when a shortcut changes. FROM ANY APP (F9–F11) only
  while `GlobalHotkeys` is on. Design notes in `design/progress.md` Decisions.
- **Verified**: ThemeLab `--window stats --w 900` (real library; `--nohotkeys 1` hides the
  last group) rendered and looked at: Top Artists gone, the guide's keys in one aligned
  column, the long Ctrl+D line wraps under its description. The left column is now
  shorter than the right; the window scrolls as before. Installed.

### Changes from session 46, part 6 (2026-10-12): another app jumping in front after closing a tag window

- **The user's report**: closing the tag window sometimes brought another application to
  the front instead of AudioFool. Not reproduced: that needs real windows taking the
  foreground, which is off limits on the user's machine.
- **Likely cause, the well-known WPF one**: as a window closes, Windows picks the next to
  activate, and WPF can drop the owner link before it does, so the pick falls to
  whatever is next on the desktop ("sometimes": it depends on what else is open).
- **Fix, the usual remedy**: `Services/OwnerActivation.Attach(window)`. While the closing
  window is still active, its owner is activated first. Called in the constructors of
  the three non-modal windows: `TagEditWindow` (song and album edits), `AnalysisWindow`,
  `ArtWindow`. Skipped while modal (`ComponentDispatcher.IsThreadModal`): WPF's
  `ShowDialog` already re-activates the window that was active before, and the owner is
  still disabled at Closing. Skipped when the closing window isn't active, so a window
  closed while the user is in another app doesn't pull AudioFool forward.
- **Trap found on the way: a class handler on `Loaded` never fires for a `Window`
  either** (session 5 found it for `MenuItem`). The first version hooked every window
  that way; ThemeLab showed it never attached.
- **Verified**: ThemeLab `--shortcuts 1`, section 5: the three windows, built and never
  shown, carry the Closing handler. The probe can't show which window comes to the
  front. **Confirmed by the user (2026-10-12)**: windows no longer pop in front of AudioFool.
  If it ever comes back, the next suspect is WPF-UI's title-bar close button. Installed.

### Changes from session 46, part 7 (2026-10-12): Statistics without tooltips or footer hint

- **The user's ask**: no "Click a row to show those tracks in the library." beside Close,
  and **no tooltips anywhere in Statistics** ("they aren't needed and make the page
  messy"). The rows' `ToolTip` binding, `BarRow.ToolTip`, every `ToolTip =` in
  `StatisticsViewModel`, `QualitySectionViewModel` and `CoverSectionViewModel`, and
  `ShowTracks` are gone. Rows still click, and their accessible names are unchanged.
  Don't add tooltips back to this window.
- **Verified**: ThemeLab `--window stats --w 900` now counts every element with a tooltip:
  **0**. The render shows Close alone at the bottom right. Installed.

### Changes from session 47 (2026-10-12): artist rows show their size

- **The user's ask**: after the album count in the Artists list, a dot and the space the
  artist takes in GB. One decimal (the user's pick): "1 album · 0.4 GB",
  "12 albums · 14.2 GB". Binary GB, like the status bar's total.
- `ArtistGroup.AlbumSummary` (with `SummaryText(culture)` underneath, for tests) sums
  `FileSize` over the albums listed, so unticked folders drop out as the count does.
  `LibrarySummary.GigabytesOneDecimal` sits beside `Gigabytes`; what would round to
  0.0 reads "<0.1 GB" (the user's call; only no bytes at all says 0.0). Spec 6.3 updated.
- **Verified**: 618 tests (7 new); ThemeLab main render on sample data, the line fits
  with room to spare. Not yet seen on the real library in the running app. Installed.

### Changes from session 47, part 2 (2026-10-12): ARTISTS · SIZE

- **The user's ask**: clicking the header after ARTISTS · RECENT shows ARTISTS · SIZE,
  largest artists first; the next click goes back to A-Z.
- `Core/Library/ArtistOrder` (Name, Recent, Size) replaces `MainViewModel.ArtistsByRecent`
  as the setting; `ArtistsByRecent` and `ArtistsBySize` remain as read-only flags for the
  header's labels. `SortRules.SortArtistsBySize` (by `ArtistGroup.TotalBytes`, the same
  figure the row shows; ties A-Z), `SortArtists(artists, order)` and `Next(order)`.
- **The header's tooltip is gone** (the user's call; `ArtistSortTooltip` removed).
- ThemeLab: `--clickartists N` clicks N times and prints the visible label;
  `--artistsort size`. Use `--window click` with it: the sample data isn't the library
  a click re-sorts, so the list comes out empty without it.
- **Verified**: on the real library ARTISTS → · RECENT → · SIZE (Dream Theater 21.8 GB,
  Rush 19.8, Ozric Tentacles 17.0), `settings.json` and `library.json` unchanged;
  623 tests. Not tried with a real mouse click. Installed.

### Changes from session 47, part 3 (2026-10-12): saved cover thumbnails, tag windows read in the background

- **The user's report**: on another machine, album art was slow to load while browsing.
  Measured on 200 random albums here (a probe, read-only): a cover is typically 309 KB
  and 1200 px, one in ten over 1.4 MB / 2250 px, the largest 11.7 MB / 4000 px. Per
  album, opening the file and finding the picture took 3.2 ms (median), shrinking it to
  96 px 3.8 ms, 38+ ms for big ones, 22 ms for PNGs. Nothing persisted between runs, so
  a slower drive or CPU paid that after every launch. Opening with `ReadStyle.None`
  made no difference.
- **Fix**: `Core/Art/ArtDiskCache` keeps the list thumbnail (96 px) and the header
  (320 px) as small JPEGs (PNG when the picture has transparency) in
  `%LOCALAPPDATA%\AudioFool\art`. Named by a SHA-1 of the width and the first five
  tracks' `QualityCache.KeyOf` (file name, size, write time), so a drive-letter change
  still finds it and a retag makes a new name. A zero-length copy means "no cover",
  written only when every file looked in was read (`TagReader.TryReadEmbeddedArt`), so an
  unplugged drive or a locked file is never remembered as no art. `InvalidateAlbum`
  deletes the album's copies. Copies older than 30 days are re-stamped when used;
  `Prune` deletes ones untouched for 90 days, and stray `.tmp` files, once a run.
  The now-playing art (per song, could reach ~160 MB) and the art viewer are unchanged.
- **Prefill** (the user's call, after asking the size): `MainViewModel.ArtPrefill.cs`.
  After each library check (not a cancelled one), a below-normal thread makes the
  thumbnail for every album without one, one at a time, leaving the in-memory cache
  alone (`AlbumArtService.EnsureSavedThumbnail`); a new scan and shutdown stop it.
- **Measured** with a probe driving the real `AlbumArtService` on the real library
  (copies in a scratch folder): thumbnail median 18.5 → **3.3 ms**, p90 56 → 4.1, max
  185 → 6.2; header median 16.6 → 5.4, max 224 → 12. Prefill: 2,168 albums in 57 s;
  a second pass that finds them all 3.5 s. Folder: 16.8 MB for every thumbnail plus 200
  headers. Thumbnails average 4.2 KB, headers 29 KB (measured on 191 covers).
- **#5, Edit Artist Tags slow on big artists**: measured 1.1–1.8 s frozen the first
  time (Rush 428 tracks 1.81 s, Buckethead 578 1.64 s; 0.1–0.25 s read in parallel and
  warm). `TagReader.ReadDetails(paths)` reads four at a time in order;
  `TagEditViewModel`'s album and selection constructors start `ReadDetailsAsync` and
  the window opens at once with the fields grid greyed (`IsReadingDetails`, the dialog
  text box's tokenised disabled opacity) and Save off until the values arrive. The
  one-song window still reads its one file at once. `DetailsRead` lets ThemeLab wait.
- **#6 (the scan's memory peak) left alone**, the user agreed: only during a full scan.
- **Verified**: 634 tests (10 new in `ArtDiskCacheTests`). ThemeLab `--window tags`
  (Saturn Return with `--set`, Goodbye Yellow Brick Road `--pick 1-8 --set`, Chronicles,
  The Inevitable End `^Zeros`): every line of output (fields, placeholders, Save payload)
  and every pixel of the render identical to a build of HEAD; the windows open greyed
  with Save off and fill in ~57 ms. Main window renders 0 px different. Installed (the
  app wasn't running). **Not verified**: the real app making its copies and prefill
  (the shell's `LOCALAPPDATA` is a container copy), and the other machine.

### Session 47, part 4 (2026-10-12): release 0.4.0

- The user's ask. Notes confirmed with the user first (New: keyboard shortcuts, artist
  sizes, ARTISTS · SIZE; Improved: faster album art, tag windows opening at once, leaving
  the search box, Statistics; Fixed: Bit-Perfect starting a paused song, another app
  jumping in front). 634 tests; `Version 0.4.0` (`3a531a6`) pushed; exe reports
  0.4.0; the same 19 files as v0.3.0; zip 60.2 MB; tag checked with `git rev-list`.
- The user closed the app themselves; the same build is installed.
- The user said the art "appears to be loading faster" here, and after installing 0.4.0
  on the other machine (where it had been slow): "I didn't see any slow loading this
  time". The big-artist tag window not yet reported.

### Session 48 (2026-10-13): stutter log, Open in Windows Explorer, PNG covers converted

- **Stutters (open).** The user hears occasional stutters while working in other
  apps, Bit-Perfect on or off. `Core/Playback/PlaybackDiagnostics` logs to
  `playback.log`: every device pull timed (wall, CPU cycles, GC pause, gap; LATE FILL
  when a gap passes the learned rhythm + 20 ms), a normal-priority watcher sampling the
  queued audio every 5 ms (BUFFER LOW, APP STARVED), and a summary each minute. Why
  stutters are possible: decoding, file read from D: included, runs inside the WASAPI
  callback with only the 200 ms buffer as slack. A silent headless probe found no
  stall under busy normal-priority threads, 5.7 GB of competing reads on D: or GC
  storms. The one real stutter (~8:24, Bit-Perfect 44.1 kHz) lined up with a single
  WASAPI pull 33 ms late while our fill took < 1 ms: below our code, pointing at the
  driver, but one event isn't proof. Then ~30 min clean, and none reported since.
  Output is a **Topping DX5 on Topping's own driver** (5.74.0.18449, Thesycon-based);
  its control panel was checked with the user: the buffer size there is **ASIO
  only** (512 samples, Safe Mode on) and Streaming is Always On, so nothing there
  applies to WASAPI. Windows shared format: 24-bit 96 kHz.
- **Open in Windows Explorer** on the song menu (`Core/Library/ExplorerTarget`,
  `OpenInExplorerCommand`); confirmed by the user.
- **Statistics → PNG COVERS**: embedded PNGs from the cover check
  (`CoverFinding.PngBytes`, covers.json v2) and `.png` files in song folders, counted
  when the window opens (`PngCoverStatistics`, `PngSectionViewModel`); confirmed.
- **Convert PNG Covers to JPEG** from the artist and album menus under a PNG COVERS
  filter (`PngCoverConverter`, `CoverCleaner.ReplaceCover`, `Services/RecycleBin`,
  `MainViewModel.PngConversion`). The user's calls: quality 95 at 4:4:4 (measured on
  60 real covers: q100 kept 81% of the size and made 1 in 4 bigger, q95 36%), convert
  even when bigger, replaced files to the Recycle Bin. **Run on the whole library by
  the user** after a backup of the 140 affected folders to `C:\AudioFool PNG backup\`
  (42 GB, `folders.txt` lists them; delete once the user is happy). Audited against
  that backup: 1,137 of 1,144 songs byte-identical audio, same tags, one same-size JPEG
  that decodes, creation dates kept; the other 7 are *Bucketheadland* MP3s the user
  retagged afterwards (cover from Cover.jpg, "04/7" to "4/7"), audio identical. All
  131 cover files converted; the 7 scans in song-less subfolders converted too; no PNG
  left in D:\Music. Saved 1.66 GB (1.37 GB in songs, 287 MB of image files, the latter
  still on D: in the Recycle Bin until it's emptied).

### Session 48, part 2 (2026-10-13): release 0.5.0

- The user's ask. Notes confirmed with the user first (New: Convert PNG Covers to
  JPEG, PNG COVERS in Statistics, Open in Windows Explorer; Improved: the playback log,
  the cover check recording formats, run once more after updating). 658 tests;
  `Version 0.5.0` (`a8bffb1`) pushed; exe reports 0.5.0; the same 19 files as v0.4.0;
  zip 60.2 MB; tag checked with `git rev-list`. Installed (the app wasn't running).

### Session 49 (2026-10-14): the post-scan memory clean-up no longer freezes playback

- **A cause of the stutters found and fixed.** The user heard one
  at 7:40, playing from the SD card (`E:\Music`; the SSD wasn't connected). The log
  showed the whole app frozen 300 ms at 7:31, a minute after launch, feed thread
  included, the buffer down to 10 ms of 200. The log couldn't name it (it counted GC
  only inside a fill, and a GC between two pulls holds the next one back at the
  managed callback), so it now counts GC across the gap and labels a watcher freeze
  **GC PAUSE** or **APP STARVED**. A probe confirmed: `ReclaimScanMemory`'s full
  compacting collection on a 458 MB heap froze the feed 352 ms, 20 ms left. It runs
  after the startup scan and the art prefill, both soon after launch. Fix:
  `ReclaimScanMemory` waits while playing (`_reclaimPending`) and runs on pause or
  stop; `GCSettings.LatencyMode` is `SustainedLowLatency` while playing. ThemeLab
  `--window reclaim --file <audio>` (real library, silent): postponed with 0 ms paused;
  a scan's worth of garbage while playing gave 3 background full collections and no
  LATE FILL or BUFFER LOW; on pause it ran (109 ms, 42 MB committed). The log notes
  "memory clean-up postponed" / "ran". 7:40 itself: a switch into Bit-Perfect at
  7:39:52 (a gap by design) and a 73 ms whole-app freeze at 7:40:25 with the feed on
  time. Installed; unreleased.

### Session 49, part 2 (2026-10-14): Bit-Perfect mode keeps a reserve

- At 7:57:56 (Bit-Perfect, 44.1 kHz) the user
  heard a gap exactly where the log had APP STARVED 64 ms with 0 ms of GC (the PC, not
  us) and a pull 39 ms late; yesterday's 8:24 was the same, 33 ms late. Shared mode
  rode out 55–60 ms freezes unheard. Exclusive mode was **event-driven**: one 200 ms
  block per device request, and on the DX5 ~35 ms late was audible. Now exclusive
  opens **timer-driven** like shared (`OutputChain`: buffer 0.2 s, period
  `ExclusivePeriodSeconds` 0.01; BASSWASAPI wants buffer ≥ 4× period in exclusive),
  falling back to event-driven if refused; the log's "device opened" line names which
  ("Exclusive (timer)"). Silent probe on the DX5 (80 s of digital silence, exclusive
  has no volume): opened timer-driven, refills every 20 ms (max gap 22 ms) all minute,
  reserve never below 80 ms, and an in-process CPU flood that starved the rest of the
  probe 248 ms didn't delay a single fill. Same samples, still bit-perfect. Also fixed
  a flaky test from session 48 (`A_failed_conversion_leaves_the_file_as_it_was`
  looked for working files across all of %TEMP%). Installed; **the user has to listen**.

### Session 50 (2026-10-14): Keep Best Cover handles DSF; fewer Quality Check flags

`TagPadding` reads a DSF's layout (header "DSD ", chunk size 28, file size, tag
pointer; one ID3v2 tag after the music) and rewrites it: everything before the tag
copied as is, the tag less its extra APIC frames with padding cut to 5 KB, nothing
after it, the file size set right. `TagLayout.AudioEnd` (the pointer) bounds the music
for `Verify`'s audio hash. Found on the real files: **TagLib writes a DSF's file size
one byte too big** (accepted: size = tag end or tag end + 1), and the 9 *Dark Side of
the Moon (R2R Stereo Master)* DSFs each carried ~1.38 MB after the tag, past the
header's file size, leftovers of a shrunk tag (counted as padding and dropped). Each
had three covers: FrontCover 1417² 38 KB (kept, by the front-cover rule), BackCover
1525² 1.19 MB, Artist 800×444 485 KB. Probe on copies: Cleaned, ~3.05 MB freed each,
tags and duration the same, a second run NothingToDo. Fixture `TestData/sample.dsf` is
synthetic (8 KB of random "music", no tag). 669 tests. Run by the user on the real files
in session 51.

**Then Quality Check:** the user had cleared 161 tracks and asked for fewer flags.
Measured all 161 with the real analyzer. Most flags are measured facts (16-bit in
24-bit files; silence above 24 kHz), so only the weakest rule changed, the user's pick:
**"possibly fake hi-res" now needs the 25–32 kHz band 45 dB under the treble, not 35**
(`QualityOpinion.FaintUltrasonicDb`); the user's 38 such tracks measured 35–44.
Re-measured: those 38 now clean, every other flag unchanged. `QualityCache` version 2,
so the next check reads every track again (~11 min). Clearances kept. 670 tests.
Offered and declined: turning off Fake 24-bit and the "possibly" lossy rows.

### Session 51 (2026-10-14): DSD passthrough folded into Bit-Perfect

- The user found that clicking **DSD passthrough** (logo menu) started audio. Cause:
  `AudioEngine.DsdMode`'s setter called `JumpTo(_index)` whenever a track was loaded,
  so a paused track restarted from the top, the bug Bit-Perfect had before session 46.
- Asked whether the item was needed: the engine already fell back to PCM whenever DoP
  couldn't work (shared output, or a rate the device can't clock), so the only use of
  "off" was a DAC that takes the rate without understanding DoP. The DX5 does DoP. **The
  user's call: remove it and fold it into Bit-Perfect.** `DsdMode` (enum, setting,
  engine property), `IsDsdPassthrough`, `CanUseDsdPassthrough` and
  `BassRuntime.SupportsDop` are gone; `TryCreateDopStream` checks only for exclusive
  output and the device's rates. Toggling Bit-Perfect already reopens the playing track
  (`SwitchDevice`), so DSD switches form there, in place. A leftover `"DsdMode"` key in
  settings.json is ignored on load and dropped on the next save. Menu rendered with
  `--menushot`: opens with Libraries, no stray separator. 670 tests.
- Confirmed by the user: "Exclusive · 352.8 kHz · DSD over PCM" on the DSD128 *Dark Side
  of the Moon (R2R)*, and Bit-Perfect on/off doesn't start audio.

### Session 51, part 2 (2026-10-14): gapless joins were up to a block early

- The user heard a gap between DSD tracks in Bit-Perfect. `playback.log` showed a clean
  splice (no reopen, no late fill), so it was downstream of the engine's bookkeeping.
- Probe (scratchpad `dopprobe`, BASS on no-sound, the real DSFs, read-only):
  - Each DSF decodes as unbroken DoP, first marker 05, last FA, even frame count, no
    padding; so the marker pattern runs on across tracks. Not the files.
  - A decode mixer built as `OutputChain` builds it, A's last 2 s, B added from A's
    mixtime END sync as `OnCurrentStreamEnded` does, pulled in 20 ms blocks: **the
    output over A's last block is A + B** (checked frame by frame). BASSmix mixes a
    source added from that sync from the *start of the block being mixed*, so B began
    up to one block (≤ 20 ms) early, summed with A's tail. In DoP the sum wipes out the
    markers (FA + 05 ≈ 0) and the DAC drops out of DSD: the gap. In PCM it's a ≤ 20 ms
    overlap, inaudible in practice, but wrong all the same. `BassMix.ChannelSetSync`
    behaves the same.
  - Adding B with `MixerAddChannel(..., start, 0)` delayed by the frames A delivered
    in that block (A's position before the pull to its end, subtracted from its end)
    gives a sample-exact join: every frame of A as decoded, B from the next frame,
    unchanged. Checked on 08→09 and 06→07 in DoP and on 08→09 as PCM.
- Engine: `OutputChain.BeforePull` (runs on the device thread before each pull)
  lets `AudioEngine.NotePullStart` note the playing stream and its position;
  `SpliceDelay` turns that into the start delay. Only when the ended track is at the
  mixer's rate (always so in Bit-Perfect); resampled shared-mode joins keep the old
  behaviour. **Repeat One needed nothing**: rewinding the ended channel in its own END sync
  is BASSmix's looping case and continues mid-block (scratchpad `repeatprobe`, Eclipse.dsf and
  a 96 kHz FLAC ending off the block grid: tail unchanged, start on the very next frame;
  the re-add with a delay is ignored for a channel already in the mixer). The user confirmed
  the gapless fix by ear.
  `playback.log` says "gapless: next track joined N frames into the block" (or "at
  the block start") at each join.
- ThemeLab `--window splice --long "a;b"` plays a silently into b (from 2.0037 s before its
  end, off the 10 ms pull grid) and prints the log's join line. Real engine, shared
  96 kHz, two BadBadNotGood 96 kHz pairs: "joined 356 frames into the block" both times
  (0.0037 × 96000). Seeking to exactly 2 s first gave "at the block start", correctly:
  the track ended on a pull's edge, where no delay is needed. Installed. 670 tests.

### Session 51, part 3 (2026-10-14): the close X now and then did nothing

- The user's report: sometimes the X of Statistics or a tag window doesn't close it.
  WPF-UI 4.3.0 doesn't click title-bar buttons through WPF input: its window hook
  marks a button pressed on WM_NCLBUTTONDOWN over it and clicks (through the button's
  automation peer, queued at Input priority) on WM_NCLBUTTONUP, and `RemoveHover`,
  run on any WM_NCMOUSELEAVE or hit-test miss in between, clears the mark. Off-screen
  (`--window closex`, real Statistics window, messages sent in order) it closed every
  time, so whatever clears it only comes with a real mouse; not pinned down (the user
  chose a fallback over a diagnostic log).
- `Services/CloseButtonFallback`, attached in all eight windows with a `ui:TitleBar`
  (main window included): watches WM_NCLBUTTONDOWN/UP on
  `ComponentDispatcher.ThreadPreprocessMessage`, before any hook can swallow them,
  wParam being the hit test (HTCLOSE). After a press and a release both on one
  window's X, it waits until input has run (Background priority) and closes the
  window unless WPF-UI raised `TitleBar.CloseClickedEvent` meanwhile, so a close the
  window cancelled (unsaved-changes prompt) stays cancelled.
- Trap found by the test: `TitleBar.CloseClickedEvent`'s declared handler is
  `TypedEventHandler<TitleBar, RoutedEventArgs>`, but at the window the sender is the
  window, so a typed handler there throws (it would have crashed every close). Use a
  plain `RoutedEventHandler`.
- `--window closex`, messages posted to the queue as real input arrives: normal click
  (WPF-UI closes, fallback idle), a click WPF-UI loses (WM_NCMOUSELEAVE between press
  and release: WPF-UI clicked 0, fallback closed), a cancelled close (stays open),
  press on X released on the caption (nothing): all OK. Installed. 670 tests.
- **Removed the same day at the user's request**: they saw no hover highlight on the
  three window buttons with it installed. The fallback only read messages off the queue
  (it never set handled), so whether it caused that wasn't established; the user will
  test further later. `--window closex` is kept; without the fallback its "click WPF-UI
  loses" case reports WRONG, which is the bug itself.

### Session 52 (2026-10-14): PS2 Dark, build session 1 of 3 (two token sets, live switching)

The user's design for a second theme, PS2 Dark, is in `design/ps2-dark/` (spec, tokens,
brief, the three build-session prompts, the CLAUDE.md text for session 3). This
session built the plumbing and the switch; the title-bar glow and the Play/Pause glow
are session 2. Planned and approved with three calls: do the §9 rename, 12 px chip
padding on both sides (not §3.1's 10/12), no logo-menu item. Decisions in
`design/progress.md` (PS2 Dark).

- **Tokens**: the six §6 keys added to `design/theme-tokens.json` (transparent in Light);
  the dark file embedded as `AudioFool.theme-tokens.dark.json` and linked into the
  tests' `TestData`. **Rename**: `accent.teal` / `accent.tealText` →
  `accent.playback` / `accent.playbackText` in both files, `Chrome.xaml`, the tests, both
  specs, progress.md and CLAUDE.md's colour rule.
- **Parity tests** (`ThemeTokensTests`): same keys, identical values outside `color.*`
  and `shadow.*`; the shipped-file tests run on both files. **Settings**:
  `AppSettings.Theme` (`AppTheme` in Core/Theme), Dark by default, read by
  `ThemeSettingConverter`, which turns anything unknown into Dark without failing the
  file (the shell's settings copy still says `"Theme": "Vista"` from before session
  18; a strict reader would have reset every setting). `ThemeSettingTests`.
- **ThemeService**: `Apply(theme)` at startup; `Switch(theme)` swaps the token
  dictionary in place, swaps WPF-UI's `ThemesDictionary` (Light/Dark), re-applies the
  accent, refreshes `LiveColors`, tells `WindowFrames`, raises `Switched`.
- **Every colour follows**: `type.*` Foreground setters are `DynamicResourceExtension`s;
  the 10 brushes in `Chrome.xaml`'s style resources and MainWindow's `PaletteRedBrush`
  bind their colour with the new `{theme:LiveColor}` (`Theming/LiveColor.cs`), because a
  sealed style's resources can neither be rebuilt nor resolve a `DynamicResource`;
  `{theme:Token}` refuses colours, effects and styles; MoldedFace holds a resource
  reference to its first inset brush so a switch always redraws it; `WindowFrames` sets
  `DWMWA_USE_IMMERSIVE_DARK_MODE`.
- **The control**: a Theme chip left of Bit-Perfect (`ThemeButton`: moon + "Dark" or
  sun + "Light", named "Theme: Dark" / "Theme: Light"), Ctrl+T (`Shortcut.Theme`), one
  command (`MainViewModel.ToggleThemeCommand`) that switches and saves. Ctrl+T added to
  README's table and to the Statistics shortcut guide. README's "one look" bullet now
  describes both.
- **ThemeLab**: `--theme light|dark`, `--switch light|dark`, `--window themeswitch`; the
  token sheet checks against the theme in use; `--shortcuts` covers Ctrl+T.
- **Verified** (numbers in `design/progress.md`, PS2 Dark session notes): Light renders
  against a ThemeLab build of HEAD differ only by the new chip, the guide's new row
  and the token sheet; 24 of 27 cases switched live are pixel-identical to a fresh
  start in that theme, both ways (the other three can't be reached by design); brush
  dumps of the main window and four dialogs identical fresh and switched, after two
  fixes they found: windows' own background (WPF-UI copies `ApplicationBackgroundBrush`
  in once; now a resource reference, set again at each switch) and dialog title bars'
  hover in Dark (WPF-UI's template trigger on `ApplicationTheme`; a style trigger puts
  the token back). `--window themeswitch`: 100 ms and 78 ms switches with playback,
  selection, scroll and two dialogs intact. Installed app (minimised, shell's settings
  copy, UI Automation): opens Dark with no Theme saved and with "Vista", switches,
  saves, reopens in the saved theme; DWM dark flag 1 in Dark, 0 in Light; Windows
  draws a 1 px border. 692 tests. **The user's own instance** (their settings, no Theme
  saved): opened in Dark; switched to Light and back through UI Automation while
  playing (67 and 45 ms, playback on, everything but the moving seek bar identical
  after the round trip in `PrintWindow` captures).
- **Found on the way**: WPF's `Popup` keeps its child attached between openings and
  refreshes it on each open (re-registering with its placement target, then
  `TreeWalkHelper.InvalidateOnTreeChange`), so closed context menus and tooltips pick a
  switch up when they next open. ThemeLab's `--artmenu` / `--trackmenu` open real
  popups, which Windows keeps on a monitor; left out of the render sets.
- A duplicate session started by mistake with the same prompt sent four review notes
  and stopped without editing; all four were already covered or checked here.

### Session 53 (2026-10-15): PS2 Dark, build session 2 of 3 (dark-only details)

The second prompt in `design/ps2-dark/session-prompts.md`: the title bar's menu glow
(§7.1), Play/Pause's ring and glow (§7.3), and the rest of §7 checked against ThemeLab
renders in Dark. Planned and approved, with the user's call on the one open question:
**Close hovers grey in Dark too**, as Light has since 2026-10-02, though the dark spec
said red with a white X "as in PS1"; its §1, §4 and §7.2 now say grey. Decisions and
numbers in `design/progress.md` (PS2 Dark).

- **§7 measured before any change**: every colour as the spec says (the window buttons,
  Shuffle and Repeat and the repeat-one badge, the status lights, the now-playing row,
  a liked heart, the waveform, the search box at rest and focused); only Close's hover
  differed, now settled. `status.lastFmDot` is never drawn: the Last.fm chip hides while
  connected.
- **Menu glow**: `Theming/TitleGlow.cs`, a `FrameworkElement` drawing §7.1's radial
  gradient (centre 40 px above the top, 900 × 130; stops 0, 0.45 at 40% of the alpha,
  clear at 0.75, kept as constants in the class) from `color.window.titleGlow` and
  `titleBar.glow.*`, behind `AppTitleBar` in `MainWindow.xaml`. The end stop is the same
  blue at zero alpha, because WPF interpolates the colour channels too. Nothing is drawn
  while the colour is transparent. Main window only.
- **Play/Pause**: in `theme.transportButton`'s template, behind the face, switched on by
  the `Tag = shadow.playButton` trigger: a ring (an `Ellipse` one border width outside
  the face, in `color.control.playRing`) and the glow (`shadow.playGlow` on a disc one
  border width inside the face, which hides it). The disc collapses while its effect is
  missing or transparent: even a transparent `DropShadowEffect` in the button moved 76
  pixels of the face's own shadow by one level at 125%.
- **Found on the way: `DropShadowEffect` draws its colour's linear-light values as
  sRGB.** The glow's (76,141,255) came out as about (16,66,255), in ThemeLab's software
  renderer and in hardware (a test window cloaked with `DWMWA_CLOAK`, so never on
  screen, captured with `PrintWindow`). `TokenResources.Shadow` now hands the token's
  sRGB values over as scRGB (`Color.FromScRgb`), a straight blend of the token's colour
  in both renderers; black shadows, all the others, are unaffected. WPF's blur is also
  tighter than CSS's (18 fades out about 12 px past the edge, CSS's 18px about 22);
  left at the token's value.
- **Verified**: Light 0 pixels different from HEAD in 17 renders and at 125% and 150%;
  Dark different only in the title bar and an 84 px square round Play/Pause, matching
  the gradient and colours to within one level; a live switch both ways identical to a
  fresh start; a brush dump fresh against switched identical; the token sheet passes
  in both themes; 692 tests. Installed (the app wasn't running); a minimised launch
  found the main window and no error, and closed through UI Automation.

### Session 53, part 2 (2026-10-15): PS2 Dark, build session 3 of 3 (polish and testing)

The third prompt, done in the same session at the user's request, after committing
build session 2 on its own (`21fe924`). Checked first, then planned; approved with the
user's two calls: Statistics' warning bars **stay standby red** in Dark, and the search
box's selection matches the dialogs' fields.

- **Checked**: every window, prompt, menu and tooltip ThemeLab draws (the main window,
  both tag windows, Statistics, Analyze, Last.fm in three states, art search, the art
  viewer, both prompts, the album editor, the logo menu, the Libraries submenu, a
  context menu, a tooltip), in both themes at 100%, 125% and 150%: 144 renders. No
  colour from the other theme in any pixel or in the brush dumps of ten windows each
  way; no gaps in any window; each live switch identical to a fresh start, both ways;
  `--window themeswitch` passed. §8's 29 contrast figures match the dark tokens, and
  each colour is where the table assumes it in the brush dump.
- **The search box's text selection** is `color.text.muted`, as `theme.dialogTextBox`
  has it: it was WPF-UI's Windows accent blue (`#0078D4`) in both themes.
- **ThemeLab**: `--dpi` lays dialogs, prompts, drop-downs and tooltips out at the
  scale (`LayOutAt` in `Save`), where it used to draw them enlarged from 100%, and sizes
  the bitmap from that layout when the case asked for the element's own size;
  windows are placed by their layout box, which removed a 2 px strip from the Dark art
  viewer (its cover shadow reaches past the window's left edge). All 48 renders at 100%
  otherwise unchanged.
- **Docs**: `CLAUDE.md` describes both themes (`design/ps2-dark/claude-md-addition.md`
  merged); the PS1 spec's `slider.volumeFill` (`#75726E`) and its Close hover (grey)
  corrected; the dark spec's §10 and §11 marked done; 20 screenshots, ten windows in
  each theme, in `design/ps2-dark/screenshots/` with a README of the commands. A
  HANDOFF note about a 6 px magenta strip in every main-window render was no longer
  true and is replaced.
- 692 tests. Installed; a minimised launch found the main window and no error.
  Committed as `5f2942d`, after build session 2's `21fe924`; both pushed to origin.

### Session 54 (2026-10-15): the Theme button icon only; a click outside saves an edit; v0.6.0 and v0.6.1

The Theme button is icon only; a click anywhere outside an in-place edit box saves it
and closes the box (`SaveEditOnClickOutside`, ThemeLab `--window edit` step 5b2). Both
in `design/progress.md`. Released as **v0.6.0**. Then **a cover saved in the app shows
in the now-playing bar straight away** (it was only loaded when a track started): the
three cover-save paths call `MainViewModel.InvalidateAlbumArt`, which reloads the bar's
picture when the playing track is on the album. ThemeLab `--window nowplayingart`:
BROKEN before the fix, OK after. Released as **v0.6.1** (tag on `695f971`).

### Session 55 (2026-10-16): audio gaps traced to the NVIDIA GPU waking

No code changed. The user heard gaps in Bit-Perfect (Exclusive, timer-driven,
44.1 kHz FLAC from D:, Topping DX5) on their work laptop, a Dell Pro Max 14 MC14250
(Intel Arc 140T and an NVIDIA RTX PRO 500 Blackwell, driver 596.71; company-managed:
Intune, SentinelOne, Zscaler, Dell TechHub and Optimizer; the user is an admin).

- **The log, gap by gap.** 7:37: one LATE FILL 45 ms with 180 ms queued, file clean
  (ffmpeg: no decode errors, no silences). 7:50:50: a 47 ms late wake plus a 30 ms fill
  with ~0 busy, as LatencyMon started. 8:24 ("very small bump"): nothing logged; the
  track change at 8:24:28 joined two near-silent ends. 8:46–8:47 (just after a reboot)
  and 9:15:04: freezes of 72–132 ms, APP STARVED with 0 ms GC, 50–110 ms left. 9:19:08:
  only 23 ms late. 9:23:32: 110 ms, two seconds after the user opened Task Manager.
- **LatencyMon.** First runs: `nvlddmkm.sys` DPC up to 4.6 ms, `ACPI.sys` ISR 0.86 ms.
  The NVIDIA GPU activity icon showed ~30 apps on the NVIDIA GPU (AudioFool among them)
  with no display connected to it, so every frame was copied across. The user set
  AudioFool to Power Saving (Windows per-app graphics) and NVIDIA's global preferred GPU
  to Auto-select, then rebooted: NVIDIA's peak fell to 0.6 ms. But LatencyMon, running
  through the 8:47 freezes, saw at most 0.7 ms interrupt-to-process latency: it does not
  see these freezes. AudioFool's threads: two at priority 22 and 24 (MMCSS range), the
  rest normal; both the feed and the normal-priority watcher stalled together.
- **Listening test** (`pauseprobe`, a scratch console app on ManagedBass 4.0.2 with
  `bass.dll` and `basswasapi.dll`; not kept, rebuild if needed): opens the default
  device as `OutputChain` does in Bit-Perfect (`BassWasapi.Init(dev, 44100, 2,
  Exclusive | Buffer, 0.2f, 0.01f, proc)`), writes a 330 Hz tone at amplitude 0.03 in
  the callback, and at 5 s intervals sleeps inside the callback for 20, 50, 80, 110,
  140, 170 and 300 ms, logging `GetData(Available)` before and after. Silent dry run on
  the Realtek speakers (`--amp 0 --device Realtek`) first; on the DX5 the user heard
  nothing until the 300 ms control. **The 200 ms reserve covers a frozen feed up to
  170 ms on the DX5**, so the gaps heard with reserve left came from something hitting
  the USB audio at the same moment, not from AudioFool being late.
- **The cause.** `nvidia-smi --query-gpu=pstate` run three times 20 s apart (waking the
  sleeping NVIDIA GPU) gave freezes of 99, 109 and 107 ms in `playback.log`, ~0.33 s
  after each start; **the user heard all three**. Task Manager wakes it too. Auto-select
  made gaps more frequent (the GPU sleeps more, so it is woken more): before it, only
  small hiccups; after it and the reboot, six ~100 ms freezes in 40 minutes.
- **Leads not followed to the end.** WMI loaded `Provider_PlatformBios`, `StorageWMI`
  and `Provider_DiagnosticsServices` within a second before the 7:37, 8:46:00 and
  9:15:04 freezes (likely a Dell or IT tool querying the hardware, which would wake the
  GPU); the BIOS provider also loads every ~15 minutes, mostly without a freeze, and the
  client wasn't identified. The DX5 reaches the laptop through three USB hubs in an
  AW-CU603 dock (Fresco Logic 1D5C:5801, Realtek 0BDA:5480 and 0BDA:5485); a direct
  connection wasn't tried.
- **Given to the user** (all theirs to do): revert the NVIDIA global setting to
  High-performance (quickest); hybrid graphics off in the BIOS, if offered; a newer
  NVIDIA driver (Windows 11, Production Branch, clean install; they were on the download
  page); avoid GPU wakers such as Task Manager. Docs committed as `8aec113`.

### Session 56 (2026-10-19): the remaining pops traced to Dell TechHub

No code changed. The user had installed NVIDIA driver 597.16 (Windows: `32.0.15.9716`)
and listened in Bit-Perfect with LatencyMon running.

- **NVIDIA:** no ~100 ms freezes all morning; LatencyMon's worst for `nvlddmkm.sys` was
  2.8 ms. The driver fixed session 55's GPU-wake stall. The `nvidia-smi` wake test
  wasn't repeated.
- **Pops heard at 7:28, 7:39, 7:42 and 7:49.** `playback.log` stayed at 170–190 ms
  queued every time. 7:28 had nothing logged (worst gap 36.7 ms). 7:42:40 and 7:49:22
  had a single 45–49 ms LATE FILL. So these were short laptop-wide hiccups that the USB
  audio driver couldn't ride out, while AudioFool's reserve was untouched.
- **Event logs.** 7:28:55–7:29:12 and 7:39:28–7:39:43: bursts of three VSS snapshots of
  C: (Application, VSS 8231; System, Ntfs 98 "HarddiskVolumeShadowCopyN is healthy").
  The caller stack was `esentutl.exe /y C:\windows\system32\sru\SRUDB.dat ... /vss` ←
  `Dell.TechHub.Instrumentation.SubAgent.exe` ← `Dell.TechHub.exe`. Also at 7:08.
  7:42:43 and 7:42:56: Volsnap 33, the oldest shadow copy deleted to stay under the
  storage limit. 7:49: no snapshot; IsolationSession's start type flipped at 7:48:56
  and 7:49:26 (cause unknown).
- **LatencyMon** (its numbers have no timestamps): a run covering 7:28 showed
  `storport.sys` DPC 8.4 ms and interrupt-to-process 7.6 ms. A run covering 7:42 and
  7:49 showed nothing over 3 ms (`ACPI.sys` 3.0, `nvlddmkm.sys` 2.7). That suggests
  firmware or SMI stalls, which LatencyMon can't attribute.
- **Ruled out.** The dock: the DX5 was moved straight to the laptop before 7:39, and
  pops continued. The Topping driver: its panel only has ASIO buffer size (512, Safe
  Mode on; no effect on WASAPI) and Streaming (Always On, kept);
  `ToppingUsbAudio.sys` peaked at 0.5 ms.
- **The test.** The user stopped the Dell TechHub service. Its sub-agents kept running
  under the same PIDs, so they were ended in Task Manager: Instrumentation,
  Instrumentation's User Process, Analytics, Data Manager. From 8:03 to 8:35: no pops,
  no VSS snapshots, and no LATE FILL apart from a device reopen at 8:13. One Volsnap 33
  at 8:15:13 went unheard.
- **Given to the user:** set Dell TechHub's startup type to Disabled in `services.msc`
  (no scheduled task relaunches it). Caveats given: Dell updates or Intune may switch it
  back on, it powers some SupportAssist and Dell update features, and the user may want
  to tell IT. Dell Optimizer is the next suspect if pops return. Not known at the end of
  the session whether the user disabled it.

### Session 58 (2026-10-19): visualizer planning, then the hearing clock

The user wants a visualizer, MilkDrop-like but calmer. Decided with the user:
- **Theming:** the window follows Light/Dark; the visualization itself may use any
  colours.
- **Renderer:** build the shared groundwork first with a plain placeholder picture, then
  try projectM in that window, and build our own only if projectM can't be calmed
  enough.
- **Controls:**
  - Ctrl+Shift+F opens it, from an icon-only chip beside the Theme button.
  - Up/Down change the intensity, with a small level number that fades after a second.
  - Double-click or Alt+Enter toggles fullscreen (F11 is AudioFool's system-wide Next).
- **The GPU choice doesn't matter:** the session 55 gaps were the NVIDIA chip waking,
  not AudioFool running on it.

Built: step 1 of the groundwork, session 45's fix. 705 tests (13 new).
- **`Core/Playback/HearingTimeline`** (pure, tested):
  - Every pull the device takes is appended with its track and start position.
  - The heard frame is the total handed over less `OutputChain.QueuedFrames`
    (`BASS_WASAPI_GetData(Available)`; float at the chain's layout, 70,560 bytes =
    200 ms at 44.1 kHz stereo, from `playback.log`).
  - It has one writer and lock-free readers: a ring, a count published after each
    entry, and a generation for `Reset`.
  - A seek is marked the moment the device applies it (`MarkSeek`). Until it is heard,
    the lookup gives the target.
- **`OutputChain`:**
  - `AfterPull(frames, sought)`.
  - A pending seek is now cleared only after `AfterPull`: a compare-exchange, so a newer
    seek stays pending. This closed a 10–20 ms flick back to the old spot that the probe
    caught.
- **`AudioEngine`:**
  - `Heard` (`HeardPoint`: track and position). It holds still while paused or while a
    save has the file, and falls back to the decode position.
  - `_playing` pairs the stream and its track for the device's thread
    (`SetCurrentStream` everywhere `_currentStream` changes).
  - The END sync records where in the pull the next track, a Repeat One restart or
    silence begins.
  - **At a gapless join, `TrackChanged` waits until the new track is heard**
    (`WaitUntilHeardAsync`, at most 2 s of playing). It is dropped if a new play
    (`_plays`) or another track superseded it; a save reopening the track doesn't.
  - `Position` stays the decode position for the engine's own logic.
- **`MainViewModel.OnPositionTick`:**
  - The bar and the scrobbler use `Heard`.
  - Right after a skip, while the speakers are still on the old track, the bar waits
    (`_shownEngineTrack`).
  - The duration refreshes only when heard and current agree.
- **Probe** (scratch `heardprobe`, not kept; digital silence, DSD as the 0x69 idle
  pattern, its own log). In shared, exclusive and DoP:
  - Lag behind the decoder 170–219 ms; slope 1.0000; worst 0.6 ms (shared) and 5.2 ms
    (exclusive) off a straight line; never backwards.
  - A seek shows the target at once, never the old spot (~580,000 readings), and holds
    207–227 ms.
  - Pause is still, with no jump on resume.
  - At a gapless join, the heard switch comes 177–203 ms after the decoder's, with
    TrackChanged on it (±0 ms); the old track is heard to 3.998 s of 4.000.
  - Repeat One never runs past the end and raises no TrackChanged; the end of the queue
    goes silent.
  - A 44.1→96 kHz rate change is announced once; the Bit-Perfect toggle works both ways.
- Found, not changed: a Bit-Perfect toggle or a save reopens the stream at the
  *decode* position, so the ~200 ms that was in the flushed buffer is skipped. With
  `Heard` it could reopen where you heard instead; not offered yet.
- Published, installed (AudioFool closed normally first) and committed (`6baf2ea`).

Then step 2, **the tap**. 718 tests (13 new).
- **`Core/Playback/SampleTap`:**
  - Keeps the last second of what the device is given, in memory set aside when it is
    turned on, numbered as `HearingTimeline` numbers frames.
  - One writer and lock-free readers; a reader may only start in the newest
    three-quarters of the ring, so a block being written can't reach it.
  - Off by default: then the device's thread does a null check and nothing else.
  - Tested: copying a block allocates nothing, the source is left as it was, a
    concurrent reader only ever sees whole runs of frames.
- **The hook:** `OutputChain.AfterPull` now carries the buffer and runs *before*
  `ApplyGain`, so the copy is full level whatever the volume. `MixerChannels` is the
  buffer's layout.
- **The engine:** `AudioEngine.TapEnabled`, `TapFormat`, and `TryReadHeard` (the frames
  ending at the heard frame).
- **Probe** (`heardprobe --tap`). The test file was 24-bit stereo noise of ±1–8 LSB
  (−120 dBFS and below, so inaudible); the DAC's side was read from BASSWASAPI's copy of
  its output (`BassWasapi.GetData`):
  - **Exclusive, tap off and on:** 4,096 frames at the DAC matched the file exactly.
  - **The tap:** the file's samples with 0 differing, and its window ends within 1 ms
    of `Heard`.
  - **Shared at volume 0:** the DAC got all zeros while the tap held the full-level
    samples.
  - **Paused:** the window holds still.
  - **Cost:** 1.1–1.4 µs per 20 ms block at 352.8 kHz.
  - **DoP:** 8,192 frames at the DAC, markers alternating `FA`/`05`, the idle payload
    `9696` throughout (a DSF stores its bits LSB first; BASSDSD sends them MSB first,
    so 0x69 arrives as 0x96). The tap holds the same words.
  - The step 1 probe passed again.
- Published, installed and committed (`0ae9a86`).

Then step 3, **the conversion**. 754 tests (36 new).
- **`Core/Analysis/TapConverter`:**
  - **Interface:** one window of the tap at a time, nothing carried between windows.
    Fill `Input` (`InputFrames`), call `Convert`, read `Output` (`OutputFrames` at
    `OutputRate`). It allocates nothing.
  - **PCM:** halved while the rate stays at 44.1/48 kHz or above, through Kaiser
    half-band filters: 127 taps for the last halving (flat to 20 kHz, ≥90 dB from
    24.1 kHz, the point that folds onto 20 kHz) and 27 for earlier ones. Odd rates
    (32 kHz, 64 kHz) stay as they are.
  - **DoP:** detected when nine frames in ten carry the same marker in every channel;
    a frame without one is read as idle. The bits (16 a word, oldest first) go
    through a 128-tap low-pass at the bit rate, done as 16 byte tables, then the
    same halvings. Gain is 6 dB, so half modulation is full scale.
  - **Delay:** under 1 ms, not compensated.
- **Tests:**
  - Output rates for every rate from 32 to 768 kHz.
  - Below 20 kHz the level holds within ±0.05 dB, and nothing folds back from above
    (at least 80 dB down, at 25 to 360 kHz).
  - The channels stay apart.
  - DSD from a second-order modulator (DSD64 and DSD128, 1 and 16 kHz) comes back
    at PCM level ±0.2 dB, with the residual more than 60 dB under the sine.
  - The idle pattern is silence, and PCM at a DoP rate isn't taken for DoP.
- **Probe** (`heardprobe --convert <dsf> <start s>`; decode only, nothing played, the
  file only read):
  - **A made DSD64 DSF with 1 and 16 kHz tones:** ours gave +0.00 and +0.01 dB;
    BASSDSD's own conversion to 88.2 kHz gave −0.03 and **−2.09 dB**. BASS's filter
    rolls off; ours doesn't.
  - ***Time* and *Money* (DSD128), 20 s each, third-octave bands:** within
    0.02–0.05 dB of BASSDSD below 2 kHz, and +0.03/+0.04 dB overall from 20 Hz to
    20 kHz. Ours is louder only in the treble (+0.5 dB at 10 kHz, +1.1 dB at 16 kHz),
    which is BASS's roll-off.
  - **DSD's noise:** BASS's raw 88.2 kHz PCM carries it at 24–44 kHz (−56 to −57 dB of
    the audible power), and ours removes it.
  - **Cost:** 0.98 ms per 4,096-frame DSD128 window in Release.
- Not installed: nothing in the app uses it yet. Committed (`c9761fe`).

Then step 4, **the live analysis**. 776 tests (22 new).
- **`Core/Analysis/SpectrumScale`:** the Hann window, `ZeroDb` (a full-scale sine's
  peak bin reads 0 dB), `HannBins` (1.5) and `ToDb`, moved out of
  `SpectrumAccumulator`. The formula is the same, so Analyze and Quality Check are
  unchanged; their tests pass.
- **`Core/Analysis/LiveSpectrum`:** one window a frame (2,048 points at 44.1 or
  48 kHz), with the channels' powers averaged.
  - **Bands:** 32 log-spaced from 20 Hz to 20 kHz. Each is its bins' sum over 1.5, so
    a sine inside one reads its own dBFS. That's AES17's convention, so noise reads
    3 dB over its mean square; the first test expected otherwise and was wrong. A band
    narrower than a bin takes the nearest one.
  - **`Bands`:** smoothed in dB, quick to rise and slow to fall.
  - **`LevelDb`:** the whole of 20 Hz to 20 kHz.
  - **`Bass`/`Mid`/`Treble`:** each power over its own ~3 s average, raised to
    `Reaction`. Silence is 0 and usual is 1 at any intensity. The first version
    (1 + (ratio − 1) × gain) gave silence 0.1; a test caught it.
  - **`Intensity` 1–10:** attack 50 ms × 0.85ⁿ, release 600 ms × 0.8ⁿ, reaction
    0.5 + 0.1n.
- **Setting:** `AppSettings.VisualizerIntensity`, default 5, clamped on read.
- **`AudioEngine.TryReadHeard(..., framesAhead)`** centres a window on what is heard.
- **Probe** (`heardprobe x --live <dsf> <start s>`; decode only): 20 s of *Money*
  (DSD128) at 60 frames a second, as its DoP and as BASS's 88.2 kHz PCM, each through
  `TapConverter` and `LiveSpectrum` with windows centred on each frame.
  - Bands under 10 kHz louder than −60 dB differ by 0.08 dB on average (worst 0.41).
  - Bass, mid and treble correlate 1.000.
  - The bass pulses every 0.5 s (*Money*'s bass line). Mid and treble reach 22–35×
    usual on the till sounds, so step 6's picture will need to compress them.
  - 0.71 ms a frame for both chains (Release).
- Not installed: nothing in the app uses it yet. Committed (`18d5339`).

Then step 5, **the window**, with step 6's placeholder bars. The plan was approved by
the user first. 785 tests (9 new).
- **`Core/Analysis/VisualizerFeed`:**
  - **Each frame:** `TryReadHeard` half a window ahead (centred on now), then
    `TapConverter`, then `LiveSpectrum`.
  - **No sound** (paused, stopped, nothing to read): silence goes in, so the picture
    sinks.
  - **A new layout** gets a new converter, and a new analysis only when the converted
    rate changes; the intensity carries over.
  - Tested with a stand-in tap, allocation included.
- **`VisualizerWindow`:**
  - **The window:** not owned by the main one. `theme.dialogTitleBar`; bounds saved
    (`AppSettings.VisualizerWindow`), else centred on the main window. Opening turns
    the tap on, closing turns it off.
  - **The bars:** 32 `Rectangle`s with a `ScaleTransform`, set from 1,025 boxed
    heights made once, so no boxing each frame. Drawn from `CompositionTarget.Rendering`
    while visible, not minimised and not locked (`SessionSwitch`).
  - **Fullscreen:** `WindowPlacement.Cover` puts it over the monitor's whole
    rectangle, in pixels. The title bar collapses, corners go square, resizing is off,
    and `DWMWA_BORDER_COLOR` is set to none.
  - **The cursor** hides after `visualizer.cursorHideMs` still; moves under 2 px
    don't count.
  - **The display:** `SetThreadExecutionState` keeps it awake while fullscreen and
    playing.
  - **A monitor gone** (`DisplaySettingsChanged`) ends fullscreen into a window.
  - **Keys:** Escape, Alt+Enter, Ctrl+Shift+F (`ClosesOn`), and Up/Down (the
    `LevelText` number, an opacity animation). Everything else goes to
    `MainWindow.HandlePlaybackShortcut`: the playback and theme subset.
- **`MainWindow`:**
  - The Visualizer chip (column 3; Theme and Bit-Perfect moved to 4 and 5), opening
    and closing it with `ToggleVisualizer`.
  - Ctrl+Shift+F resolves before the plain-Ctrl checks, so it works in a text box
    too.
  - Closing the main window closes it, since `ShutdownMode` is the default and it
    would keep the app alive.
- **Tokens:** `color.visualizer.*`, the same in both files (a new test), and
  `visualizer.*`. The colour count test is now 65.
- **Shortcut guide:** a VISUALIZER group, and Ctrl+Shift+F under WINDOWS.
- **ThemeLab `--window visualizer --file <audio> [--fullscreen 1]`:** real engine,
  volume 0, the visualizer opened quietly off-screen, real settings put back.
  - Opening turned the tap on, and closing turned it off.
  - 64–72 frames a second, each with sound.
  - Bars at the test tones (80 Hz, 1 kHz, 6 kHz).
  - Up showed "6", gone 1.75 s later.
  - Paused, it sank to −100 dB.
  - Light and Dark, 0 magenta; a Dark→Light switch matched a fresh Light start in the
    title strip, 0 pixels.
  - **Allocation:** 11.4 KB per frame on the UI thread with or without the visualizer
    (ThemeLab's own loop), so the visualizer adds 17 bytes.
- **The main window, against a build of HEAD in a scratch worktree**, both themes:
  0 pixels different above the status bar; in it, x 956–1152 only, the new chip and
  Last.fm moved left.
- **Click tracks for the user's timing test,** in `D:\Music\_AudioFool visualizer
  timing test\` (the user agreed, on condition it's deleted afterwards): a 44.1 kHz WAV
  and a DSD64 DSF, a 1 kHz ping and a 60 Hz thump on every whole second, 60 s, tagged.
  `heardprobe x --clicks <folder>`; `--tones <file>` made ThemeLab's tone file.
- **Not checked by me on screen:** fullscreen covering a monitor, the cursor, the display
  kept awake, a monitor coming and going. ThemeLab can't cover a monitor without
  showing on the user's.
- Published and installed.
- **The user's test (2026-10-19):** the click "seems to be on time", and Bit-Perfect, the
  DSD file and fullscreen are "all fine". The click-track folder was then sent to D:'s
  Recycle Bin. A monitor coming and going wasn't tried. Committed (`f619811`).

Then **the projectM trial**, planned and approved by the user, downloads included.
- **Downloads** (each in a new folder; checked against MSYS2's published SHA-256):
  - From MSYS2's UCRT64 repository: libprojectm 4.1.6-1, glew 2.3.1-4, libgcc and
    libstdc++ 16.2.0-6, libwinpthread 14.0.0.r495. gcc-libs and cc-libs were fetched
    first; they turned out to be meta-packages.
  - Unpacked with Windows' own `tar` (libarchive reads zstd): six DLLs, 4.6 MB, in
    `lib/projectm/x64`, git-ignored.
  - "Cream of the Crop" (9,795 presets, 161 MB on disk) and the MilkDrop texture pack
    (68 files), shallow-cloned from projectM's GitHub into
    `%LOCALAPPDATA%\AudioFool\visualizer\`. The first checkout stopped on long names;
    `core.longpaths` and a restore fixed it.
  - OpenTK was not needed after all.
- **Found in projectM's own code (4.1.6):**
  - `RenderFrame` ends with `glBindFramebuffer(GL_DRAW_FRAMEBUFFER, 0)`, under "ToDo:
    Allow external apps to provide a custom target framebuffer". So projectM draws into
    a native child window with its own WGL context, not into WPF.
  - `projectm_set_frame_time` (speed) exists only in master; not in 4.1.6, 4.1.7 or
    4.1.8. **No speed knob in the trial.**
  - The host must call `glewInit`, as projectM's SDL frontend does; the first try
    crashed in `projectm_create` with an access violation without it.
- **Built:**
  - Core `Visualizer/`: `ProjectMNative`, `GlContext`, `ProjectMSession`,
    `PresetLibrary` (4 tests).
  - `VisualizerFeed.Pcm`, `PcmRate` and `PcmNow`.
  - The app's `ProjectMHost` (its own thread and feed; commands from the UI;
    `DwmFlush` pacing). It passes double-clicks, mouse moves and cursor hiding through
    to the window.
  - `VisualizerWindow`: projectM when the DLLs and presets are there, the bars
    otherwise or on failure. The keys are B, Right/Left, L and Delete. The level text
    goes in a `Popup` over projectM.
  - The shortcut guide, README, HANDOFF and progress.md.
- **Smoke test** (scratch `heardprobe x --pm-smoke`, hidden window): it ran on the
  **NVIDIA RTX PRO 500** (OpenGL 4.6, driver 597.16). Idle picture 4.75 ms a frame; a
  preset loaded in 77 ms.
- **ThemeLab `--window projectm`** (off-screen, silent, the real engine):
  - projectM drew after 1.9 s, at 60 frames a second, while WPF ran 54 a second on the
    UI thread.
  - A frame read back, 1200×615 (960×492 DIPs at 125%), 38% lit: *Serge mashup002*.
  - Right changed the preset; L locked and unlocked; B went to the bars and back
    (drawing again after 0.97 s); closing turned the tap off.
- **Installed:** 25 files, the 19 plus six DLLs.
- **The preset screen, the whole pack** (scratch `heardprobe x --screen`):
  - Every preset loaded in a hidden window on the NVIDIA chip, 30 frames each at
    960×540, in 12.3 minutes.
  - **9,728 OK, 67 failed to load, 0 crashed, 0 slower than 40 ms.** All 67 gave
    `std::exception`, probably the HLSL-parser bugs 4.1.8 fixed.
  - Frames averaged 1.39 ms; the slowest was 18.7 ms (*ye olde rotgasm*); 20 were
    over 10 ms.
  - Written to `screen-results.tsv` and `screened-out.txt` (the 67) in the
    visualizer folder.
  - **Not screened on the Intel chip.** projectM logs the renderer it gets
    ("visualizer: projectM 4.1.6 on …" in playback.log), so a run on Intel will show
    there.
- Committed (`14cb44f`).

Then **"the visualizer doesn't appear to be starting"** (the user):
- **First problem: off-screen.** UI Automation, read-only, then one Invoke of the
  Visualizer button with the user waiting for it. The window opened at x 2091 on a
  1920-pixel screen. `CentreOnMain` used the maximised main window's Left/Top, which
  are its restore position, on a monitor that had gone. Fixed: centred on the main
  window's real rect (`WindowPlacement.RectOf`), clamped to its monitor's work area
  (`WorkAreaOf`, `MoveTo`). The open window was moved into view with SetWindowPos
  (no activation).
- **Second problem: projectM never started.** No log line, no opengl32 in the process,
  no child window. Added log lines and reinstalled (AudioFool closed with the user's
  OK; the first CloseMainWindow closed only the visualizer). The user pressed it
  again, and the log said "visualizer: the bars (no …\AudioFool\visualizer\presets)".
- **The cause:** Claude's shells run inside the Claude desktop app's MSIX package.
  New AppData folders they create are redirected to
  `…\Packages\Claude_pzs8sxrjxfjjc\LocalCache\Local\…` (`Get-Item .Target` shows it).
  The presets, textures and screen results were all there, invisible to AudioFool.
  - **Stray private copies:** `settings.json`, `library.json` and `playlists.json`
    from earlier sessions are there too, so Claude's reads of them were stale.
  - **Not redirected:** `Programs\AudioFool`, tested with a probe folder.
- **The fix:**
  - `PresetLibrary(packFolder, userFolder)`: the pack beside the exe, the skip list in
    AppData. `Default()` falls back to AppData for dev builds. 790 tests (1 new).
  - The pack copied with robocopy to `Programs\AudioFool\visualizer`: 9,795 presets,
    68 textures, 67 screened out; checked real.
  - Published and committed, **not installed** at the end of the session:
    AudioFool was open. HANDOFF's session-58 entry has the next steps.

Then, in a new conversation the same evening (session 58 continued):
- **Installed** with the user's OK. projectM ran for the user: "projectM 4.1.6 on NVIDIA
  RTX PRO 500 … 9728 of 9795 presets", first minute of playback clean.
- **The user's verdict:** after several songs and presets they "couldn't tell if the
  visualizer was doing anything related to the beat".
- **Measured** with a scratch probe: a fake tap through the real `VisualizerFeed` and
  `ProjectMHost`'s slicing, projectM in a hidden window in real time, every frame read
  back, frames grouped by where they fall in the beat (R² = the share of the picture's
  change the beat explains; ~0.02–0.06 by chance).
  - **Our feed is right.** A test preset whose brightness follows `bass` reacted the same
    through the feed as fed directly (R² 0.44 / 0.46), peaking on the kick.
  - **projectM's readings are normal MilkDrop ones.** Read with "meter" presets that
    paint the border bass/mid/treb × 0.2 (now `tools/presetscreen/meter.milk`): on a
    drum loop bass ~1.55 on the kick, ~0.7 between; on *Love* (Uppermost) p10–p90
    0.69–1.51. A pure 60 Hz kick barely moves it: MilkDrop's "bass" is bins 0–85 of
    512, 0–3.7 kHz, weighted towards the top. (A comp-shader meter drew nothing.)
  - **The old intensity did nothing.** Beat sensitivity 0.48 and 2.49 gave the same
    readings: in 4.1.6 it only decides hard cuts, which are off.
  - **Most presets barely pulse.** 20 random presets on the drum loop: 6 clearly
    beat-locked (R² ≥ 0.25), 10 nothing beyond chance.
- **The user chose to keep projectM**, keep only presets that pulse, and make Up/Down
  real (over building our own renderer).
- **`BeatShaper`** (Core/Visualizer): the sound handed to projectM (never the DAC's)
  split into projectM's three bands (Linkwitz–Riley at 85/1024 and 170/1024 of the rate,
  measured through clean band-passes, applied through a split that adds back up
  exactly); each band scaled by (level / its loudest of the last ~2 s)^(swing − 1).
  Swing 2.0 at intensity 5, ×1.25 a step (0.82 at 1, 6.1 at 10); gain kept within
  1/16–16. A first version turned the beats *up* and clipped loud music, squashing the
  treble on every kick (a test caught it); this one turns the quiet down, so nothing
  comes out louder than it went in. Measured on *Love*: bass p10–p90 0.67–1.49 at 1,
  0.47–1.55 at 5, 0.24–1.92 at 10 (unshaped 0.69–1.51); on the drum loop, kick/between
  ~3× at 1, ~8× at 5, ~25× at 10 (unshaped ~5×). `ProjectMSession.SetIntensity` and
  the beat-sensitivity import are gone. 11 tests.
- **`PresetLibrary.NoBeatPath`**: `no-beat.txt` in the pack, left out like the
  screened-out. 1 test. 803 tests in all.
- **`tools/presetscreen`** (tracked, outside the solution): `beat` screens the pack on a
  120 BPM drum loop at the default intensity, 4 s a preset after 0.5 s, 320×180, three
  workers, each preset in a child process restarted after a crash, resumable; writes
  `beat-screen.tsv` and `no-beat.txt` (R² < 0.25 left out) into the pack. `cutoff`
  rewrites the list; `meter` reads projectM's bass/mid/treb. Repeatability: the same 30
  presets screened twice, 27 the same verdict (the 3 that flipped scored 0.15–0.37).
  30 presets with shaping: 12 pass. The full run started at 20:55, ~36 a minute. Its
  parent died after 93 presets: the minute's progress count read a results file a
  child was writing (now read shared); the workers were stopped and the run resumed.
- Installed at 21:28 with the user's OK, and committed. The user hasn't watched it yet.
- **The beat screen ran into the next day.** As a background shell of Claude's session
  it ended with the session at 21:40 (1,770 done). Restarted 2026-10-20 07:27 in a
  Terminal panel tab; that stopped at 09:25 at ~6,410 (the tab was gone, most likely
  sleep); restarted 12:56 in a new tab (resumed at 6,447), **done 14:19**, 1.4 h in all.
  All 9,728 OK. **5,005 keep playing (R² ≥ 0.25), 4,723 in `no-beat.txt`.** Kept at
  other cutoffs: 0.10 6,789 · 0.15 6,077 · 0.20 5,538 · 0.30 4,485 · 0.40 3,496 ·
  0.50 2,380. Kept by category: Sparkle 575/790, Dancer 896/1,336, Waveform 826/1,279,
  Supernova 228/377, Hypnotic 155/280, Geometric 508/1,018, Particles 166/389, Drawing
  464/1,143, Fractal 533/1,331, Reaction 654/1,781, Transition 0/4. projectM printed
  shader compile errors for some presets ("Syntax error: expected ';' near '*'"); they
  rendered and scored anyway. No reinstall: the visualizer reads the list each time it
  opens.

### Session 59 (2026-10-20): clicks don't scroll, songs from Explorer, Clear All, a close-X log

- **A click never scrolls a list.** The user's report: double-clicking the album cut
  off at the bottom of the Albums list played the album below it. The first click
  scrolled the half-visible row into view (its focus asked to be brought into view, and
  `BrowserList_SelectionChanged` scrolled to the selection), so the second click landed
  on the row that moved under the pointer. The user's calls: don't scroll at all (over
  scrolling after the double-click time), in all five lists. `MainWindow._pressedList`
  is the list a press went into, until just after the release (cleared by any key);
  `Row_RequestBringIntoView` (EventSetters on `BrowserRow` and the grid's row style)
  refuses a row's bring-into-view meanwhile, and the selection's own scroll is skipped.
  ThemeLab `--window rowclick` presses the cut-off row twice at one point, as a mouse
  does: before, Artists, Albums, Songs and Recently Added all scrolled and
  double-clicked the next row (Nhato: *Gekka* → *Atlas*); after, none, and Down still
  scrolls the next row in. **Confirmed by the user** ("works now"). `df67a6b`.
- **PS2 Dark seen on a real screen** (the menu glow, Play/Pause's ring and glow, the
  search box's muted selection): "looks good".
- **The close X that ignores clicks.** The window buttons do highlight on hover, but
  in tag windows and Statistics the X sometimes ignores several clicks in a row. From
  WPF-UI 4.3.0's source: it clicks the X only from WM_NCLBUTTONDOWN/UP, and while
  anything in the window holds the mouse captured, Windows sends clicks there as
  client WM_LBUTTONDOWN/UP instead, which it ignores. The user chose a log first:
  `Services/TitleBarClickLog` writes `titlebar:` lines to `playback.log` (installed in
  `App.OnStartup`, read off the thread's queue so the X's state is as before WPF-UI saw
  each message). `PlaybackDiagnostics.Note` now starts the log's writer itself. ThemeLab
  `--window closex` prints the log and adds a client-click case (WRONG, as the
  lost-click case is, while the bug is open).
- **Songs opened from Explorer play, in one AudioFool.** A double-click on a song
  started a second copy that ignored the file. `Services/SingleInstance`: the first copy
  owns a named mutex and listens on a named pipe (per user SID and session,
  `PipeOptions.CurrentUserOnly`); a later copy calls `AllowSetForegroundWindow`, sends
  its files, one path per line, and quits; the files are batched until 500 ms pass with
  none (Explorer starts one copy per file). `MainWindow.BringToFront` restores a
  minimised window as it was. `MainViewModel.OpenFiles`: the user's calls, a library
  song shown in its album (out of playlists, search or filter) and played with the album
  after it; several as one queue, sorted by folder then natural name
  (`Core/Library/OpenedFiles`, 6 tests). A song from elsewhere plays on its own, isn't
  added to the library and isn't remembered as last played. At startup an opened song
  waits for the engine, and for the library when it is under a music folder; it takes
  the place of last time's song. ThemeLab `--singleinstance 1` (children started at
  once arrived as one batch, out of order, four activations) and `--window openfiles`
  (all five cases) OK. Not verified: a real double-click in Explorer.
- **Clear All in the Quality Check section** (the user's request and calls: beside
  Check quality, asks first, hidden when nothing is left).
  `QualityStatistics.Flagged` / `Uncleared`, `MainViewModel.ClearAllQuality`,
  `QualitySectionViewModel.ClearAll` through `PromptWindow.Confirm`. 2 tests. ThemeLab
  `--window stats --fakeflags 1 --clearall 1`, both themes: 30 flagged, all rows None,
  Cleared by you 159 → 189, the button gone. `18d4ef3`.
- **A test audit** (the user asked whether there were too many or outdated tests): 811
  run in ~3 s, and every Core type and method they call is used by the app, except
  `SortRules.SortArtistNames`, which only the A-Z artist tests called; they now go
  through `SortArtists`, and it's gone. Removed as unused: `BassRuntime.SupportsDopFor`,
  `AudioEngine.WhileReleased` (ThemeLab's queue test calls `Saving`, which it wrapped),
  `SpectrumAccumulator.FrequencyOf`. `9bcc1e8`.
- Committed as `df67a6b`, `18d4ef3`, `9bcc1e8`, `91e0de9` and `fe53900` (docs), all
  pushed. Installed. 811 tests. Unreleased (the last release is v0.6.1).

### Session 60 (2026-10-20): a review of the whole app; three data-safety fixes

- **A review of the whole app** (the user asked for one): eight read-only reviewers,
  one per area (playback, library, file writes, the main view model, windows and
  services, UI against the specs, analysis/visualizer/Last.fm, product). The serious
  findings were checked against the code; the shared-mode gapless one also against
  `playback.log`. The open ones are in HANDOFF's *Suggested next steps*, step 6. The
  user chose the data-safety fixes first.
- **settings.json can't be wiped.** It was the one file written in place
  (`File.WriteAllText`), and `RememberLastPlayed` (every track change) and
  `SaveVolumeOnly` (at close) re-read it and saved what they got: defaults when the
  read failed. Defaults drop `D:\Music` and the Last.fm login, and the next scan then
  drops every track of the real folders from library.json. Now:
  - `Save` writes `settings.json.tmp`, flushes it to the disk and swaps it in with
    `File.Replace`, keeping the save before as `settings.json.bak`.
  - `Load(path, now)` tries a locked file three times 100 ms apart. An unreadable one
    (bad JSON, `null`, `MusicFolders: null`) is moved aside to
    `settings.unreadable-<time>.json`, as playlists.json is, and the backup is read.
  - A file still locked after the retries: the session runs on the backup, or on
    defaults, with `IsReadOnly` set. `Save` then does nothing, `SaveCacheAsync` skips
    library.json, and the status bar says the settings file couldn't be read.
  - `TryLoadCurrent(whenMissing, out settings)` for the two one-value saves: false when
    the file can't be read, so nothing is written; with no file yet, the settings in use
    are saved whole.
- **A drive lost mid-scan is unplugged, not blank or deleted.** Each file's stamp was
  taken before its tags were read, so a file the scan couldn't open was stored blank
  ("Unknown Artist") with its real size and date, and never read again; files the
  listing hadn't reached were taken as deleted. Now:
  - `TagReader.Read(path, stamp, out couldNotOpen)`: an `IOException` or
    `UnauthorizedAccessException` opening the file gives the track an unknown stamp, so
    no cache trusts it. A file that opens but can't be parsed keeps its real stamp, as
    before.
  - The scanner keeps a known track's cached tags when its file couldn't be opened
    (`ScanSummary.Unopened`; a re-read for a new cache version stays unfinished, like a
    missing drive).
  - A root whose listing threw, or that is gone once the tags are read, joins
    `UnavailableFolders`: its tracks come from the cache, what was read of it is
    dropped, and nothing in it counts as removed. Removed is now counted as cached paths
    missing from the result.
- **Edits made during a scan are kept.** The scan works from the library as it was
  when it started, and its result replaced the whole library, undoing tag saves, adopted
  folder covers and Keep Best Cover commits made meanwhile. `ReplaceTracksInLibrary`
  (every library edit goes through it) notes each song while `IsScanning`, and
  `Core/Library/EditsDuringScan.Apply` puts those copies over the scan's when it lands,
  unless the scan read the file changed later still. A tie goes to the edit (an adopted
  cover doesn't change the audio file's stamp).
- **Checked:** 21 new tests (`SettingsFileTests`, `DriveLostMidScanTests`,
  `EditsDuringScanTests`), 832 in all, three runs. The mid-scan drive loss is a real
  scan whose folder is deleted from its first progress report, after the listing and
  before the tags; on the old code it would return the new file and no unavailable
  folder. Locked files are `FileShare.None` streams. Not verified: a real SSD pulled
  mid-scan. Installed (not running at the time). The first full run of the session also
  failed `LiveSpectrumTests.An_update_allocates_nothing` once (7,264 bytes on a cold
  run after a build); it passed every run since, and `Update` allocates nothing.
- **Then (2026-10-21) shared-mode gapless and the loud first block**, the review's
  next two, the user's pick.
  - **Gapless in shared mode at any rate.** `canSplice` required the next track's
    rate to equal the output's, but in shared mode the mixer runs at Windows' rate and
    resamples every source. A track at another rate (Au5 3-03 44.1 kHz → 3-04 48 kHz on
    2026-10-20, no "gapless:" line) went through `JumpTo` → `PlayCore` →
    `_output.Stop()`, which flushed ~200 ms of the old track's tail before a gap. Now
    shared mode always splices; exclusive keeps the rule (`OutputChain.MixerRate`).
    `SpliceDelay` scales the ended track's frames to the mixer's rate when they differ
    (it returned 0 before, so a resampled join would start up to a block early), and
    converts with `MixerChannels` rather than the device's reported channel count.
    The log line adds "(resampled)".
  - **A new output chain starts at the volume set.** `_appliedGain` started at 1, so
    the first block (up to the 200 ms prefill) ramped from full volume down to the
    setting: the first play after launch, a song picked while paused, a device switch,
    Bit-Perfect turned off. It starts unset now, and the first block takes the volume
    asked for.
  - **Checked:** ThemeLab `--window splice` on the real files, shared 44.1 kHz,
    volume 0: 3-03 → 3-04 (44.1 → 48) "joined 164 frames into the block (resampled)",
    3-04 → 3-05 (48 → 44.1) 134 frames (resampled), 3-05 → 3-03 (44.1 → 44.1) 164
    frames, each playing on into the next track. 832 tests (the allocation test failed
    once more on the first run after a build, then passed). Installed. Not verified:
    the first block's level, which nothing off-screen measures (the tap is before the
    volume); the user to hear it. **Confirmed by the user** ("seems to be working
    well", 2026-10-21).
- **Then safer tag saves** (the review's next item, the user's pick).
  - **The problem:** `TagLib.File.Save()` rewrites in place. An edit that fits the
    tag's room changes a few KB; one that doesn't (a new cover, a long field) moves
    the audio along the file, rewriting the whole song, and anything stopping it
    partway (closing, sleep, the SSD pulled) left the song damaged. Closing didn't
    wait for a save. For a file playback held, the whole save was first tried on a
    copy in %TEMP% (`TrialSave`) to learn which kind it was.
  - **A rehearsal first:** `Core/Library/DryRunStream`, a stream over the file that
    serves reads from it and keeps writes in 4 KB pages in memory. TagLib saves
    against it (`TagWriter.Rehearse`). Kept the size and never truncated: the pages
    are written into the real file, shared, flushed (`WriteInPlace`). Otherwise, or
    past 32 MB of writes (`TooMuchRewrittenException`, only a save that moves the
    audio gets there): `SaveOnCopy`, a `.audiofool-save-<guid>.part` beside the song,
    TagLib told the format, flushed, `CoverCleaner.SameAudio` (TagLib's length, rate
    and channels the same; the audio's bytes by SHA-256 where `TagPadding` knows the
    layout), then `FileSwap.Replace`. The rehearsal's answer is also the holder's
    `needsRelease`, so `TrialSave` and its %TEMP% copies are gone. A file changed
    between the rehearsal and the save isn't written ("try again").
  - **`FileSwap.Replace`:** `File.Replace` with a backup
    (`.audiofool-backup-<guid>-<name>.bak`), deleted once the copy is in place; if
    the swap breaks off with the original under the backup name, it is moved back.
    `CoverCleaner` (Keep Best Cover, KeepOnly, ReplaceCover, so PNG conversion too)
    used `File.Replace(result, path, null)`, which in ERROR_UNABLE_TO_MOVE_REPLACEMENT
    leaves only the copy, which its `finally` then deleted.
  - **Closing waits:** `MainViewModel.Writes.cs`. Every tag save, Keep Best Cover and
    PNG conversion holds a `BeginWrite()` scope for its whole method; `MainWindow
    .OnClosing` cancels the close while `IsWriting`, says "Finishing saving -
    AudioFool will close when it's done.", stops Keep and PNG after the song in hand,
    and closes once the count reaches 0. `Dispose` now cancels `_pngCts` too.
  - **Leftovers:** the scan collects files beside songs starting `.audiofool-`
    (`ScanResult.Leftovers`). Working copies (`.part`) not written for 10 minutes are
    deleted (`FileSwap.DeleteLeftovers`; a save can be running during a scan); a
    backup is never deleted, and the status bar names it.
  - **Checked:** 14 new tests (`SafeTagSaveTests`, `DryRunStreamTests`,
    `LeftoverTests`), 846 in all. A save that fits and one that moves the audio,
    FLAC, MP3 and DSF, each byte for byte what TagLib's own save makes, the path
    taken confirmed through the holder's question, creation dates kept, nothing left
    behind; a refused swap leaves the song untouched. ThemeLab `--window safesave`
    (new): copies of Au5 3-03..3-06 given a 900 KB cover album-wide through
    `ApplyAlbumEditAsync`, the window closed straight after: it stayed open with the
    message and closed when the save ended; each copy +803 KB, audio identical, one
    cover, creation date kept, no leftovers. `nowplayingart`, `pngconvert` and
    `queue` (saves to files the real engine is playing, gapless and Next onto files
    being saved) all OK; `queue`'s "after saves, playback resumes ... Stopped" line is
    the same on the previous build (its last fixture is 0.6 s long). `covers` needs an
    album with extra covers, which the library no longer has: run on a scratch album
    of two Arch Echo copies given a second cover, both down to one, no leftovers.
    Installed (AudioFool closed for it at the user's word). Committed `5e8799a`.
- **Then the album window keeps what isn't changed** (the review's next item, the
  user's pick).
  - **The problem:** the album window filled Artist, Album Artist, Album and Year from
    the first track (Year from `Album.Year`, the earliest; Album from `Album.Title`,
    so "Unknown Album" for an untagged album), and `WriteAlbumTrackTags` wrote all
    four to every track whatever was changed. A compilation's artists became track
    1's, an untagged album got the words "Unknown Album", mixed years became the
    earliest, and an empty first track blanked the rest (`Clean` gives "", so the
    `?? album.ArtistName` fallback never ran).
  - **The fix:** `AlbumTagEdit` is all optional (`Artist`, `AlbumArtist`, `Album`, a
    `DateEdit? Date` in place of `Year` + `Date`); `WriteAlbumTrackTags` and
    `Track.WithAlbumTags` keep what it leaves null, as the selection edit does.
    `TagEditViewModel.FillSharedFields`, shared with the selection window, fills each
    of the four only when every track agrees (Year from `ReleaseDate ?? Year`, the
    cache's full date), and `BuildAlbumEdit` sets each only when changed. The album
    date special case in `ReadDetailsAsync` went with it. An empty Album box may be
    saved when it started empty (`Revalidate`). `SearchArtist` falls back to the name
    the album is listed under when both artist boxes start empty.
  - **Checked:** 6 new tests (`AlbumEditKeepsTests`: a genre-only save on a
    two-artist, two-year compilation, FLAC and MP3, keeps every track's own; the
    library copy too; no album tag stays none; a typed album and year reach every
    track; an emptied album artist clears), the 16 places building an album edit
    moved to the new form. 852 tests. ThemeLab `--window albumkeep` (new): the real
    window and `ApplyAlbumEditAsync` on scratch albums, all OK (the compilation opens
    with Artist and Year varying, Album Artist and Album filled; Genre alone saved
    and every artist and year kept; the untagged album opens with an empty, savable
    Album box and stays untagged; a typed album reaches every track). `--window tags
    --scratch` rendered in both themes (design/progress.md). Installed (AudioFool
    closed through its own window close, so it saved its place and volume).

### Session 61 (2026-10-21): the tooltip clean-up, the Dark hover, two launch fixes, the rate-change tail

- **17 tooltips removed, 2 kept, one turned into text** (the user's calls on session
  60's review finding, which counted 17 but listed 19). Gone: Repeat, Shuffle,
  Refresh, the search box and its clear ×, the filter chip, the Last.fm chip, the
  Remove folder items; in the tag window the ✕ clear buttons, Search Internet, Save
  Embedded Art, Year, Remove Leading Zeros, Composer and Genre; the art search tiles.
  Kept: the greyed-out volume's explanation and the device name on the output
  readout, besides the album title one. The tag window's cover source, which only the
  tooltip showed, is now a third line under the cover's size and format: "Embedded",
  the folder file's name, or "Unsaved" for a new cover Save will write (no wider than
  the cover, "…" past it). Dead code went with them (`RepeatTooltip`,
  `ShuffleTooltip`, `ClearToolTip`); `LastFmToolTip` is `LastFmHelpText`, still the
  chip's screen-reader help text. ThemeLab, both themes on magenta: the main window
  and the track window 0 pixels different; the album window 16 px taller, 0 magenta;
  "cover.jpg", "Embedded" and (`--useart`) "Unsaved" rendered. 852 tests. Installed
  (the app wasn't running). Not verified: a folder file name too long for the line
  (none found in the library).
- **The status-bar buttons' hover shows in Dark** (the user's pick, B of three
  previewed on a recoloured render). New token `status.chipHover`: Light #ECE9E5 (as
  before), Dark #272A32 (was `control.faceHover` #1B1D23 on the #1A1C22 chip). Used by
  `theme.chip` and the filter chip. Both specs' tables have it; the token count test
  is 66. Renders at rest 0 pixels different in both themes; the key and the filter
  chip's brushes resolve as set. 852 tests. Installed. Not seen with a real pointer.
- **A copy started while AudioFool closes no longer loses its song** (review
  finding). `OnExit` let go of the mutex first, while the pipe listener lived on
  until the process ended. Reproduced with the new ThemeLab `--singleinstance exit`
  before the fix: the next copy took over, but one more, started while the first
  was still saving, handed its song to the closing copy and it was lost; the copy
  that took over also kept retrying its own pipe (1.9 s of CPU in 4 s). No crash
  in that run, but the listener caught only `IOException` on a thread of its own,
  where anything else would have ended the app. Now: the window's `Closed` stops
  the listener and `OnExit` lets go last; the first copy answers a handover only
  once its UI thread took the files (`Deliver`, 3 s, else withdrawn); a later copy
  with no answer keeps trying for 10 s and takes over as soon as the mutex is free;
  the listener catches everything and retries after 200 ms. `--singleinstance
  exit`, three cases, ALL OK three times (no song reaches a closing copy; a busy UI
  thread still gets it once; the taker used 0.9 s of CPU); `--singleinstance 1`
  still OK.
- **A fault during startup ends the app.** `DispatcherUnhandledException` set
  `Handled`, so a fault in `OnStartup` left a process with no window holding the
  mutex, and every later start handed its songs to it. Now `OnStartup` catches,
  shows the error and calls `Shutdown(1)`; the handler also shuts down when no
  window is open. Not run: it would put an error box on the user's screen. Both
  installed (AudioFool had already been closed). 852 tests.
- **A Bit-Perfect rate change keeps the old track's end** (review finding). The END
  sync fires when the decoder runs dry, and the reopen at the new rate (`JumpTo` →
  `PlayCore` → `_output.Stop()`) flushed what the device still held. Now the worker
  waits (`WaitUntilHeardAsync` on the old track's last frame, the same wait a
  gapless join uses before announcing the next track) and reopens only if no other
  play has started, nothing is playing and Stop wasn't pressed (checked again under
  the lock). A pause holds the wait. `NoteRateChange` writes a "rate change:" line
  to playback.log: the wait and what the reopen dropped. New ThemeLab `--window
  ratechange` (two WAVs of digital silence written on the spot, 44.1 then 96 kHz,
  through the real engine and the user's DX5, with the user's go-ahead): before
  the fix 174 ms dropped, after it waited 168 ms and dropped 0 ms; `--stopinwait 1`:
  Stop pressed 983 ms after the seek, inside the wait, and the second track never
  opened. 852 tests. Installed. Not heard on real music yet.

### Session 62 (2026-10-21): the folder cover files, the date tag that failed scans

Two data findings from session 60's review, the user's pick, and the plan approved
before any edit.

- **A date tag in other digits made every scan fail.** `ReleaseDate`'s patterns used
  `\d`, which in .NET matches any script's digits (Arabic-Indic "٢٠١٤", full-width
  "２０１４"), and `int.Parse` then threw a FormatException. Nothing caught it per file,
  so `Parallel.ForEach` ended the scan ("Scan failed: ...") at every launch, until the
  song was retagged elsewhere; typed into the Year box, it threw in the tag window too.
  Now `[0-9]`: such a date reads as no date and the scan carries on. New tests (the two
  patterns, and a FLAC with such a DATE through `TagReader.Read`) failed on the old
  code with exactly that exception, and pass now. The user's scans work, so the
  library holds no such tag today.
- **The folder cover file** (`TagWriter.WriteFolderArt`), three weak spots:
  - It wrote over the cover in place (`File.WriteAllBytes`): cut off partway, a
    half-written cover. Now a `.audiofool-cover-*.part` working file, flushed, renamed
    over the target (`File.Move(..., overwrite: true)`; the scan's leftover clean-up
    already deletes such files after 10 minutes).
  - For a format change it deleted the old cover first, so a failed write left the
    folder with none. Now the old file goes only after the new one is in, through a
    `recycle` callback: the app passes `RecycleBin.Send` (**the user's call**: the
    Recycle Bin, as the PNG conversion does). Where the bin refuses (no bin on the
    drive), the old file stays, `FolderArtWriteResult.Warning` says so in the status
    bar, and the path returned is the one `FindFolderArt` picks (cover.jpg ranks before
    cover.png, so a new PNG over an old cover.jpg isn't shown then).
  - It wrote into every folder holding a song of the album, so a "Singles" folder's
    cover.jpg, shown by every album there, was replaced by this album's. Now
    `FolderArtTargets.HoldsOtherAlbums` skips a folder holding another album's song:
    the same album name (trimmed, `SortRules.NameComparer`) counts as this album, so an
    album split across two artists by one track's tags still gets its file; an empty
    album name never does, since untagged songs of every artist share it. The status
    bar names the skipped folder ("No folder cover file in Singles: other albums' songs
    are there too."); its songs still get the embedded cover.
  - Tests: recycle after the new file is in, kept with a warning when the bin refuses,
    a failed write (a read-only blocker) keeping the old cover of another format (the
    old code deleted it) and of the same format, no working files left, and five for
    `HoldsOtherAlbums`. 867 tests.
  - New ThemeLab `--window folderart`: scratch songs from the fixtures, through the
    view model's own `ApplyAlbumEditAsync` and the real Recycle Bin. "Blue" in
    "Blue CD1" (with an old cover.png) and one song in "Singles" beside "Red" and
    Red's cover.jpg. ALL OK: cover.jpg new, cover.png gone and found in the bin,
    Singles' cover.jpg still Red's, the status naming Singles, all three Blue songs
    holding the new cover, Red's untouched, a second JPEG over the first, no leftovers.
- Installed (AudioFool wasn't running).
- **Then *Save Embedded Art* and Keep Best Cover's cover.jpg**, found on the way and
  fixed at the user's go-ahead. `EmbeddedArtExtractor.ExtractToFolders` wrote cover.jpg
  in place (`File.WriteAllBytes`) and into every folder holding the songs, shared
  ones included; it never deleted anything, so the damage was a half-written cover or
  another album's cover replaced (only by a bigger picture).
  - The "write beside, then rename over" step is now `FileSwap.WriteWhole`, used by
    both writers (its working file is `.audiofool-write-*.part`).
  - `ExtractToFolders` takes `sharedFolder`; such a folder gets the new outcome
    `Shared`. `Describe` names it ("No cover.jpg in Singles: other albums' songs are
    there too.", or "Not saved as cover.jpg: ..." when every folder is shared); Keep
    Best Cover's status counts it ("no cover.jpg in 1 folder shared with other
    albums").
  - The album window gets its check from `NewAlbumEditorViewModel` (a new optional
    `sharedFolder` on `TagEditViewModel`'s album constructor, asking the library when
    the button is pressed). Keep Best Cover's `CleanFolder` passes the folder's songs
    to a new `FolderArtTargets.HoldsOtherAlbums(IEnumerable<Track> own, ...)`
    overload: songs of two album names among them count as shared too.
  - Tests: a shared folder skipped beside one that is written, only-shared wording, a
    read-only cover left whole with no working file, no working file after a save, two
    for the overload. 873 tests (the flaky `An_update_allocates_nothing` failed once
    after the build, as HANDOFF says it does; the rerun passed).
  - ThemeLab `--window folderart` gained step 3 (Save Embedded Art through the real
    album window's view model) and step 4 (Keep Best Cover over all four songs, each
    given a bigger front and a back cover), with Red's cover made smaller than Blue's
    so only the shared rule keeps it: ALL OK, Blue CD1's cover.jpg written both
    times, Singles' still Red's, the message and status naming the shared folder,
    every song left with its front cover only, no leftovers.
  - Installed (not running).
- Committed as `a829f40` (date), `0fc3305` (covers) and `11c7784` (docs), pushed.
- **The user tried cover saves in the app: "looks good"** (2026-10-21). Which windows
  wasn't said; a shared folder's message not reported.

### Session 63 (2026-10-21): Find and Replace

The user's request and sketch: a logo-menu item opening a modal window with a Find box
and button, a Replace box and button, a grid of what would change, a confirmation
with the count, and Cancel bottom right; an empty Replace deletes. They asked to be
grilled first: two rounds of four questions, every answer the recommended option (the
four cached tags; Match case and Whole words; a row per song and tag with its file;
tick boxes; the window stays open with Undo; spaces tidied; no field drop-down;
Ctrl+H). Then the plan, approved before any edit.

- **Core** (`Library/FindReplace.cs`, `Library/TagWriter.Replace.cs`; `TagWriter` is
  now `partial`):
  - `TextReplace` matches by character (`Ordinal` or `OrdinalIgnoreCase`), so accents
    always count and a match is as long as the Find text. Whole words: a match whose
    first or last character is a letter, digit or combining mark mustn't run on into
    another. Every match is replaced once, left to right; at each seam two spaces
    meeting become one, then the ends are trimmed. Null when nothing matched or the
    result reads as before.
  - `FindReplace.Find` lists `ReplaceMatch(Track, Field, Before)` over Title, Artist,
    Album Artist and Album, from the library (instant).
  - `TagWriter.WriteReplacement` works the replace out again from the file's own
    values, inside `SaveTags`, so it sees the file exactly as saved. If any tag no
    longer reads as the preview showed, the plan throws inside the rehearsal and
    nothing is written (`ReplaceOutcome.Changed`): the song is untouched, byte for
    byte. Every artist value gets the replace (the cache keeps only `FirstPerformer`;
    writing from it, as the tag windows do, would drop a second artist). A song with no
    artist tag shows its album artist as the artist: with Album Artist written too,
    nothing is added; alone, Artist is written as a tag of its own. A value the replace
    empties is removed. `UndoReplacement` writes the before values back where the file
    still holds exactly what the replace wrote.
  - 23 tests (`FindReplaceTests`): the matching and tidying rules, the writes on FLAC
    and MP3, two artists, an emptied artist, a song changed since Find (bytes and write
    time unchanged), the no-artist song both ways, Undo exact, Undo refusing a song
    changed since. With the changed-since check removed, its test failed on both
    formats. 896 tests.
- **App:** `FindReplaceWindow` + `FindReplaceViewModel` (rows hidden while their
  replacement changes nothing, through the default view's filter; ticks counted once in
  bulk; `ConfirmReplace` settable, as Clear All's is), `MainViewModel.FindReplace.cs`
  (the songs: `_folderFilteredLibrary` less folders that are unavailable or missing now;
  the saves song by song off the UI thread under `BeginWrite`, then
  `ReplaceTracksInLibrary`, `FollowEditedTracks` and library.json), the menu item, Ctrl+H
  (`Shortcut.FindReplace`, opened after the key event as Statistics is), the shortcut
  guide's row. `Theming/SongTableLayout` holds the Songs table's derived paddings, now
  used by both tables. Enter finds only from the Find box (a default button would find
  again from the Replace box and re-tick every row). A press doesn't scroll a half-shown
  row in (`Row_RequestBringIntoView` while the button is down).
- **ThemeLab `--window findreplace`**: five scratch songs in a scratch "Music" folder,
  through the real window and saves, off-screen. ALL OK in Light and Dark at 100, 125
  and 150% (32 checks each): the options, the header box, a row unticked, a
  replacement that changes nothing (rows leave the view), AFTER following, a song
  retagged elsewhere after Find (left alone, not a byte changed, named in the footer),
  the two-artist song keeping both, the library's copies and stamps, Undo exact, Ctrl+H.
  0 magenta in all 30 renders. Against HEAD (a scratch worktree): the main window and
  the tag window 0 pixels different in both themes; the logo menu has the new item;
  Statistics is one row taller.
- **ThemeLab `--window findreplaceperf`**, over the real library.json (26,861 songs,
  read-only), each step timed with the table laid out again: Find "e" 80,211 rows over
  26,359 songs in ~0.2 s, "the" 16,606 rows in 0.11 s, "(Remastered)" 120 rows in
  0.06 s; a replacement typed over the 80,211 rows ~0.05 s a letter; the header box
  ~0.01 s; a sort by BEFORE 0.26 s.
- Published; the user saw the screenshots, then said install. Installed 14:24
  (AudioFool wasn't running): all 25 files byte-identical to `publish\`. **No smoke
  launch from the shell**, which had been the habit: the app writes playback.log after
  its startup scan, and from Claude's shell that write would leave the shells a stale
  private copy of the log the close-X diagnosis reads (HANDOFF, Gotchas).
- **The user tried it** and sent a screenshot: the window widened by hand to about
  1,640 px (the height still the default 620) to read the FILE paths. Asked for it to
  open "just a little narrower than the full width of the app window, there should be
  space on both sides". Now `FindReplaceWindow.OpeningWidth`: the main window's width
  less `findReplace.ownerMarginX` (48, a new token; `findReplace.width` 900 removed)
  either side, at least `minWidth`, at most the work area of the main window's
  monitor; `CentreOver` places it on the main window as it is on screen, using the
  monitor's work area when the main window is maximised (WPF's Left and Top are then
  the restore position, which the other dialogs still centre on). ThemeLab: 1464 wide
  in a 1560 main window, the placement on five made-up screens, and all variants OK
  with 0 magenta; at an emulated 150% the 1560 main window is wider than the real
  screen, and the window stops at the screen's width, as it should. The screenshot
  also showed every row unticked (asked whether that was the header box; not answered
  yet) and "(Film )" left by deleting "version"; the user was told about typing
  " version". Installed 15:12 at the user's OK: AudioFool, open with nothing playing
  and Find and Replace idle, was closed through UI Automation's window Close (that
  window first), so it shut down normally; 25 files hash-identical.
- **Confirmed by the user:** "The new Find and Replace width looks right."
- Committed as `2526a88` (the feature, its tests, the tokens and ThemeLab) and
  `6188810` (docs), pushed, at the user's request, with each git step explained.

### Session 64 (2026-10-21): About, the PlayStation intro

- **The request:** an About item at the bottom of the logo menu, an easter egg that
  plays the PlayStation 1's start-up sound with its two screens (the Sony Computer
  Entertainment screen, then the PlayStation screen). The user supplied the sound
  (`psx.mp3`, 14.92 s, 128 kb/s) and both pictures (1280×720 and 739×415).
- **Planned and approved**, with three calls, each the recommended option: music
  playing pauses and carries on afterwards; in Bit-Perfect AudioFool lets go of the
  DAC for the intro and takes it back (pictures alone would have needed no engine
  change); it covers the main window rather than the screen.
- **Where the PlayStation screen starts:** measured, not guessed. ffmpeg's loudness
  every 0.1 s showed no gap between the two sounds; the bass jumps at 3.0 s (inside
  the Sony part) and the treble above 3 kHz rises from −45 dB at 7.30 s to −27 dB by
  8.3 s: the chime. So the Sony screen is gone by 7.3 s and the PlayStation screen
  fades in from there (`intro.logoAtMs`).
- **Built:** `Core/Theme/IntroTimeline` (each screen's opacity at a time, from the
  `intro.*` tokens; 5 tests, plus a test that `color.intro.*` match in both files);
  `IntroWindow` (a plain borderless `Window`, drawn each frame from a `Stopwatch`
  started with the sound; silent if the sound won't open in a second);
  `MainViewModel.About.cs`; `WindowPlacement.VisibleRectOf` (DWM's extended frame
  bounds, so the intro covers what shows of the main window, not its invisible resize
  borders); `AudioEngine.LendDevice()` (`Release(_ => true, closeDevice: true)`, and
  `Reacquire` on dispose, both under `_releaseGate` but not across the intro).
- **Two things found on the way:** the pictures' short pack URIs drew nothing in
  ThemeLab (the entry-assembly trap the handoff describes), so they use the
  assembly-qualified form; and an unshown plain `Window` draws nothing through
  ThemeLab's VisualBrush, so `--window intro` renders directly.
- **Checked:** ThemeLab `--window intro` at nine moments, Light and Dark
  byte-identical, 0 magenta, also at 125%; the sound unpacked to the temp folder
  opened in WPF's MediaPlayer in 0.4 s (duration read 15.3 s), never played.
  `--window lend` on the DX5, with the user's OK and digital silence: before the loan
  a second exclusive open was refused, during it accepted, after it refused again;
  the track stayed paused within 50 ms of its place, Bit-Perfect, and Resume played
  on; from stopped, nothing reopened. Its log went to a temp file, never
  `playback.log`. 902 tests.
- Installed 15:44 (AudioFool wasn't running): 25 files hash-identical.
- Committed as `fb2b20b` (the feature) and a docs commit, pushed, at the user's
  request, with each git step explained.
- **Then the user's two notes** ("We're on the right track"): the version under the
  logos, and a better picture for the PlayStation screen.
  - **The version:** "AudioFool v0.6.1" bottom centre on both screens (the user's
    pick), read from the exe so a release bump shows by itself, 12 px, 24 px up, in
    each picture's small-print colour measured from it (Sony blue `#103C8C`, the
    "Licensed by" grey `#A0A0A0`).
  - **The picture:** searched the web; the Audiovisual Identity Database's PlayStation
    page has two 1439×1080 captures. Downloaded both to scratch with the user's OK:
    one is the same North American screen (SCEA), the other the European one. The
    user chose the SCEA one after seeing it beside theirs. Its edges are pure black.
  - The first test run after the build had one failure; the rerun passed all 902.
    Most likely the known flaky `LiveSpectrumTests.An_update_allocates_nothing`
    (Suggested next steps, step 6), but its name wasn't captured.
  - ThemeLab `--window intro` in both themes: byte-identical, 0 magenta, the line
    centred. Installed 18:44 (AudioFool wasn't running): 25 files hash-identical.
  - Committed as `942c013` and a docs commit, pushed, at the user's request.
- **Confirmed by the user:** "About looks great" (not said whether with music playing
  or Bit-Perfect on).

### Session 65 (2026-10-21): the logo menu in alphabetical order; the visualizer removed

- **Find and Replace confirmed in real use:** "find and replace is working well"; the
  user replaced on several songs and put them back with Undo, with D:\Music unplugged
  (they keep one album on the laptop and know Find skips a missing drive's folders).
- **No more git walkthroughs** (the user's call): commits and pushes are reported in a
  line. Committed `e1bdd91` and `abd44ef` (docs).
- **The logo menu in alphabetical order** (the user's request, plan approved): Find and
  Replace…, Last.fm…, Libraries, Statistics…, then a line and About. The line under
  Libraries went, so the four are one group. Only the order in `MainWindow.xaml`
  changed. ThemeLab `--menushot` in both themes. The tests failed twice in a row on
  `LiveSpectrumTests.An_update_allocates_nothing` before passing (902). Installed
  (AudioFool had already closed by the time UI Automation looked for its window); 25
  files hash-identical. Committed `b30812c`. **Confirmed by the user:**
  "Alphabetization looks good".
- **The visualizer removed** (the user's verdict on the screened presets: "I honestly
  can't tell if the visualizer is in time with the music. The visualizers aren't that
  great either. I'm not sure we'll keep this feature."). Offered: remove it all, keep
  only the bars, or park it; the user chose removal and to keep the tested groundwork,
  since they may build a visualizer of their own later.
  - **Gone:** the status bar's Visualizer chip, Ctrl+Shift+F, the shortcut guide's row
    and VISUALIZER section, `VisualizerWindow`, `ProjectMHost`, `Core/Visualizer/*`
    (`BeatShaper`, `GlContext`, `PresetLibrary`, `ProjectMNative`, `ProjectMSession`)
    and their tests, `tools/presetscreen`, ThemeLab's `--window visualizer` and
    `--window projectm`, `AppSettings.VisualizerIntensity` and `VisualizerWindow`
    (a settings.json that still has them loads, tested), `WindowPlacement.MonitorOf`,
    `Monitors` and `Cover` (fullscreen only), the `color.visualizer.*` and
    `visualizer.*` tokens in both files, the csproj's projectM glob and the
    `.gitignore` line for `lib/projectm/`.
  - **Kept:** the hearing clock (`AudioEngine.Heard`, the seek bar's timing), the tap
    (`SampleTap`, `TapEnabled`, `TryReadHeard`; off unless something turns it on),
    `TapConverter`, `LiveSpectrum` and `VisualizerFeed`, with their tests. The playback
    engine wasn't touched.
  - **Checked:** builds with 0 warnings; 878 tests pass. ThemeLab against renders made
    before the change: the main window differs only in the status bar's right-hand
    chips (Last.fm shifted right), in both themes; Statistics is 198 px shorter, and
    with the old shortcut guide put back temporarily it was 0 pixels different in both
    themes, so the guide is the only change there. The magenta row at the bottom of the
    shorter Statistics render is the known fractional-height artifact.
  - The handoff's visualizer notes moved here, under *Reference notes retired from the
    handoff*.

### Session 66 (2026-10-22): the to-do list; the close X caught in the act, and a safety net

- **The to-do list and recommendations** (the user's question). Four read-only
  reviewers checked session 60's 20 unchecked leads against the code; the verdicts are
  in HANDOFF, step 6 (most real, most small). Recommended order: likes and playlists
  saved safely, then the playback fixes as one batch (pulling the engine's decisions
  out into tested pieces, as `PlayOrder` was), then the drive handling, the tag-save
  fixes, then the queue view. New ideas offered: Windows' own media controls (SMTC)
  and a Duplicates row in Statistics. Nothing picked yet.
- **The close X caught in the act.** The user had Statistics open with its X ignoring
  clicks, and said so while it was happening. `playback.log`:
  - 19 lost clicks from 07:32:01 to 07:41:44, then one at 07:41:53 that closed it.
    Each a clean "NC down hit CLOSE ... over Close; X pressed False, hovered True;
    capture none, WPF capture none", then "NC up hit CLOSE ... X pressed False", then
    "STILL OPEN". In the 40-odd working clicks since 20 October, the mark was True at
    the release.
  - Ruled out: mouse capture (none), a WM_NCMOUSELEAVE (none logged), how long the
    button is held (44–150 ms failed; working ones 67–227 ms), the window's place (it
    filled the work area's height at the top of the screen, but its X worked there on
    20 and 21 October), the pointer moving (the same pixel, press and release).
  - WPF-UI 4.3.0's source (`gh api` to the scratchpad, tag 4.3.0): `_buttons` is
    maximize, minimize, close, help. `TitleBarButton.ReactToHwndHook`: a WM_NCHITTEST
    over the button hovers it and returns its code, else `RemoveHover`; a
    WM_NCMOUSELEAVE calls `RemoveHover`; WM_NCLBUTTONDOWN over it sets
    `_isClickedDown`; WM_NCLBUTTONUP while set and over it calls `InvokeClick`.
    `RemoveHover` clears `_isClickedDown` (only while hovered), and the title bar's
    "another button hovered" fix calls it too. `IsMouseOverElement` is RenderSize
    containing `PointFromScreen(lParam)`, and `IsHitTestVisible`. So between press and
    release only a hit test off the X (or over another button) or a mouse leave clears
    the mark, and hit tests are sent, never queued: the queue log couldn't see them.
    WPF-UI also ignores WM_NCLBUTTONDBLCLK: seven of the 19 were a double-click's
    second press, lost whatever else happened.
  - The window (UI Automation, read-only): Statistics 900×1392 at 2131,0 on the
    3440×1440 primary, X at 2985–3031 × 0–48. Nothing of ours hooks a dialog's window
    procedure (`GlobalHotkeys` is on the main window only).
  - Running on the laptop: PowerToys (FancyZones, Always On Top, Crop And Lock, Peek,
    Color Picker, Run, Quick Access, Command Palette), Logi Options+, ShareX, Teams,
    Dell Pair. Not proven to be any of them.
  - A live test, posting the open window a press and then a mouse leave to see whether
    the mark survives without the real mouse, was blocked by Claude's safety check:
    messages into the user's running app need their OK first.
- **The safety net** (the user's go-ahead, both parts): `Services/CloseButtonSafetyNet`,
  installed in `App.Launch` after the log. It reads presses and releases off the
  thread's queue and never handles one. A release on the X that followed a press on
  it (a double-click's second press, or a client click while the mouse is captured,
  count the same) waits for Background priority; if WPF-UI raised `CloseClicked`
  meanwhile it does nothing, otherwise it calls the X's own `InvokeClick()`, so the
  window closes by WPF-UI's own path (CloseClicked, then `Close`) and a cancelled close
  stays cancelled. No reflection. Logs "WPF-UI lost the click on the X; the safety net
  clicked it".
- **The click log's hit tests:** a `WH_CALLWNDPROC` hook on the UI thread logs every
  WM_NCHITTEST between a press on the X and its release (dropped after 3 s): the spot,
  the real pointer (`GetCursorPos`), the button there, the X's mark and hover before
  it, and "this thread" or "another thread" from `InSendMessageEx` (the hook's own
  wParam read "this thread" for a send from a worker thread of the same process). The
  after-release line moved from Background to ContextIdle, after the net.
- **ThemeLab `--window closex`**, 8 cases, ALL OK in Light and Dark: a normal click
  (WPF-UI clicks, the net doesn't); lost to a mouse leave, to another thread's hit test
  on the caption, a double-click's second press, a client click while captured (the
  net clicks, once each); a close the window cancels and a lost click on such a window
  (stay open, no second click); a press on the X released on the caption (nothing).
  Fixed in passing: the log is pointed at the scratch file before the library loads
  (loading logs "memory clean-up ran", which could have reached the real
  playback.log), and each case waits for its own report (the net now closes the
  dialog before the case reports, so results ran into the next case).
- Builds with 0 warnings; 878 tests pass. Published: 19 files, only `AudioFool.exe`
  different from the installed copy. Installed 08:08 (AudioFool wasn't running, so
  without asking, as the user's standing rule says): 19 files hash-identical.
- **The user: "It's working well so far."** The log from their launch at 08:10: five
  Statistics closes, each clicked by WPF-UI itself (X pressed True at the release),
  so the net wasn't needed yet; each release's own hit test was logged "from this
  thread" at the pointer, over Close. Hover highlight not mentioned. Committed
  `5a4ba56` (code), then the docs, and pushed.

### Session 67 (2026-10-22): Find and Replace on the selected songs

- **The user's request:** with more than one song selected, Ctrl+H or the logo
  menu's Find and Replace… looks only through those. Planned and approved as
  proposed; several artists or albums selected don't count (offered, not taken).
- `MainViewModel.NewFindReplace` takes the paths of `SelectedTracks` when there are
  two or more; `FindReplaceSongs(picked)` then looks them up in `_library` at each
  Find, so a Find after a Replace or Undo sees the new copies. The ticked-folders
  filter doesn't apply to them (a playlist can show songs from an unticked folder,
  and the user picked them); a folder whose drive is gone is still left out.
- The window is titled "Find and Replace - 2 tracks" (`FindReplaceViewModel.WindowTitle`),
  as the several-songs tag window is "Edit Tags - 2 tracks"; no other change to it.
- ThemeLab `--window findreplace` steps 10 and 11: two songs selected (title, only
  their 4 rows, Replace leaves the other songs alone, Find again finds nothing,
  Undo, Find again finds the two), and one song selected (the library). ALL OK in
  Light, Dark and at 125%; the selection render 0 magenta in all three. 878 tests.
  Committed `f4a994d`, pushed.

**Then the small fixes from session 60's review** (HANDOFF step 6's UI items, the
flaky test, the README), the user's calls on four of them (asked together):
- "..." became "…" in the two tag-window buttons and 14 progress and status lines;
  "Add Folder…" and "Remove Folder" in title case (and in the two status messages
  naming it); the art viewer's fallback title "Album Art".
- Window titles: " · " everywhere (the user's pick over the en dash and the hyphen):
  the tag windows, Find and Replace, the art viewer's captions, and the main
  window's own title (taskbar, Alt-Tab), which was "Artist – Song". Analyze already
  had it.
- The main button first: tag window Save, Cancel; art search Use Image, Cancel.
- Escape: the art search's Cancel is `IsCancel`; the tag window handles Escape on
  `KeyDown` (so a box using Escape has it first): nothing typed, it closes as
  Cancel; typed, it asks through `MainViewModel.AskSaveChanges` ("Save your changes
  before closing?"). Save in the modal several-songs window is `DialogResult = true`;
  in a following window it raises `SaveRequested` and closes when the owner
  re-enables the window, unless something is still unsaved (and not at all if no
  save started). ThemeLab `--window albumeditor` steps 12–15: no question with
  nothing typed; Cancel keeps the window and the typing; Save writes Blues and
  closes; Don't Save closes and writes nothing.
- The filter chip's text `text.status` (and pressed), measured #33312F / #B3B9C4.
- `theme-spec.md` §6.5 (clock-style duration, "1 track"), §6.7 (tier format line,
  `control.faceHover`, the speaker's `control.iconOff`, the readouts), §6.8
  (`status.libraryDot`, Last.fm only when not connected, the Theme chip).
- The art search comment said 1,000 px; the code's minimum is 600.
- `LiveSpectrumTests.An_update_allocates_nothing`: five rounds, the fewest bytes
  must be 0.
- README About: the version line no longer names v0.6.1.
- Builds with 0 warnings; 878 tests. Rendered in both themes, 0 magenta.
  Committed `dbde12f`, pushed.

**Then likes, playlists and clearances saved safely** (session 66's first
recommendation, the user's pick):
- The finding: `PlaylistStore.Save` and `QualityClearances.Save` wrote a temp file
  and moved it over the old one without flushing, so a crash or power cut in the
  seconds after could leave an empty or garbage file; a damaged playlists.json was
  then moved aside and replaced with an empty Liked, without a word.
- `Core/Library/SafeJsonFile`: `Write` is settings.json's save, shared (working file
  flushed to disk, then `File.Replace` keeping `.bak`, or a move on the first save);
  `Load<T>` reads the file, else the backup, and says how (`SafeLoad`: Read,
  Missing, FromBackup, Damaged, Locked). A damaged file (not JSON, or "null") is
  moved aside as before; a locked one is shown from the backup and never saved over.
  `AppSettings.Save` now calls `Write`; its own `Load`, with its retries, is unchanged.
- A store read from its backup saves at once, so the next start reads its own file.
- The status bar, for the session, after the settings warning: the playlists file
  read from its backup ("That change may be missing"), damaged with no backup, or
  locked (`MainViewModel.PlaylistsWarning`). Not seen on screen: no ThemeLab case.
- `QualityClearances` saves one at a time (`_saveLock`), serialising and writing
  together, so two saves can't share the working file or land out of order.
- Six new tests: the backup holds the save before; a damaged file reads the backup,
  is kept aside, and the file is written again; a missing file reads the backup; a
  locked one shows the backup and isn't written; a first run is Missing; clearances
  the same. 884 tests. ThemeLab `--window playlists` and `--window reorder` as before,
  with a `.bak` beside each scratch file.
- Left as they were: library.json (a scan rebuilds it) and scrobbles.json.
  Committed `ad165b6`, pushed.

**Then the playback fixes as one batch** (session 66's second recommendation, the
user's pick, with the decisions pulled out of the engine "the way shuffle was done"
and checked on the DX5 with silent files):
- **New tested pieces** (`Core/Playback`): `PlayOrder.Candidates(start, forward,
  wrap)`; `TrackEnd.Decide` and `TrackEndAction`; `ReopenPoint.Choose`; `DopRule.MayOpen`
  and `MayPlayOn`. `PlaybackDecisionTests` and five `PlayOrderTests`: 903 tests.
- **Skipping:** `PlayCore(…, Skip)` opens each candidate in turn and raises
  `TracksSkipped` for those that wouldn't open; `Next`, `Previous`, the END's
  OpenNext and Reopen, and `Reacquire`'s move on after a save use it. Before, a next
  track that wouldn't open ended the queue (the prefetch gave up silently), and Next
  tried the same song for ever. A double-click (`Play`) still plays only that song.
  The view model shows "Skipped x.flac: it couldn't be opened (moved, deleted or
  damaged)." or a count.
- **Letting go:** `Stop` closes the device connection; at the END with nothing to
  play the engine waits until the last track is heard, then closes it, then raises
  Stopped and PlaybackFinished (they came at once before, ~0.2 s early). The device
  no longer runs on silence after a queue, and Play after Stop has no old buffer.
  `SupportsVolume` with no device: the requested mode's answer.
- **Reopens:** `Release` keeps `ReopenPoint.Choose(track, Heard, Position)`: the
  heard place on the same track, 0 if a gapless join hasn't been heard yet, the
  decoder's place when nothing is known.
- **DoP:** `TryCreateDopStream` reads the refused rates (under the gate, which the
  prefetch thread didn't take before); the END reopens instead of joining DoP onto a
  shared output; `AttachOutputLocked` (`PlayCore`, `Reacquire`) reopens a DoP stream
  as PCM if `EnsureOutput` fell back to shared. `CreateDecodeStream(path, allowDop)`.
- **On the DX5** (`--window playbackfixes`, the user's go-ahead in the request; WAVs
  of digital silence and a 6 s DSF of 0x69, DSD's idle pattern; AudioFool not
  running): skipped at the end of a track, by Next and Previous, Next with nothing
  after returning false and staying put, a queue ending on missing songs (Stopped,
  Finished, device let go); in Bit-Perfect, others could open the DAC after Stop and
  after a queue ended, not while playing or paused; reopened 0–1 ms from the heard
  place playing and paused (the decoder was 188–200 ms ahead); DoP with the DAC
  free, PCM at 352.8 kHz with 176.4 kHz refused, and a DSF after a shared track
  reopened exclusive as DoP. ALL OK. Then `lend`, `ratechange` (both ways), `queue`,
  `splice`, `device`: all OK, once three checks compared a reopen with the heard
  place rather than the decoder's.
- Not staged on hardware: a first-time exclusive refusal at a DoP rate (a DAC held by
  another program refuses shared mode too, so the fallback can't be produced here).
- Installed 09:29, committed `5689b7f`, pushed. **The user:** "Turning bit-perfect off
  and on is working well." The rest not yet reported at the end of the session, when
  the handoff's start-of-session section was rewritten for session 68.

### Session 68 (2026-10-22): drives noticed while AudioFool runs

**The user's confirmations first:** Find and Replace on a selection, the tag window's
button order and Escape, the " · " titles ("These all look good"); the DAC free after
Stop or an album's end, and DSD in Bit-Perfect ("These both check out as well"). Of
session 67 only skipping a song that won't open is unreported.

**Then the drive handling** (session 66's third recommendation; the plan approved with
both extras the user was offered: refresh on unplugging too, and re-point the queue):
- **Before:** relocation (`RelocateMovedFoldersAsync`) ran only at startup. F5 only
  scanned, so a drive back under a new letter needed a restart; under the same letter
  songs played but the warning stayed until F5. Nothing listened for drives.
- **F5 relocates:** F5, Ctrl+R and the status bar's Refresh run `RefreshCommand`
  (`MainViewModel.Drives.cs`: relocate, then `ScanAsync`). `ScanCommand` is still the
  scan alone, used inside the view model.
- **Mid-session relocation** (`RepointShownTracksAsync`): the lists on screen are
  rebuilt from the re-pointed tracks first (a scan that finds nothing changed leaves
  the lists alone, so they would have kept the old letter), then the engine's queue
  (`AudioEngine.Repoint`, in place under the gate, order and index kept) and
  `NowPlaying` through `LibraryRelocator.MovedCopy` (the library's copy at the new
  path, else the track re-pointed). The scrobbler isn't told: a song can't play on
  from a drive that was pulled.
- **The move is said after the scan:** "Music folder moved to …" used to be replaced
  by the counts when the scan ended (at startup too); now the scan shows it
  (`_relocationNote`, `TakeRelocationNote`) unless a warning outranks it.
- **Drives heard:** `Services/DriveWatcher` hooks the main window for WM_DEVICECHANGE
  (DBT_DEVICEARRIVAL / DBT_DEVICEREMOVECOMPLETE of a volume; broadcast to every
  top-level window, no registration) and reports once the notices stop for 1.5 s.
  `DriveChange.WorthRefresh` decides: a folder back while listed unavailable, gone
  while not, or (on an arrival) still missing. A change during a scan or a load
  (`_loadingLibrary`) waits and is judged again after the scan
  (`RunWaitingDriveChangeAsync`).
- **Tests:** `DriveChangeTests` (7) and `MovedCopyTests` (3): 913 tests.
- **ThemeLab `--window drives`** (new, `tools/themelab/DrivesCase.cs`): three songs on
  a subst drive, the real main window off-screen, one song played at volume 0 and
  paused. An unrelated drive came and went: no scan. The music drive pulled: the
  warning, songs still listed. Back under another letter: folder, library, rows on
  screen, queue, now playing, library.json and settings.json all on the new letter,
  the status "Music folder moved to …", Next played the queue's next song from the
  new letter and the queue ran on, nothing skipped. Pulled and back under the same
  letter: the warning cleared. F5 with the watcher detached, after another letter
  change: re-pointed. ALL OK. **Windows does send WM_DEVICECHANGE for subst**, though
  not every time within a second; the case sends the same message itself when none
  comes.
- Installed 15:06 (AudioFool not running; 19 files hash-identical). Not yet tried by
  the user with the real SSD.

**Then a crash the user hit sorting the Songs table** (a screenshot of the error
dialog): "'System.Windows.Documents.Run' is not a Visual or Visual3D" from
`MainWindow.FindAncestor` in `TrackGrid_PreviewMouseLeftButtonDown`. The column
headers are letter-spaced (`LetterSpacing.ApplyEm` writes one Run per letter), and a
press right on a letter starts at a Run, which has no visual parent; `FindAncestor`
climbed with `VisualTreeHelper.GetParent` only. Not new: every header since the
press handler first climbed from the source. Fixed as `IsWithin` already did: a text
element climbs its logical parent. New ThemeLab `--window headerpress`: a press
raised on a letter of each of the ten headers, then the header's click: "old climb
throws" for all ten, no exception now, each sorts. ALL OK. Installed 15:19 (19 files
hash-identical).

**Then a single click on the status line opens Statistics** (the user's request; a
double-click before), with the hand pointer and an underline on the text while the
text or the dot is hovered (the user's addition to the plan). `LeftClick`
MouseBindings, `MainWindow.HookStatusLineHover`; spec §6.8 and `design/progress.md`.
ThemeLab `--window statusclick` ALL OK in Light and Dark; hovered renders looked at.
Installed 15:26 (19 files hash-identical). **Confirmed by the user, with the header
fix above, after the commit:** "These are both working well."

**Then the old format line back in the now-playing bar** (the user's request; they
remembered "bit depth · sample rate", but the line replaced on 2026-10-05 was
"FLAC · 1,516 kbps · 44.1 kHz", and they picked that). A fourth line,
`NowPlayingDetails` (the pre-`309fb20` code), between the artist and the tier. New
ThemeLab `--window nowplayinglines`: four formats, Light, Dark, Dark at 125%, the lines
85 px beside the 88 px art, the bar 104 px as with nothing playing; ALL OK, renders
looked at. Spec §6.7 and `design/progress.md`. Installed 15:33 (19 files
hash-identical). **Confirmed by the user** with a screenshot: "new track information
looks good". Then, at their request, **the bit depth before the sample rate** ("FLAC ·
1,364 kbps · 24 bit · 44.1 kHz"; none for a lossy file, "1 bit" for DSD); the longest
likely line fits at the minimum window width; `--window nowplayinglines` ALL OK in
both themes.

### Session 69 (2026-10-22): the tag-save fixes

Session 66's fourth pick: session 60's four "file writes" findings. Each was checked
against the code before the plan; the user approved the plan as proposed ("convert
instead of refusing" was offered for the third and not taken).
- **The song window dropped a song's other artists.** The library holds only the
  first artist (`TagReader.Read`: first performer, else first album artist), the
  window shows that, and `WriteTrackTags` wrote `[box]` on every save, so a title fix
  turned "A; B" into "A", and a song with only an album artist was given an artist
  tag of the same name. Now each of the two is written only when the box no longer
  reads the file's first value (checked inside the save against the file itself),
  empty as no value (it wrote `[""]`); the returned track takes the artist the file
  now reads. `TrackEditArtistsTests` (8).
- **A FLAC with an ID3v2 tag in front lost its new cover from its own blocks.**
  TagLib writes the cover into both tags; `TagPadding.TryShrink`'s keep-only pass
  kept the first copy found, the ID3 one. It now looks through the FLAC PICTURE
  blocks first. `FlacCoverPlacementTests` failed before (no FLAC picture), passes now.
- **Choose Image… went by the extension.** `ArtPayload.FromImage` judges the bytes
  through `ImageInfo` (null for anything but a readable JPEG or PNG);
  `TagEditViewModel.UseImageFile` reads the file when picked and holds the payload
  (`_pickedArt`, which replaces `PickedArtFilePath` and `_downloadedArt`), so moving
  the file before Save no longer fails the save. A refused file: "That image isn't a
  JPEG or PNG." on the message line. `ArtPayloadTests` (5).
- **An album save could stop part-way without a word.** Besides the moved file
  (above), `TagPadding.FrameImage` read past a frame cut off right after its MIME
  type: `Array.IndexOf` with a start past the end threw ArgumentOutOfRangeException,
  which `CoverCleaner`'s catch (file errors only) let through `TidyCover`, out of the
  album save's `Task.Run`, into a task nobody awaited. Reproduced by
  `TruncatedPictureTests` (an MP3 with two ID3v2 tags, the second holding the
  cut-off frame) before the fix. Now `FrameImage` returns null there, `TidyCover`
  turns any exception into the song's cover warning, and `FinishAlbumDialogAsync`
  and the selection window's save put any error in the status bar.
- **Checks:** 928 tests (15 new), 0 warnings. ThemeLab `--window tags --album
  "Saturn Return" --pickimage <file>` (new) in Light and Dark: a renamed WebP gives the
  message and no cover on Save; a PNG named .jpg shows "PNG · Unsaved" and Save still
  gets image/png after the file is moved away; renders looked at. `--window albumkeep`
  ALL OK. Installed 18:11 (AudioFool not running; 19 files hash-identical).
  Committed `5a33adc`, pushed. **Confirmed by the user:** "Fixes are working well".

**Then v0.8.0** (the user asked how the version numbers work first: last number for
fixes only, middle for new features, 0 in front until the user calls it finished).
Tests 928 passed; "Version 0.8.0" (`4893ac4`, the csproj's byte-order mark kept),
pushed; the release build reads 0.8.0 and has v0.7.0's 19 file names; 60.7 MB zip.
Notes New / Improved / Fixed from `git log v0.7.0..HEAD`, approved by the user as
drafted; `gh release create` with the tag on `4893ac4`, the uploaded zip the same
size as the local one. Installed 18:36 (AudioFool not running; 19 files
hash-identical, exe 0.8.0).

### Session 70 (2026-10-22): cut-off covers

The user: the close X has been fine. Then two albums showing only the top of their
cover, one Marcus Johnson's *FLO*. The SSD was away, so the investigation used what's
on C:. Marcus Johnson isn't in `C:\AudioFool PNG backup\`, so the PNG conversion never
touched FLO. Of the 7,894 saved thumbnails, four (two pictures, 96 px, made 2026-10-14)
end in flat #808080, and that is how WIC draws a JPEG whose data stops early: a
fixture cut to 40% decoded without an error, the bottom 128,128,128 (a cut PNG: black).
The 18 other flat-bottomed thumbnails were covers meant to look that way (AC/DC's
*Back In Black* and the like). None of the four matched an album in Claude's stale
library.json copy, so the second album is still unnamed.

Found on the way: `BestCover` ranked by the header's size, which a cut-off JPEG still
gives in full, so a cut-off copy could beat a smaller whole one, and Keep Best Cover
keep it and drop the whole one. Whether that is what happened to FLO needs its files.

Built, the plan approved with both recommended answers (a cut-off cover still shows
when it's all there is; its own section):

- `Core/Art/CutOffImage`: the end looked for, a JPEG block by block to the end marker
  after its last scan (an APP1 thumbnail's own end skipped over), a PNG chunk by chunk
  to IEND. `IsFile` reads the last 4 KB first. `WholeFirst` orders an album's pictures.
- Shown: `BestCover` takes whole JPEG/PNG pictures over the rest before any other rule;
  `AlbumArtService` tries tracks' covers and the folder file whole ones first; the
  cover check has the albums of cut-off songs it read draw their thumbnails again.
- Kept out: Choose Image… ("That image is cut off."), Search Internet's download,
  `UseDownloadedArt`, `EmbeddedArtExtractor` (never writes one, replaces a bigger
  cut-off cover.jpg), `PngCoverConverter` (skips a cut-off PNG; a cut-off JPEG beside a
  PNG isn't a duplicate).
- Found: `CoverFinding.CutOff`, `CoverCache` version 3, `CutOffCoverStatistics`,
  `CutOffSectionViewModel`, Statistics' CUT-OFF COVERS (two rows, as PNG COVERS).
- 40 new tests (968). Three test files' made-up pictures now end properly. ThemeLab
  `--window stats --cutoffdemo 1` (new: five scratch albums, the real check, the art
  as drawn) ALL OK in Light and Dark; `--window tags --pickimage` with a cut-off JPEG
  shows the message. Installed 19:31 (19 files hash-identical). Not tried on the real
  library.

### Session 71 (2026-10-23): cut-off covers on the real library; the status bar's ×; session 60's last findings

**Cut-off covers, done.** The user ran *Check covers* (27,095 songs read). Two albums
came up, each cut off in every copy (all songs' embedded picture and `cover.jpg` the
same bytes):
- **Night Verses, *Live Sessions Vol. 1*** (4 songs, 1400×1400, exactly 1,835,008
  bytes: a stopped download; files from 2026-07-28, before AudioFool touched them).
  The user saved a new cover: 3000×3000, whole in all four songs and `cover.jpg`.
- **311, *Full Bloom*** (10 songs, 1500×1500): only its last bytes missing (no end
  marker). WIC draws all of it; the user saved a new cover anyway (1400×1400, whole
  everywhere). The old `cover.jpg` was already cut off in March 2026; the songs were
  rewritten 2026-10-08 by session 44's Keep Best Cover run, so whether a smaller whole
  copy was dropped then can't be known (no backup).
- **FLO**: all three albums whole. *FLO - Chill* had a new cover saved in the app on
  2026-10-20, which fixed the one the user saw.
- The check deleted both albums' saved thumbnails, as built. Six grey-bottomed 96 px
  thumbnails from 2026-10-14 remain in `art\`, keyed to none of these albums; harmless.

**A bare × after the status text clears a Statistics filter** (the user hadn't noticed
the title bar's chip and used Refresh to get the totals back; they picked a bare × over
a chip). `StatusClearFilter` in `MainWindow.xaml`, beside `StatusLine` in a
left-aligned grid; runs `ClearLibraryFilterCommand`. No new tokens; spec §6.8 and
`design/progress.md`. ThemeLab `--window statusfilter` (new) ALL OK in Light and Dark
at 100% and 125%; with no filter 0 pixels different from HEAD. Installed 07:44.

**Then the same × dismisses any one-off message** (the user asked for a scan's new and
removed tracks, then picked "any one-off message"): `CanDismissStatus` (the line
differs from `DescribeStatus(default)`, nothing under way, library not empty, or a
filter on), `DismissStatusCommand`, `StatusDismissName`; the button renamed
`StatusDismiss`. Resting warnings get no ×. `--window statusfilter` extended: ALL OK in
both themes at 100% and 125%. 968 tests. Installed 08:06 (`175844c`).

**Then session 60's seven remaining review findings** (the user asked for all seven;
the plan approved with both recommended answers). 988 tests (20 new). Installed 11:43
(`63c4d4a`, `68a9b4b`).
- **Windows open over the main window as it is, on its monitor**
  (`Services/DialogPlacement`, Find and Replace's helpers moved there): tag windows,
  Statistics (its height cap too), prompts, Last.fm, the art viewer (its size cap too),
  Analyze (kept on its own monitor as it grows). ThemeLab `--window dialogplacement`
  (new; hidden windows on each of the three monitors): ALL OK.
- **A failed play says why** (`Core/Playback/PlayFailure`, `AudioEngine.LastPlayFailure`,
  `MainViewModel.DescribePlayFailure`): drive not connected, file gone, file held by
  another program, the device's own reason, or a real format failure. ThemeLab
  `--window playfailure` (new, the real engine and BASS, nothing reaches the device):
  ALL OK for the four file cases; the device case is unit-tested only.
- **Ctrl+J and the now-playing title**: the album holding the song's file, the song
  selected and scrolled to (`RevealTrackRequested`), a search or filter cleared only
  when it hides the song (the user's call). ThemeLab `--window nowplayingjump` (new,
  real library.json): ALL OK.
- **Clearances tell discs apart**: the name-artist-album fallback also needs the same
  folder name (`QualityClearances.SameSong`); a moved drive or music folder still
  matches. Three new tests failed on the old code.
- **Analyze on a file under ~46 ms**: the column clamped at 0; the new 20 ms test
  failed on the old code.
- **library.json and scrobbles.json saved safely** (`SafeJsonFile`, now with a
  streaming `Write(path, Action<Stream>)` and a streamed read): flushed, swapped in,
  `.bak` kept and read when the file is missing or damaged (a damaged one is moved
  aside as `library.unreadable-….json`). `LibraryCache.Load/Save` take an optional path
  for the tests; `Delete` removes the backup too.
- **The Last.fm secret and session key encrypted** with DPAPI, current user
  (`Settings/ProtectedStringConverter`, P/Invoke to crypt32, no new package):
  `"dpapi:…"` in the file; a plain value from before is read and encrypted at the next
  save; one that can't be decrypted (another PC, damaged) reads as missing, so Last.fm
  asks to connect again.

**v0.8.1 released** (2026-10-24): tag on `7b2766a` "Version 0.8.1", 60.7 MB zip, the
same 19 files as v0.8.0; sessions 70 and 71. Notes New / Improved / Fixed, approved by
the user, who named the version 0.8.1 (0.9.0 was offered). Installed 16:53 (19 files
hash-identical, exe 0.8.1).

### Session 72 (2026-10-27): the end of a queue goes back to its first song

The user's request: when an album ends, the now-playing bar should go back to its first
song at 0:00, the cover still showing, the music staying stopped. The plan was
approved as proposed: for playlists and other queues, the first song of the queue;
with shuffle on, the first in queue order; the lists don't move; the first song is
remembered for the next launch.

- `AudioEngine.Queue`: a copy of the queue last played, kept after it ends.
- `MainViewModel.OnEnginePlaybackFinished` no longer clears the bar. It shows the
  queue's first song through `ShowRestoredTrack(track, queue)`, the launch's "last
  time's song" path, which now takes the queue Play should start. `RememberLastPlayed`
  records that song.
- ThemeLab `--window queueend` (new, `QueueEndCase.cs`): ALL OK in Light and Dark.
  No new unit test: the choice is one line, and the check runs through the real engine.
  988 tests; one unnamed test failed once and then passed five runs in a row.
  Installed 13:54 at the user's OK (19 files hash-identical). Committed `3d83668`,
  pushed. Confirmed by the user (2026-10-28): "looks good".
- **v0.9.0 released** (2026-10-28): tag on `4762fbd` "Version 0.9.0", 60.7 MB zip, the
  same 19 files as v0.8.1, notes under Improved. The user picked 0.9.0 over 0.8.2.
  Installed 18:16 (19 files hash-identical, exe 0.9.0).

### Session 74 (2026-11-02): Listening History

The user asked whether Last.fm listening metrics could show in AudioFool, then picked a
window of its own over a section in Statistics, the name **Listening History** and
**Ctrl+Y** (Ctrl+L, their first pick, is Like). The plan was approved with the three
recommended answers: a row of words for the period switch, a logo-menu item, and a
click on a row closing the window and going to it.

- **Core** (`Scrobbling/`): `LastFmApi` gains five reads (`GetProfileAsync`, the three
  top lists, `GetRecentTracksAsync`), sent as unsigned GETs with only the API key: no
  secret, no session. The POST path and the new GET path share one response reader
  (`SendAsync`). `ListeningHistory.cs` holds the records, the periods and their
  Last.fm names, `ListeningJson` (numbers as strings, `#text` text nodes, a list of
  one as an object, one extra row while a song plays) and `ListeningTime` ("12 min
  ago", "Yesterday", "Oct 30"). `ListeningMatch` finds the library's copy of a named
  artist, album or song, loosely: no case, accents or punctuation, "&" as "and", and a
  trailing bracketed part tried without; an artist's own entry before a compilation
  they're on. 17 new tests (`ListeningHistoryTests`); 1,005 in all.
- **Window**: `ListeningHistoryWindow` + `ListeningHistoryViewModel`, modal, Statistics'
  width and tokens, as tall as the work area from the start (the answer comes after it
  opens). Five tiles, the period switch (`PeriodButton`, radio buttons drawn as words;
  a hidden emphasised copy keeps each word's width), TOP ARTISTS / TOP ALBUMS left,
  TOP TRACKS / RECENTLY PLAYED right. Each period is fetched once per opening. Messages
  for loading, offline and not connected (with a link to the Last.fm window). One new
  token, `listeningHistory.periodGap` (20), in both files.
- **Main window**: `ShowListeningHistoryCommand`; `NavigateTo(track, depth)` is Ctrl+J's
  navigation, generalised (artist only, artist and album, or the song).
  `NavigateToNowPlaying` calls it. Ctrl+Y, the logo-menu item between Libraries and
  Statistics, and a WINDOWS row in Statistics' shortcut guide.
- ThemeLab `--window listening [--state loaded|loading|offline|disconnected]` (new,
  `ListeningHistoryCase.cs`), over the real library.json read-only, with Last.fm's
  answers made up from it: ALL OK in Light and Dark at 100, 125 and 150%. Installed 15:46
  at the user's OK (19 files hash-identical). 0 magenta
  in every render except the 125/150% renders of a failed period, where the bitmap
  keeps the earlier, taller height below the window (a harness quirk; 0 at 100%).
- **Not checked**: the real Last.fm. Claude's shell has no API key (stale settings),
  so the five reads haven't run against Last.fm itself. The parser was written from
  Last.fm's documented shapes and made tolerant.
- **v0.10.0 released** (2026-11-02): tag on `0f0ea4d` "Version 0.10.0", 60.8 MB zip, the
  same 19 files as v0.9.0, notes under New. Installed 16:00 (19 files hash-identical,
  exe 0.10.0).
- **Confirmed by the user** (2026-11-04), on their real Last.fm account: "Last.fm
  listening screen is awesome."

### Session 75 (2026-11-04): the Genius window

The user asked whether genius.com could show what it has on a track, comments included,
from a right-click. Checked live first: genius.com's own web API (`genius.com/api/`, the
one its pages use) needs no key and has everything; the documented developer API
(`api.genius.com`, a free key) has no comments and no Q&A; neither gives lyrics. The user
picked every section, one column, the window staying on its song, and the nearest
results offered when nothing matches.

- **Core** (`Genius/`): `GeniusClient` (the web API in `text_format=plain`, the shared
  `HttpClient` pattern of `LastFmApi`, every failure a `GeniusException`), `GeniusJson`
  (search hits, song, annotations, answers, comments; a question's text comes as a bare
  string while everything else is `{"plain": …}`, found on the live site),
  `GeniusMatch` (title extras left off: brackets or a " - " tail holding remaster, live,
  mono, version, edit, mix, feat, from, a year and the like, but not "Part 2"; artist
  and title both compared loosely with `ListeningMatch.Key`, any artist of a joint
  credit, a leading "The" optional; Genius's own "Genius … Translations" pages never
  match), and `GeniusLookup` (search "artist title", then the title alone; the page's
  four requests together, only the song required; finds and whole pages kept for the
  run, failures never). 64 new tests (`GeniusTests`); 1,069 in all.
- **Window**: `GeniusWindow` + `GeniusViewModel`, not modal, one at a time
  (`MainViewModel.ShowGenius` reuses an open one), as tall as the work area, centred
  over the main window. `Formatting/LinkedText` makes web addresses in text into links.
  Three new tokens, `genius.width`, `genius.creditLabelWidth`, `genius.entryGap`, in both
  files. Right-click → Genius… under Analyze…, Ctrl+G, a row in Statistics' shortcut
  guide.
- ThemeLab `--window genius` (new, `GeniusCase.cs`): a made-up Genius, every state,
  ALL OK in Light and Dark at 100, 125 and 150%, 0 magenta in all 54 renders.
- **Live**: a probe on `AudioFool.Core` over 50 songs sampled from library.json: 32
  matched, all correctly (remixes and live versions go to the original's page); the 18
  misses are soundtracks, instrumentals and fan arrangements Genius doesn't have (it
  offers its nearest results for them). Ten real pages parsed whole, comments
  most-voted first; the probe found the bare-string questions, fixed the same session.
- Installed 15:55 at the user's OK (19 files hash-identical). Not yet seen in the running
  app.

### Session 76 (2026-11-06): ARTIST VS ALBUM ARTIST in Statistics

The user asked for a Statistics card checking where Artist and Album Artist differ.
First counted on library.json (Claude's private copy, saved 2026-10-15): every track has
an Album Artist, and 113 of 26,861 name a different one, in three kinds: capitals only
(92 tracks, 16 albums: Void of Vision / Void Of Vision, meganeko / Meganeko, and six
more), spelling only (10, 1: Dirty Dozen Brass Band / The Dirty Dozen Brass Band) and a
different name (11, 2: Kx5 / deadmau5, Valerie Broussard / Battle Tapes). No "feat."
credits. The plan (three rows, a click showing only the tracks that differ) was
approved as offered.

- **Core**: `LibraryStatistics.ArtistGaps` (an `ArtistGap` per row, fixed order),
  `CompareArtists(Track)` → `ArtistMismatch` (None, Capitals, Spelling, DifferentName).
  Both names trimmed; a blank on either side is None (MISSING TAGS has it). Spelling
  compares `SortRules.ArtistSortKey` (no leading "The"), "&" as "and", accents, capitals,
  spaces and punctuation taken out. Albums are the sidebar's holding at least one of the
  tracks; the filter is per track. 17 new tests in `LibraryStatisticsTests` (the
  every-row-filter test covers the new rows); 1,086 in all.
- **Window**: `StatisticsViewModel.ArtistGaps`, the section in `StatisticsWindow.xaml`
  under ALBUMS THAT DISAGREE. No new tokens. ThemeLab `--window stats` prints the rows.
- **Checked**: ThemeLab `--window stats` in Light and Dark (0 magenta; the counts match
  the separate count), `--window click --click` on each row (filter, chip, status line).
- The first full test run failed `VisualizerFeedTests.A_frame_allocates_nothing` (7,000
  bytes), on the cold run after a build, as `LiveSpectrumTests.An_update_allocates_nothing`
  has before; it passed alone and in two full runs after, and the change is elsewhere.
- Installed 12:45 at the user's OK (19 files hash-identical). Not yet seen in the running
  app. Committed `80f8a6b` + `6d882e0` and pushed.

### Session 76, continued (2026-11-09): LEADING ZEROS in Statistics

The user asked for a card finding every track with leading zeros. The catch: the scan
keeps numbers as numbers, so "01" and "1" were the same 1 in library.json; only the tag
window read the spelling from the file (`TagReader.ReadNumbers`). A read-only probe on
`AudioFool.Core` over the drive (24,893 of the private cache's tracks still there, 51 s):
309 tracks in 35 albums, 25 padded throughout (Röyksopp, Silent Planet, Karnivool…), 10
partly (tracks 01–09 of *AD:TRANCE 10*, *The White Album*…); by field, track # 113,
track total 105 ("1/06"), disc # and disc total 96 (FLAC, 7 albums). The user picked one
row over a row per field. The same re-read showed ARTIST VS ALBUM ARTIST at None in all
three rows: the user has fixed those 113 since the cache copy was saved.

- **Core**: `Track.LeadingZeros` (bool?, null = not known; omitted from the cache while
  null), set by `TagReader.Read` from the same TagLib file (`LeadingZerosIn`; a file that
  opens but won't parse is false, one that won't open null). Every `Track` copy carries
  it; `WithLeadingZeros` is new. `TagWriter.SaveTags` reads it off the file with the edit
  applied and returns it, so every save (song, album, selection, grid, Find and Replace)
  hands back the track as the file now spells it. `NumberTexts.IsPadded` /
  `HasLeadingZeros` (the tag window's rule, moved to Core). `LibraryCache` version 4: a
  version 3 cache is shown and every file re-read in the background, as for release dates;
  the scanner also re-reads a matching track whose `LeadingZeros` is null (a drive the
  re-read couldn't reach). `LibraryStatistics.LeadingZeros` (`LeadingZeroGap`: albums,
  tracks, share, unknown; filter "Leading zeros", per track).
- **Window**: `StatisticsViewModel.LeadingZeros` (one row) and `LeadingZeroNote`; the
  section in `StatisticsWindow.xaml` under ARTIST VS ALBUM ARTIST. No new tokens.
- **Tests**: 20 new (the scan's note in FLAC and MP3 for each field, a missing file,
  each kind of save, Find and Replace, the re-read of an unknown track, version 4, every
  copy and the JSON round trip, the counts and the filter); `DateAddedTests`' old-cache
  track given `LeadingZeros = false`, since an unknown one is now read again. 1,106 in all.
- **ThemeLab**: `--rereadtags 1` reads the cached library's files again with the scan's
  reader before `--window stats` or any case using the real library (about 50 s).
  Checked as in `design/progress.md`.
- Installed 09:05 (the app wasn't running; 19 files hash-identical). Not yet seen in the
  running app, and the one-time re-read on the user's machine not yet seen either.

### Session 77 (2026-11-10): the playback bar in the cover's colour

The user asked for the phone's Now Playing colours on the desktop, in both themes: the
artist's name, Previous, Play and Next, and the seekbar following the playing cover's
colour (AudioFool-Android 0.12.0–0.14.0). Planned and approved as offered: those four,
plus Play/Pause's ring and glow in Dark (part of the Play button), without the phone's
extras (Repeat and Shuffle when on, a ring in Light, the top glow), which were offered as
"Match Android fully" and not chosen.

- **Core**: `Art/CoverColor.cs`, the phone's `CoverColor.kt` ported with its numbers:
  `Main` (the hue with the most colour in OKLab, greys left out, null under 2% coloured)
  and `Accent` (the same hue at a lightness within `lightnessRange` of the theme colour it
  stands in for, on the side away from the background). Colours are 0xAARRGGBB `uint`s.
  20 tests in `CoverColorTests`, from the phone's.
- **Token**: `playbackBar.coverAccent.lightnessRange` (0.15), both files.
- **App**: `Theming/CoverAccent.cs`, attached `Color`, `Keys` and `FitTo`: puts the
  fitted colour (a frozen brush at the theme brush's alpha, or the theme glow's copy with
  the colour as scRGB) under each named theme key in the element's own `Resources`, where
  its style's and template's `DynamicResource`s find it first; removes them with no
  colour; refits on `ThemeService.Switched`. `MainColorOf` samples the square the bar
  shows. `MainViewModel.NowPlayingCoverColor`, worked out off the UI thread and set with
  `NowPlayingArt`. `MainWindow.xaml`: `NowPlayingArtist` (fitted to `accent.blue`),
  `PreviousButton` and `NextButton` (`control.iconNeutral`), `PlayPauseButton`
  (`control.playPause`, `control.playRing`, `shadow.playGlow`), `SeekBar`
  (`slider.seekFill`).
- **Found by the render**: the bar's art shows a wide cover's left square and a tall
  one's top square (`UniformToFill` keeps WPF's top-left), not the middle the phone uses.
  The colour is taken from the shown square; the display was left alone (not asked).
- **Docs**: spec §6.7 *Cover colour* and the table rows; PS2 Dark spec §7.3; CLAUDE.md's
  colour rule (the exception); README's colour list; `design/progress.md`.
- **Checked**: ThemeLab `--window coveraccent` (new), ALL OK in Light and Dark; a
  switched render 0 pixels from a fresh start both ways; with no cover colour the main
  window and `--window nowplayinglines` 0 pixels from the previous commit, both themes.
  Details and contrast figures in `design/progress.md`. 1,126 tests.
- Installed 09:00 (the app had been closed; 19 files hash-identical). Not yet seen by the
  user on real covers.
- **Then: Play/Pause's glow only while playing** (the user's request; instant, no fade,
  the user's pick; the ring stays). `Theming/PlayGlow.cs`, attached `Lit`, bound to
  `IsPlaying` on `PlayPauseButton`; `theme.transportButton`'s template sets the glow's
  effect by a `MultiTrigger` on `Tag` and `Lit`. PS2 Dark spec §7.3; spec §6.7's line.
  ThemeLab `--window coveraccent` extended (paused, nothing loaded, playing again; the
  drawn arcs round the button change in Dark, not in Light): ALL OK in both. Installed
  11:53, 19 files hash-identical; not yet seen by the user.
- **Then: the album header's artist name in its own cover's colour** (the user's
  request, with a screenshot of *PSY2K*; the header's own cover, the user's pick over
  the playing one). `MainViewModel.AlbumHeaderCoverColor`, set with `SelectedAlbumArt`
  in `LoadAlbumHeaderArtAsync`; `HeaderArtist` in `MainWindow.xaml` with
  `theme:CoverAccent` fitted to `accent.blue`. Spec §6.5 and §6.7, CLAUDE.md's colour
  rule, README. ThemeLab `--window headeraccent` (new), ALL OK in both themes; the main
  window 0 pixels from the last commit except Dark paused's glow; on 60 real albums the
  header and the bar agree to a shade (details in `design/progress.md`). Installed
  12:21; not yet seen by the user.
- Committed `0b9c505` + `d3b73a8` and pushed. **Released v0.11.0** at the user's request
  (version and notes OK'd as drafted): everything since v0.10.0, the Genius window and
  session 76's two Statistics sections included. Version commit `2c1fcdf` (the tag's),
  60.8 MB zip, 19 files, the same list as v0.10.0. Installed (19 files hash-identical,
  the exe reads 0.11.0).

### Session 78 (2026-11-12 to 11-16): the phone's cover-colour changes, and the EQ plan

Written up in session 79 from `design/progress.md`, which session 78 kept; it ended
without a wrap-up, so its work was committed in session 79 (`b5238c3`).

- **The phone's changes of 2026-11-11, copied** (the user: "Could we mimic/copy these
  features over to this desktop version?"; the plan approved as offered). The playback
  bar's artist name takes the seekbar's colour (`accent.playback`, or the cover's colour
  fitted to it; the `type.nowPlayingArtist` token). A black-and-white cover gives a
  neutral grey (`CoverColor.Main` returns a grey at the cover's lightness; Dark uses
  `playbackBar.coverAccent.greyOnDark`, 0.9 OKLab, new in both token files); only no
  cover keeps the theme's colours (making that grey too was offered, not chosen). The
  finder skips black pixels whatever their tint, weighs each pixel by its chroma squared,
  and needs 0.5% coloured pixels instead of 2%. `CoverColorTests` 20 → 26.
- **Then the album header's artist name matches the bar's** (the user, with a TesseracT
  *Crucible* screenshot; "match fully" chosen over keeping `accent.blue` without a cover):
  `HeaderArtist` fitted to `accent.playback`. `accent.blue` is now only the Genius
  window's.
- **Not copied** (declined in session 77, unchanged): Repeat and Shuffle in the cover's
  colour, a ring round Play/Pause in Light, the glow at the top.
- Checked with ThemeLab `--window coveraccent` and `--window headeraccent`, ALL OK in
  both themes. 1,132 tests. Installed. Spec §6.5 and §6.7, PS2 Dark spec, CLAUDE.md's
  colour rule, README. For the user to judge: in Light the bar's teal artist name is a
  little harder to read than the old blue (3.2:1 against 4.7:1 on `panel.bg`).
- **The equalizer plan** (the user: "I wonder if there's a way to build in an equalizer
  like Equalizer APO?"): `docs/equalizer-plan.md`, written for the next session.

### Session 79 (2026-11-16): a built-in equalizer

Built from `docs/equalizer-plan.md` in its three pieces; that file keeps the design, the
measurements and what each piece verified. Committed `87f7574`.

- **The user's calls**, asked in one go before any code, all as recommended: the EQ runs
  in Bit-Perfect too (over the exclusive connection; the readout says "· EQ"; the
  Bit-Perfect chip keeps its meaning); DSD over PCM skips it, Shared DSD gets it;
  remembered across launches; Peace's presets read in place plus AudioFool's own folder;
  an EQ chip and menu (the other options offered: EQ in Shared only, DSD converted to PCM
  with EQ on, starting off each launch, a settings-window entry).
- **Core** (`Equalizer/`): `Biquad` (peak and shelves, ported from Equalizer APO's own
  `BiQuad.cpp` / `BiQuadFilter.cpp`, read from its GitHub mirror, including the default
  shelf slope and the LS/HS corner-frequency shift), `EqDesign` (a preset at one rate,
  0 dB and above-Nyquist bands left out), `EqProcessor` (double state, no allocation),
  `PeacePresetReader` (peak sliders, preamp, `[Disabled]`; Peace's `[Filters]` codes are
  undocumented, so a moved slider with one is unsupported), `EqualizerApoTextReader`
  (AutoEq's format, Equalizer APO's own parsing rules), `EqPresetLibrary`.
- **Engine**: `OutputChain.ApplyEqualizer` between the seek fades and the volume, a
  10 ms crossfade on any change, nothing touched with no design, a block that starts on
  DoP untouched; `AudioEngine.Equalizer`; `TrackEnd`: DoP and PCM don't splice while the
  EQ is on; the readout's "· EQ"; `eq:` log lines and the minute line's time and clip
  count.
- **UI** (the user approved the proposal as offered): the EQ chip between Theme and
  Bit-Perfect, tokens `status.eqOff` / `status.eqOn` with Bit-Perfect's values; the menu
  (Off, Peace's presets, the own folder's, Open EQ Folder…), only supported and non-flat
  presets; `AppSettings.EqualizerPreset` / `EqualizerFolder`. The first render showed no
  tick: WPF-UI draws it only on a checkable item, which also gives every row a box, as the
  Libraries menu has. Then, at the user's request, **Open Peace…** (Peace, not Equalizer
  APO's Editor, which edits the live system config; offered and approved) and an edit to
  the preset in use taken up as the menu opens. Taking it up when AudioFool is switched
  back to was offered, not asked.
- **Checked**: 56 new tests (1,188). A headless probe (shared, muted): EQ off
  bit-identical; EQ on bit-identical to the processor offline after the fade; switches no
  sharper than the same audio unswitched; a gapless join bit-identical with the state
  carried over; 0 clipped samples with IER-M9; worst block 1.8 ms. Real DoP not probed (it
  needs exclusive mode). ThemeLab `--window equalizer` (new) ALL OK in both themes.
  Installed (19 files hash-identical); not yet seen by the user.
- **Found on the way**: the "allocates nothing" tests (`VisualizerFeedTests`,
  `SampleTapTests`, as `LiveSpectrumTests` before) fail now and then; not chased (asked,
  no answer yet).

---

### 2026-11-20: v0.12.0 released

- Code `3da522d` (shuffle buttons, Settings submenu, the logo menu renamed to Library
  Statistics and Listening History, the About row's update check) and docs `5e9ecac`.
  **Released v0.12.0** at the user's request (version and notes OK'd as drafted):
  everything since v0.11.0. Version commit `2fff6ad` (the tag's), 60.8 MB zip, 19 files,
  the same list as v0.11.0; GitHub's `releases/latest` answers v0.12.0 with the zip the
  update check looks for. Sessions 80 and 81's own notes are still to be written here.

### 2026-12-02: session 85, Listening History on AudioFool's own record; Last.fm removed

- **Why**: Last.fm put reading a user's history behind Pro on 2026-12-01. The user asked
  for AudioFool's own listening history from both apps, with plays and minutes, and
  Last.fm replaced completely. Their calls: sync through a private GitHub repository, a
  play = a minute heard (a shorter song to its end), Last Month = 30 days, Last Year =
  the previous calendar year.
- **Built**: `Core/History` (the record, `ListenTracker`/`ListenRecorder`, month files
  per device in `%LOCALAPPDATA%\AudioFool\listens\`, `ListenStats`, `GitHubContents` and
  `ListenSync`); Listening History rebuilt on it; Settings › History Sync… in place of the
  Last.fm window; Last.fm's code, chip, settings and tests removed. Contract with the
  phone: `docs/listening-history.md`. Commit `1ad26d4` (with session 84's Lyrics and art
  zoom, never committed until then).
- **Live**: the repository `mpaulrenlund/audiofool-listens` (private; created with `gh`
  after the user signed in as mpaulrenlund; `gh` left active as marcusrenlund). The first
  real sync uploaded `desktop-2026-12.json` and read back identical.
- **Last.fm history imported** with `tools/lastfm-import` from the user's lastfm-to-csv
  export: 13,220 scrobbles (7 Dec 2025 to 2 Dec 2026) as `lastfm-<month>.json`, minutes
  estimated from library lengths (83% matched, the rest the average). The first import
  merged 1,005 pairs of scrobbles sharing a second; fixed (a millisecond apart) and
  replaced with `--replace` before the desktop had pulled it. Year to Date in the app
  (12,492 plays) matched a count straight from the CSV.
- **AudioFool-Android**: planned in its `docs/listening-history-plan.md` and built in its
  own session (its 0.25.0, on both phones, sync confirmed by the user).

### 2026-12-03: v0.13.0 released

- **Released v0.13.0** at the user's request (version and notes OK'd as drafted):
  Listening History on its own record with History Sync, Lyrics, the cover viewer's zoom,
  the UI/UX review's fixes, Last.fm removed. Version commit `7e54514` (the tag's),
  60.9 MB zip, 19 files, the same list as v0.12.0. 1,303 tests passed.
  Installed over the installed copy (hashes identical). The user's calls this session:
  everything offered was taken (GitHub sync, the Last.fm import with estimated minutes,
  the six periods, a short song as a play when heard to its end, 0.13.0 and its notes);
  nothing was turned down. Lyrics (session 84) is still to be tried by the user.

### 2026-12-03: the in-app update's "Access to the path is denied" on the home PC

- **The first real in-app update** (v0.12.0 → v0.13.0, logo menu → Refresh) on the user's
  home PC failed: "Couldn't install AudioFool v0.13.0. Access to the path is denied.
  Nothing was changed." No code changed this session.
- **Cause:** the rename of an installed file to `.old` in `UpdateInstaller.Swap`. Checked
  with a .NET 10 probe against a folder denied delete/write: only `File.Move` gives that
  message without a path; `File.Copy` and `File.Create` name the file. So Windows refused
  to let AudioFool rename its own files where it ran from: a protected folder such as
  Program Files (most likely), or security software's folder protection. The rollback
  worked as designed.
- **The user's calls:** they moved the home PC's copy to `%LOCALAPPDATA%\Programs\AudioFool`
  and will try Refresh again when the next release is out. **Turned down (for now):** a
  pre-check of the app folder before downloading, with an error that names the folder.
  Also offered, not picked: asking for administrator rights (UAC) for the swap only, to
  allow an install under Program Files.

### 2026-12-03: session 86, Statistics in three columns; Keyboard Shortcuts window; the logo's click area

Three UI changes, each planned, approved by the user as offered, built, checked in
ThemeLab in Light and Dark, and installed. The user hasn't seen them in the app yet. The
design decisions are in `design/progress.md`.

- **Library Statistics reorganised.** The tiles are Artists, Albums, Tracks, Playtime,
  On Disk (the user's order and wording). Three columns, in the user's grouping: files
  (File Types, Audio Quality, Quality Check), tags (Missing Tags, Albums That Disagree,
  Artist Vs Album Artist, Leading Zeros), covers (Extra Covers, PNG Covers, Cut-Off
  Covers). The window widened from 900 to 1,200 px (minimum 960); Listening History got
  its own size tokens and stays 900.
- **Tracks by Decade moved to Listening History**, under Top Albums. It still counts
  the library's tracks, not plays, so it ignores the period, and a click still narrows
  the library (`LibraryStatistics.DecadesOf`, `ListeningRow.Filter`). **Offered, not
  picked:** counting plays per decade for the chosen period instead.
- **Keyboard Shortcuts got a window of its own**: Logo menu › Settings › Keyboard
  Shortcuts…, 640 px wide (`ShortcutsWindow`), with one panel per group and every
  description on one line. It left Statistics, where in the narrower third column five
  descriptions had wrapped. No shortcut key of its own.
- **The logo menu's click area** (the user: "way too many misclicks"; nothing to change
  visually). The item's own target was 32 × 28, smaller than the logo. An invisible
  area behind it now reaches from the window's left edge to 10 px short of the search
  box (`titleBar.logoHitGap`), and the title bar's full height: 77 × 44. WPF-UI calls
  everything outside its header's bounds the caption, so the area needed a WM_NCHITTEST
  hook that answers before WPF-UI's. An `HwndSource` asks its hooks last-added first,
  and only adding it after the title bar had loaded worked (*Title bar layout* in
  `docs/architecture.md`). The resize border is untouched. Renders before and after
  are pixel-identical in both themes. `ThemeLab --menu 1` now measures the click area
  with Windows' own hit test.
- **Checks**: 1,303 tests. ThemeLab `--window stats`, `--window listening` (new decade
  checks), `--window shortcuts` (new) and `--menu 1` (extended).

**Later the same day** (commits `2ff5703`, `f53414c`; details in `design/progress.md`):
Listening History went to four columns (TOP ARTISTS, TOP ALBUMS, TOP TRACKS, RECENTLY
PLAYED), 1,500 px wide, with Close and the sync line under RECENTLY PLAYED, and fits its
cards once they load. **The user's call:** Tracks by Decade removed from the app
altogether (its filter too; `LibraryStatistics.DecadesOf` stays in Core). A press beside
the logo now leaves the menu open on release (`HookLogoAreaRelease`). Statistics no
longer opens taller than its cards (a second fit once on screen).

### 2026-12-07: session 87, Listening History's SUMMARY card; the status bar centred

- **SUMMARY card** under TOP TRACKS in Listening History (the user's request, from a
  "Wrapped" picture; committed `7d050e7`): the top artist's cover (their most-played
  album the library holds), the top five artists and tracks side by side, and the
  period's minutes. Follows the period; nothing clickable. **The user's calls:** no genre
  (AudioFool has none), no Plays beside the minutes, the reference's salmon text and swirl
  background left out. Checked in ThemeLab, Light and Dark, 100/125/150% and the 960
  minimum. **Not verified:** a real cover from the drive, and the installed app.
- **The status bar centred** (the user's request, plan approved as offered; `badb7c4`).
  The chips sat 13 px under the playback bar and 5 px above the window's bottom: the
  playback bar's 8 px bottom margin came before a 36 px status bar that centred them in
  its own height only. `layout.playbackBarBottomMargin` 8 → 0 and `statusBarHeight`
  36 → 44, both token files: the same strip, 9 px each side. **Offered, not picked:**
  dropping the margin and keeping 36 px (5 px each side, cramped). Spec §2 and §6.8.
  ThemeLab in Light and Dark: chips 865–891 in a 856–900 strip; a pixel diff against
  the old build changed nothing above the status bar. 1,303 tests. Installed with
  `tools\ship.ps1`; not yet seen by the user.

### 2026-12-07: session 88, the mini player

- **The mini player** (the user's request, with a screenshot of a small dark strip:
  "similar to this picture, but please include the Album name below the Artist. CTRL+U";
  committed `62384c3`). Ctrl+U or the logo menu's Mini Player hides the main window and
  shows a 340 px always-on-top window: cover, title, artist (the seekbar's colour),
  album, flat Previous/Play/Next, and a thin progress line that seeks on a click. Ctrl+U
  again, a double-click or closing it brings the main window back; a second start of
  AudioFool does too. Spec §6.11; design/progress.md, *The mini player*.
- **The user's calls:** the plan approved as offered (Ctrl+U swaps the windows, always on
  top, the cover's colour as on the bar, follows a theme switch, a menu row and a
  Keyboard Shortcuts row); then **it opens in the main display's bottom-right corner
  every time**, not where it was last dragged (offered both). **Offered, not picked:**
  removing the shadow Windows draws round it (a frameless window has none, but the
  rounded corners might go with it), and the cover's own small shadow: both stay.
- **Choices of mine the spec didn't settle:** 52 px cover; no hover colour on the icons;
  no handle or times on the progress line; only the playback shortcuts work inside it.
- **Found in checking:** WPF-UI's window style gave it a 460 × 320 minimum (an empty
  panel under the line); `MinWidth`/`MinHeight` 0 on the window fixed it. Its first
  sizes aren't its own, so it is put back on the corner each time its height settles,
  until dragged.
- **Verified:** 1,306 tests (3 new, `MiniPlayerPlacement`). ThemeLab `--window
  miniplayer` (new; the window shown cloaked through `MainWindow.ShowMiniPlayerWindow`
  and `ShowMainAgain`, which only ThemeLab replaces) ALL OK in Light and Dark: Ctrl+U in
  and out, 340 × 96 placed 16 px in from the work area's corner, text, colours with and
  without a cover and after a switch, a long title trimmed. `--shortcuts 1` all OK; 0
  unpainted pixels. Installed with `tools\ship.ps1`; **not yet seen by the user** in the
  real app.

### 2026-12-08: session 89, the seekbar waveform taller; cover art for a single song

- **The seekbar waveform** as tall as Play/Pause, 28 → 60 px (`6366f4b`).
- **Cover art in the song's Edit Tags window** (the user's request: an album whose songs
  have different covers; plan approved as offered; `367b3ec`). The single-song window has
  the album window's cover block (preview, Choose Image…, Search Internet…). Save writes
  the picture into that file only, as its only picture; the folder's cover file and the
  album's other songs stay as they are. Save Embedded Art stays album-only. The cached
  pictures are dropped, so the playback bar and the album picture follow.
  design/progress.md, *The song tag window has the cover block too*.
- **Verified:** 1,306 tests; ThemeLab `--window trackart` (new) ALL OK; the song window in
  Light and Dark on a real track; the album and selection windows unchanged to the pixel.
  **Not yet tried by the user** in the real app.

### 2026-12-08: v0.14.0 released

- **Released v0.14.0** at the user's request (version and notes OK'd as drafted): the mini
  player, cover art for a single song, a Keyboard Shortcuts window, Listening History's
  four columns and SUMMARY card, Statistics in three columns, the taller waveform, the
  status bar centred, the logo's bigger click area and its menu fix (sessions 86–89).
  Version commit `6db23ad` (the tag's), 60.9 MB zip, 19 files, the same list as v0.13.0.
  1,306 tests passed. Installed over the installed copy (hashes identical).

### 2026-12-08: the in-app update's ManagedBass.Mix error; v0.14.1 released

- **The home PC's v0.13.0 → v0.14.0 update** (the user's screenshot): after Install,
  "AudioFool hit an unexpected error", `FileNotFoundException` for `ManagedBass.Mix`
  from `AudioEngine.Stop` in `InstallUpdateAsync`. The swap had finished; closing and
  reopening runs v0.14.0.
- **Cause:** the published app is one self-contained, compressed file, and each assembly
  (the framework's too) is read from AudioFool.exe by name the first time it's needed.
  After the swap that name is the new release's exe, so an assembly not read yet can't
  load. Nothing had been played, so ManagedBass.Mix hadn't been. A single-file probe
  with the same publish flags (scratchpad `swapprobe`) failed the same way, including for
  framework assemblies; loading only the first one early didn't bring its own references.
- **Fix** (`d08a2c5`): `UpdateInstaller.LoadEverything` walks the app's references
  and loads them all before `Swap` (the probe: 58 assemblies, under 0.1 s, then passed);
  the engine is stopped before the swap. Limit: an assembly loaded only by name at run
  time (reflection, BAML, satellite resources) isn't covered. 1,307 tests (one new).
- **Released v0.14.1** at the user's request (version and notes OK'd as drafted). Version
  commit `563ce68` (the tag's), 60.9 MB zip, 19 files, the same list. Installed (hashes
  identical). Updating to it still runs v0.14.0's updater: the notes say to play a song
  first, and to reopen AudioFool if the error shows anyway.

### 2026-12-10: session 90, a cleanup review; four fixes from it

- **Before this session** (`4270b74`, not logged then): the main window calls
  `AudioEngine.Silence()` at the start of closing, so the music stops with the click on
  X rather than 2-3 s later, after the exit saves.
- **The review** (the user's request: cleanup and technical debt). Four reviewers took
  Core playback, the rest of Core, the WPF C#, and the XAML / tokens / tools / tests; the
  main claims were re-checked by hand. Written up, ranked, in `docs/cleanup-review.md`.
  Baseline: one compiler warning (CS8620, `LocalLyrics.cs:129`), 1,307 tests, the theme
  rules fully kept, little dead code. The debt is mostly size (`MainViewModel` 2,900
  lines, `MainWindow.xaml.cs` 1,650, `AudioEngine` 1,750 untested, ThemeLab's 3,000-line
  `Main`) and copy-paste (`Track`'s seven copy methods, name matching 3-4 times, five
  HttpClient setups).
- **Four bugs it found, fixed at the user's go-ahead** (`f17f2fa`):
  - **A freeze at a song's end.** The END sync, on the device's thread inside a pull,
    waited for `_gate` without a limit, while Pause, Next, Stop, a save and quitting
    hold `_gate` around BASS calls that wait for that pull. Measured with the new
    ThemeLab `--window gatefreeze`: `BassWasapi.Stop(true/false)`, `MixerRemoveChannel`
    and `BassWasapi.GetData` under the lock across a track's end never returned, nor did
    the engine's own Pause, Next and Stop. The END sync now waits at most 50 ms, then
    leaves the rest of the pull silent and hands the end to the next pull
    (`_endPending`, `NotePullStart`). After: every call returns in under 80 ms, Pause
    holds on the ended song and Resume plays the next, Next plays it, Stop stops.
    *The END sync and the engine's lock* in `docs/architecture.md`.
  - **The X during a save of the playing song started it again** (from `4270b74`):
    the save's hand-back restarted the device while closing waited for it. `Silence()`
    now sets `_silenced`; `PlayCore`, `Reacquire`, `Resume` and `PrefetchAfter` check
    it. ThemeLab `--window quitsave` (new) fails on the engine before the fix.
  - **Song rewrites not on the disk before the swap:** `FileSwap.Replace` now flushes
    the copy for every caller (the cover clean-ups had none; `TagWriter`'s own flush
    dropped), and the PNG cover converter writes through the new `FileSwap.WriteNew`.
  - **Background faults lost:** the end-of-track and prefetch work go through
    `AudioEngine.RunLogged` (playback.log; the end of a track stops rather than show
    Playing over silence), `App` logs `UnobservedTaskException`, and `AlbumArtService`
    has one decoder catch list and turns any other load fault into a logged "no cover",
    so a failure is no longer cached and thrown again for every row.
- **Verified:** 1,310 tests (three new `FileSwapTests`); ThemeLab `quitsave`,
  `gatefreeze` (each call), `queueend`, `splice` on two real FLACs ("joined 164 frames
  into the block"); with the user's OK the Bit-Perfect probes `ratechange` (0 ms
  dropped), `ratechange --stopinwait 1`, `lend` and `playbackfixes`, all passing.
  Installed with `tools\ship.ps1` (19 files, hashes identical; AudioFool wasn't running);
  pushed. **Not yet seen by the user.**
- **The user's calls:** asked for the review; "fix them" for its three bugs; "start on"
  the suspected freeze; OK'd taking the DAC for the Bit-Perfect probes; commit, install,
  push. Still open: which cleanup items next (HANDOFF step 6), whether `ScanOnStartup`
  (never read by the app) goes or gets wired up, the " - " → " · " wording in ~14
  messages, and whether to chase the flaky tests (a likely cause in the review, §8).
  Nothing was turned down.

### 2026-12-10: session 91, the user's confirmations

- **Confirmed by the user** ("Everything from this list is working correctly"): session
  90's fixes (play, Pause, Next and Stop as usual; closing during a save of the playing
  song); the Genius window (session 75); the equalizer (sessions 79–80); sessions 86–88
  in v0.14.0 (the mini player, the status bar centred, Listening History's SUMMARY card,
  Statistics' three columns, Keyboard Shortcuts, the logo's click area); and the close X
  since the safety net (no ignored click, the window buttons still highlight on hover).
- **HANDOFF:** the Genius step and the close-X step retired (below, *Retired from
  HANDOFF.md, 2026-12-10, session 91*); the remaining steps renumbered 0–4 (the cleanup
  review is now step 4, the smaller items step 3). Still to try: session 89 and the
  older lists not named above.
- **The cleanup review's quick sweep** (the user's request; `ScanOnStartup` deleted, the
  user's call). What went, what stayed and why: `docs/cleanup-review.md`, top. In short:
  dead code removed, stale comments fixed, the CS8620 warning gone (0 warnings), the five
  web clients set up by `AppHttp` with a User-Agent carrying the app's version, the four
  stores' failed saves logged to playback.log, and the flaky "allocates nothing" tests
  fixed (no tiered JIT in the test project; `Allocations.Fewest`), with the tests' log
  lines sent to a temporary file. Verified: Release build of the solution and ThemeLab;
  1,310 tests, three runs; the four allocation tests, 15 fresh runs, no failure.
  Installed with `tools\ship.ps1` (19 files, hashes identical; AudioFool wasn't
  running); committed and pushed.

### 2026-12-14: session 92, YouTube comments in the Genius window

- **The request:** "In the Android version of AudioFool, on the Genius screen, we
  appended the top 20 highest liked comments from the official YouTube music video of
  the song. Can we replicate that feature here?" The plan (the phone's behaviour as it
  is, a key window under Settings, the key encrypted in settings.json) was approved as
  offered.
- **Built** (`e0d6cee`): YOUTUBE COMMENTS last in the Genius window, only when Genius's
  page links a video (`youtube_url`, else `media`); YouTube's 100 top comments
  (`commentThreads`, `order=relevance`), the 20 most-liked shown, kept per video for the
  run; lines for no key (**Add a Key…**), loading, none, comments off, a refused key
  (**Change the Key…**) and no network (**Try again**); **Open on YouTube**.
  **Settings › YouTube…** (`YouTubeKeyWindow`, History Sync's parts): checks the key's
  shape, then YouTube once (`i18nLanguages`), keeps it only if taken (a used-up key
  counts), `AppSettings.YouTubeApiKey` DPAPI-encrypted, sent only in the
  `X-Goog-Api-Key` header; **Remove Key**. Core in `AudioFool.Core/YouTube/`, ported
  from the phone's `core/.../youtube/` with its tests. No new tokens or colours.
- **Verified:** 1,357 tests (47 new). ThemeLab `--window genius`, extended over a
  made-up YouTube, in Light and Dark (run by a subagent): every new state rendered and
  looked over, all new checks OK after fixing three wrong checks in the test itself.
  Installed with `tools\ship.ps1` (19 files, hashes identical; AudioFool wasn't
  running). The user tried it with their key: "It works." Committed and pushed.
- **The user's calls:** approved the plan as offered; install; commit and push. Not
  taken up (offered, no answer): fixing ThemeLab's stale "Genius… sits just under
  Analyze…" check, and changing the phone's "the desktop has no YouTube" comment and
  spec line. Nothing was turned down.

### 2026-12-14: session 93, the Spotify history and a Year menu

- **The request:** "I downloaded my spotify listening history … is it possible to import
  this data into AudioFool for the listening history screen? If so, we'll probably need
  a year dropdown." The export is at `D:\my_spotify_data` (Extended Streaming History:
  nine `Streaming_History_Audio_*.json`, May 2019 to 4 Dec 2026, 75,284 song streams;
  the Desktop copy the user first named was an empty folder).
- **Measured first:** 81% of Spotify's plays since 7 Dec 2025 were already in the
  Last.fm import (Spotify scrobbled to Last.fm), so importing all of it would count them
  twice. 62–68% of the plays are songs in the library (Last.fm's was 83%).
- **Built** (`401e6dc`): `SpotifyImport` (Core) and `tools/spotify-import`, the Last.fm
  tool's shape: real heard time (`ms_played`), start = `ts` less `ms_played`, songs only,
  under a second left out, a stream another device holds (same song, start within
  5 min) left out, same-millisecond starts nudged in a fixed order. Listening History's
  **Year** word after All Time (period-word look plus a `ChevronDown16`; tokens
  `listeningHistory.yearChevronSize`/`yearChevronGap`, both files): the app's context
  menu of years holding a play, newest first, ticked; a year shows that calendar year,
  local time (`HistoryPeriods.YearRange`/`Years`, `ListeningHistoryViewModel.SelectYear`).
- **Imported:** a dry run, then the real run into `mpaulrenlund/audiofool-listens`
  (token from `gh auth token --user mpaulrenlund`, never printed): 64,875 listens,
  37,780 plays, about 147,000 minutes, 92 `spotify-<month>.json` files; 2,384 streams
  left out as already in Last.fm's. A second dry run found all 64,875 there and nothing
  new to add.
- **Verified:** 1,362 tests (5 new). ThemeLab `--window listening`, extended with the
  Year word, the menu (rendered off-screen, never opened on the desktop) and 2025 chosen,
  in Light and Dark (run by a subagent): ALL OK, looked over, nothing clipped; `empty`
  and `local` ALL OK. Installed with `tools\ship.ps1` (hashes identical; AudioFool had
  been closed by then). Not seen by the user yet; the phones not checked.
- **The user's calls:** keep Last.fm's copies and leave Spotify's out (offered against
  cutting the import off at 7 Dec 2025); the Year menu as planned; install; commit and
  push. Incognito plays (~300) were included as offered, with no objection. Nothing was
  turned down.

### 2026-12-20: session 94, the visualizer, our own engine

- **The request:** "I'd like to explore implementing a Milkdrop type music visualizer
  as a part of this app. We've tried this before, but I'd like to get this included at
  this point." Compared, with research agents (projectM left out, as decided in session
  65): our own engine; MilkDrop 2 Web (Ryan Geiss's WebGPU port of MilkDrop 2.25c,
  released 2026-12-07, 1,799 presets, `set_pcm` for a host's sound) in WebView2, with
  butterchurn as the WebGL fallback; the original MilkDrop (MilkDrop3 3.37: WASAPI
  loopback only, so blind in Bit-Perfect; C++ and DirectX 9 to embed). Recommended and
  chosen: our own, since any engine playing MilkDrop's presets keeps their loose beat
  (session 58's measurements). Asked whether MilkDrop presets would work: not in this
  version (8,251 of the old pack's 9,795 carry their own shader code); the engine is
  built in MilkDrop's terms so a preset reader can come later.
- **Built** (Core, tested): `Visualizer/BeatDetector` (the kick: the low end as one
  stream across frames, 4 ms blocks), `MilkValues` (MilkDrop's per-frame variables and
  defaults), `WarpGrid` (its grid and arithmetic, checked against its BSD source),
  `MilkGeometry` (wave modes 0, 6, 7; custom shapes; borders; darken_center),
  `SceneInput`/`VisualizerInputs`, `Scene` (Tunnel, Smoke, Rings),
  `SceneDirector`/`MilkFrame`; `VisualizerFeed.LeadSeconds`. App: `Visualizer/MilkShaders`
  (MilkDrop 2's shader environment), `MilkRenderer` (Direct3D 11 through Vortice 3.9.0),
  `VisualizerHost` (child window, own thread). Back from `b30812c`, adapted: the window
  (Right/Left scenes, the level number always a popup), the chip, Ctrl+Shift+F, the
  settings, the tokens (not the bars'), the Keyboard Shortcuts rows, ThemeLab
  `--window visualizer`; new ThemeLab `--window scenescore`. Details: docs/architecture.md,
  *The visualizer*; design/progress.md.
- **Measured:**
  - d3dcompiler_47 with backwards compatibility compiles Direct3D 9 `sampler`/`tex2D` for
    ps_4_0 and ps_5_0, so MilkDrop's HLSL needs no translating.
  - The beat: every kick of a 120 BPM loop found once, within 25 ms, at 30, 60 and 144
    frames a second, with uneven frames and under loud chords; hi-hats, chords and a
    held bass note give none.
  - The beat score (R², 12 s after 4 s, intensity 5 / 1 / 10): Tunnel 0.66 / 0.56 /
    0.88, Rings 0.64 / 0.59 / 0.54, **Smoke 0.36 / 0.46 / 0.33, under the 0.5 bar**: its
    light swells about 25% and its motion about 65% between beat phases, but its slow
    drift is most of its change. The first run found Smoke flat white (floating-point
    trails piling past 1): fixed with MilkDrop's 0 to 1 ceiling on the warp; then a soft
    knee, a calmer swirl, a push and a stronger ripple took it from 0.09 to 0.36.
  - About 1 ms a frame at 320 × 180 with read-back, on the NVIDIA RTX PRO 500.
  - ThemeLab `--window visualizer` in both themes and the main window against HEAD: see
    design/progress.md (ALL OK; only the chip differs). Keyboard Shortcuts: right;
    ThemeLab's expected groups updated.
  - **The first check put the visualizer on the user's screen**, top left, for about
    13 s at 17:32 (no focus taken; its level popup showed twice): it centres on the main
    window, which ThemeLab keeps off-screen, so it was clamped onto the monitor. Fixed:
    `VisualizerWindow.MakeQuiet` cloaks it before it is shown and never opens the popup,
    and ThemeLab stops at once if it isn't cloaked. Re-checked with a window poll every
    500 ms: nothing on the screen, ALL OK. (docs/traps.md has the trap.)
  - 1,406 tests (49 new); build 0 warnings; publish 19 files (Vortice is inside the
    exe).
- **Installed** with `tools\ship.ps1` (19 files, hashes identical; AudioFool wasn't
  running). For the user's look: `1 Click every second.wav` and `2 Drum loop 120
  BPM.wav` in `C:\Users\MarcusRenlund\Music\AudioFool visualizer test\`, outside
  the library.
- **The user's look (2026-12-21):** "Something's off", then: "It's on beat now. I had bit
  perfect turned on. It's on beat when bit perfect is off." So: **on the beat in shared
  output; off the beat in Bit-Perfect**, an open bug, not investigated (HANDOFF lists the
  suspects). The log of that look: Direct3D 11 on the NVIDIA chip, 960 × 492, opened at
  182,182 (session 58's saved place, the same settings key), no errors, no gaps.
- **The user's calls:** our own engine (recommended) over MilkDrop 2 Web in WebView2
  (butterchurn as its fallback) and the original MilkDrop (not recommended: blind in
  Bit-Perfect, C++ and DirectX 9); built in MilkDrop's terms so a preset reader can come
  later (offered: formula-only presets in about two sessions, shader ones a few more;
  to decide after living with the scenes). The plan's picks, approved as offered: the
  chip left of Theme and Ctrl+Shift+F; a scene change about once a minute, Right/Left
  with no text; each scene its own calm colours (the playing cover's colour offered for
  a later round); no frame-rate setting. projectM stayed out (session 65's call).
  Committed on wrap-up.

### 2026-12-22: session 96, six more visualizer scenes

- **The request:** "Is now a good time to make a bunch of varied visualizer templates?"
  Answered yes, six first rather than many, after one engine addition; "Build the six".
- **Built:** `Scene.WarpShader` with `MilkFrame.WarpShader` / `BlendsWarp`, both warps drawn
  during a change; `_decay` and `_frames` in the shaders' environment;
  `MilkRenderer.Prepare` (shaders compiled ahead on another thread); `MilkShape.Streak`;
  `ShaderScenes.cs` with the six. ThemeLab: `--window scenesheet`, `--intensity` and
  `--scene` for `scenescore`, every scene stepped through in `--window visualizer`.
- **Found on the way:**
  - **Samplers in the wrong slot.** Session 94 took a shader's texture and its sampler to
    share a slot; the compiler numbers them apart, by first use. Ink and Starfield were
    the first scenes where they differed: Ink had a hard frame round it (reads past the
    edge came back from the other side) and Starfield's cloud ran in streaks (its noise
    held at the edge). The streaks were first taken for the noise's grids lining up; a
    probe of the noise alone had come out clean, since with one sampler the slots agree.
  - **The window check's first "stalls" (up to 284 ms) weren't the picture's:** it timed
    them from ThemeLab's UI thread. On the visualizer's own thread the longest is 17 ms.
  - Ink's first flow read its slopes from blur level 2, too fine at 2560 × 1440: jagged
    outlines. Level 3, with the mixing scaled to the height, is smooth.
  - Stars drawn as dots can't keep up with a kick's surge, however many: a line from the
    last place to this one does.
- **Measured:** design/progress.md, *Six more visualizer scenes*.
- **Installed** with `tools\ship.ps1`. Committed `5b7b25f`.
- **The user's verdict** (2026-12-22), asked whether all six stay once watched with real
  music: "Keep all six". Smoke, the default intensity and the window's opening place are
  still to be judged.

### 2026-12-27: session 97, "Q2" in Recently Played

- **Why:** the Shanling Q2 player's own app (a separate project) began uploading its plays
  to the shared listening record that day, as `q2-<yyyy-MM>.json`. `ListenLog` took the
  files as they were; only the label was missing, so the plays looked like this PC's.
- **Built:** `ListeningHistoryViewModel.Q2Device`, and `MakeRecentRow` names the device from
  one switch. ThemeLab's listening case has a Q2 play, and its label checks now compare each
  recent row with its play's device (before: some row ends in "Phone", some row doesn't).
- **In the contract** (`docs/listening-history.md`): device `q2`, and that its time heard is
  an estimate, from start times only.
- **Measured:** design/progress.md, *"Q2" on the Shanling Q2 player's plays*.
- **Installed** with `tools\ship.ps1` (19 files, hashes identical; the app wasn't running).
  Committed `48219d7`.

## Reference notes retired from the handoff


### The visualizer and the projectM trial (sessions 58–59; removed in session 65)

Retired from the handoff when the user dropped the visualizer (session 65). The
window, projectM host and preset tools can be read in git at `b30812c`; the Core
groundwork (hearing clock, tap, `TapConverter`, `LiveSpectrum`, `VisualizerFeed`)
is still in the code. Below: the handoff's session 58 summary, then its next step 5,
as they stood.

- **58** (2026-10-19, finished 2026-10-20): **visualizer: groundwork built and
  confirmed; projectM runs for the user; beats made visible.**
  - **Where it stands:**
    1. projectM runs for the user: "projectM 4.1.6 on NVIDIA RTX PRO 500 … 9728 of
       9795 presets". The pack is beside the exe (9,795 presets, 68 textures, 67
       screened out, the six DLLs).
    2. **The user's first verdict:** they "couldn't tell if the visualizer was doing
       anything related to the beat". Measured why (HISTORY, session 58): the feed is
       right and on time, the old Up/Down did nothing in 4.1.6, and only ~6 of 20
       random presets clearly pulse.
    3. **The user chose:** keep projectM, play only presets that pulse, make Up/Down
       real. Built: **`BeatShaper`** (Up/Down turn the quiet between beats down in the
       copy of the sound handed to projectM, never the DAC's; swing 2.0 at 5, ×1.25 a
       step; `playback.log`'s projectM line ends "beats shaped at intensity N"),
       **`no-beat.txt`** (left out by `PresetLibrary.Playable()`), and
       **`tools/presetscreen`** (see *The preset screens* under next step 5).
    4. **The beat screen is done** (2026-10-20 14:19, after two restarts; HISTORY has
       the story): all 9,728 OK, **5,005 kept at R² ≥ 0.25**, 4,723 in `no-beat.txt`.
       Kept at other cutoffs: 0.10 6,789 · 0.15 6,077 · 0.20 5,538 · 0.30 4,485 ·
       0.40 3,496 · 0.50 2,380. `PresetScreen cutoff <R²>` rewrites the list in
       seconds, no rescreen. The visualizer reads it each time it opens; no reinstall.
    5. The user last opened the visualizer at intensity 1 (2026-10-20 06:52, from
       `playback.log`), probably left there by Down presses while Up/Down did nothing.
       5 is the default; told them to press Up.
    6. **Next:** the user watches again. Does it follow the beat now, and is 5 the right
       default? Record the verdict here and in HISTORY, then decide whether projectM
       stays (next steps, 5).
  - **A long job belongs in a Terminal tab**, not a background shell of Claude's
    session: those end with the session (see *Background shells end with the session*
    under Gotchas). A closed lid or sleep stops it too.
  - **Why projectM never started for the user:** see *Claude's shells and AppData*
    under Gotchas. The presets Claude cloned into AppData went into the Claude app's
    private package storage, invisible to AudioFool.
  - **The plan, settled with the user** (see next step 5): build the groundwork with a
    placeholder picture, then try projectM.
  - **Built: the hearing clock.** The seek bar, the time and the scrobbler follow what
    the speakers play (`AudioEngine.Heard`, via `Core/Playback/HearingTimeline`), not
    the decoder ~200 ms ahead.
  - **Built: the tap** (`SampleTap`, `AudioEngine.TryReadHeard`), not used by anything
    yet. With it on, the probe found the DAC's samples bit-for-bit unchanged, PCM and
    DoP.
  - **Built: the visualizer window** with placeholder bars. It opens from a new status
    bar chip left of Theme, or Ctrl+Shift+F; fullscreen by double-click or Alt+Enter.
    Installed and committed. **Confirmed by the user:** the bars land on the clicks,
    and Bit-Perfect, DSD and fullscreen are "all fine". The click tracks are deleted.
  - **Built: the live analysis** (`Core/Analysis/LiveSpectrum`, the intensity
    setting), now used by the window. On *Money*, DSD and BASS's PCM of it look the
    same through the whole chain: bands within 0.08 dB, bass/mid/treble correlated
    1.000.
  - **Built: the conversion** (`Core/Analysis/TapConverter`), not used by anything yet,
    so not installed. On *Dark Side of the Moon* (R2R, DSD128) it agrees with BASSDSD
    within 0.05 dB below 2 kHz. BASS's own conversion falls 2 dB at 16 kHz on a made
    DSF; this one is flat.
  - **At a gapless join,** `TrackChanged` fires when the new track is heard.
  - **Checked by a silent probe** in shared, exclusive and DoP. 705 tests.
  - Installed and committed. The user hasn't tried it yet.


5. **The visualizer (sessions 58–59, waiting on the user).** **Next:** the user watches
   it again with the screened presets: does it follow the beat now, and is intensity 5
   right? Then decide whether projectM stays (its to-do list is at the end of this
   item). The groundwork's steps, as agreed with the user:
   1. ~~A hearing clock~~ Done in session 58 (`AudioEngine.Heard`).
   2. ~~A tap~~ Done in session 58. `Core/Playback/SampleTap` keeps the last second of
      what the device is given, before the volume and numbered as the timeline is.
      `AudioEngine.TapEnabled` (off by default), `TapFormat` and `TryReadHeard`.
   3. ~~Conversion on the visualizer's side~~ Done in session 58. `Core/Analysis/TapConverter`
      takes one window of the tap at a time, with nothing carried over:
      - **PCM:** halved down to 44.1 or 48 kHz through half-band filters (127 taps for
        the last halving, 27 for earlier ones), flat to 20 kHz, ≥80 dB against anything
        that would fold below it.
      - **DoP:** detected from its markers, then a 128-tap filter over the bit stream
        through byte tables, with 6 dB gain (BASSDSD's own).
      - Fill `Input` with `InputFrames` from `TryReadHeard`, call `Convert`, read
        `Output`. It allocates nothing; about 1 ms per 4,096-frame DSD128 window in
        Release.
   4. ~~Live analysis~~ Done in session 58: `Core/Analysis/LiveSpectrum`.
      - **What it measures:** 32 log-spaced bands from 20 Hz to 20 kHz (in dBFS, a sine
        reading its own level), the whole band's level, and bass/mid/treble (20–250 Hz,
        250 Hz–4 kHz, 4–20 kHz). Bass/mid/treble are each against their own last
        ~3 s: 1 is usual, 0 silence.
      - **Smoothing:** quick to rise, slow to fall.
      - **Intensity:** sets the rise (50→12 ms), the fall (600→80 ms) and how far
        bass/mid/treble swing (raised to 0.5→1.4).
      - **Shared with Analyze:** `SpectrumScale` holds the window and the 0 dB
        calibration now, and Analyze's results are unchanged.
      - **Settings:** `AppSettings.VisualizerIntensity`, 1–10, default 5.
      - **Centring:** `TryReadHeard(..., framesAhead)` centres the window on what's
        heard: read half a window ahead, which the device's buffer always holds.
   5. ~~A window~~ Built in session 58 (`VisualizerWindow`, `Core/Analysis/VisualizerFeed`,
      `WindowPlacement.MonitorOf`/`Monitors`/`Cover`; ThemeLab `--window visualizer --file
      <audio>`), as below. Fullscreen was checked by the user, not by ThemeLab, which
      can't cover a monitor without showing on the user's screen.
      With Analyze's chrome:
      - **Opening it:** Ctrl+Shift+F, or an icon-only chip left of Theme. No logo-menu
        item.
      - **Fullscreen:** double-click or Alt+Enter, Escape leaves. It covers the monitor
        it's on, hides the cursor after 3 s, keeps the display awake, and drops back to
        a window if that monitor goes.
      - **Keys:** Up/Down change the intensity, with a level number that fades after a
        second. The playback shortcuts work there too.
      - **Nothing is drawn** while it's hidden or minimised, or the PC is locked.
   6. ~~A placeholder spectrum~~ Built with step 5 (32 bars). **The user judged the timing
      on 2026-10-19:** "click seems to be on time", and Bit-Perfect, DSD and fullscreen are
      "all fine". The click tracks (`heardprobe x --clicks <folder>` makes them again)
      were deleted from `D:\Music` to the Recycle Bin.
   - **The projectM trial (session 58, built; the user to judge whether projectM
     stays).**
     - **The DLLs:** libprojectM **4.1.6**, the newest any prebuilt has. From MSYS2's
       UCRT64 packages (libprojectm, glew, libgcc, libstdc++, libwinpthread; each
       checked against MSYS2's published SHA-256), in `lib/projectm/x64` (**git-ignored
       while a trial**) and copied beside the exe by the csproj.
     - **The presets:** "Cream of the Crop" (9,795) and the MilkDrop texture pack,
       shallow-cloned from projectM's GitHub. Some names pass Windows' path limit, so
       the clone needs `git config core.longpaths true`.
       - **Where AudioFool reads them:** beside the exe, in
         `Programs\AudioFool\visualizer\presets` and `textures`, with
         `screened-out.txt`.
       - **The clone itself** sits in Claude's private AppData copy, at
         `%LOCALAPPDATA%\AudioFool\visualizer` as Claude's shells see it, and was
         copied from there with robocopy.
       - **Not in `publish\`:** an install doesn't carry them, but doesn't delete them
         either.
     - **Core:**
       - `Visualizer/ProjectMNative` (P/Invoke from the package's own headers).
       - `GlContext` (a Win32 window, `wglCreateContext`, `DwmFlush` pacing,
         `ReadPixels`).
       - `ProjectMSession` (calm settings, the playlist). **The host must call
         `glewInit`** first, as projectM's own frontend does: without it
         `projectm_create` crashes on null GL pointers.
       - `BeatShaper` (the intensity: the sound handed to projectM, its quiet between
         beats turned down per band; see session 58's "Where it stands").
       - `PresetLibrary` (the pack less `screened-out.txt`, `no-beat.txt` and
         `skipped.txt`).
     - **App:** `ProjectMHost`, an `HwndHost` child window with projectM on its own
       thread and its own `VisualizerFeed`. It hands projectM the frames since the
       last one, ending at what is heard, through a `BeatShaper`.
     - **4.1.6's limits:** it **always draws into framebuffer 0** (so OpenTK's
       GLWpfControl couldn't be used, and no NuGet packages were added), and it has
       **no `projectm_set_frame_time`**, so no speed knob. Both exist only in
       projectM's unreleased master, not in 4.1.7 or 4.1.8. Building master or 4.1.8
       needs Visual Studio's C++ tools and CMake, which this laptop doesn't have.
       **Its beat sensitivity only decides hard cuts** (measured: 0.48 and 2.49 give
       presets the same bass/mid/treb), so it can't be the intensity.
     - **The preset screens:**
       - **Load and crash** (session 58, scratch `heardprobe x --screen`, not kept):
         every preset in a hidden window, a child process restarted after a crash. It
         wrote `screen-results.tsv` and `screened-out.txt`. On NVIDIA: 9,728 OK, 67
         failed to load (now skipped), none crashed, none slower than 40 ms. Not
         screened on Intel.
       - **Beat** (`tools/presetscreen`, tracked, outside the solution; build it with
         `dotnet build tools\presetscreen -c Release`): `PresetScreen beat [--workers 3]
         [--limit N]` plays each preset a 120 BPM drum loop for 4 s at the default
         intensity, through the real `VisualizerFeed` and `BeatShaper`, at 320×180,
         reads every frame back, and scores how much of the picture's change follows
         the beat (R², ~0.06 by chance). Resumable (`%TEMP%\AudioFoolBeatScreen`).
         Writes `beat-screen.tsv` and `no-beat.txt` (R² < 0.25) into the pack;
         `PresetScreen cutoff <R²>` rewrites the list. The same 30 presets twice: 27
         the same verdict, the rest near the cutoff. Re-screen after changing
         `BeatShaper`'s default or projectM's version.
       - **Meter** (`PresetScreen meter [--music <file>] [--intensities 0,1,5,10]`):
         projectM's own bass/mid/treb, painted into the border by `meter.milk` (and
         `_att` by `meteratt.milk`) and read back. Intensity 0 is unshaped.
     - **ThemeLab `--window projectm --file <audio>`** reads frames back from the
       context.
     - **If projectM stays:**
       - Move it into its own process, so a crash can't stop the music.
       - Package the DLLs (the release file list grows by six).
       - Ship the LGPL notice and the other licences (in the MSYS2 packages:
         `share/licenses`).
       - Decide about the presets folder.
       - Consider building 4.1.8 or master, for the crash fixes and the speed knob.
   - **The user's theming call:** the window follows Light/Dark; the visualization
     itself may use any colours (recorded in `design/progress.md`).

Notes that described one session's work or features since removed. Kept as written.

### New source files added in session 2

| File | Purpose |
|---|---|
| `src/AudioFool/ViewModels/FolderFilterItem.cs` | Observable VM wrapping a folder path + `IsEnabled` bool. `DisplayName` is the last path segment; `FolderPath` is the full path (settable for drive-letter relocation). |
| `src/AudioFool/BindingProxy.cs` | `Freezable` subclass that inherits `DataContext`. Used to relay ViewModel commands into `CompositeCollection` items that otherwise have no DataContext. |
| `src/AudioFool/Formatting/IsCurrentTrackConverter.cs` | `IMultiValueConverter` — returns `Visible` when two bound values are the same object reference, `Collapsed` otherwise. Powers the now-playing indicator. |

### New source files added in session 3

| File | Purpose |
|---|---|
| ~~`src/AudioFool/ViewModels/ThemeItem.cs`~~ | *Deleted in session 18* with the Themes menu. Was the observable VM for one theme menu item. |
| `src/AudioFool/ThemeService.cs` | `Apply()`, called once from `App.OnStartup` before the window is built: merges `Ps1Theme.xaml` (plus `Ps1Motion.xaml` when Windows animations are on), then applies and pins the accent. Since session 18 it no longer switches themes or sets a backdrop. |

### New source files added in session 6

| File | Purpose |
|---|---|
| `src/AudioFool.Core/Library/TagEdit.cs` | `TrackTagEdit`, `AlbumTagEdit`, `ArtPayload` — immutable records describing a pending write. Their positional fields are authoritative. Since session 11 their init-only members (`NumberEdit?` counts, `TagDetailsEdit`) use null for "keep", and `TagDetails` holds what a file currently has for the five detail fields. |
| `src/AudioFool.Core/Library/TagWriter.cs` | Static write layer: `WriteTrackTags`, `WriteAlbumTrackTags`, `WriteFolderArt`. Never throws — all results are `TagWriteResult`/`FolderArtWriteResult` records. Re-stamps `FileSize`/`ModifiedUtc` via `FileStamp.For(path)` after each write so `Track.MatchesFile` stays correct. |
| `src/AudioFool/ViewModels/TagEditViewModel.cs` | Backs `TagEditWindow` for both single-track and album-batch modes. `IsAlbumMode` flag drives which fields are visible. `BuildTrackEdit()` / `BuildAlbumEdit()` / `PickedArtPayload()` are read after `ShowDialog() == true`. |
| `src/AudioFool/TagEditWindow.xaml[.cs]` | Modal dialog (FluentWindow, `WindowBackdropType="None"`, owner-centered). Save/Cancel in code-behind set `DialogResult`. Album mode hides Title and the Track # row and shows the art panel and a standalone Track Count, via `Visibility` bindings. Disc and the five detail rows (each with a ✕ clear button) are in both modes. |
| `tests/AudioFool.Core.Tests/TagWriterTests.cs` | Round-trip tests: all fields survive write+read; art bytes match; `FileStamp` changes after write; album mode leaves Title/Track# untouched; missing file fails cleanly. |
| `tests/AudioFool.Core.Tests/TestData/sample.flac` | 0.5 s silence fixture for tag-writer tests (generated by ffmpeg). `.gitattributes` marks as binary. |
| `tests/AudioFool.Core.Tests/TestData/sample.mp3` | Same for MP3 path (different TagLib code path). |
| `tests/AudioFool.Core.Tests/TestData/cover.jpg` | 8×8 gray JPEG for art round-trip tests. |

### New source files added in session 7

| File | Purpose |
|---|---|
| ~~`src/AudioFool/Themes/DesignTokens.xaml`, `Components.xaml`, `Ps1Theme.xaml`, `Ps1Motion.xaml`~~ | *Deleted in session 31.* The old design system (`Af*` keys) and the old PS1 theme, replaced by `theme-tokens.json` and `Theming/Chrome.xaml` (sessions 25–31). In git history before that. |
| `src/AudioFool/Formatting/LetterSpacing.cs` | `LetterSpacing.Spacer` attached property: interleaves a spacer character between letters and keeps the unspaced text as the automation name. WPF has no tracking property. |
| `tools/themelab/` | Renders the real windows off-screen to a PNG for theme review. Not in the solution. |

### New source files added in session 10

| File | Purpose |
|---|---|
| `src/AudioFool.Core/Library/LibraryStatistics.cs` | `LibraryStatistics.Compute(MusicLibrary)` plus the `Slice`, `ArtistStat`, `TagGap` records and `QualityTier`. No UI, no file access. |
| `src/AudioFool/ViewModels/StatisticsViewModel.cs` | Formats a `LibraryStatistics` once into `StatTile`s and `BarRow`s. No change notification — it is a snapshot. |
| `src/AudioFool/StatisticsWindow.xaml[.cs]` | The modal window. One `BarRowTemplate` for every section. |
| `tests/AudioFool.Core.Tests/LibraryStatisticsTests.cs` | Totals, ranking, album-artist grouping, shares summing to one, every quality tier, decade order, tag gaps, essential-tag count, and every row's filter matching its count. |

### New source files added in session 12

| File | Purpose |
|---|---|
| `src/AudioFool.Core/Art/JpegSize.cs` | Reads a JPEG's pixel size from its frame header (SOF0–SOF15, skipping DHT/JPG/DAC). `NotJpeg` / `NeedMore` / `Found`. |
| `src/AudioFool.Core/Art/OnlineArtSearch.cs` | The online cover search: the iTunes, MusicBrainz, Cover Art Archive and fanart.tv requests and parsers, range-request measuring, the size and format rule, and relevance ranking. Its parsers are public static so they can be tested offline. |
| `src/AudioFool.Core/Library/ReleaseDate.cs` | Parses and normalises `yyyy`, `yyyy-mm` and `yyyy-mm-dd`, strictly when typed and leniently from tags (it drops a time part). `HasMonth` decides whether a date field is needed. |
| `src/AudioFool/ArtSearchWindow.xaml[.cs]` | The Search Internet results window. Its item style is its own, with an accent ring rather than WPF-UI's filled selection. |
| `src/AudioFool/ViewModels/ArtSearchViewModel.cs` | Runs the search, inserts results in sorted order, loads previews, and downloads the chosen cover. Also `Decode`, used by the tag dialog for its preview. |
| `tests/AudioFool.Core.Tests/OnlineArtSearchTests.cs` | 27 tests: JPEG measuring, the size and format rule, URL rewriting, each source's parser, relevance. |
| `tests/AudioFool.Core.Tests/ReleaseDateTests.cs` | 29 tests: parsing, and date round trips on FLAC and MP3, including the raw-bytes ID3v2.4 check. |
| `tests/AudioFool.Core.Tests/ReleaseDateSortTests.cs` | 9 tests: album order by date, earliest-track dating, the v2 cache re-read. |

### New source files added in session 13

| File | Purpose |
|---|---|
| `src/AudioFool/Services/TaskbarControls.cs` | The four taskbar thumbnail buttons: builds the `TaskbarItemInfo`, draws the glyphs, swaps Play/Pause on `IsPlaying`, recolours them when the taskbar's light/dark mode changes. |

### New source files added in session 14

| File | Purpose |
|---|---|
| `src/AudioFool.Core/Library/InlineTagEdit.cs` | `InlineField`, `InlineEditResult`, and `InlineTagEdit.Build` / `InitialText`: one cell's text to a one-field `TracksTagEdit`. |
| `src/AudioFool/InlineEditColumn.cs` | `DataGridTextColumn` that stays editable with a one-way binding. |
| `tests/AudioFool.Core.Tests/InlineTagEditTests.cs` | 18 tests: unchanged text, the file-name title, each field alone, bad numbers, empty album, round trips on FLAC and MP3. |

### New source files added in session 15

| File | Purpose |
|---|---|
| `src/AudioFool.Core/Scrobbling/LastFmApi.cs` | Signed Last.fm 2.0 calls: getToken, getSession, updateNowPlaying, scrobble (batches ≤ 50). `LastFmException` classifies error codes. `ParseScrobbleOutcomes` reads per-scrobble ignored codes. |
| `src/AudioFool.Core/Scrobbling/ScrobbleEntry.cs` | One play as Last.fm sees it. Also the queue file's format. `From` refuses tracks with no title or artist. |
| `src/AudioFool.Core/Scrobbling/PlayTracker.cs` | The scrobble rule, counted from position steps. Pure, and every time is an argument. |
| `src/AudioFool.Core/Scrobbling/ScrobbleQueue.cs` | `%LOCALAPPDATA%\AudioFool\scrobbles.json`, saved atomically on every change, 14-day prune on load. |
| `src/AudioFool.Core/Scrobbling/LastFmScrobbler.cs` | Tracker → now playing, queue, batched flush, backoff, reconnect state. Takes a `TimeProvider` and an API factory for tests. |
| `src/AudioFool/ViewModels/LastFmViewModel.cs` | Connect (token, browser, poll), disconnect, the scrobbling switch, the queue status line. |
| `src/AudioFool/LastFmWindow.xaml[.cs]` | The modal dialog: setup panel or connected panel. |
| `tests/AudioFool.Core.Tests/ScrobblingTests.cs` | 34 tests: signing, entries, the rules (seek, pause, loop, same-file restart, short tracks), response parsing, queue, and the scrobbler against a fake HTTP handler. |

### New source files added in session 25

| File | Purpose |
|---|---|
| `src/AudioFool.Core/Theme/ThemeTokens.cs` | Parses `design/theme-tokens.json` into colours, numbers, texts, flags, shadows and type styles keyed by JSON path. `ThemeColor` (hex / `rgb()` / `rgba()`), `ShadowLayer` (CSS box-shadow lists), `ThemeTokenException` names the bad path. |
| `src/AudioFool/Theming/TokenResources.cs` | Loads the embedded JSON and builds the resource dictionary: brushes, text styles, radii, drop-shadow effects, inset-shadow parts. |
| `src/AudioFool/Theming/TokenExtensions.cs` | `{theme:Token key}` and `{theme:Thickness ...}` markup extensions. |
| `tests/AudioFool.Core.Tests/ThemeTokensTests.cs` | 27 tests: colour and shadow parsing, the path walk, reference checks, the shipped file. |
| `tools/themelab/TokenSheet.cs` | `--window tokens`. |

### New source files added in session 44

| File | Purpose |
|---|---|
| `src/AudioFool.Core/Library/TagPadding.cs` | Reads a FLAC's or MP3's layout from the bytes (ID3v2 tags at the front, FLAC blocks, padding, picture count) and rewrites it with extra pictures dropped and padding cut to 5 KB, every other byte as it was. |
| `src/AudioFool.Core/Art/CoverCleaner.cs` | `Survey`, `Clean` (Keep Best Cover), `KeepOnly` (after a new cover is saved), `Verify` (audio byte for byte, tags, exactly one picture), `CanClean`; the copy-check-`File.Replace` swap. |
| `src/AudioFool.Core/Art/CoverCache.cs` | `CoverCache` (`covers.json`) and `CoverScanner`, the background check. |
| `src/AudioFool.Core/Art/CoverStatistics.cs` | The Extra covers row: tracks, albums, space to free, the filter. |
| `src/AudioFool/ViewModels/MainViewModel.Covers.cs` | The check, Keep Best Cover from the artist and album menus (folder by folder, saved every 30 s, stoppable), the status messages. |
| `src/AudioFool/ViewModels/CoverSectionViewModel.cs` | The EXTRA COVERS section of Statistics. |
| `tests/AudioFool.Core.Tests/BestCoverTests.cs` | 12 tests: which of several covers is shown. |
| `tests/AudioFool.Core.Tests/CoverCleanerTests.cs` | Cleaning, the check catching broken copies, two ID3 tags, an ID3 tag before a FLAC, APE tags, held files, a new cover being the only one. |
| `tests/AudioFool.Core.Tests/CoverCheckTests.cs` | The check, its cache and the row. |

### New source files added in session 42

| File | Purpose |
|---|---|
| `src/AudioFool.Core/Analysis/QualityClearances.cs` | Songs the user cleared from Quality Check rows, in `quality-cleared.json`: by path or name + artist + album, voided by a format change, `RowOf` pairing each "possibly" row with its row, menu and row wording. |
| `src/AudioFool/ViewModels/MainViewModel.QualityClearances.cs` | The song and album menu commands, Clear / Put Back for the Analyze window, the status message, `QualityClearancesChanged`. |
| `tests/AudioFool.Core.Tests/QualityClearanceTests.cs` | 13 tests: save and load, one row only, the possibly twin, retag, drive letter and repointing, format change, MP3 bitrate, Put Back, unreadable file, the rows and their live filters. |

### New source files added in session 40

| File | Purpose |
|---|---|
| `src/AudioFool.Core/Library/TagSelection.cs` | Several Artists or Albums rows → every track of those whole artists/albums (each once, row order) and the dialog title's "3 artists, 214 tracks". |
| `src/AudioFool/ViewModels/MainViewModel.AlbumEditor.cs` | The non-modal Edit Album Tags window: following the Albums list, asking about unsaved changes, Save that stays open. Also the `ShowAlbumEditorWindow` / `AskSaveChanges` seams ThemeLab replaces. |
| `src/AudioFool/ViewModels/MainViewModel.TrackEditor.cs` | The same for the one-song Edit Tags window and the Songs table. |
| `tests/AudioFool.Core.Tests/TagSelectionTests.cs` | 7 tests: whole artists and albums, searched views, duplicates, row order, wording, `AlbumHolding`. |

Also new: `MusicLibrary.WholeArtistOf` / `AlbumHolding`, `PromptWindow.AskSaveChanges`
(a Don't Save button) and `UnsavedChoice`, `TagEditWindow.FollowsSelection` /
`SaveRequested` / `SetViewModel`, `TagEditViewModel.HasChanges`.

### New source files added in session 34

| File | Purpose |
|---|---|
| `src/AudioFool.Core/Analysis/Fft.cs` | Radix-2 complex FFT of one fixed size. |
| `src/AudioFool.Core/Analysis/SpectrumAccumulator.cs` | Samples in, `SpectrumAnalysis` out: mean and peak spectra, the 800 × 512 picture, the peak sample, the 24-bit bit count. Pure. |
| `src/AudioFool.Core/Analysis/TrackAnalyzer.cs` | Opens a decode-only BASS stream (DSD at 176.4 kHz) and feeds the accumulator, with progress and cancellation. `AnalysisException` for a file it can't read. |
| `src/AudioFool.Core/Analysis/Waveform.cs` | The seekbar waveform: `Waveform.Read` decodes a file on its own stream into 600 RMS columns (`WaveformLevels`), null if it can't. |
| `src/AudioFool/Theming/WaveformView.cs` | Draws those levels in `theme.slider`, played part in the slider's Foreground; `SeekWaveform.Levels` switches the groove for it. |
| `src/AudioFool.Core/Analysis/QualityOpinion.cs` | `QualityClaim` (what the file says), the cliff and image-notch detectors, and the `Opinion`: verdict, headline, findings worst first, cutoff. Pure. |
| `src/AudioFool/Services/SpectrogramImage.cs` | Paints the picture with the heat-map tokens; the legend gradient. |
| `src/AudioFool/ViewModels/AnalysisViewModel.cs` | Runs the analysis in the background; the headline, explanations and footer figures. |
| `src/AudioFool/AnalysisWindow.xaml[.cs]` | The non-modal window: picture, axes, legend, cutoff marker, opinion. |
| `tests/AudioFool.Core.Tests/SpectrumAnalysisTests.cs` | 19 tests on synthetic audio: the FFT, 0 dB calibration, power averaging, the picture's rows, short and silent tracks, bit counting and its share, restarts between slices, where slices go. |
| `tests/AudioFool.Core.Tests/QualityOpinionTests.cs` | 36 tests on synthetic spectra, one per rule and flag, plus the claim and kHz wording. |
| `src/AudioFool.Core/Analysis/QualityCache.cs` | (part 2) The saved check results, `quality.json`, keyed by file name + size + write time. |
| `src/AudioFool.Core/Analysis/QualityScanner.cs` | (part 2) The library check: sampled reads on background threads, progress, periodic saves, stop and resume. |
| `src/AudioFool.Core/Analysis/QualityStatistics.cs` | (part 2) The QUALITY CHECK rows and their filters. |
| `src/AudioFool/ViewModels/QualitySectionViewModel.cs` | (part 2) The live Statistics section: rows, summary, Check / Stop button. |
| `tests/AudioFool.Core.Tests/QualityCheckTests.cs` | (part 2) 6 tests: the cache's key and round trip, the scanner with a fake analyser (skip, missing, unreadable, cancel), the rows and filters. |

### Logo and icon resource files

| File | Purpose |
|---|---|
| `PlayStation-Logo-1994.png` | Source logo image (1280×974, transparent background). |
| `src/AudioFool/Resources/logo.png` | Copy embedded as a WPF Resource for the title bar. |
| `src/AudioFool/Resources/logo_square.png` | 1280×1280 transparent square, the logo trimmed to its alpha bounds and fitted to 92% of the width, used as input for icon generation. |
| `src/AudioFool/Resources/AudioFool.ico` | Regenerated from `logo_square.png` — full logo visible at all sizes. |

### The old design system (sessions 7–30, removed in session 31)

From session 7 every value lived in `Themes/DesignTokens.xaml` (`Af*` tokens),
`Themes/Components.xaml` (components and "themeable slots": `ControlTemplate`s on a
plain `Control`), `Themes/Ps1Theme.xaml` (the grey-console PS1 of sessions 17–18:
`Af*` overrides, about 160 WPF-UI key overrides, implicit `DataGridColumnHeader`,
`DataGridCell`, `ProgressBar` and `ToggleButton` styles) and `Themes/Ps1Motion.xaml`
(the row hover fade, merged only when Windows animations were on). The session notes
above that name `Af*` keys describe that system; they are history. The files are in git
history before session 31.

### Column auto-fit (session 5; removed in session 27)

**Removed at the user's request in session 27.** Columns now start at the spec widths from
`songTable.columns` and are never refitted; see `design/progress.md`. The notes below are
history.

Double-clicking the divider between **#** and **Song** fits every column at once.
Every other divider keeps WPF's stock behaviour of fitting the single column it
belongs to. Implemented in `MainWindow.xaml.cs` as `TrackGrid_PreviewMouseLeftButtonDown`
plus `AutoFitColumns`.

Three things about it that are not obvious:

- **The hook is `PreviewMouseLeftButtonDown` with `ClickCount == 2`, not a
  double-click event.** `DataGridColumnHeader` wires its own handler to the gripper
  `Thumb` to auto-fit that one column. Tunnelling from the `DataGrid` is what gets
  there first and lets `e.Handled = true` suppress it. A bubbling `MouseDoubleClick`
  handler runs too late.
- **The divider is found by geometry, not by template part name.** The handler walks
  up to the `DataGridColumnHeader` and checks whether the click landed within 6 px of
  its left or right edge, then matches the column against `TrackNumberColumn` /
  `SongColumn`. Both sides of the divider are accepted, because whether the gripper
  belongs to the left column or the right one is a template detail. Every column now
  carries an `x:Name` so none of this depends on header strings.
- **Widths are measured by setting each column to `Auto` and reading `ActualWidth`
  back after `UpdateLayout()`.** Row virtualisation means that measures the realised
  rows, so the fit follows what is on screen. That is the useful answer; measuring
  26,000 rows would stall the UI.

The allocation order is the one that was asked for. `TrackNumberColumn` and the six
narrow facts (Time, Disc, Kind, Bitrate, Bit Depth, Sample Rate) are satisfied first
and always get their full width — they are the columns whose *headers* are wider than
their values, so clipping them costs a word rather than a character. What remains goes
to Song, then Artist, then Album, each holding back a 70 px floor for the ones behind
it. Song is then applied as a **star** column rather than a pixel width, so it collects
whatever is spare and keeps flexing when the window is resized. At minimum window
width the narrow columns alone overrun the space; the floors are deliberately allowed
to overflow into a horizontal scrollbar rather than collapsing Artist and Album to
20 px slivers.

`IndicatorColumn` is excluded throughout: it is a fixed 22 px by design and has no
header text worth fitting.

### Seek bar, volume and slider fixes (2026-10-01)

**Seek-bar clicks seek on mouse-down** (2026-10-01). The bar is two-way bound to the
250 ms position timer, and a click on the track (click-to-point) jumps the value without
a drag, so `IsSeeking` never parks the timer. The seek used to wait for mouse-up, and a
tick landing while the button was down put the old position back: the handle went
there, back, and there again. `SeekBar_PreviewMouseLeftButtonDown` (attached with
`handledEventsToo`, since the slider handles the press) now commits at once. A drag
still seeks on `DragCompleted`. A headless probe showed the engine itself reports the
new position within 1 ms of `Seek`. `--window seek` parks the window to the right of
every monitor so the real pointer maps to 0:00.

**Keyboard seeking works too** (same day). The arrow, Page and Home/End keys moved the
value with nothing to commit it, so the next tick undid them. `SeekBar_KeyDown` (also
`handledEventsToo`) commits each press. The steps were WPF's defaults, 0.1 s and 1 s;
they are now **5 s for the arrows and 30 s for Page Up/Down** (the user's choice),
as `SmallChange` / `LargeChange` on `SeekBar`. `--window seek` also presses Right,
Page Up and Left through `InputManager` and checks each step lands and holds; with
the handler switched off, all three bounce.

**Seeks no longer click** (same day; the user heard it with the arrow keys). A seek joins
two unrelated points of the waveform, and with `MixerChanNoRampin` (kept for gapless)
nothing smooths the step. `AudioEngine.Seek` now hands the seek to
`OutputChain.SeekBetweenBlocks`; the WASAPI callback (`OutputChain.Fill`, an instance
method now) fades the tail of the block it just pulled out over 5 ms, applies the seek,
and fades the next block's head in. DoP streams are never faded (it would break the
markers), so DSD passthrough seeks still click. Until the next pull applies it,
`Position` reports the pending target, so the seek bar can't bounce in between. A paused
device applies it on Resume. In exclusive mode the fade alters those 10 ms, which is not
bit-perfect for that moment.
- **Measured** with a scratch probe that decodes real FLACs through a mixer built like
  `OutputChain`'s and pulls 10 ms blocks, as the device does. Click size is the largest
  second difference within 1 ms of the seek, against the track's 99.9th percentile:
  quiet orchestral tracks (*2001* soundtrack) showed **7–51x** before, **0.0–0.1x** with
  the real `Fill` (called by reflection, no device). BASSmix's own ramp-in only got it
  to 2–22x. A noisy live recording hid the click (under 1x either way), so test on
  quiet material.
- Also checked: positions read the target at 0 ms and count on; a paused seek holds at
  the target and resumes from it; `--window seek` and `--window queue` (gapless) pass.

**Volume and Mute work now** (same day; the user found the slider and Mute did nothing).
They never had: `OutputChain.SetVolume` set BASS's `ChannelAttribute.Volume` on the
mixer, and BASS ignores that attribute when a decode channel is read directly, which is
all this mixer is. Measured: identical output at 1, 0.5, 0.1 and 0. Code unchanged since
the initial commit. `Fill` now applies the gain itself, gliding from the last block's
gain to the new one across a block so a drag or Mute doesn't click; exclusive mode stays
at unity. Checked against a second chain at full volume on the same audio: output is
exactly 0.500 / 0.100 / 0.000 / 0.250 / 0.800 of full, and no sample step exceeds the
full copy's by more than 0.0002. Volume changes take effect after the 0.2 s device
buffer, since that audio is already pulled.
- **So any earlier probe or ThemeLab mode that relied on volume 0 for silence** (for
  example `--window queue` and `--window clicks`) actually played at full level. From
  now on, engine volume 0 really is silent. Session 13's muted-session technique
  (`BassWasapi.SetMute`) was silent either way.

**Press on a slider's track and drag** (same day; the user couldn't drag the volume
slider). WPF's `IsMoveToPointEnabled` jumps the value to a press on the track but starts
no drag, so only a press on the handle itself (12 px on the volume slider) could drag.
`Theming/SliderDrag.cs` (`theme:SliderDrag.FromTrack`, set in `theme.slider`, so both
sliders) hands such a press to the handle after the jump, and its drag carries on from
there. On the seek bar that press is now a drag too, so `IsSeeking` parks the timer until
the button comes up and the seek lands on release; the mouse-down commit is a fallback.
ThemeLab **`--hitthumb SeekBar,VolumeSlider`** hit-tests each handle, drags it through
`DragDelta` events, and presses the track to check a drag starts. Raise that press on the
**Slider**: raised on its `Track`, the slider's own class handler never ran.

### Finished items from the old "Suggested next steps"

*Done in session 13:* the running app has performed the version 3 cache re-read
(`library.json` is `"Version":3` with `ReleaseDate` on 6,934 tracks, matching the
headless figure), and fanart.tv is confirmed with a real key.

*Done in session 14:* in-place editing of #, Song, Artist and Album (commit
`8526fb6`, pushed).

*Done in session 15:* Last.fm scrobbling (commit `1fbdc9d`), confirmed working
by the user. If scrobbles ever stop, check `%LOCALAPPDATA%\AudioFool\scrobbles.json`,
which the shell *can* read. Entries piling up mean sending fails, and the Last.fm
window shows why. The status-bar indicator is done too. Possible follow-up, not built:
a Love button.

*Done in session 17:* the grey-console PS1 theme (commit `eea12aa`), revised
twice from the user's feedback.

*Done in session 18:* PS1 lost its selection bar, pane marks and row focus ring,
and became the only theme.

*Done in session 19:* queued tracks show their new tags when they come up; the
playing and next tracks can be saved (resizing saves to them are refused); a
retag of the playing track reaches the scrobbler.

0. ~~**Ask the user about session 40's windows**~~ Asked 2026-10-07: both tag windows follow
   clicks, the Save / Don't Save / Cancel prompt works, and the header-art right-click opens the editor.
   Still not built: if big artists feel slow to open in
   Edit Artist Tags, or Ctrl+A bites, the fix is reading the detail fields off the UI
   thread (or a confirmation over some track count); not built, not offered yet.
0. ~~**Ask the user about Recently Added**~~ Asked 2026-10-07: picking albums, going back to every song, the taller rows and double-click to play all feel good to the user.
0. ~~**Ask the user about session 42's clearing**~~ Asked 2026-10-08: the user says
   clearing songs from Quality Check rows works well.
0. ~~**Ask the user how in-place editing feels in the running app**~~ Asked
   2026-10-06: the user says it works great.
0. ~~**A new cover on the playing album skips the playing and next tracks**~~ Done in
   session 37: the engine lets go of the file for the save and reopens it at its
   position.
2. ~~Library-wide tag stripping~~, ~~recovering dates lost to pre-session-12 saves
   from MusicBrainz~~, ~~resuming playback on launch~~, ~~a Last.fm Love button~~ and
   ~~TAK/DTS playback~~: **dropped by the user (2026-10-06). Don't build or suggest them.**
4. ~~**Show the full date in the album header?**~~ Done in session 33. The Albums list
   subtitle still shows only the year.

0. **PS1 is open to more critique.** The user works in a screenshot loop: they
   look, then give precise notes. Lately each note removes decoration. Things to
   know going in:
   - **Suggested and not picked**: filled transport glyphs, and coloured
     shuffle/repeat when on. Don't add them unasked.
   - **Watch the green.** At the darker greys it is 1.0–1.4:1, so the seek fill
     and the ▶ read by hue alone. If the user finds them faint, a thicker keyline
     or a bolder mark is the fix.
4c. ~~**The flaky test**~~ Found and fixed in session 37 (a `QualityScanner` race and a
   test that looked at all of %TEMP%).

### Retired from HANDOFF.md, 2026-11-11

The handoff's *State at handoff* and *Suggested next steps* as they stood after session 77,
kept word for word when HANDOFF.md was cut down to the open items (headings moved down
two levels). Anything still open carries on in HANDOFF.md; this copy keeps the story,
the finished items and the reference notes (such as *If audio pops are reported again*).

#### State at handoff

##### Where things stand

- **Everything in `README.md` is implemented and verified**, **1,126 tests** pass.
- **Last release: v0.11.0** (2026-11-10, session 77, at the user's request): the Genius
  window (session 75), ARTIST VS ALBUM ARTIST and LEADING ZEROS in Statistics (session
  76), the cover's colour in the playback bar and on the album header's artist name, and
  Dark's Play/Pause glow only while playing (session 77). Nothing unreleased. Installed.
- **The library cache is version 4** (session 76: `Track.LeadingZeros`). The first start
  after installing re-reads every song's tags in the background, once.
- Since session 63 an install is checked by hashing the files, not by launching
  AudioFool from Claude's shell (see *A launch from Claude's shell writes
  playback.log* under Gotchas in `docs/traps.md`).
- **Nothing is half-done.** Open items are under *Suggested next steps* at the end.

Recent sessions, newest first (the full notes, file names and checks are in
`HISTORY.md`):

- **77** (2026-11-10): **the playback bar takes the cover's colour**, as the phone's Now
  Playing does: the artist's name, Previous, Play/Pause (and its ring and glow in Dark),
  Next and the seekbar, fitted to the theme; a black-and-white cover or none keeps the
  theme's. The phone's `CoverColor` rule ported to Core with its tests;
  `Theming/CoverAccent.cs` puts the colour under the theme keys in each element's own
  resources. Installed 09:00; not yet seen by the user. Then **Play/Pause's glow only
  while playing** (Dark; `theme:PlayGlow.Lit` bound to `IsPlaying`, the ring stays),
  installed 11:53, not yet seen by the user. Then **the album header's artist name in its
  own cover's colour** (the user's pick over the playing cover's; spec 6.5;
  `AlbumHeaderCoverColor`), installed 12:21, not yet seen by the user.
- **76** (2026-11-06): **ARTIST VS ALBUM ARTIST** in Statistics, under ALBUMS THAT
  DISAGREE: tracks whose Album Artist differs from their Artist in capitals only, in
  spelling only (a leading "The", punctuation, accents, "&"), or by name; a click shows
  just those tracks. 113 of 26,861 on the 2026-10-15 cache (92 / 10 / 11), all fixed by
  the user since. Installed 12:45; not yet seen by the user. Then (2026-11-09) **LEADING
  ZEROS**: one row, tracks with a track or disc number or total like "01"; the scan
  notes the spelling (`Track.LeadingZeros`, cache version 4, a one-time background
  re-read), saves note how they left it. 309 tracks in 35 albums on the drive. Installed
  09:05; not yet seen by the user.
- **75** (2026-11-04): **the Genius window** (right-click a song → Genius…, Ctrl+G): what
  genius.com has on a song (write-up, Q&A, annotations, credits, connections, comments),
  from its undocumented web API (`genius.com/api/`, no key; the documented one has no
  comments). Matching checked live on 50 library songs; see `HISTORY.md`. Installed
  15:55, committed `89926f0` + `dc0b6a2` and pushed; not yet seen by the user.
- **74** (2026-11-02): **Listening History** (Ctrl+Y, logo menu): Last.fm totals, top
  artists, albums and tracks for a chosen period, recent plays; a click goes to the row in
  the library. Confirmed by the user on their real Last.fm account (2026-11-04).
- **73** (2026-10-30): docs clean-up only. This file slimmed (past sessions' details
  live in `HISTORY.md`, which gained sessions 50, 54 and 71); the finished PS2 Dark
  build prompts and CLAUDE.md addition deleted. No app change.
- **72** (2026-10-27): **the end of a queue goes back to its first song**: the bar
  shows it at 0:00 with its cover, stopped; Play starts the queue from it. Confirmed
  by the user. **v0.9.0** released.
- **71** (2026-10-23): cut-off covers fixed on the real library (Night Verses and 311
  re-covered by the user); **a bare × after the status text** clears a Statistics
  filter or dismisses a one-off message; **session 60's seven remaining findings**
  (dialogs on the main window's monitor, failed plays say why, Ctrl+J selects the song,
  discs' clearances apart, Analyze on tiny files, library.json and scrobbles.json saved
  safely, the Last.fm secret encrypted). **v0.8.1** released (with session 70).
- **70** (2026-10-22): **cut-off covers**: a whole cover is shown and kept over a
  cut-off one, a cut-off one is never saved, Statistics' CUT-OFF COVERS finds them.
- **69** (2026-10-22): **the tag-save fixes** (confirmed). **v0.8.0** released.
- **68** (2026-10-22): **drives noticed while AudioFool runs**; a crash on a press on
  a Songs header letter; a single click on the status line opens Statistics; the
  now-playing format line ("FLAC · 1,364 kbps · 24 bit · 44.1 kHz").
- **67** (2026-10-22): Find and Replace on a selection; the review's small UI fixes;
  playlists and clearances saved safely; the playback fixes (skip unopenable songs,
  let go of the DAC on Stop, reopen where heard, no DoP to shared).
- **66** (2026-10-22): the close X caught in the act; `CloseButtonSafetyNet` and
  hit-test lines in the click log.

Standing preferences from the user that the code doesn't show:

- **No tooltips or hint text** (2026-10-12). Keep accessible names.
- **Grey is primary; colour only in its spec role** (`design/theme-spec.md`).
- **Explain plainly.** Findings first in everyday words, with an analogy where it
  helps; the technical names second.
- **Don't explain commit and push** (the user's call, 2026-10-21): they know it now.
  Report the result in a line. Commit and push only when asked.
- **Ask before closing AudioFool to install:** it stops whatever is playing. When the
  app isn't running, install without asking.
- **Ask before posting messages to the user's running AudioFool** (a live test in
  session 66 was blocked by Claude's safety check).
- The features under *Dropped* in the next steps are dropped for good: don't build or
  suggest them.

##### Deliberately not done

- **No TAK or DTS decoder.** un4seen publishes neither. Needs a third-party build or a
  libVLC fallback; `AudioEngine.CreateDecodeStream` is the single seam for that.
- No queue view (playlists came in session 38). Shuffle and repeat are done (session 5); what is still
  missing is a visible, editable queue.
- Memory was profiled in session 43 (`HISTORY.md`). Still left: FLAC tag reads load the cover
  (TagLib ignores PictureLazy for FLAC), so a big scan still peaks high before the reclaim.

##### If audio pops are reported again

Sessions 55–57 traced the user's gaps to the work laptop, not AudioFool: first the
NVIDIA GPU waking (fixed by driver 597.16), then **Dell TechHub** (its snapshots of C:
and their cleanup), which the user disabled. Closed; don't raise it. If pops come back:

- **Reading `playback.log`:** a full reserve with a 40–50 ms LATE FILL (or nothing at
  all) while the user hears a pop = a laptop-wide hiccup downstream of the app. A
  ~100–130 ms APP STARVED + LATE FILL with 0 ms GC = the old GPU wake. GC PAUSE = a
  full GC froze the app. SLOW FILL with little "busy" = waiting on the file. Read the
  Windows event logs for that minute too (VSS 8231 in Application, Volsnap 33 in
  System): LatencyMon has no timestamps and misses firmware stalls.
- Check TechHub is still off: `Get-CimInstance Win32_Service -Filter
  "Name='DellTechHub'"` (StartMode Disabled), `Get-Process Dell.TechHub*` (empty).
- Output is a **Topping DX5 on Topping's own driver** (Thesycon-based); its control
  panel's buffer size is ASIO only, so nothing there applies to WASAPI.

#### Suggested next steps

Open items only; finished ones are in `HISTORY.md`. Open a session by asking the user
about step 1 (ask; don't re-explain); then ask about step 3, then step 5, then which of
steps 4 and 6 to take.

1. **Ask how the Genius window went** (session 75; installed, never seen by the user).
   Right-click a song → Genius…, or Ctrl+G. Worth hearing about: a song it matched to
   the wrong page, or missed though Genius has it (the fix is in `GeniusMatch`, see
   *The Genius window* in `docs/architecture.md`); how the sections read; "Show 50 more" on a song with
   many comments; the closest results offered for a soundtrack or instrumental. A
   design note from the user means the usual plan-then-approve loop.
2. **Done: v0.11.0 released** (2026-11-10, session 77; the user asked for it before
   reporting on the Genius window, so step 1 still stands). A fix from step 1 or 3 goes
   out as 0.11.1 (last number: fixes only), with the version and notes confirmed first
   (*Releases* in `docs/build-and-release.md`).
3. **Ask the user to try what was checked off-screen only:**
   - **Session 77:** the album header's artist name in its cover's colour (browse a few
     albums, and a theme switch), and Dark's Play/Pause glow going on pause. The bar's
     cover colour itself the user has seen (their screenshot that asked for the header).
   - **Session 76:** Statistics → ARTIST VS ALBUM ARTIST, a click on a row, and a
     fixed track leaving the filter. LEADING ZEROS: the one-time re-read on the first
     start ("Updating the library for this version…", about a minute), then the row,
     and an album leaving it after Edit Album Tags → Remove Leading Zeros.
   - **Session 71:** the × after the status text (clears a Statistics filter,
     dismisses a one-off message); a dialog with the main window maximised on the
     second monitor; Ctrl+J under a search; Last.fm still connected after the update
     (its secret is now encrypted).
   - **Session 68, drives:** with AudioFool open, pull the SSD: the status bar says
     D:\Music is not available within a couple of seconds. Plug it back in: the
     warning clears; under another letter the status bar says "Music folder moved
     to …" and songs play (Next carries on in the queue). F5 does the same if the
     drive came back while AudioFool wasn't looking.
   - **Session 67, playback:** a song that won't open skipped by Next or the queue
     (the status bar names it).
   - **Session 61:** a Bit-Perfect rate change keeping the old track's last ~0.2 s,
     heard on music.
   - **Session 60:** closing AudioFool during an album save with a new cover keeps the
     window open with "Finishing saving" until it's done; the album window on a
     compilation (boxes start empty with "Varies by track - kept unless changed", and
     saving another field leaves each track's own).
   - **Session 59:** double-click a song in Explorer, one from `Downloads` (plays on
     its own, the view stays) and one from `D:\Music` (goes to its album and plays with
     the album after it), with AudioFool open and closed, and several at once; **Clear
     All** in Statistics' Quality Check (the prompt, then every row None).
   - **Session 39:** edge scrolling while dragging in a playlist (real drags are
     confirmed; asked 2026-10-20: not tried yet).
4. **A visible, editable queue view**: the most conspicuous missing player feature.
5. **The close X that sometimes ignores clicks** (sessions 51, 59 and 66). In tag
   windows and Statistics the X sometimes ignored **several clicks in a row**. Caught
   in session 66: 19 lost clicks on Statistics' X, each a clean non-client press and
   release with no capture and no mouse leave, WPF-UI's mark gone by the release. Since
   then `Services/CloseButtonSafetyNet` clicks the X when WPF-UI loses a click, and the
   click log records every hit test between a press on the X and its release (*The
   close X: safety net and click log* in `docs/architecture.md`). The user: "It's working well so far."
   - Ask whether it has ignored a click since, and whether the window buttons still
     highlight on hover (session 51's fallback was removed over that, though it was
     never shown to be the cause).
   - Read the `titlebar:` lines in `playback.log`. "WPF-UI lost the click on the X; the
     safety net clicked it" marks each catch. The "hit test at x,y from another thread,
     pointer at ..., over nothing; X pressed True" line before it is the question that
     wiped the mark: a spot far from the pointer, sent by another thread, means another
     program (PowerToys, Logi Options+, ShareX and Teams run here; quitting them one at
     a time during a spell would name it). If no hit test shows and the mark is already
     False at the first one, the press never registered: look at WPF-UI's handling of
     the press instead.
6. **Smaller open items** (session 60's review is otherwise all fixed):
   - Harmless: a new scrobble skips the Last.fm backoff (one request each, the backoff
     isn't reset); an exception other than `LastFmException` escaping a send skips it
     altogether (unlikely).
   - `AudioEngine` itself has no tests (1,500 lines; `OutputChain` and `BassRuntime`
     neither). Session 67 pulled the playback decisions out into tested pieces
     (`TrackEnd`, `ReopenPoint`, `DopRule`, `PlayOrder.Candidates`); the rest is still in it.
   - `LiveSpectrumTests.An_update_allocates_nothing` used to fail now and then; made
     sturdier in session 67. Watch that it stays quiet.
   - A folder added during a scan is skipped by that scan (F5 or the next start reads
     it); small, left out on purpose.
   - **Ideas offered in session 66, not picked yet:** Windows' own media controls (SMTC:
     the media keys from any app, the song and cover in Windows 11's media pop-up,
     headphone buttons; F9–F11 could then go) and a Duplicates row in Statistics (albums
     held twice, and the space they take).
7. **The visualizer: removed in session 65** (the user's call; they may build one of
   their own later). The notes are in `HISTORY.md` (*The visualizer and the projectM
   trial*), and the code can be read in git at `b30812c`. **Kept as groundwork** (the
   user confirmed keeping it, session 73): the hearing clock (`AudioEngine.Heard`, also
   the seek bar's timing), the tap (`SampleTap`; `AudioEngine.TapEnabled`, off by
   default, `TapFormat`, `TryReadHeard(..., framesAhead)`), `Core/Analysis/TapConverter`,
   `Core/Analysis/LiveSpectrum` and `Core/Analysis/VisualizerFeed`, each with its tests.
   A visualizer of our own would start from `VisualizerFeed`: give it a window and a
   renderer, and new tokens in both files. Don't suggest projectM again.

**Design notes for the next round of critique.** The user works in a screenshot loop:
they look, then give precise notes, and lately each note removes decoration.
Suggested and not picked: filled transport glyphs, and coloured shuffle/repeat when
on. Don't add them unasked.

**Dropped by the user (2026-10-06): don't build or suggest them.** Library-wide tag
stripping, recovering dates lost to pre-session-12 saves from MusicBrainz, resuming
playback on launch, a Last.fm Love button, TAK/DTS playback. Also declined
(2026-10-07): converting hi-res files to 16-bit to save space. Dropped 2026-10-14:
noticing a change of the Windows shared format without a restart, lowering memory
during a scan (FLAC reader skipping PICTURE blocks, `GCConserveMemory`), and code
signing.

### Retired from HANDOFF.md, 2026-12-03

Moved word for word at the end of session 85 to bring the handoff under 15 KB. Apart
from session 85, none of it had been confirmed by the user then.

**The handoff's "Built and installed, not yet seen by the user" list** (sessions 84 and
82 have since been committed in `1ad26d4` and `d751f15` and released in v0.13.0):

- **Session 85** (released in v0.13.0, installed, `1ad26d4`; **confirmed by the user**:
  "This is working well"): Listening History on AudioFool's own record,
  synced with the phones through `mpaulrenlund/audiofool-listens`; Last.fm removed and its
  history imported. HISTORY.md, *session 85*; `docs/listening-history.md`.
- **Session 84 (built, not yet installed; uncommitted)**: the Lyrics window (right-click a
  song → Lyrics…, Ctrl+K; the song menu now Analyze, Edit Tags, Genius, Lyrics). Spec
  §6.10; design/progress.md, *The Lyrics window*; docs/architecture.md.
- **Session 82 (uncommitted at the time of writing)**: a UI/UX review of the whole app,
  `design/ux-review.md` (its *Status* says what's done and what's open), and its fix round:
  the library dot in the "off" colour beside a problem, the tag window saying when the drive
  is away, first-run lines naming Settings › Libraries, plain network errors, Enter and
  Ctrl+S saving, shortcut text in the menus, no Minimize on blocking windows, and four
  smaller wording fixes. design/progress.md, *The UI/UX review's fix round*.
- **Session 80**: EQ panel, chip double-click (`697f77d`); header shuffle buttons
  (`3da522d`). Spec §6.3–6.5, §6.8; design/progress.md.
- **Session 79** (committed `87f7574`): the built-in equalizer, its EQ chip and menu.
  Design and measurements: `docs/equalizer-plan.md`; README *Equalizer*. Real DSD over
  PCM with the EQ on was never played (it needs exclusive mode).
- **Session 78** (committed `b5238c3`): the bar's and the header's artist names in the
  seekbar's colour; a black-and-white cover gives a grey.
- **Session 77** (committed `0b9c505`): the album header's artist name in its own cover's
  colour; Dark's Play/Pause glow only while playing. The playback bar's cover colour
  itself the user has seen.
- **Session 76**: Statistics → ARTIST VS ALBUM ARTIST (committed `80f8a6b`) and LEADING
  ZEROS (committed `5f34ead`, with the one-time re-read).
- **Session 75**: the Genius window (committed `89926f0` + `dc0b6a2`).
- Older items checked off-screen only, from sessions 71, 68, 67, 61, 60, 59 and 39.

**Next step 2's older items, "what was checked off-screen only":**

   - **Session 71:** the × after the status text (clears a Statistics filter,
     dismisses a one-off message); a dialog with the main window maximised on the
     second monitor; Ctrl+J under a search.
   - **Session 68, drives:** with AudioFool open, pull the SSD: the status bar says
     D:\Music is not available within a couple of seconds. Plug it back in: the
     warning clears; under another letter the status bar says "Music folder moved
     to …" and songs play (Next carries on in the queue). F5 does the same if the
     drive came back while AudioFool wasn't looking.
   - **Session 67, playback:** a song that won't open skipped by Next or the queue
     (the status bar names it).
   - **Session 61:** a Bit-Perfect rate change keeping the old track's last ~0.2 s,
     heard on music.
   - **Session 60:** closing AudioFool during an album save with a new cover keeps the
     window open with "Finishing saving" until it's done; the album window on a
     compilation (boxes start empty with "Varies by track - kept unless changed", and
     saving another field leaves each track's own).
   - **Session 59:** double-click a song in Explorer, one from `Downloads` (plays on
     its own, the view stays) and one from `D:\Music` (goes to its album and plays with
     the album after it), with AudioFool open and closed, and several at once; **Clear
     All** in Statistics' Quality Check (the prompt, then every row None).
   - **Session 39:** edge scrolling while dragging in a playlist (real drags are
     confirmed; asked 2026-10-20: not tried yet).

### Retired from HANDOFF.md, 2026-12-07

Next step 2's items for sessions 76–80, "what was checked off-screen only", moved here word for word
to keep the handoff under 15 KB. None of them had been tried by the user yet.

   - **Session 80:** the EQ panel (album, playlist, seekbar's colour, compact
     below ~1396 px, click opens Peace, edits show on switching back); the chip's
     double-click; the headers' shuffle icons.
   - **Session 79, the equalizer:** a preset (dot lit, "· EQ"); switching mid-song
     without a click; Bit-Perfect with it on; a DSD album in Bit-Perfect with it on (no
     "· EQ"); still chosen after a restart; Open Peace… and an edit heard once the menu
     opens; an AutoEq `.txt` in the EQ folder.
   - **Session 78:** the bar's artist name now the seekbar's colour (in Light a little
     harder to read than the old blue), a black-and-white cover's grey.
   - **Session 77:** the album header's artist name in its cover's colour (browse a few
     albums, and a theme switch), and Dark's Play/Pause glow going on pause. The bar's
     cover colour itself the user has seen (their screenshot that asked for the header).
   - **Session 76:** Statistics → ARTIST VS ALBUM ARTIST, a click on a row, and a
     fixed track leaving the filter. LEADING ZEROS: the one-time re-read on the first
     start ("Updating the library for this version…", about a minute), then the row,
     and an album leaving it after Edit Album Tags → Remove Leading Zeros.

### Retired from HANDOFF.md, 2026-12-10

Moved here word for word to keep the handoff under 15 KB (session 90). None of next step
2's items below had been tried by the user yet.

   - **Session 84:** Lyrics on a playing song (the lit line, the follow, the wheel pausing
     it), a click on a line of another song (starts it there), a song with a .lrc file,
     one with lyrics only online (LRCLIB), and Ctrl+K.
   - **Session 82:** with the SSD unplugged, open Edit Tags (greyed, the message at the
     bottom) and double-click a song (the dot turns yellow/red beside "Can't open …"); Enter
     and Ctrl+S in a tag window; the shortcut text in the logo menu and the song menu;
     Statistics with no Minimize.
   - **Session 83:** the cover viewer: the wheel or a pinch zooms at the pointer, + / − /
     0, a drag moves a zoomed cover, the open and closed hand pointers.

The state paragraphs that stood under *State at handoff*:

**Sessions 86–89** (released in v0.14.0 and installed; **not yet seen by the user**; to
try: step 2; `HISTORY.md`): Statistics in three columns; Listening History in four columns
with a SUMMARY card; a Keyboard Shortcuts window; a bigger logo click area; the status
bar's buttons centred (`badb7c4`); the mini player, Ctrl+U (`62384c3`); the waveform
taller (`6366f4b`); cover art in the song's Edit Tags window (`367b3ec`).

**Released in v0.13.0 and installed:** session 85, Listening History (`1ad26d4`,
**confirmed by the user**); session 84, Lyrics, and 83, the cover viewer's zoom; session 82,
the UI/UX review's fixes (`d751f15`; `design/ux-review.md` *Status* has what's open). Sessions
82–84 **not yet seen by the user**, nor sessions 75–80 (Genius, Statistics' rows, the cover
colour, the equalizer and EQ panel): what to try is in next steps 1 and 2. The per-session
lines that stood here are in `HISTORY.md`, *Retired from HANDOFF.md, 2026-12-03*.

### Retired from HANDOFF.md, 2026-12-10, session 91

Moved here word for word once the user confirmed them (session 91). The old next steps 1
and 3, and next step 2's items for sessions 86–88 and 90:

1. **Ask how the Genius window went** (session 75; installed, never seen by the user).
   Right-click a song → Genius…, or Ctrl+G. Worth hearing about: a song it matched to
   the wrong page, or missed though Genius has it (the fix is in `GeniusMatch`, see
   *The Genius window* in `docs/architecture.md`); how the sections read; "Show 50 more"
   on a song with many comments; the closest results offered for a soundtrack or
   instrumental. A design note from the user means the usual plan-then-approve loop.

   - **Session 90:** play, Pause, Next and Stop as usual (the freeze fix is in the
     song-end code); close AudioFool while a tag save of the playing song runs (the music
     stays off).
   - **Session 88:** Ctrl+U: the corner, a drag, a click on the line, a double-click back.
   - **Session 87:** the status bar's buttons and text centred in the strip under the
     playback bar; Listening History's SUMMARY card (the top artist's cover from the
     drive, the period switch).
   - **Session 86:** a click just beside or above the logo opens the menu and it stays
     open (the corner still resizes the window); Statistics' three columns, fitted to its
     cards; Listening History's four columns, Close under RECENTLY PLAYED;
     Settings › Keyboard Shortcuts….

3. **The close X that sometimes ignores clicks** (sessions 51, 59 and 66). In tag
   windows and Statistics the X sometimes ignored **several clicks in a row**. Since
   session 66 `Services/CloseButtonSafetyNet` clicks the X when WPF-UI loses a click, and
   the click log records every hit test between a press on the X and its release (*The
   close X: safety net and click log* in `docs/architecture.md`). The user: "It's working
   well so far."
   - Ask whether it has ignored a click since, and whether the window buttons still
     highlight on hover (session 51's fallback was removed over that, though it was
     never shown to be the cause).
   - Read the `titlebar:` lines in `playback.log`. "WPF-UI lost the click on the X; the
     safety net clicked it" marks each catch. The "hit test at x,y from another thread,
     pointer at ..., over nothing; X pressed True" line before it is the question that
     wiped the mark: a spot far from the pointer, sent by another thread, means another
     program (PowerToys, Logi Options+, ShareX and Teams run here; quitting them one at
     a time during a spell would name it). If no hit test shows and the mark is already
     False at the first one, the press never registered: look at WPF-UI's handling of
     the press instead.

   Answered in session 91: no ignored click since, and the buttons still highlight. If
   it is reported again, the `titlebar:` reading above is the place to start.

### Retired from HANDOFF.md, 2026-12-21, session 95

Moved here word for word to keep HANDOFF.md under 15 KB; both confirmed by the user
(session 91). From *State at handoff*:

- **Session 90 (2026-12-10):** a cleanup review of the whole app,
  **`docs/cleanup-review.md`** (ranked, with what's fixed), and four fixes from it,
  committed `f17f2fa`, installed, **confirmed by the user** (session 91): Pause, Next, Stop or a
  save at the exact end of a song froze the app for good (*The END sync and the engine's
  lock*, `docs/architecture.md`); the X during a save of the playing song started it
  again; song rewrites now on the disk before the swap; background faults logged. Also
  installed with it: `4270b74` (the X silences the music at once).
- **Session 91 (2026-12-10):** the cleanup review's quick sweep (dead code incl.
  `ScanOnStartup`, the one warning, one HttpClient setup `AppHttp`, failed saves logged,
  the flaky-test fix): `docs/cleanup-review.md`, top. Build 0 warnings. Installed
  (19 files, hashes identical); nothing in it shows on screen.
