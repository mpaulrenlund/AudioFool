# AudioFool — session handoff

Updated 2026-12-20 (session 94: the visualizer, our own engine). Read this alongside
`README.md`: the README covers *how the app works*, this covers *where things stand and
what is open*. How-to and reference notes are in `docs/` (index at the end); read a file
only when its line says so. What each past session changed, and why, is in
**`HISTORY.md`** (oldest first); look there when you need the story behind a piece of
code, not at the start of every session.

---

## Where everything lives

| What | Path |
|---|---|
| Source | `C:\MusicPlayer` (solution is `AudioFool.slnx` — the new XML format, not `.sln`) |
| **Installed app** | `%LOCALAPPDATA%\Programs\AudioFool\` ← what the shortcuts launch |
| Publish output | `C:\MusicPlayer\publish\` (a build artifact, *not* what runs) |
| Settings | `%APPDATA%\AudioFool\settings.json` |
| Scan cache | `%LOCALAPPDATA%\AudioFool\library.json` (~13 MB) |
| Saved cover thumbnails | `%LOCALAPPDATA%\AudioFool\art\` (~11 MB, disposable; session 47) |
| Playback log | `%LOCALAPPDATA%\AudioFool\playback.log` (stall diagnostics, rolls at 4 MB; session 48; the first stutter reads are under sessions 48–49 in `HISTORY.md`). Readable from Claude's shell as long as the shell never writes it |
| Native BASS DLLs | `C:\MusicPlayer\lib\bass\x64\` (13 of them) |
| Music library | `D:\Music` — external 4 TB SSD "Marc SSD", ~26,000 tracks, 692 GB |
| Session history | `C:\MusicPlayer\HISTORY.md` (what each session changed, oldest first) |
| Theme spec and decisions | `C:\MusicPlayer\design\` (`theme-spec.md`, `theme-tokens.json`, `progress.md`); PS2 Dark's in `design\ps2-dark\` (spec of differences, `theme-tokens.dark.json`, `screenshots\` of both themes) |

**The single most important workflow fact:** `dotnet publish` writes to
`C:\MusicPlayer\publish`, which is **not** the copy the user runs. Publishing without
copying makes it look like your change did nothing. Always finish with the copy step.

---

## Build and install

`tools\ship.ps1` builds in Release, runs the tests, publishes, and installs over the
installed copy; `-NoInstall` stops before installing, and `-InstallOnly` installs what is
already in `publish` without rebuilding. Ask before closing a running
AudioFool to install (it stops the music). Releases: the `/release` skill,
`.claude/skills/release/SKILL.md`. The manual commands, and the traps behind each step:
`docs/build-and-release.md`.

## Version control

`C:\MusicPlayer` is a git repository on branch `main` (no feature branches), with a
**private** GitHub remote `origin`; `git push origin main` works with no setup. Commit and
push only when the user asks, and report the result in a line. Write the message to a file
and use `git commit -F <file>`: a double quote in a PowerShell here-string breaks the
commit. More (vendored DLLs, `eol=lf`, ignores): `docs/build-and-release.md`.

---

## State at handoff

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
- **Session 92 (2026-12-14):** the phone's YOUTUBE COMMENTS, ported to the Genius
  window (the 20 most-liked on the video Genius links), with **Settings › YouTube…** for
  the user's own YouTube Data API key (DPAPI-encrypted, as History Sync's token).
  Built, installed, committed `e0d6cee`, pushed, **confirmed by the user** ("It works").
  Not in a release yet. Details: `design/progress.md`, README *Genius*.
- **Session 94 (2026-12-20): the visualizer is back**, our own MilkDrop-style engine
  (Direct3D 11; Tunnel, Smoke and Rings, each built round the kick; `docs/architecture.md`,
  *The visualizer*). Built, installed, committed (see `git log`). **Confirmed by the
  user in shared output: on the beat** (2026-12-21); **in Bit-Perfect it isn't** (open
  bug, below). Smoke's beat score (0.36) is under the 0.5 bar; Tunnel 0.66, Rings 0.64.
  Test files: `C:\Users\MarcusRenlund\Music\AudioFool visualizer test\` (delete when done).
- **1,406 tests** pass. **Last release: v0.14.1** (2026-12-08, tag on `563ce68`): the
  in-app update's fix (every assembly loaded before the swap). v0.14.0 (`6db23ad`) had
  the mini player, cover art for a single song, Keyboard Shortcuts window, Listening
  History's and Statistics' new columns (sessions 86–89).
- **In-app update on the home PC** failed for v0.13.0 ("Access to the path is denied"):
  its copy ran from a folder AudioFool couldn't rename files in. The user moved it to
  `%LOCALAPPDATA%\Programs\AudioFool`. Its v0.14.0 update then swapped the files but
  threw FileNotFoundException (ManagedBass.Mix) in Stop: fixed in v0.14.1 (`HISTORY.md`,
  2026-12-08). The update to v0.14.1 still runs v0.14.0's updater (play a song first);
  the fix is first tried for real on the update after it.
  A pre-check naming the folder was offered and turned down for now (`HISTORY.md`,
  2026-12-03).
- **Flaky tests:** the four "allocates nothing" tests failed now and then; fixed in
  session 91 (no tiered JIT in the test project, `Allocations.Fewest`). Watch that
  they stay quiet.
- **The library cache is version 4** (session 76: `Track.LeadingZeros`). The first start
  after installing re-reads every song's tags in the background, once.
- An install is checked by hashing the files, not by launching AudioFool from Claude's
  shell (*A launch from Claude's shell writes playback.log* in `docs/traps.md`).
- Old session lists: `HISTORY.md`, *Retired from HANDOFF.md* (2026-11-11 onwards).

**Confirmed by the user** (session 91, 2026-12-10; `HISTORY.md`): session 90's fixes,
sessions 86–88 (Statistics' three columns, Listening History's SUMMARY card, Keyboard
Shortcuts, the logo's click area, the status bar centred, the mini player), the Genius
window (75), the equalizer (79–80), and the close X's safety net (no ignored click,
hover fine). Session 85, Listening History, confirmed before.

**Released and installed, not yet seen by the user** (to try: step 1): session 89 (the
taller waveform, a single song's cover art); sessions 82–84 and 76–78 (the UI/UX fixes,
Lyrics, the cover zoom; Statistics' rows, the cover colour).

**Waiting on the user:** the rest of their look at the visualizer (step 1); which of the UI/UX review's open items to take next (its
*Status*, `design/ux-review.md`); which cleanup items to take next (step 4), and whether
~14 messages change " - " to " · " (`docs/cleanup-review.md` §9); how the home PC's
in-app update goes on the next release.

**Known open bugs:** **the visualizer is off the beat in Bit-Perfect** (the user,
2026-12-21; on the beat with Bit-Perfect off). Not investigated. Suspects, unchecked: the
exclusive device's buffer against the hearing clock, the 1.5-frame lead, `TryReadHeard`
failing at the window's far end. Start with a playback.log line of the feed's lead and
reads in each mode, then the click track in Bit-Perfect. Otherwise only the small items
under step 3. The close X's ignored clicks
are caught by the safety net (*The close X: safety net and click log* in
`docs/architecture.md`; the old step is in `HISTORY.md`, *Retired from HANDOFF.md,
2026-12-10, session 91*).

**Audio pops** were traced to the work laptop (sessions 55–57), not AudioFool. Closed;
don't raise it. If they are reported again, read *If audio pops are reported again* in
`HISTORY.md` (under *Retired from HANDOFF.md, 2026-11-11*).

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

---

## Suggested next steps

Open items only; finished ones are in `HISTORY.md`. Open a session with step 0, then ask
about step 1 (ask; don't re-explain), then which of 2, 3 and 4.

0. **Listening History** (session 85): set up, imported and in use on the desktop and
   both phones. A newer Last.fm export only matters for plays made before a phone had
   0.25.0 (`tools/lastfm-import`, `docs/listening-history.md`). **Session 93:** the
   Spotify history (May 2019 to Dec 2026, 64,875 listens) imported into the repository
   as device `spotify` (`tools/spotify-import`), and a **Year** menu after All Time:
   built, installed, committed `401e6dc`, **not yet seen by the user**. Ask them to try
   the menu, and whether the phones cope with the 92 new month files (the phone has no
   Year menu; not asked for).
1. **Ask the user to try what was checked off-screen only:**
   - **Session 94, the visualizer** (on the beat in shared, confirmed): does Smoke read as
     on the beat (under the bar)? Is intensity 5 right? Which scenes stay? Where does it
     open (it reuses session 58's saved place; unchecked)? MilkDrop presets: later, the
     user's call after living with the scenes.
   - **Session 89:** the seekbar waveform as tall as Play/Pause; Edit Tags on one song of
     an album with different covers: Choose Image… or Search Internet…, then Save (that
     song's picture only; the bar's cover follows).
   - **Sessions 39–84** (the × after the status text, drives, Explorer double-clicks,
     Clear All, album saves, a Bit-Perfect rate change, playlist edge scrolling; the
     cover colours, ARTIST VS ALBUM ARTIST, LEADING ZEROS; Lyrics, the cover viewer's
     zoom, session 82's UI/UX fixes): the lists are in `HISTORY.md`, *Retired from
     HANDOFF.md*, 2026-12-03, 2026-12-07 and 2026-12-10 (the equalizer's items there
     are confirmed).
2. **A visible, editable queue view**: the most conspicuous missing player feature.
   The equalizer's later steps, each its own design round, none asked for yet: a slider
   editor like Peace's, the GraphicEQ format, presets per headphone switching on their
   own (`docs/equalizer-plan.md`, *Not in this change*).
3. **Smaller open items** (session 60's review is otherwise all fixed):
   - `AudioEngine` itself has no tests (1,800 lines; `OutputChain` and `BassRuntime`
     neither). Session 67 pulled the playback decisions out into tested pieces
     (`TrackEnd`, `ReopenPoint`, `DopRule`, `PlayOrder.Candidates`); the next seams are in
     `docs/cleanup-review.md` §5.
   - Unverified, ask before chasing: tracker modules are played without BASS's Prescan,
     which may mean no seeking in them (`docs/cleanup-review.md` §1).
   - ThemeLab `--window genius` has one stale check, "Genius… sits just under
     Analyze…": the song menu has had Edit Tags… between them since Lyrics
     (2026-11-30). A one-line fix, offered in session 92, not taken up yet.
   - The phone's `core/.../youtube/YouTube.kt` comment and `design/android-spec.md`
     §5.2 still say "the desktop has no YouTube"; left for the user to decide.
   - A folder added during a scan is skipped by that scan (F5 or the next start reads
     it); small, left out on purpose.
   - **Ideas offered in session 66, not picked yet:** Windows' own media controls (SMTC:
     the media keys from any app, the song and cover in Windows 11's media pop-up,
     headphone buttons; F9–F11 could then go) and a Duplicates row in Statistics (albums
     held twice, and the space they take).
4. **The cleanup review** (session 90, `docs/cleanup-review.md`; its bugs are fixed).
   The quick sweep is done (session 91). Recommended order for the rest: `Track`
   as a record; the tag window's rules into Core with tests; split `MainViewModel` and
   `MainWindow` into partials. Later: ThemeLab's `Main`, AudioEngine seams. The shared
   dialog styles are visual: plan first.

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
signing. The visualizer was removed in session 65 and is back since session 94 with our
own engine; don't suggest projectM again (the trial: `HISTORY.md`, *The visualizer and
the projectM trial*).

---

## Other docs: read when...

- **`docs/verifying.md`**: before any visual check or UI test (UI Automation and
  `PrintWindow`, ThemeLab, theme-before-window, testing a portable drive with `subst`).
- **`docs/traps.md`**: before running shell commands that build, test or touch AppData
  (Claude's AppData redirect, PowerShell traps, WPF gotchas that cost real time).
- **`docs/architecture.md`**: before changing playback, the library cache, tagging,
  themes, the title bar, single-instance start-up or the Genius window.
- **`docs/build-and-release.md`**: if `tools\ship.ps1` fails, for the manual build
  commands, or for a release (with the `/release` skill).
- **`docs/cleanup-review.md`**: before any cleanup or refactor (the 2026-12-10 review,
  ranked, file and line for each item).
- **`docs/equalizer-plan.md`**: before changing the equalizer (its design, the user's
  answers, what each piece measured).
- **`HISTORY.md`**: the story behind a piece of code, finished items, and reference notes
  retired from this file.
