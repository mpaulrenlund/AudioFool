# AudioFool

> New session? Read [HANDOFF.md](HANDOFF.md) first — it covers current state and the
> open items, and points to `docs/` for the build-and-install loop, verifying and the
> traps worth not rediscovering.

A lightweight Windows 11 music player built around one idea: **Artist → Album → Song**,
with nothing else in the way.

- Artists sort alphabetically, with a leading "The" ignored — *The Beatles* files under **B**.
- Albums sort oldest at the top, newest at the bottom - by full release date where the
  files carry one, so two albums from the same year still come out in release order.
  An album tagged with only a year sorts at the start of that year.
- Songs sort by disc number, then track number.
- Two looks, switched at any time with the **Theme** button in the status bar or
  **Ctrl+T**, and remembered for the next start (Dark until you pick one):
  - **PS1 Light**: the light grey of the original PlayStation console. Lighter
    panels (`#CAC7C3`) sit on a slightly darker window (`#BAB7B3`), with 1 px outlines
    and squarish 4 px corners. The round transport buttons echo a controller's face
    buttons.
  - **PS2 Dark**: the matte black of the PlayStation 2, with the same layout, sizes and
    molded buttons.

  Colour is rare and always means something:
  - **The playback colour** (teal in Light, blue in Dark): Play/Pause, the seek bar's
    waveform and the playing song's row.
  - **Artist names** in the playback bar and the album header have the seek bar's
    colour; the Genius window's has a colour of its own (blue in Light, a pale blue
    in Dark).
  - **The cover's colour:** in the playback bar, the artist's name, Previous,
    Play/Pause, Next and the seek bar take the playing cover's main colour instead,
    made dark enough for Light or light enough for Dark, as on the phone. The album
    header's artist name does the same with the header's own cover. A black and
    white cover gives a neutral grey (a bright one in Dark); only a song with no
    cover keeps the colours above.
  - **Shuffle and Repeat when on:** Shuffle turns blue and Repeat red.
  - **Status chips:** in Light a yellow dot means off and a teal one on; in Dark,
    standby red and power-light green. The dot before the status line takes the "off"
    colour while the line reports a problem (a song that won't open, a failed save,
    the drive not connected).

  Selection is a row a shade off the panel with no outline, and lists scroll without
  visible scrollbars. The design is specified in `design/` (spec, tokens and mockup;
  `design/ps2-dark/` for what Dark changes).
- A waveform in the seek bar: the playing track's loud and quiet parts, in the playback
  colour (or the cover's) up to where you are and grey after, moving smoothly while it plays. It's read in the background
  when the track starts (well under a second for most files); until then the bar is plain.
- Gapless playback.
- The seek bar, the time and the now-playing song follow what you hear, not the decoder,
  which runs about 200 ms ahead (the audio waiting in the device). At a gapless join the
  title and cover change when the new song reaches the speakers; a seek still shows its
  target straight away.
- [Listening History](#listening-history): plays and minutes from this PC and the phone, by period.
- [What Genius says about a song](#genius): its write-up, questions and answers,
  explanations of the lyrics, credits and listeners' comments.
- [A song's lyrics](#lyrics), with the line being sung lit as it plays; click a line
  to jump there.
- Optional [bit-perfect output](#output-modes) — exclusive WASAPI at the source's own
  sample rate, with DSD-over-PCM passthrough for DACs that support it.

---

## Prerequisites

| What | Why | Install |
|---|---|---|
| **.NET 10 SDK** | Builds the app | `winget install Microsoft.DotNet.SDK.10` |
| **BASS libraries** (x64) | Audio decoding and output | See [one-time setup](#one-time-setup-bass) |

Visual Studio is **not** required. The `dotnet` CLI is enough. If you'd like an IDE,
Visual Studio 2022+ (free Community edition) or VS Code with the C# Dev Kit both work.

---

## One-time setup: BASS

Playback uses [BASS](https://www.un4seen.com/) from un4seen. The NuGet packages
(`ManagedBass.*`) contain only the C# bindings — the actual native DLLs can't be
redistributed through NuGet, so they have to be fetched once by hand.

**They are already in place** at `lib/bass/x64/`. If you ever need to redo it:

1. Download these from <https://www.un4seen.com/bass.html>:

   | Zip | Gives you |
   |---|---|
   | `bass24.zip` | Core: MP3, Ogg Vorbis, WAV, AIFF, MOD/S3M/XM/IT |
   | `bassmix24.zip` | The mixer that makes gapless playback possible |
   | `bassflac24.zip` | FLAC |
   | `bassdsd24.zip` | DSD (`.dsf`, `.dff`) |
   | `basswasapi24.zip` | WASAPI output (needed later for native DSD / bit-perfect) |

2. From each zip, take the DLL out of the **`x64/`** folder — not the one at the root,
   which is 32-bit — and drop it into `lib/bass/x64/`.

The `.csproj` copies everything in that folder next to the executable automatically,
so no code changes are needed when you add an add-on.

> **Licence.** BASS is free for non-commercial use. If AudioFool ever became a product
> you sold, un4seen would want a licence fee. Not an issue for personal use.

### Format coverage

All of these are installed and loading. `BassRuntime` reports any that go missing.

| Format | Provided by |
|---|---|
| MP3, Ogg Vorbis, WAV, AIFF, MOD/S3M/XM/IT | `bass.dll` (core) |
| FLAC | `bassflac.dll` |
| DSD (`.dsf`, `.dff`) | `bassdsd.dll` |
| Opus | `bassopus.dll` |
| AAC / M4A | `bass_aac.dll` |
| ALAC (Apple Lossless) | `bassalac.dll` |
| WMA | `basswma.dll` |
| APE (Monkey's Audio) | `bassape.dll` |
| WavPack | `basswv.dll` |
| Musepack | `bass_mpc.dll` |
| AC-3 | `bass_ac3.dll` |

A missing add-on is never fatal — the app starts, names what's unavailable in the
status bar, and refuses only the files it genuinely can't decode.

**Two formats from the original wish list are not covered: TAK and DTS.** un4seen
publishes no add-on for either. The options are a third-party build
([BASS_DTS](https://github.com/pudding-fox/BASS_DTS),
[BASS_FFMPEG](https://github.com/pudding-fox/BASS_FFMPEG) which covers a wide range
via FFmpeg), or wiring LibVLCSharp in as a fallback decoder for anything BASS
refuses to open. `AudioEngine.CreateDecodeStream` is the single seam where that
would slot in.

Note the third-party add-ons live under `un4seen.com/files/z/2/...` rather than
`files/...` — worth knowing if a download 404s.

---

## Build, test, run

```bash
dotnet build AudioFool.slnx
```

```bash
dotnet test tests/AudioFool.Core.Tests/AudioFool.Core.Tests.csproj
```

```bash
dotnet run --project src/AudioFool/AudioFool.csproj
```

---

## Creating an .exe

```bash
dotnet publish src/AudioFool/AudioFool.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o publish
```

That produces `publish/AudioFool.exe` (~61 MB) alongside a handful of DLLs that
**must stay in the same folder**:

- `bass.dll`, `bassmix.dll`, `bassflac.dll`, `bassdsd.dll`, `basswasapi.dll` — the audio engine
- `wpfgfx_cor3.dll`, `PresentationNative_cor3.dll`, `D3DCompiler_47_cor3.dll`, `PenImc_cor3.dll`, `vcruntime140_cor3.dll` — WPF's own native bits, which .NET cannot bundle into a single file

**Self-contained** means the target PC needs no .NET installed. If you'd rather have a
~2 MB executable and don't mind requiring the
[.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0), swap
`--self-contained true` for `--self-contained false`.

Add `-p:DebugType=none` to skip the `.pdb` files in a distribution build.

### SmartScreen

The executable is unsigned, so the first launch on another machine shows
"Windows protected your PC" → **More info** → **Run anyway**. Getting rid of that
requires an Authenticode code-signing certificate (a few hundred dollars a year),
which is rarely worth it for a personal project.

---

## Project layout

```
AudioFool.slnx
├── src/AudioFool.Core/          class library, no UI dependencies
│   ├── Models/                  Track, Album, ArtistGroup
│   ├── Library/                 SortRules, TagReader, LibraryScanner, LibraryCache,
│   │                            LibrarySearch, LibraryRelocator
│   ├── Playback/                BassRuntime, AudioEngine, OutputChain
│   └── Settings/                AppSettings (JSON in %APPDATA%\AudioFool)
├── src/AudioFool/               the WPF app
│   ├── ViewModels/              MainViewModel, AlbumItemViewModel
│   ├── Services/                AlbumArtService, GlobalHotkeys, TaskbarControls
│   ├── Formatting/              column display + converters
│   └── MainWindow, ArtWindow    the two windows
├── tests/AudioFool.Core.Tests/  xUnit tests: sorting, cache, search, drives
└── lib/bass/x64/                native BASS DLLs (see above)
```

The sorting rules live in `SortRules.cs` with no UI or file-system dependencies,
which is why they can be tested directly — see `SortRulesTests.cs`.

---

## Keeping the library on a portable drive

Fully supported, including the two things that normally break a music player on
removable storage.

### Moving the library

1. Copy your music to the drive. Use a method that **preserves timestamps** -
   `robocopy /MIR`, or Explorer drag-and-drop, both do. That lets the cached tags be
   reused after the move instead of every file being re-read.
2. In AudioFool, logo menu → Settings → Libraries → **Add Folder…**, and point at the new location.
3. Confirm the track count matches, and play something.
4. Only then remove the old copy.

The first scan of a new location reads every tag, which takes longer over USB than
off an internal disk - budget a couple of minutes for a large library. It happens
once; after that startup is back to a fraction of a second.

> AudioFool's cache stores file paths and tags, not audio. **It is not a backup.**
> Verify the copy plays before deleting anything.

### When the drive letter changes

Windows assigns letters in the order things are plugged in, so a drive that is `E:`
today can be `F:` tomorrow. Every cached path would then point nowhere and the
library would look empty.

On startup, any configured folder that has gone missing is looked for under the
other drive letters. A candidate is only accepted once files the cache knows about
are confirmed present there - so it can't latch onto an unrelated drive that happens
to have a folder of the same name. When it matches, the folder setting and all cached
paths are re-pointed and **no tags are re-read**.

Verified end to end with `subst`: a library scanned on `X:`, disconnected, then
brought back as `Y:` was re-pointed with zero tags re-read.

The same happens **while AudioFool runs**. Pressing **F5** (or the status bar's
Refresh) looks for a missing folder under the other letters before it scans. And
AudioFool hears drives being plugged in and pulled out: when one of the music
folders has come or gone, it refreshes by itself about a second and a half later.
Pull the drive and the "not available" warning shows; plug it back in and the
warning clears, or, under a new letter, the status bar says "Music folder moved to
…". The lists, the play queue and the song playing follow the new letter, so Next
carries on. A drive that holds none of the music folders (a phone, a USB stick)
changes nothing.

### When the drive isn't connected

The library stays browsable, showing what the last scan found, and the status bar
says which folder is unavailable. Playing a track reports that the file can't be
reached rather than failing silently.

Critically, **a disconnected drive is never mistaken for a deleted library**. Tracks
on an unreachable folder are carried over untouched instead of being reconciled, so
the cache survives intact and reconnecting costs nothing. This was a real bug during
development - an absent folder was silently skipped, every track was reported
removed, and the cache was overwritten with nothing. There are now tests for both
halves of the distinction: an *unreachable* folder preserves its tracks, while a
folder that is present and genuinely empty still reports them as removed.

The same holds when the drive goes **during** a scan. A folder whose listing breaks
off, or that is gone by the time the tags have been read, is treated as unplugged
from the start, and the status bar says so. A song whose file can't be opened (the
drive going, or the file locked) keeps the tags it had; a new one is listed by its
file name and read properly at the next scan. Anything saved in AudioFool while a
scan runs (tags, a cover) is kept when the scan finishes.

### The settings file

`%APPDATA%\AudioFool\settings.json` holds the music folders and the History Sync token.
Each save is written beside it first and then swapped in, and the one before is kept
as `settings.json.bak`. A damaged file is moved aside as
`settings.unreadable-<time>.json` and the backup is used. If the file is there but
locked for more than a moment at startup, AudioFool runs without saving anything
that session (the status bar says so) rather than write defaults over it.

### Playback

Nothing special is needed. BASS reads through ordinary Windows file I/O, so any drive
letter works the same. Verified playing FLAC from a mounted drive letter in exclusive
bit-perfect mode.

If the drive is pulled *during* playback, the current track stops. Reconnect and
press play again: the queue is still there, under the new letter if it changed.

---

## Keyboard shortcuts

Logo menu › Settings › **Keyboard Shortcuts…** lists them all in the app (a section of
Library Statistics until 2026-12-03).

**Global** — these work from any application, whether AudioFool has focus or not:

| Key | Does |
|---|---|
| **F9** | Play / pause |
| **F10** | Previous track, or restart the current one if more than 3 seconds in |
| **F11** | Next track |

F10's split behaviour is the convention every player has trained us to expect: press
it early to go back a track, press it mid-song to start that song again.

> **These keys stop working in other applications while AudioFool is running.**
> Windows grants a hotkey exclusively to whoever registers it first, so F11 will no
> longer toggle fullscreen in a browser, and F10 won't open a menu bar. That is how
> `RegisterHotKey` works, not a choice made here.
>
> To turn them off, set `"GlobalHotkeys": false` in
> `%APPDATA%\AudioFool\settings.json` and restart. There is deliberately no UI toggle
> — taking keys away from every other app shouldn't be one stray click away.

If another application already owns one of the keys, AudioFool cannot claim it. It
says so in the status bar on startup rather than leaving you pressing a key that
does nothing.

Auto-repeat is suppressed, so holding F11 skips one track rather than tearing through
the album.

### Window shortcuts

These only apply when AudioFool has focus:

| Key | Does |
|---|---|
| Media keys | Play/pause, next, previous, stop |
| **F5** | Rescan the library |
| **Enter** | Play the selected track |
| **F2** | Edit the selected track's #, Song, Artist or Album in place (the cell you last clicked). A second single click on the selected row does the same. **Enter** saves, **Escape** cancels |
| **Escape** | Close the album-art viewer (so does Ctrl+D) or a dialog; in a tag window it asks first if something was typed (Save, Don't Save, Cancel); in the search box, leave it and keep the search (the × clears it) |
| **Enter**, **Ctrl+S** (in a tag window) | Save, as the Save button does (Enter in Comments starts a new line). In the main window Ctrl+S is still Shuffle |
| **Space** | Play / pause |
| **Ctrl+S** | Shuffle on / off |
| **Ctrl+E** | Next repeat setting (off → whole queue → this track) |
| **Ctrl+Left / Ctrl+Right** | Previous / next track |
| **Ctrl+Up / Ctrl+Down** | Volume up / down by 5% (unmutes; nothing in Bit-Perfect, where the volume is fixed) |
| **Ctrl+M** | Mute / unmute |
| **Ctrl+L** | Like / unlike the playing song |
| **Ctrl+J** | Jump to the playing song in the lists and select it (clears a search or Statistics filter that hides it; a click on the now-playing title does the same) |
| **Ctrl+F** | Go to the search box |
| **Ctrl+B** | Bit-Perfect on / off |
| **Ctrl+T** | Switch between the Light and Dark themes (as the status bar's Theme button does) |
| **Ctrl+R** | Rescan the library (as F5) |
| **Ctrl+W** | Statistics |
| **Ctrl+Y** | [Listening History](#listening-history) |
| **Ctrl+H** | [Find and Replace](#find-and-replace) |
| **Ctrl+Q** | Analyze the selected song, or the playing one if no song is selected |
| **Ctrl+G** | [Genius](#genius) for the selected song, or the playing one if no song is selected |
| **Ctrl+K** | [Lyrics](#lyrics) for the selected song, or the playing one if no song is selected |
| **Ctrl+D** | Album-art viewer for the playing album, or the selected album if nothing is playing; Ctrl+D again closes it |
| **Ctrl+U** | Mini player: a small always-on-top window with the playing song, in place of the main window (also in the logo menu). It opens in the main display's bottom-right corner; drag it to move it. Ctrl+U again, a double-click on it, or closing it brings the main window back. Space, the Ctrl+arrows and the other playback keys work in it too |
| **Ctrl+Shift+F** | The [visualizer](#the-visualizer) (as the status bar's Visualizer button does); again to close it, from either window |
| **+ / −** (in the album-art viewer) | Zoom in / out at the centre of the cover. **0** shows the whole cover again. Ctrl may be held too, as in a browser |

**Zooming the album-art viewer.** The mouse wheel zooms in and out at the pointer,
and so should a touchpad pinch (Windows sends it as the wheel with Ctrl). A zoomed
cover can be dragged around with the left button: the pointer is an open hand over it,
and closes while you drag. The two hands are AudioFool's own (Windows has no grab
pointers), white with a black outline like Windows' default pointers, sized to your
pointer size and each monitor's scaling; they don't follow Windows' black or coloured
pointer styles. The viewer opens on the whole cover, which is also as far out
as it goes; the far end is 400% of the file's own pixels. The window keeps its size:
the cover zooms inside its frame. While zoomed, the caption under the cover adds the
zoom level ("3000 × 3000 · JPG · 250%"). The viewer loads a copy at most 2,000 px
wide; zoomed past what that copy holds, it decodes the file at its own size (once, and
only for that window). Double-click, Escape and Ctrl+D still close it.

Space is left to the text while you type in the search box or edit a cell, and to
the name while you type to jump in Artists or Albums ("pink floyd"); otherwise it is
always play/pause, even on a focused button. While a song-table cell is being edited
the Ctrl shortcuts are off (Enter saves, as before), and in the search box the
Ctrl+arrows move by word as usual. Holding a key acts once, except the volume.

### Taskbar controls

Hover AudioFool's taskbar icon and the thumbnail carries **Previous, Play/Pause, Next
and Stop** buttons. Play/Pause shows ▶ when nothing is playing and ⏸ while something
is. The glyphs are white on a dark taskbar and black on a light one. The thumbnail's
heading — and the taskbar tooltip and Alt-Tab — read "Artist · Title" while a track
is loaded, "AudioFool" otherwise.

### Fitting the track columns

Double-click the divider between **#** and **Song** to fit every column to what is
on screen at once. Double-clicking any other divider fits just the column to its left,
which is what a data grid normally does.

The fit is not a plain measure-and-set. Time, Disc, Kind, Bitrate, Bit Depth and
Sample Rate are sized first and always get their full width — their headers are wider
than their values, so clipping them loses a word rather than a character. Whatever is
left over goes to **Song**, then **Artist**, then **Album**, in that order, with each
keeping a minimum so it never collapses. Song ends up absorbing the slack, so it keeps
growing and shrinking with the window afterwards.

---

## Play order

Two small buttons sit at the right end of the transport controls in the now-playing
bar, stacked: **repeat** on top, **shuffle** below. Both light up in the accent colour
when active (repeat shows a small "1" on its corner for "this track"), and both are
remembered between sessions.

| Control | States |
|---|---|
| Shuffle | Off, or on |
| Repeat | Off → whole queue → this track → off (the button cycles) |

Shuffle keeps the queue itself in album order and plays it through a separate order,
which has three consequences worth knowing:

- **Turning shuffle on never interrupts what is playing.** The current track is pinned
  to the front of the new order and everything else falls in behind it.
- **Turning shuffle off restores the album running order**, again without interrupting
  the current track.
- **Previous walks back through what you actually heard**, not through the album order.

Shuffle covers the whole queue exactly once before stopping — or before wrapping, if
repeat is set to the whole queue. It will not play the same track twice in a pass.

**Shuffling the library or an artist.** The shuffle icon at the right end of the
ARTISTS header plays your whole library (every song in the ticked folders) from a random
song; the one at the right end of the ALBUMS header does the same with the selected
artist (or every selected artist). Both turn shuffle on, so Next keeps picking at random
from that queue, and neither moves the lists (Ctrl+J goes to the song).

---

## Likes and playlists

The last column of the song list is a heart. Click it to **like** a song, which adds it
to the end of the **Liked** playlist; click again to unlike it. A liked heart is filled
pink.

The small list button at the right of the **ARTISTS** header switches that panel to
**PLAYLISTS**: **Liked** first, **Recently Added** second, then the rest most recently
changed first; click it again, or click the PLAYLISTS label, to go back. While playlists
show, the Albums panel is empty and the song list shows the chosen playlist, in its
order, under a header with its picture, name, when it was last changed, how many
tracks and how long. **#** is the song's place in the playlist. Double-click a
playlist to play it from the top.

- **Add songs** by right-clicking them (one or a selection) and choosing **Add to
  Playlist**, which also offers **New Playlist…**. A song already in a playlist isn't
  added twice.
- **Remove songs** with **Remove from Playlist** on the same menu, while a playlist
  shows. The files are untouched.
- **Reorder songs** by dragging them: press a row (or one of several selected) and
  drag, and a line shows where they'll land. Hold near the top or bottom edge to
  scroll; Esc cancels. This works in the playlist's own order: if you've sorted by
  another column, click **#** first. A song already playing keeps the order it started
  with; the new order applies the next time you start a song.
- **Rename, delete or give a playlist a picture** by right-clicking it. Without a
  picture it shows the first song's cover. Liked can't be renamed or deleted.
- Typing in the search box goes back to Artists: search covers the library.

**Recently Added** holds every song that arrived on the drive in the last 30 days,
going by each file's creation time (as the ARTISTS · RECENT sort does), from the ticked
library folders. Nothing is saved for it: it's worked out again on every scan, tag save
or folder tick, and each time the Playlists panel opens. Here the **Albums** panel is
used again: it lists the albums with new songs, newest arrival first, each row naming
its artist on a line under the title, with the year and track count below that. The song list
starts with every recent song, album by album, newest album first, each in disc and track
order, under a "Recently Added · Last 30 days" header. **Click an album** to narrow the
list to it, under the usual album header ("9 of 13 tracks" when only part of it is new);
click **Recently Added** again to see everything. It can't be renamed, deleted, given a
picture, added to, removed from or reordered; **#** is the track number. A library copied
to a new drive gets new creation times, so everything would read as recently added for
30 days.

Playlists live in `%LOCALAPPDATA%\AudioFool\playlists.json`, not in the music files,
with chosen pictures copied beside it in `playlist-pictures\`. Each song is stored by
its path plus its artist and album, so a library drive that comes back under another
letter is matched up again. **A song whose file can't be found stays in its playlist**
and simply isn't shown (the header says how many are "not found"), so an unplugged
drive never empties a playlist.

The file is saved as `settings.json` is: each save is written beside it, flushed to
the disk and swapped in, and the one before is kept as `playlists.json.bak`, so a
crash or a power cut mid-save can't lose your playlists. If the file can't be read
at startup, the backup is used (your last playlist change may be missing) and the
damaged file is kept as `playlists.unreadable-<time>.json`; if it is locked,
playlists are shown from the backup and nothing is saved over it that session. The
status bar says which, for the session.

---

## Listening History

AudioFool keeps its own record of what you listen to, on this PC and, with the phone
app, on the phone, and adds the two together. It replaced Last.fm on 2026-12-02, after
Last.fm started charging (Pro) to read your history back.

Logo menu → **Listening History** (or **Ctrl+Y**) shows it, laid out like Statistics:

- **A period switch**: Last Week, Last Month, Last 3 Months (the last 7, 30 and 90
  days), Year to Date, Last Year (the previous calendar year) or All Time. It opens on
  Year to Date.
- **Tiles** for the period: plays, minutes, and how many artists, albums and songs you
  played.
- **TOP ARTISTS, TOP ALBUMS, TOP TRACKS**: ten each for the period, as "312 plays ·
  1,040 min", with bars measured by plays against the first.
- **RECENTLY PLAYED**: the last 20 plays, newest first, whatever the period; plays from
  the phone end in "· Phone", and from the Shanling Q2 player in "· Q2".
- **SUMMARY**, under TOP TRACKS: the period at a glance. A cover of the top artist's
  (their most-played album's, or any of theirs the library holds), the top five artists
  and tracks side by side, and the minutes. It follows the period; nothing on it is
  clickable.
- **The line beside Close** says whether the phone's plays are included and when they
  were last fetched.

**What counts.** A song is a **play** after a minute of listening, or, if it is shorter
than that, when heard to its end. **Minutes** count every second heard, including songs
skipped before the minute. Only listening counts: seeking forward, pausing or the PC
sleeping adds nothing, and going back to the start of a song (Previous in its first
3 s, or a Repeat One loop) begins a new listen. A song with no title tag goes by its
file name.

**A click on a row goes to it** in the library and closes the window: an artist, an
album, or a song selected in its album. Only rows the library holds can be clicked
(ticked folders only). Names are matched loosely (case, accents, punctuation and "&"
don't matter, nor a trailing "(Remastered)"), because the phone's tags or an edit since
may spell them differently; a row that still doesn't match can't be clicked.

**Your Last.fm history is in it too** (imported 2026-12-02, 13,220 plays from 7 Dec 2025):
every scrobble counts as a play, but Last.fm kept no listening time, so those minutes
are estimated from each song's length. `tools/lastfm-import` and
`docs/listening-history.md` say how to import a newer export.

The record is kept in `%LOCALAPPDATA%\AudioFool\listens\`, one file per device and
month (`desktop-2026-12.json`), saved as the playlists are, with a `.bak`. A song in
progress is saved every 30 seconds of listening.

### History Sync

Logo menu → Settings → **History Sync…** sets up the sharing with the phone, through a
private GitHub repository of yours:

1. Make a private repository on GitHub (any name, e.g. `audiofool-listens`).
2. Make a fine-grained token on GitHub for that repository alone, with **Contents** set
   to **Read and write**.
3. Enter the repository (`owner/name`, or paste its address) and the token, and click
   **Save and Sync**. The token shows as dots.

AudioFool then syncs when it starts, after a play when the last sync is five minutes
old, when Listening History opens, and when it closes (a few seconds at most). Each
device writes only its own month files and reads the other's; if both write one at the
same moment, GitHub refuses the second and the next sync puts them together, so nothing
is lost. **Stop Syncing** forgets the token here; the repository keeps your listens.

The token is stored in `settings.json`, encrypted with Windows' own per-account
encryption (DPAPI): a copy of the file is no use on another PC or to another Windows
account, where History Sync asks for it again. The file format and the sync are written
down in `docs/listening-history.md`, the contract with the phone app.

---

## Find and Replace

Logo menu → Settings → **Find and Replace…** (or **Ctrl+H**) changes text across the whole library
at once: deleting "(Remastered)" from every title and album, say.

1. Type the text in the top box and press **Find** (or Enter). Every match in the
   **Title, Artist, Album Artist and Album** tags of the ticked library folders is
   listed, one row per song and tag, with the file it's in. The search box makes no
   difference, and a folder on a drive that isn't connected is skipped. **With two
   or more songs selected** in the Songs table when it opens, it looks only through
   those, and the title says how many ("Find and Replace · 12 tracks"), until the
   window closes.
2. Type what goes in its place in the second box: **AFTER** shows the result as you
   type. Leave it empty to delete the text. The spaces a change leaves are tidied, so
   deleting "(Live)" from "Song (Live) Mix" gives "Song Mix".
3. Untick a row to leave that tag alone. The box in the header ticks or unticks every
   row, and Space flips the selected rows together. Then press **Replace**: it asks
   first, with the number of songs and tags, and saves them one by one with the
   progress under the list.

- Case doesn't matter unless **Match case** is ticked. **Whole words** stops "and"
  from matching inside "Andy" or "Band". Accents always have to match: "Motley" doesn't
  find "Mötley".
- A tag that would read the same afterwards isn't listed, and isn't written.
- **Changing the Find text clears the list**, so Replace only writes what you can see.
  Ticking an option finds again.
- **Every artist a song holds is changed**, not only the first one, which is all the
  Songs table shows. A song with no artist of its own shows its album artist in both
  rows, and gets no artist tag added.
- **A song changed since Find** (in Mp3tag, say) is left exactly as it is, and named
  afterwards. A song changes whole or not at all: all its ticked tags, or none.
- **Undo** puts back everything the last replace changed, for as long as the window
  stays open. A song changed again since then is left alone.
- The saves are made as the tag windows' are, so a cut-off save can't damage a song, and
  closing AudioFool (or the window) waits for one under way.

---

## About

Logo menu → **About** plays the PlayStation's start-up over the main window: the Sony
screen, then the PlayStation screen as the chime starts, with the start-up sound
(about 15 seconds), and AudioFool's version ("AudioFool v" and the version this copy
is, read from the app itself) at the bottom of each. A click or any key ends it early.
The About line in the menu shows the same version beside it, in grey ("About v0.11.0").

- Music that is playing pauses for it and carries on from the same place afterwards.
- In Bit-Perfect, AudioFool holds the DAC for itself, even paused, so no other sound
  could reach it. For the intro it lets go of the DAC and takes it back afterwards,
  still Bit-Perfect. The sound plays at AudioFool's volume through Windows' default
  device.
- The pictures and the sound are inside the exe; the sound is unpacked to the temp
  folder (`AudioFool-intro.mp3`) when played, because Windows' media player needs a file.

### Checking for updates

The **Refresh** icon at the right end of the About line checks GitHub for a newer
release (the rest of the line still plays the intro). The status bar says "Checking
for updates…" meanwhile.

- **Nothing newer:** "No new version is available. You have the latest, v0.11.0."
- **A newer release:** "AudioFool v0.12.0 is available… Download and install it?" with
  **Install** and **Cancel**. Install downloads the release's
  `AudioFool-<version>-win-x64.zip` (the status bar shows the percentage), unzips it to
  the temp folder, swaps the files into the folder AudioFool runs from, and restarts
  into the new version. Music that is playing stops.
- **How the swap works:** Windows won't overwrite a running program's files but lets
  them be renamed, so each file is renamed to `name.old` and the new one copied in. If
  any file can't be swapped, every file is put back and the app is unchanged. The new
  copy waits for the old one to close (settings and library saved as on any close),
  then removes the `.old` files.
- **Offline, or GitHub refuses** (it allows 60 checks an hour without signing in):
  "Couldn't check for updates" and the reason. Nothing changes.
- It relies on the release zip's name; see docs/build-and-release.md.

---

## Finding a song's file

Right-click a song → **Open in Windows Explorer** opens its folder with the file
selected. With several rows selected, it opens the one you right-clicked. If the file
has moved, the nearest folder that still exists opens instead; if the drive isn't
connected, the status bar says so.

---

## Genius

Right-click a song → **Genius…** (or **Ctrl+G** for the selected song, or the playing
one) opens a window with what [Genius](https://genius.com) has on it. The top is your
own song: its cover, title, artist, album and year, and an **Open on Genius** link to
the page in your browser. Under it, each part Genius has, in one column:

- **ABOUT**: Genius's write-up of the song.
- **QUESTIONS & ANSWERS**: the answered ones, Genius's pinned ones first.
- **ANNOTATIONS**: the line-by-line explanations, each under the lyric line it explains
  (in grey). The artist's own are marked **Verified**. Genius's unreviewed ones are left
  out.
- **CREDITS**: written by, produced by, released, recorded at, then everything else
  the page lists (mastering, players, artwork, label…).
- **CONNECTIONS**: what it samples and what samples it, covers, remixes and live
  versions; five of each, then "and 80 more". Genius's translation pages are left out.
- **COMMENTS**: listeners' comments, most-voted first, with name, date and votes. 50 at
  a time; **Show 50 more** at the end fetches the next ones.
- **YOUTUBE COMMENTS**: the 20 most-liked comments on the song's YouTube video, most
  likes first, with name, date and likes, and an **Open on YouTube** link at the end.
  The video is the one Genius's page links (the official one as a rule); with none
  linked there is no section, as YouTube isn't searched. Needs your own YouTube key
  (below).

A part Genius has nothing for isn't shown. Web addresses in the text are links.
Genius doesn't give out lyrics, so the window has none beyond the short lines the
explanations quote.

**Finding the page.** The song is searched as artist and title, then by the title
alone. Extras are left off the title first, because Genius's search finds nothing with
them: "(Remastered)", "- 2011 Remaster", "(Live)", "(feat. …)", "(from …)", a year in
brackets. A result counts only when both its artist and its title are your song's,
compared loosely (case, accents, punctuation, "&"/"and" and a leading "The" don't
matter; one artist of a joint credit is enough). With no such result the window says
"Genius has no page that matches this song. Click one of the closest below if it's the
right one." and offers up to five of Genius's closest results; a click on one loads its
page under your song's header. Game and film
soundtracks and many instrumental tracks have no page.

**One window.** It stays open while you use the player. Opening it for another song
switches it to that song; it doesn't follow the next song that plays. Each song is
looked up once per run, so opening it again is instant. Nothing is saved to disk.

It reads the API genius.com builds its own pages from, which needs no account or key
but isn't documented: if Genius changes it, the window says it couldn't load the page,
and nothing else in AudioFool is affected. If only the comments, the annotations or
the questions fail, the rest shows with a line saying which were missing.

**YouTube comments** come from the YouTube Data API with a key of your own, free from
Google Cloud: turn on the YouTube Data API v3 in a project, make an API key, and paste
it in **Settings › YouTube…** (the phone's key works too). Save checks it with YouTube
once and keeps it only if YouTube takes it; it is kept in settings.json encrypted for
your Windows account, as History Sync's token, and sent only to YouTube, in a request
header. **Remove Key** forgets it. Without a key the section says so, with an **Add a
Key…** link to that window. YouTube is asked for its 100 "Top comments" and the 20
with the most likes are shown (YouTube can't sort by likes itself); each video is asked
once per run, which costs 1 of the key's 10,000 free requests a day. If YouTube turns
the key down, the section offers **Change the Key…**; if it can't be reached, **Try
again**.

---

## Lyrics

Right-click a song → **Lyrics…** (or **Ctrl+K** for the selected song, or the playing
one) opens a window with its lyrics, under the same header as the Genius window: its
cover, title, artist, album and year. The window stays on that song; right-clicking
another one with it open switches it.

**While that song is playing**, the line being sung is lit in the seekbar's colour (the
cover's, as the seekbar) and a little larger; the lines already sung are a lighter grey.
The list scrolls by itself to keep the lit line about a third of the way down. Scroll it
yourself and it leaves you alone for three seconds. **Click a line** and the song plays
from there: it jumps if the song is already playing or paused, and otherwise starts it
as a double-click would and then jumps.

**Where the lyrics come from**, in this order (the phone's rule):

1. **A .lrc file beside the song** with the same name (`03 Song.flac` → `03 Song.lrc`),
   as LRCGET and foobar2000 save them. UTF-8, UTF-16 with its mark, or Windows' Western
   code page.
2. **The song's tags**: timed lyrics in an ID3v2 SYLT frame, then LYRICS (USLT in MP3s),
   SYNCEDLYRICS and UNSYNCEDLYRICS, which often hold LRC text. Timed lyrics win over plain
   ones, whichever of the two holds them.
3. **[LRCLIB](https://lrclib.net)**, a free, open lyrics database, only when the files
   have none. It is told the artist, title, album and length. Its answers are kept until
   AudioFool closes; nothing is saved to disk.

Lyrics without timing are shown as written, with nothing lit, and clicking does
nothing. A line under the lyrics says where they came from. Nothing is ever written to
your music or its folder.

---

## The visualizer

The status bar's **Visualizer** button (three bars, left of Theme) or **Ctrl+Shift+F**
opens it in a window of its own; the same again closes it.

It is AudioFool's own, drawn the way MilkDrop draws: each frame is the last one
zoomed, turned and warped a little and faded, with the waveform and shapes drawn on
top, which is where the trails, tunnels and smoke come from. Unlike MilkDrop's
presets, every scene is built round the kick drum: AudioFool finds each kick in what
you hear (the low end, about 35 to 130 Hz, jumping well above the moment before it)
and the picture moves on it.

- **Nine scenes**, changing about once a minute on a beat, blended over three
  seconds, each starting in a fresh colour:
  - **Tunnel:** the picture flows towards you through a ring made of the waveform;
    each kick speeds the zoom, the edges most, then it eases back.
  - **Smoke:** a slow swirl drifting upwards with a thin wave through it; each kick
    pushes it outwards, sends a ripple out from the middle and lifts the light.
  - **Rings:** each kick releases a ring that spreads and fades while the picture
    turns slowly; a soft glow in the middle swells with the kick, and the treble
    sparkles.
  - **Kaleidoscope:** soft lights and the waveform, mirrored round the middle; each
    kick turns the folds and swells the lights.
  - **Starfield:** stars flying at you past a dim cloud; each kick surges the flight
    and stretches them into streaks.
  - **Ink:** each kick drops colour that spreads, runs together and curls like ink in
    water, lit as a liquid.
  - **Ribbons:** the left channel sheds silk upwards, the right downwards; each kick
    swells both and throws the silk further.
  - **Landscape:** a wireframe country flown over at a steady pace; each kick throws
    the hills up.
  - **Crystal:** nested outlines turning against each other, their trails split into
    rainbow colours; each kick swells them from the inside out.

  A picture of each: `design/screenshots/visualizer-scenes.png`.
- **Right / Left:** the next or previous scene.
- **Up / Down:** how hard the beat hits, 1 to 10 (saved). The level shows for a
  moment in the bottom-right corner.
- **No strobing:** anything that brightens on a kick rises over 30 ms rather than
  flashing.
- **On time.** It draws what is coming out of the speakers, not what the decoder has
  reached ~200 ms earlier, and reads it a frame and a half ahead: the time a frame
  takes to reach the screen.
- **[ / ]:** the picture 5 ms earlier or later, up to 90 ms either way, saved. The
  sound takes a different time to reach your ears in Bit-Perfect than through
  Windows' mixer, and AudioFool can't measure that part, so each is kept apart: set
  it with Bit-Perfect on and again with it off. The popup says which ("Bit-Perfect ·
  -15 ms"). The keys go by the character typed, so AltGr+8 and 9 work on a Swedish
  keyboard.
- **It never touches the audio.** It reads a copy of what is sent to the DAC, taken
  before the volume (so turning down doesn't shrink it), and only while the window is
  open. In Bit-Perfect the DAC still gets exactly the same samples, DSD over PCM
  included.
- **DSD looks like the CD.** DoP is unwrapped and filtered back to PCM for the
  picture, and everything above 20 kHz is left out, so DSD's ultrasonic noise and
  hi-res content up there don't make it busier.
- **Fullscreen:** double-click the picture or press **Alt+Enter**; again, or
  **Escape**, to come back. It covers the monitor it is on, hides the cursor after
  3 s still, and keeps the display awake while music plays. Unplug that monitor and
  it comes back as a window. Escape in a window closes it.
- **Playback keys work in it too:** Space, Ctrl+Left/Right, Ctrl+Up/Down, Ctrl+M,
  Ctrl+L, Ctrl+S, Ctrl+E, Ctrl+B and Ctrl+T.
- **Drawing:** Direct3D 11 on the graphics chip Windows gives AudioFool (Windows' own
  software renderer if there is none), on a thread of its own, at the monitor's
  refresh rate. Nothing is drawn while the window is minimised or the PC is locked.

---

## Opening songs from Explorer

Double-click a song (with AudioFool as its app, or through **Open with**) and it plays
at once, in place of what was playing. Only one AudioFool runs: a song opened while
it's open goes to it, and its window comes to the front; starting it again just
brings the window forward.

- **A song in the library** plays as a double-click on its row does: AudioFool goes
  to its artist and album (leaving playlists, a search or a Statistics filter) and
  plays it with the rest of the album after it.
- **A song from anywhere else** plays on its own; the library view stays where it
  was. It isn't added to the library and isn't remembered as the last song played.
- **Several songs opened together** play as one queue, by folder and then by name as
  Explorer lists them ("2" before "10").

Opened while AudioFool is starting, a song waits for the audio engine, and a song in
a music folder also for the library, so it can be shown in its album.

---

## Analyzing a track

Right-click a song → **Analyze…** opens a window with the track's **spectrogram**
(time left to right, frequency bottom to top, loudness from black through purple, red
and orange to yellow) and **AudioFool's opinion** of whether the audio matches what the
file claims to be: its format, bit depth, sample rate and bitrate, as the song table
shows them.

The whole file is decoded in the background, about a second or two per track, without
touching playback. The window isn't modal, so several can be open side by side to
compare tracks; closing one stops its analysis. If several rows are selected, the one
you right-clicked is analysed.

The opinion is one of **Consistent**, **Can't tell**, **Possibly not…** or **Not…**,
with the reasons in plain sentences and the measured figures underneath. What it looks
for:

- **A lossy source in a lossless file.** MP3 and AAC encoders cut everything above
  16–20.5 kHz, depending on bitrate, and the spectrum stops dead there. A real CD master
  fades out, or ends at 21 kHz or above where the converter's filter is. A cutoff below
  19 kHz is called lossy outright; one between 19 and 20.6 kHz only *possibly* lossy,
  since a few masters are filtered there too. The cutoff is drawn on the picture as a
  dashed line.
- **An MP3 re-encoded from a lower bitrate.** A 320 kbps file that stops at 16 kHz was
  made from something around 128 kbps. Only *possibly* when it's less than 2 kHz short:
  older iTunes and Xing encoders cut at 16 kHz whatever the bitrate.
- **Fake hi-res.** An 88.2 kHz-and-up file (or DSD) with nothing above about 24 kHz, or
  with a mirror image of the treble just above 22.05 kHz, was upsampled from CD quality.
  Faint noise only up there is called *possibly* not hi-res.
- **Fake 24-bit.** A 24-bit file whose music uses only 16 bits, the other eight zero.
  Real 24-bit audio uses them in nearly every sample; some albums are 16-bit with only
  the fades or edits done in 24-bit, and those count as fake too.

It can't see everything: a very quiet or dull recording leaves nothing above 14 kHz to
judge, and is reported as **Can't tell**, as is music that stops below 11 kHz (old
game samples, lo-fi), since no encoder cuts that low. DSD is read as 176.4 kHz PCM for
the analysis. Tracker modules have no source quality to check.

### Checking the whole library

Logo menu → **Library Statistics** has a **QUALITY CHECK** section with a row per problem:
likely and possibly transcoded lossless, upscaled and possibly upscaled MP3, fake and
possibly fake hi-res, and fake 24-bit. Click a row to show those tracks in the library,
as with the other rows.

**Check quality** reads three 10-second slices of each track (about 11 minutes for
26,800 tracks, on four background threads while you keep listening; the slices gave the
same verdict as reading whole tracks). Progress shows in the status bar, and Statistics
can be closed while it runs. The results are kept in
`%LOCALAPPDATA%\AudioFool\quality.json`, so later checks only read new or changed
files, and stopping (or quitting) keeps what was done. A result follows its file to a
new drive letter; a retagged file is checked again. Only the ticked folders are checked.

### Clearing a song you know is genuine

The check is sometimes wrong: an early digital master filtered at 20 kHz reads as
possibly transcoded, for example. To take a song out of a row:

- **From the library.** Click the row in Statistics, then right-click a song, several
  selected songs, or an album → **Not Fake 24-bit** (the wording follows the row: **Not
  Fake Hi-Res**, **Not Transcoded**, **Not Upscaled**). An album clears only the songs the
  row shows. They leave the list at once, and the status bar says how many are left.
- **From Analyze.** The window has a button beside Close for each row the song is in.
  Pressing it clears the song from that row and becomes **Put Back: Fake 24-bit**; a line
  under the opinion says it's cleared. The opinion itself doesn't change.

Clearing takes the song out of **that row only**: a song cleared from Fake 24-bit still
shows under Fake hi-res. A row and its *possibly* twin count as one (both say the hi-res
isn't real, for instance). Cleared songs are counted in a grey **Cleared by you** row
under the others; click it, then right-click → **Put Back in Quality Check** to undo.

- **All at once.** **Clear All**, beside the check's button, clears every song still in
  a row from every row it's in, after asking. It shows only while there is something
  to clear. Songs a later check flags (new or changed files) show up as usual.

Clearances are kept in `%LOCALAPPDATA%\AudioFool\quality-cleared.json`, apart from the
check's results, so a retag (here or in Mp3tag) or a later change to the check's rules
doesn't undo them. They follow a song to a new drive letter, as playlists do, and are
told apart by folder, so clearing disc 1's "01 Intro.flac" (in `CD1`) doesn't clear
disc 2's in `CD2`. A song
replaced by a file of a different format (another bit depth, sample rate, or an MP3's
bitrate) is no longer cleared. Nothing is written to the music files. The file is
saved as the playlists are, with the save before kept as `quality-cleared.json.bak`
and read if the file is damaged.

---

## Extra covers

Many files carry the cover two or three times. AudioFool always shows the best one (see
*When a file carries several covers* below); this removes the others and the space they
take.

- **Find them.** Statistics → **EXTRA COVERS** → **Check covers**. It reads the pictures
  in every track, about a minute and a half for 27,000 tracks off a USB SSD, while you
  keep listening, and remembers what it found in `%LOCALAPPDATA%\AudioFool\covers.json`
  (later checks read only new or changed files). The **Extra covers** row says how many
  albums and tracks and how much space would be freed.
- **Clean them.** Click the row, then right-click an album in the Albums list (not the
  header picture) or an artist in the Artists list → **Keep Best Cover**. It acts on the
  songs the row shows of that album or artist, or of every selected one: **Ctrl+A in
  Artists does the whole library**. Each song keeps only its best cover, and the empty
  room the others leave is cut to 5 KB, so a later small tag edit still doesn't rewrite
  the file. Then each folder gets `cover.jpg` from the kept cover, unless it already has
  one at least as big or also holds another album's songs (the status bar counts those).
  Progress is in the status bar; every 30 seconds the songs done
  leave the list and are saved. **To stop**, right-click an artist or album → **Stop
  Keeping Best Covers**: the song in hand is finished, and a second run picks up the rest.

The original file is never edited. Each song is rebuilt as a new copy beside it, with
every byte copied as it was except the extra pictures and the padding, and checked
before it replaces the original: the music must match byte for byte, every tag must read
back the same, and exactly one cover, the best, must be left in all of the file's tags.
Anything that doesn't check out is left as it was and named in the status bar. The file
keeps its creation date, so Recently Added is unaffected. A song that is playing is let
go for a moment and picks up where it was (a short gap). FLAC, MP3 and DSF; other
formats aren't listed.

A DSF keeps its tag after the music, where its header points, and the header also holds
the file's size. The music and the header's pointer stay as they were; the tag is
rewritten in place and the size corrected. Any bytes after the tag, past the end the
header gives (a tagger that shrank the tag without shortening the file leaves them), go
too: about 1.4 MB in each of the library's *Dark Side of the Moon* DSFs.

---

## PNG covers

Statistics → **PNG COVERS** lists the PNG covers left in the library, on the way to
converting them to JPEG. Two rows:

- **Embedded PNG covers**: songs with a PNG picture inside, with the albums, songs and
  bytes of PNG. Filled by the Extra Covers check above (no button of its own); a picture
  counts by its contents, not by the type its tag claims. Every format counts, DSF and
  M4A included.
- **PNG cover files**: `.png` files of any name in the songs' folders (`cover.png`,
  `folder.png`, a back scan), looked for each time the window opens (under a second).

Clicking a row narrows the library to those albums, as the other rows do.

**Convert them.** With a row's filter on, right-click an album in the Albums list or an
artist in the Artists list → **Convert PNG Covers to JPEG**. It acts on what the row
shows of that album or artist, or of every selected one: **Ctrl+A in Artists does the
whole library**. Progress is in the status bar; every 30 seconds the work done is saved
and leaves the list. **To stop**, right-click → **Stop Converting PNG Covers**; a second
run picks up the rest. The JPEGs are quality 95 with full colour resolution: about a
third of the PNGs' size and visually the same (quality 100 saved only a fifth and made
one cover in four bigger, measured on 60 of the library's covers). Every PNG is
converted, even the few that come out bigger.

- **Embedded:** each song's cover is re-encoded and becomes its only picture, through
  the same checked rewrite as Keep Best Cover (a new copy, checked for identical audio,
  identical tags and exactly that one picture, then swapped in, creation date kept).
  Anything that doesn't check out is left as it was. FLAC and MP3.
- **Files:** `cover.png` becomes `cover.jpg` (any name, same name). A PNG beside a JPEG
  of the same name with at least as many pixels is only removed; a bigger PNG replaces
  the JPEG. Replaced files go to the **Recycle Bin**. On a drive without one (an SD
  card) the PNG is kept and the status bar says so, and a JPEG is never overwritten.
- A cut-off PNG (see below) is left as it is: its missing part would become black in the
  JPEG for good. A cut-off JPEG beside a PNG doesn't count as a copy of it.

---

## Cut-off covers

A cover whose data stops partway through (a download or copy that ended early, a tagger
that wrote the picture without its end) still opens: Windows draws the rows it has and
fills the rest with flat grey (a JPEG) or black (a PNG), without an error. The picture's
header still gives its full size, so nothing else notices. AudioFool looks for the end
itself: a JPEG's end-of-image marker after its last scan (a small thumbnail tucked
inside, with an end of its own, isn't taken for it), a PNG's closing IEND chunk.

- **Shown:** a whole picture always comes before a cut-off one. In a file holding
  several, a whole one wins whatever the sizes; for an album, another track's whole
  cover or the folder's cover file is shown over a cut-off one. A cut-off cover is shown
  only when nothing else will do, so it can be seen and replaced.
- **Kept:** Keep Best Cover keeps the whole copy and removes the cut-off one, and never
  writes a cut-off cover as `cover.jpg`; a bigger `cover.jpg` that is cut off gives way.
- **Refused:** *Choose Image…* says "That image is cut off." and keeps the old cover;
  *Search Internet* refuses a download that stops short.
- **Found:** Statistics → **CUT-OFF COVERS**, below PNG COVERS. **Cut off in songs**
  comes from the Extra Covers check (no button of its own; since this was added, the
  check reads every song once more, so press *Check covers* after updating). **Cut-off cover files** reads
  the folder cover files the songs show each time the window opens, each from its end
  first, so a whole one costs one small read. Clicking a row narrows the library to those
  albums. To fix one: *Edit Album Tags…* → *Search Internet* or *Choose Image…*; when
  the song also holds a whole copy, Keep Best Cover is enough (it shows under Extra
  covers).
- A song's saved thumbnails are drawn again once the check finds a cut-off picture in it.

---

## Output modes

The **Bit-Perfect** switch in the bottom-right of the status bar chooses how audio
reaches the sound card. It starts off on *every* launch — not just the first — because
exclusive mode silences every other application on the machine while music is playing.
That is a per-session choice, not a setting to be surprised by days later. The volume
slider works the same way, always starting at 100%.

|  | Shared (default) | Bit-perfect (exclusive) |
|---|---|---|
| Device rate | Fixed at Windows' mix rate, usually 48 kHz | Follows each track: 44.1, 48, 88.2, 96, 176.4, 192 kHz |
| Resampling | Yes, everything is converted to the mix rate | None |
| Other apps | Play normally | **Silent while a track plays** |
| Volume slider | Works | **Disabled**, pinned to unity gain |
| Gapless | Always | Within a run of same-rate tracks |
| Feeding the device | A 200 ms reserve, topped up every 10 ms | A 200 ms reserve, topped up every 20 ms (never below 80 ms measured) |

Both modes keep a reserve rather than handing over a whole block only when the device
asks (exclusive mode did that until session 49; on a Topping DX5 a delivery 35 ms late
was an audible gap). Same samples either way: only the timing of the deliveries
changed. A device that won't open that way falls back to the old way.

Two consequences worth understanding:

**Volume is disabled in exclusive mode on purpose.** Attenuating in software means
multiplying every sample, which is the definition of *not* bit-perfect. Rather than
quietly compromise, the slider goes dead — use your DAC's volume or the Windows
mixer. Hovering it explains this.

**A sample-rate change costs a short gap.** Gapless works by never stopping the
device; re-clocking a DAC from 44.1 kHz to 96 kHz means stopping it. So a 44.1 kHz
track following a 96 kHz one in the same queue has an audible gap. That's physics,
not a shortcut — and within an album (where rates are uniform) it never happens.
The gap comes after the old track: its last ~0.2 s, still in the device's buffer,
plays out before the device is reopened (measured: 174 ms were cut before session
61, 0 ms now). `playback.log` notes each change ("rate change:").

**Stop, and the end of a queue, let go of the device.** Paused, AudioFool keeps it, so
Play carries straight on; stopped (Stop on the taskbar or the media key) or finished,
it closes the connection, so in Bit-Perfect other apps can sound through the DAC again,
and the next play opens it afresh (none of the old buffer is heard). At the end of a
queue the last ~0.2 s plays out first. While stopped in Bit-Perfect the volume slider
stays greyed, as it will be when the next track starts.

**The end of a queue goes back to its first song.** When the last song of an album (or
playlist) finishes, the now-playing bar shows the queue's first song at 0:00, with its
cover, still stopped: Play starts the album again from the top. With shuffle on it is
still the first song in the album's order. The lists aren't moved, nothing is recorded as
a listen, and that first song is what the next launch opens on.

**A track that is closed and opened again carries on from what you heard**: a save that
needs the playing file, a change of sound device, Bit-Perfect switched mid-track, the
About intro. Until session 67 it carried on from the decoder's place, up to 0.2 s
further on, so that much was skipped.

**A song that won't open is skipped** (moved, deleted or damaged): Next, Previous and
the queue moving on go to the next one that does, and the status bar names what was
skipped. If nothing after it opens, the queue ends as usual. Double-clicking a song
that won't open still plays nothing and says so.

The line under the volume slider shows what the output is actually doing, e.g.
`Exclusive 96 kHz/24-bit (bit-perfect)`. If exclusive mode is refused — another app
already has the device exclusively — it falls back to shared and says so.

**Switching sound devices.** Output always goes to the Windows default device, and
follows it when it changes while the app is open — headphones plugged in, a different
device picked in Windows' sound settings. The playing track carries on from where it was
after a short gap (a paused one stays paused), and the status line names the new device.
The device is checked again at the same time: Bit-Perfect is greyed out on one that can't
do exclusive mode (Bluetooth usually can't), and if it was on, it comes back on when you
return to a device that can.

### DSD

There is no separate DSD switch: **Bit-Perfect decides.** With Bit-Perfect on, a DSD
file goes to the DAC as DSD (passthrough, via DoP) whenever the device can clock the
rate; otherwise, or with Bit-Perfect off, it is converted to PCM. Turning Bit-Perfect on
or off mid-track reopens the track in the new form, from where it was.

| | Convert to PCM | DSD passthrough |
|---|---|---|
| What reaches the DAC | PCM | The original DSD bitstream |
| Device rate | DSD rate ÷ 8 — **705.6 kHz** for DSD128 | DSD rate ÷ 16 — **352.8 kHz** for DSD128 |
| Works on | Any DAC | DoP-capable DACs only (a DAC that takes the rate but not DoP would play hiss) |

**Convert to PCM** runs at the highest rate BASSDSD allows, which is an eighth of the
DSD rate. Only 1/8, 1/16, 1/32… of the DSD rate are valid, and all of them are in the
44.1 kHz family — converting to 48 kHz would add exactly the resampling step this
whole feature exists to avoid. (BASSDSD's own default is 88.2 kHz; AudioFool raises it
to whatever the device will accept.)

**DSD passthrough** uses DoP: the DSD bitstream is carried 16 bits at a time inside
24-bit PCM words, tagged with a marker byte that alternates `0x05` / `0xFA`. A
DoP-aware DAC recognises that pattern and unwraps the original DSD; the PCM container
is just a delivery mechanism. BASSDSD generates it via `BassFlags.DSDOverPCM`, so the
markers aren't hand-rolled here.

DoP is only offered over an exclusive connection, and refused per-file when the device
can't clock that particular DoP rate, or has refused exclusive mode at it (busy, say),
falling back to PCM conversion. A DSD file opened ahead as DoP is never joined onto a
shared output either: the device is reopened for it, exclusively if it can be, else
the file is converted. That isn't caution for its own sake: DoP relies on the bits
arriving *exactly*, and any resampling or volume change turns the markers into hiss
(quiet, by the format's maths, but not music). Hence float throughout (float32
represents 24-bit integers exactly), unity gain, and matched rates.

If you want to check the marker stream yourself, the approach is to decode a chunk,
recover each 24-bit word with `(int)Math.Round(sample * 8388608.0) & 0xFFFFFF`, and
confirm the top byte alternates between `0x05` and `0xFA` with both channels agreeing.

### Equalizer

The **EQ** chip in the status bar (between Theme and Bit-Perfect) plays the music
through an equalizer preset; its dot is lit while one is in use. A click opens the
list: **Off**, your Peace presets, and any you have put in AudioFool's own folder
(**Open EQ Folder…** at the bottom opens it: `%APPDATA%\AudioFool\eq`). The choice is
remembered across launches. The readout under the volume slider ends in "· EQ" while it
plays, e.g. `Exclusive · 44.1 kHz · EQ`. **Double-click the chip** to turn the EQ off,
or, when it's off, back on with the last preset you used (remembered across launches;
the menu flickers open on the first click, as a single click opens it).

- **Where the presets come from.** Peace's (`*.peace` in Equalizer APO's `config`
  folder, found through the registry) are read where they are and never changed. The
  list is read afresh each time it opens, and an edit to the preset in use is taken up
  then, and whenever you switch back to AudioFool: save in Peace, click back into
  AudioFool, and the edit plays (crossfaded) and shows on the EQ panel. In AudioFool's own folder
  you can drop Peace presets and Equalizer APO text files (`.txt`), the format AutoEq
  publishes headphone corrections in (`Preamp: -6.2 dB`, `Filter 1: ON PK Fc 105 Hz
  Gain 2.4 dB Q 0.70`).
- **What it runs:** the preamp, peak filters, and Equalizer APO's shelf filters (LS, HS,
  LSC, HSC), worked out exactly as Equalizer APO works them out (its own source was the
  reference), so a preset sounds the same in both. A preset that uses anything else
  (Peace's other filter types, Graphic EQ, per-speaker settings, routing, surround,
  Equalizer APO's other commands) isn't listed: half a preset isn't the preset. Neither
  is one that changes nothing (Peace's empty *Equalizer Default* and the like).
- **In Bit-Perfect** the equalizer still runs over the exclusive connection, at the
  file's own rate with nothing resampled or mixed; it just isn't bit-perfect while it
  plays, and the readout says "· EQ". **Off is untouched:** with the EQ off not a
  sample is changed (measured: byte-identical).
- **DSD over PCM is never equalized** (it would turn the markers into hiss): such a
  track plays as it always has, and the readout has no "· EQ". In shared mode DSD is
  already PCM, so it gets the equalizer. While the EQ is on, a DSD track and a PCM one
  at the same rate don't join gaplessly in Bit-Perfect; the device is reopened between
  them.
- **Changing preset mid-song**, or turning it on or off, crossfades over 10 ms, so it
  doesn't click.
- **Open Peace…** (at the bottom of the menu, when Peace is installed) starts Peace to
  edit or add presets; no administrator prompt.
- **The EQ panel.** While a preset is in use, the right of the album header (and a
  playlist's) shows its name, its preamp, its curve from 10 Hz to 20 kHz with a dot at
  each band, and each band's frequency and gain underneath, as Peace lists them. The
  curve is the bands' combined effect, the preamp left out, in the seekbar's colour (the
  playing cover's). In a narrower window it drops the band numbers for a simpler shaded
  curve, and in a very narrow one it hides. A click on it opens Peace for a Peace
  preset.
- **Equalizer APO too:** in Shared mode Windows' own audio engine also runs Equalizer
  APO. With a preset active in both, the music gets both. Bit-Perfect bypasses
  Equalizer APO, so only AudioFool's applies there. **Peace applies what you edit to
  all of Windows' sound straight away** (that's how it previews), so while you edit in
  Shared mode you hear Peace's EQ on top of AudioFool's; set Peace back to an empty
  preset when you're done.
- `playback.log` names each change ("eq: IER-M9 ChatGPT at 44.1 kHz, 11 filters,
  preamp -5.1 dB"), and the once-a-minute line adds how long the equalizer took and how
  many samples it pushed past full scale (which the DAC clips: lower the preamp).

---

## How a few things work

**The library cache.** Startup used to re-read tags from every file, which is the
only slow part of a scan. Measured on a 25,977-file, 691 GB library:

| Phase | Time |
|---|---|
| Enumerate every file | 0.17s |
| Stat size + write time | 0.90s |
| **Read tags** | **17.6s** |
| Group and sort | 0.04s |
| Load 13.4 MB cache and rebuild the tree | **0.28s** |

So tags are the only thing worth persisting. `LibraryCache` writes them to
`%LOCALAPPDATA%\AudioFool\library.json`, saved as `settings.json` is: written beside
it, flushed to the disk, swapped in, the save before kept as `library.json.bak` and
read if the file is missing or damaged (so with the drive unplugged the library still
shows). Startup now goes:

1. Load the cache and show the library — about **0.3 seconds**.
2. In the background, enumerate and stat everything (~1s) and re-read tags only for
   files whose size or write time no longer matches the cache, or whose leading zeros
   aren't known yet (a song the one-time re-read after an update couldn't reach).
3. If nothing changed, leave the view alone entirely. If something did, rebuild and
   re-save.

Size plus write time is enough to catch an edited tag: rewriting a tag in place can
leave the file exactly the same length, but it always moves the write time.

Step 3 matters more than it looks. The refresh lands a second or two after startup,
right when you might be clicking around, so a rebuild re-selects the same artist and
album by name rather than throwing you back to the top of the list — and when nothing
changed it doesn't touch the collections at all.

**Saving tags without risking the song.** A tag change that fits the room a file's tag
has (most text edits) changes a few kilobytes, and only those bytes are written: if
the save is stopped partway, the audio is untouched. One that doesn't fit (a new
cover, a long field) means moving the whole song along the file, so it is made on a
copy beside the song, checked (the same audio, byte for byte for FLAC, MP3 and DSF),
and swapped in, keeping the song's creation date. A save is first made against a
stand-in that reads the file and keeps the writes in memory, which is how AudioFool
knows which kind it is (`DryRunStream`, `TagWriter.SaveTags`). Keep Best Cover and
Convert PNG Covers swap their checked copies in the same way (`FileSwap`), keeping
the original under a backup name until the copy is in place. Closing AudioFool during
a save keeps the window open until it is done ("Finishing saving"), then closes. A
working copy a crash leaves (`.audiofool-*.part`) is deleted by the next scan; a
backup a broken-off swap couldn't put back is never deleted, and the status bar
names it.

**Opening where you left off.** Each time a song starts, its path, artist and album go
into `settings.json` (`LastPlayed`). On the next launch, once the cached library is
shown, the Artists and Albums lists select that artist and album and the song is
highlighted in the track list. It doesn't start playing. If the music drive has come back
under another letter, the song is found by artist, album and file name; if the album is
gone or its folder is unticked, the app opens on the first artist as usual.

The cache is disposable: delete it, or change `LibraryCache.CurrentVersion`, and the
next start does a full scan and writes a fresh one. It's written to a temp file and
moved into place, so an interrupted write leaves the last good cache rather than a
truncated one.

**Saved cover thumbnails.** Showing a cover means opening a music file and shrinking
a picture that is typically 300 KB and sometimes 12 MB. So the Albums list's thumbnails
and the album header's cover are also kept as small copies in
`%LOCALAPPDATA%\AudioFool\art` (about 4 KB and 30 KB each), and after a restart they
come from there: measured, a thumbnail in 3 ms instead of 19 ms, and the slowest in 6 ms
instead of 185 ms. After each library check, a low-priority background thread makes the
thumbnail for every album that hasn't got one (about a minute for 2,400 albums, ~11 MB),
so even the first visit to an artist is quick. A copy is named after its tracks' file
names, sizes and write times, so it survives a drive-letter change, and a retag or a new
cover simply makes a new one. Copies unused for 90 days are deleted. The folder is
disposable: delete it and the copies are made again. A cover file changed by another
program while no track changed isn't noticed until a track does.

**Gapless playback.** The audio device is never stopped between tracks. A BASSmix mixer
stays open and each track is a *decode* channel fed into it. When a track runs dry, a
mixtime sync fires from inside BASS's mixing pass and the next channel — already decoded
on a worker thread — is spliced in on the spot. The handover costs zero samples of
silence. One subtlety: BASSmix mixes a channel added at that moment from the *start* of
the block it is working on, which would lay the next track over the last few
milliseconds of the one ending. So it is added with a start delay of exactly the frames
the ending track still filled in that block (`SpliceDelay`), and the join is
sample-exact. That matters most for DSD over PCM, where any overlap scrambles the DoP
markers and the DAC drops out of DSD for a moment. In shared mode a track at another
rate than Windows' is resampled by the mixer and joined the same way, its frames
scaled to the mixer's rate (within the resampler's few frames); until session 60 it
reopened the device instead, cutting the last 0.2 s of the track before it. See
`AudioEngine.cs`.

**BASS holds the "no sound" device.** `Bass.Init(0, ...)` is deliberate: BASS is only
ever a decoder here, and output goes through WASAPI via `OutputChain`. If BASS held the
real endpoint open in shared mode, it would be competing with our own exclusive-mode
request for the same device.

**Artist grouping** keys off the **album artist** tag, falling back to the track artist.
Without that, every compilation shatters into a dozen one-track "artists" and every
"feat." guest gets its own row in the sidebar.

**The # and Disc columns show just the number** - "3", never "3/12". A file with no
track number shows nothing. The track and disc totals are still read and kept, and are
editable in the tag dialog (right-click a track → Edit Tags…); the grid simply doesn't
show them. Clicking the header sorts numerically, so 2 comes before 10.

**Editing tags.** Right-click a track for *Edit Tags…*, or an album in the Albums
list for *Edit Album Tags…*. Right-clicking the large cover art above the tracks opens
*Edit Album Tags…* straight away; a left-click on it opens the full-size cover. Both edit publisher, composer, conductor, genre and comments as well as the
basics; separate several composers or genres with a semicolon. The album dialog also
sets the track count and disc number for every track. Any field the tracks disagree on
starts empty and marked *Varies*, and is left alone unless you type into it. So editing
an album's genre never flattens each track's own comment. To strip a tag, press the ✕
beside it; in the album dialog that clears it on every track, even where they differed.
For an album or a selection the window opens at once and reads the files in the
background, four at a time; its fields stay greyed and Save stays off until they're read
(a fraction of a second, a second or two for a 500-song artist on a slow drive).

**Walking through albums.** *Edit Album Tags…* stays open beside the main window and
follows the Albums list: click another album (or another artist, or use the arrow keys)
and the window shows that album instead. If you've typed something you haven't saved,
it asks first: **Save** writes it to the album you were on, **Don't Save** drops it,
**Cancel** stays put. **Save** keeps the window open on the album, read again from the
files, and if you renamed the album the lists move with it. **Close** shuts it.

*Edit Tags…* on a single song works the same way with the Songs table: click another
song and the window shows it, with the same question about unsaved changes. It moves
only when one song is selected, so Ctrl-clicking a second row leaves it alone. The
dialog for several selected songs still blocks the main window while open.

**A song with several artists.** The song window shows the first artist a file holds.
Leave the Artist or Album Artist box as it opened and every artist the file holds is
kept; type a new name and it becomes the only one. A song with only an album artist
shows it in the Artist box, and saving doesn't copy it into an artist tag.

**Editing several artists or albums at once.** The Artists and Albums lists take
Ctrl-click and Shift-click, like the song table. Right-click one of the selected artists
for *Edit Artist Tags…*, or one of the selected albums for *Edit Album Tags…*: one
dialog covers every track of them all (whole artists and albums, even while a search
shows only part of one), titled with what it covers, "3 artists, 214 tracks". Every
box is filled only when all the tracks agree, and only the boxes you change are
written. So selecting the three artist rows an album is split across and typing the
same Artist and Album Artist merges them; selecting "Album" and "Album (Disc 2)" and
typing one Album name merges those. After saving, the lists move to wherever the tracks
now file. With several selected, the panels to the right keep showing the first one
picked. A single artist works too; a single album opens the usual album dialog, with
its cover art.

**Release dates.** The Year box takes a year (`2026`), a month (`2026-10`) or a full
date (`2026-10-02`), always year-month-day. A file that already carries a full date
shows it there, and saving keeps it. Albums sort by that date; the browser still
shows only the year. In
MP3 and DSF files, a full date upgrades the ID3 tag to version 2.4, the first
version with a field that holds a whole date.

**Finding cover art online.** In *Edit Album Tags…*, **Search Internet…** beside
*Choose Image…* looks the album up on the iTunes Store and the Cover Art Archive, and on
fanart.tv as well once you give it an API key. Only JPEGs of at least 600 × 600 are
shown. Each size is read from the image file itself, not taken from what the site
claims. Covers by the album's artist are shown, exact title matches first, then larger
first; anything by other artists is hidden. Double-click one to use it. Like a picked
file, it is only written when you press Save.

**A file from *Choose Image…*** is read when you pick it, and judged by what's inside,
not its name: a PNG named `.jpg` is saved as the PNG it is, and anything that isn't a
JPEG or PNG (a WebP renamed `.jpg`, say) is turned down with "That image isn't a JPEG or
PNG." on the window's message line. Moving or deleting the file before Save doesn't
matter; the picture is already held.

**A new cover is the only cover.** When Save writes a new cover (from *Choose Image…* or
*Search Internet…*), each song is then left with that one picture and no room held for
the old one, so the file shrinks when the new cover is smaller. A plain save leaves some
files with two copies otherwise: an MP3 with an APE tag gets the cover in that tag too,
and one with two ID3 tags keeps the old cover in the second. A FLAC that also has an ID3
tag in front keeps the cover in its own FLAC tag, where other players look. This is the same rewrite and
check as *Keep Best Cover* (below), and only happens when a file needs it; a save that
doesn't change the cover is as before. A song that fails the check keeps what Save wrote,
and the status bar says so. A song holding a damaged old picture (one cut off inside its
tag) is saved like any other, and the save goes on to the next song. Any other error
during a save is named in the status bar.

**The folder's cover file.** Save also writes the new cover as `cover.jpg` (or
`cover.png` for a PNG) in the album's folder, over the cover file already there. It is
written beside the old one first and swapped in when complete, so a save cut off partway
leaves the old cover whole. When the format changes, the old file (say `cover.png` before
a new `cover.jpg`) goes to the **Recycle Bin** once the new one is in; on a drive without
a bin it is kept, and the status bar says so. **A folder that also holds another album's
songs** (a "Singles" folder, say) gets no cover file, since every album there shows it:
the songs of this album still get the cover inside them, and the status bar names the
folder. Songs with the same album name count as this album; songs with no album name
never do.

**When a file carries several covers.** Many files hold the cover two or three times,
sometimes at different sizes. AudioFool shows the best one wherever it is stored: a whole
picture over a cut-off one (see *Cut-off covers*), then a front cover over other pictures
(such as a band photo), then the most pixels, then a JPEG over a PNG of the same size,
then the larger file. The same choice is used everywhere the
embedded cover is: the album header, the full-size viewer, the tag editor and *Save
Embedded Art*. Nothing is written to the files; to remove the extra copies, see
*Extra covers* above.

**Saving the embedded art as a file.** *Edit Album Tags…* also has **Save Embedded
Art**, under *Choose Image…*. It takes the cover embedded in the album's files and writes
it as `cover.jpg` in the same folder (in each folder, for an album kept as "Disc 1",
"Disc 2"…). It acts at once; you don't need to press Save, and no tags change. If the
tracks in a folder carry different pictures, the one with the most pixels is used (a JPEG
over a PNG of the same size). A JPEG
is copied byte for byte, so nothing is compressed. A PNG has to become a JPEG to be
`cover.jpg`: that is the one case where the picture is re-encoded, at quality 100 with
full-resolution colour, with any transparency set against white. An existing `cover.jpg`
is replaced only by a picture with more pixels. Other cover files (`folder.jpg`…) are left
alone. As with Save, the file is swapped in whole, and **a folder that also holds another
album's songs gets no `cover.jpg`** (see *The folder's cover file* above); *Keep Best
Cover* follows the same rule for the `cover.jpg` it saves. The message line at the bottom
of the dialog says what happened.

fanart.tv needs a free personal API key from <https://fanart.tv/get-an-api-key/>. Put
it in `%APPDATA%\AudioFool\settings.json` as `"FanartTvApiKey": "..."` and restart.
Bandcamp is not searched: it has no public API, and it turns automated requests away
with a bot check.

**Library statistics.** Logo menu → **Library Statistics** opens a summary of the library:
totals, the five artists with the most tracks, the split by file type and by audio
quality (hi-res, CD-quality, DSD, and lossy above or below 256 kbps), which tags are
most often missing, and the cover checks, in three columns. Tracks by decade moved to
[Listening History](#listening-history) on 2026-12-03. It counts the same tracks the status bar
does, so folders unchecked under Libraries are left out. The cover-art row counts
folder images only; embedded artwork is not cached, so it cannot be counted without
opening every file.

Every row can be clicked. An artist takes you to that artist. Anything else - *Missing
Year*, *FLAC*, *Lossy, under 256 kbps*, *1990s* - narrows the browser to exactly those
tracks, with a chip beside the search box naming the filter; click the chip to show
everything again. Search still works inside the filter. It is made for fixing tags:
edit an album while *Missing Year* is on and it drops out of the list, and the status
bar says how many are left.

**ARTIST VS ALBUM ARTIST** counts tracks whose Album Artist isn't written the way their
Artist is: **Capitals differ** (*Void of Vision* / *Void Of Vision*), **Spelling
differs** (a leading "The", punctuation, accents, or "&" for "and": *Dirty Dozen Brass
Band* / *The Dirty Dozen Brass Band*), and **Different names** (*Kx5* / *deadmau5*).
A click shows just those tracks, not their whole albums, so each one leaves the list as
it is fixed. A blank Album Artist is counted under the missing tags instead, and spaces
at either end of a name don't count.

**LEADING ZEROS** counts tracks with a track or disc number, or either total, written
with a leading zero ("01", "1/06"), in one row: Edit Album Tags → Remove Leading Zeros
fixes all four at once. A click shows just those tracks; Edit Album Tags still opens on
the whole album. The scan notes the spelling as it reads each song (the numbers
themselves are kept as numbers, so "01" and "1" would look alike), and a save notes how
it left them, so a fixed track leaves the list straight away. After the update that
added it, AudioFool reads every song's tags once more in the background (about a
minute); until a song has been read, the section says how many are still to check.

**Bit Depth is blank for lossy formats.** MP3, AAC, Vorbis, Opus and WMA decode to float
and have no meaningful source bit depth, so the column shows an em dash rather than
inventing a "16". DSD correctly reports 1 bit.

**Album art** prefers the picture embedded in the file and falls back to `cover.jpg` /
`folder.jpg` / `front.jpg` in the album's folder. Covers are decoded off the UI thread at
the size they'll actually be displayed, and the cache is bounded at 64 MB, evicted
least-recently-used first.

---

## Known limitations

- **No TAK or DTS decoder.** See [Format coverage](#format-coverage) for the options.
- **No visible queue.** Shuffle and repeat do have controls now
  (see [Play order](#play-order)), and so does search - but what is queued cannot be
  seen, reordered or saved - it is simply whatever the track grid was showing when
  you pressed play (an album, or a set of search results).
- **Memory sits high after a *cold* scan** (~900 MB working set for a 26,000-track
  library). A post-scan compaction runs, and the cache means this only happens on a
  first run or after the cache is invalidated - but it is still worth profiling.
- **Tracker formats** (MOD/S3M/XM/IT) load and play, but carry no useful tag metadata.
