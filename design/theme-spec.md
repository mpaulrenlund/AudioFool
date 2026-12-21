# AudioFool — PS1 Theme Spec

This is the source of truth for AudioFool's PlayStation 1–inspired theme. Every value and behavior below was settled during design review. When this file and the mockup disagree, **this file wins**.

Companion files in this folder:

- `theme-tokens.json` — the same colors, sizes, and spacing in machine-readable form. Load these into the app's central theme instead of hard-coding values.
- `mockup/AudioFool-mockup.dc.html` — source of the design mockup. Useful for exact icon shapes (SVG paths) and structure. It was made in a design tool and **will not run on its own**; read it, don't execute it. The `{{...}}` placeholders and the script block are mockup scaffolding, not app logic.
- `screenshots/` — exported images of the mockup for visual comparison.
- `progress.md` — every design decision, and what each session built and verified.

---

## 1. Design principles

- **Light console gray throughout.** No dark title bar or dark playback bar. Surfaces are the light gray of the original PS1 console.
- **Color has a job.** Teal means playback. Blue means artist names. Yellow and green mean off/on status. Shuffle blue and repeat red are the remaining nods to the controller's face buttons, and Square pink marks a liked song (added 2026-10-07). Don't introduce color outside these roles.
- **Squarer corners.** 4 px on surfaces, 3 px on row highlights. The round transport buttons are the deliberate exception (they echo controller face buttons).
- **Quiet chrome, clear content.** Headers are small, gray, and uppercase. Selection is a light-mid gray, not a dark fill.

---

## 2. Window and layout

Designed at **1720 × 1080** (close to the current window, 1718 × 1256). The layout is flexible: extra width goes to the Songs panel and the seekbar; extra height goes to the lists.

From top to bottom:

| Region | Height | Notes |
|---|---|---|
| Title bar | 48 px | Window background color, no border |
| Panels row | fills remaining space | 0 px top margin, 12 px left/right margin, 6 px bottom margin |
| Playback bar | 104 px | 12 px left/right margin, 0 px bottom margin |
| Status bar | 44 px | 12 px left/right padding; its buttons sit centred, 9 px from the playback bar and 9 px from the window's bottom |

Panels row, left to right (outer widths include the 1 px border):

| Panel | Outer width |
|---|---|
| Artists | 212 px (210 content + border) |
| Albums | 292 px (290 content + border) |
| Songs | fills the rest |

Gap between panels: **6 px**.

### Alignment rules (implement as calculations, not fixed numbers)

These keep things lined up if panel widths change later.

1. **Logo** is horizontally centered over the "ARTISTS" header label. At current sizes, the logo's left edge sits 32 px from the window edge (logo center ≈ 52 px).
2. **Search box** starts 20 px after the logo and **ends exactly at the Albums panel's right outer edge** (currently 522 px from the window edge → search width 430 px).
3. **Playback controls** start where the Songs panel starts: the Previous button's left edge lines up with the Songs panel's outer left edge (currently 528 px from the window edge). Everything from Previous rightwards in the playback bar sits under the Songs panel; the now-playing art and text sit under Artists and Albums. (Until 2026-10-02 this rule lined Shuffle up with the song table's # column, 545 px; the user moved the controls left twice, and moved Shuffle to the end of the cluster.)

---

## 3. Colors

All colors live in the central theme (`theme-tokens.json`). Names below are the token paths under `color` in that file (`panel.bg` is `color.panel.bg`), and the app uses the full path as the resource name.

### Surfaces

| Token | Value | Used for |
|---|---|---|
| `window.bg` | `#BAB7B3` | Window, title bar, status bar |
| `panel.bg` | `#CAC7C3` | Artists/Albums/Songs panels, playback bar, search box at rest |
| `panel.border` | `#A5A29D` | Panel, playback bar, and search box borders (1 px) |
| `panel.divider` | `#B3B0AB` | Line under panel headers and the album header |
| `panel.highlight` | `rgba(255,255,255,0.45)` | 1 px inset highlight along the top inside edge of panels |

### Text

| Token | Value | Used for |
|---|---|---|
| `text.heading` | `#1C1B19` | Album title |
| `text.primary` | `#22211F` | Artist names, album titles, song titles, now-playing song title |
| `text.secondary` | `#3E3B38` | Album details (year/tracks/duration), song table columns other than Song, sublines on selected rows |
| `text.muted` | `#4E4B48` | Headers, album counts, album meta, track numbers, time labels, format line, output readout, neutral icons |
| `text.placeholder` | `#5A5754` | Search placeholder |
| `text.status` | `#33312F` | Status bar text and icons |

### Accents

| Token | Value | Used for |
|---|---|---|
| `accent.playback` | `#15786C` | Play/pause icon, seekbar fill, the artist name in the playback bar and the album header (2026-11-12, the user's calls: `accent.blue` until then), now-playing triangle, Bit-Perfect "on" dot, search focus ring. In the playback bar the cover's colour stands in for it (§6.7, *Cover colour*) |
| `accent.playbackText` | `#0C5A51` | Now-playing row text; keyboard focus ring |
| `accent.blue` | `#00519A` | The Genius window's artist name (`type.headerArtist`). Until 2026-11-12 also the playback bar's and the album header's artist names, now `accent.playback` (§6.5, §6.7). Deeper version of PlayStation blue chosen for readability (≈4.7:1). |
| `accent.like` | `#A8327F` | A liked song's heart in the Like column, filled. The PlayStation Square pink, deepened to stay visible (3.6:1 on a row, 3.1:1 selected, 3.4:1 now playing); the controller's own pink, about `#E5A1C7`, is 1.0–1.2:1 there. Added 2026-10-07 at the user's request. |

### States

| Token | Value | Used for |
|---|---|---|
| `state.selectionBg` | `#BAB7B2` | Selected artist, album, and song rows |
| `state.hoverOverlay` | `rgba(0,0,0,0.035)` | Laid over any list row on hover |
| `state.nowPlayingBg` | `#B4C6BF` | Background of the currently playing song row |
| `state.searchFocusBg` | `#D9D6D2` | Search box background while focused |

### Transport controls

| Token | Value | Used for |
|---|---|---|
| `control.face` | `#E4E1DD` | Round button face |
| `control.faceBorder` | `#A9A6A1` | Round button border (1 px) |
| `control.iconNeutral` | `#3F3D3B` | Previous/Next icons |
| `control.iconOff` | `#75726E` | Shuffle/Repeat icons when off |
| `control.shuffleOn` | `#2F5DB8` | Shuffle icon when on |
| `control.repeatOn` | `#C62F37` | Repeat icon (and "1" badge) when on |
| `slider.track` | `#ADAAA5` | Seekbar and volume track |
| `slider.seekFill` | `#15786C` | Seekbar played portion |
| `slider.volumeFill` | `#75726E` | Volume filled portion |
| `slider.thumb` | `#F7F6F4` | Slider handle |
| `slider.thumbBorder` | `#8F8C88` | Slider handle border |

### Title bar window buttons (always colored)

| Token | Value | Used for |
|---|---|---|
| `window.minimize` | `#FFDA00` | Minimize icon (PlayStation yellow, brightened) |
| `window.maximize` | `#006FCD` | Maximize icon (PlayStation blue) |
| `window.close` | `#E60012` | Close icon (PlayStation red) |
| `window.buttonHover` | `rgba(0,0,0,0.06)` | Hover background of all three window buttons, Close included |
| `window.closeHover` | `#C42B1C` | Unused: Close hovers grey like the others since 2026-10-02 (see §6.1) |

### Status bar

| Token | Value | Used for |
|---|---|---|
| `status.chipBg` | `#C6C3BF` | Refresh, Theme, EQ, Bit-Perfect buttons |
| `status.chipBorder` | `#9C9995` | Their borders |
| `status.chipHover` | `#ECE9E5` | Their background on hover (and the filter chip's) |
| `status.bitPerfectOff` | `#FFDA00` | Bit-Perfect dot when off |
| `status.bitPerfectOn` | `#15786C` | Bit-Perfect dot when on (the playback teal) |
| `status.dotRing` | `rgba(0,0,0,0.25)` | Faint 1 px inner ring on the Bit-Perfect dot so yellow stays visible |

### Album art

| Token | Value | Used for |
|---|---|---|
| `art.border` | `#8F8C88` | Album header art and now-playing art border |
| `art.thumbBorder` | `#9C9995` | Album list thumbnails |
| `art.thumbBorderSelected` | `#6E6B67` | Thumbnail border on the selected album |

**Pink is used only for liked hearts** (`accent.like`, the user's call, 2026-10-07). Nothing else is pink. (The pause button was pink in an earlier draft; it's now teal.)

---

## 4. Typography

Font: **Segoe UI Variable Text**, falling back to **Segoe UI**.

| Element | Size | Weight | Color | Other |
|---|---|---|---|---|
| Panel headers (ARTISTS, ALBUMS) | 11 px | 600 | `text.muted` | Uppercase, letter-spacing 0.12 em |
| Song table headers | 11 px | 600 | `text.muted` | Uppercase, letter-spacing 0.06 em |
| Artist name | 13.5 px | 400 | `text.primary` | |
| Artist album count | 11.5 px | 400 | `text.muted` | "1 album · 0.4 GB" / "N albums · 14.2 GB" |
| Album title (list) | 13.5 px | 400 | `text.primary` | Line height 1.3, max 2 lines |
| Album meta (list) | 12 px | 400 | `text.muted` | "1998 · 21 tracks" |
| Album title (header) | 30 px | 600 | `text.heading` | Line height 1.15 |
| Album details (header) | 14 px | 400 | `text.secondary` | Line height 1.4; artist line is 600 in `accent.blue`, or its cover's colour (§6.5) |
| Song title (table) | 13.5 px | 400 | `text.primary` | |
| Other table columns | 13 px | 400 | `text.secondary` | |
| Track number | 12.5 px | 400 | `text.muted` | Tabular figures |
| Now-playing song title | 17 px | 600 | `text.primary` | |
| Now-playing artist | 14 px | 600 | `accent.playback` | The seekbar's colour: or the cover's, as the seekbar (§6.7, *Cover colour*). `accent.blue` until 2026-11-12 |
| Now-playing details and format lines | 13 px | 400 | `text.muted` | "MP3 · 320 kbps · 44.1 kHz" / "Lossy" |
| Lyric line (Lyrics window) | 20 px | 600 | `text.secondary` | Line height 1.3. Sung lines `text.muted`, the line being sung the seekbar's colour; untimed lyrics `text.primary` (§6.10) |
| Mini player: title / artist / album | 14 / 12.5 / 12.5 px | 600 / 600 / 400 | `text.primary` / `accent.playback` / `text.muted` | The artist in the seekbar's colour, or the cover's (§6.11) |
| Time labels (seekbar) | 12 px | 400 | `text.muted` | Tabular figures |
| Output readout | 11.5 px | 400 | `text.muted` | |
| Search text / placeholder | 13 px | 400 | `text.primary` / `text.placeholder` | Placeholder: "Search" |
| Status bar | 12 px | 400 | `text.status` | |

Use tabular (fixed-width) figures for track numbers, times, and numeric columns so they line up.

---

## 5. Corner radii

| Element | Radius |
|---|---|
| Panels, playback bar, search box | 4 px |
| Status bar buttons (Refresh, Theme, EQ, Bit-Perfect) | 4 px |
| Row highlights (artist, album, song) | 3 px |
| Slider tracks | fully rounded (3 px on a 6 px track) |
| Transport buttons | fully round (circles) |
| Album art and thumbnails | 0 (square) |

---

## 6. Components

### 6.1 Title bar (48 px)

- Background `window.bg`. No bottom border.
- **Logo:** the existing PlayStation logo asset, in a 40 × 36 px slot, positioned per alignment rule 1.
- **Search box:** 30 px tall, width per alignment rule 2, 4 px radius, 1 px `panel.border`, 12 px horizontal padding.
  - At rest: background `panel.bg`, subtle inset shadow (`inset 0 1px 2px rgba(0,0,0,0.15)`).
  - Focused: background `state.searchFocusBg` plus a 2 px `accent.playback` ring.
  - 16 px magnifying-glass icon in `text.muted`, 10 px gap before the text.
  - **Clear ×** at the right end, the magnifier's size and stroke in `text.muted`, 10 px after the text: shown whenever the box holds text, focused or not, and hidden when it's empty (2026-11-17, the user's request: it used to show only while the box had focus, so after clicking an artist it was gone). A click clears the search without moving focus into the box. Accessible name "Clear search"; no tooltip.
- **Window buttons:** Minimize, Maximize, Close at the far right. Each 46 px wide and full title-bar height. Icons 18 px, stroke ≈1.95 px (2.6 on a 24-unit grid), round line caps. Colors per §3. Hover: all three get `window.buttonHover` and keep their icon colors, so Close's X stays `window.close` (the user's call on 2026-10-02, replacing a red `window.closeHover` fill with a white icon).

### 6.2 Panels (shared)

- Background `panel.bg`, 1 px `panel.border`, 4 px radius, 1 px inset top highlight.
- **Header:** 28 px tall, 14 px horizontal padding, 1 px `panel.divider` bottom border. Label only — **no counts** in the Artists or Albums headers.
- List area: 6 px padding.
- **No visible scrollbars anywhere.** Lists still scroll with the mouse wheel, trackpad, and keyboard. Hide the scrollbar; don't disable scrolling.

### 6.3 Artists panel

- Rows 42 px tall, 10 px horizontal padding, two lines stacked with 1 px between:
  - Line 1: artist name (truncate with "…" if too long).
  - Line 2: "1 album" / "N albums", then a middle dot and the space those albums take in GB to one decimal: "12 albums · 14.2 GB"; under 0.05 GB, "<0.1 GB" (added 2026-10-12, the user's request).
- Selected: `state.selectionBg`; subline switches to `text.secondary`.
- Hover: `state.hoverOverlay`.
- Sorting ignores a leading "The" (e.g., "The Mercury Tree" sorts under M) — keep the current app's behavior.
- **Shuffle library** (2026-11-16, session 80, the user's request): at the right end of the ARTISTS header, right of the Playlists button, which moved left to make room; the two 24 px targets touch (`panelShuffle.gap` 0, 2026-11-17, the user's call: 4 px before, which with the empty space inside each target left 18 px between the two icons' ink, now 14). **Pulled `panelShuffle.edgeOverhang` (5 px) into the header's right padding, with the Playlists button** (2026-11-17, the user's request: "more neatly towards the right side"), so Shuffle library's ink ends 15 px from the panel's outer right edge, as the label's starts 15 px from the left; the 24 px target ends 10 px from it. The playback bar's Shuffle glyph, drawn as the Playlists button is, a 24 px target with no face, but in a 13 px icon box with a 2.5 stroke on the 24 grid (`panelShuffle`; 2026-11-16, the user's call: the same drawn size as the Playlists icon, about 11 × 11 px against its 12 × 11, at the same line weight; first built at 16 px, which drew the crossed arrows 13 × 14), `text.muted`, `text.primary` on hover. A click plays every song in the ticked folders from a random one and turns Shuffle on (§6.7), so Next keeps picking at random from the whole library; a search or a Statistics filter doesn't narrow it, and the lists stay where they are. Shown with Artists and with Playlists. Accessible name "Shuffle library"; no tooltip.
- **The ARTISTS header is the sort toggle** (added 2026-10-12, the user's request). Each click moves on: ARTISTS (A–Z) → ARTISTS · RECENT (most recently added first) → ARTISTS · SIZE (most space first, ties A–Z) → ARTISTS. Each change starts at the top of the list; the app always opens on A–Z. Hover and keyboard focus underline it. No tooltip.

### 6.4 Albums panel

- Rows 64 px tall: 4 px vertical / 8 px horizontal padding, 56 px square thumbnail, 12 px gap, then two lines (title, meta) with 3 px between. No gap between rows.
- **Title wrapping:** wrap to a maximum of **two lines**, then end with "…". Every row stays the same height.
- **Tooltip:** show the full title on hover **only when it's actually cut off**. Titles that fit get no tooltip. *This replaces the current app's single-line truncation with an always-on tooltip — remove that old tooltip.*
- Album titles are regular weight (400), matching artist names.
- **Shuffle artist** (2026-11-16, session 80, the user's request): at the right end of the ALBUMS header, the same button as Shuffle library (§6.3). Pulled into the padding the same way, its ink 15 px from the right edge (2026-11-17). A click plays every song of the selected artist (of every selected artist, when several are), album by album, from a random one, and turns Shuffle on. Hidden while the Artists panel shows playlists. Accessible name "Shuffle artist"; no tooltip.
- Selected: `state.selectionBg`; meta switches to `text.secondary`; thumbnail border `art.thumbBorderSelected`.

### 6.5 Album header (top of Songs panel)

- 22 px vertical / 24 px horizontal padding, 1 px `panel.divider` bottom border.
- 144 px square art with `art.border` and shadow `0 4px 10px rgba(0,0,0,0.25)`, then 24 px gap.
- Right column, top-aligned, 8 px between title and details:
  - Album title (30 px).
  - Four stacked lines, 3 px apart, each 14 px: **Artist** (600, `accent.playback` as the bar's artist, or the header's cover's colour: below; `accent.blue` until 2026-11-12) / **Year** / **"N tracks"** ("1 track" for one) / **Duration** in the Time column's clock format, "1:06:27", or "41:40" under an hour (the user's call; this said "1 hr 6 min" until 2026-10-22).
- No Play/Shuffle buttons and no format tags in the header.
- **EQ panel** (2026-11-16, session 80, the user's design: mock-up A of four, with mock-up D as its narrow form). While an equalizer preset is in use, the right of the header (album or playlist) shows it, top-aligned with the title, `albumHeader.paddingX` from the right edge, `eqPanel.width` (440 px) wide. Nothing shows while the EQ is off, and the header is then exactly as before.
  - **Top line:** "EQ · " (`type.eqLabel`) and the preset's name (`type.eqName`, trimmed with "…"), and on the right "Preamp −9.8 dB" (`type.eqLabel`, `eqPanel.nameToPreampGap` at least from the name); `eqPanel.nameToGraphGap` below it.
  - **Graph** (`eqPanel.graphHeight` 76 px): the preset's real response from 10 Hz to 20 kHz on a log scale, as Equalizer APO runs it, **without the preamp** (the user's call: the curve shows what the gain values under it add up to; the preamp is its own number). The scale is ±6 dB, growing in 6 dB steps to fit the curve and the gains; its top and bottom are dashed `panel.divider` lines (`eqPanel.gridDash`/`gridGap`), `eqPanel.graphInsetY` in from the graph's edges, 0 dB a solid `panel.border` line. The curve (`eqPanel.curveThickness`) and a dot at each band (`eqPanel.dotRadius`) are **the seekbar's colour**: `accent.playback`, or the *playing* cover's colour fitted to it (§6.7, *Cover colour*), not the header's own cover's, as the EQ belongs to the player and not the album. The scale's labels "+6", "0", "−6" (`type.eqAxis`) sit right-aligned in `eqPanel.axisWidth`, `eqPanel.axisGap` from the graph, centred on its three lines.
  - **Under it** (`eqPanel.graphToLabelsGap`): each band's frequency (`type.eqAxis`: "10", "577", "1k", "16k") over its gain (`type.eqGain`: "+3.1", "−1.6", "0", one decimal, a true minus), in even columns across the graph's width, lowest first, as Peace lists its sliders. The dots sit at their true frequencies, so they line up with the columns only roughly (16k and 20k are close on the curve).
  - **Narrower:** the panel takes what the header has left after the art and `eqPanel.titleRoom` (220 px) for the title, up to 440 px. When a band's column would be under `eqPanel.minColumnWidth` (28 px) it is **compact**: no dots and no band numbers, the area between the curve and 0 dB shaded in the curve's colour at `eqPanel.compactFillOpacity`, a taller graph (`eqPanel.compactGraphHeight`), and "100 Hz", "1 kHz", "10 kHz" under it at their places. Under `eqPanel.compactMinWidth` (240 px) the panel is hidden. (At today's sizes that never happens: the window's and the songs column's minimum widths keep the header at 791 px or more, a 331 px compact panel. At the default panel widths it is compact below a 1396 px wide window; measured, session 80.)
  - **A click opens Peace** to edit the preset (the user's call), when the preset is a Peace one and Peace is installed; the pointer is then a hand. Otherwise (a preset from AudioFool's own folder) a click does nothing. Not a tab stop, as the art isn't; its accessible name reads the name, the preamp and every band. No tooltip.
  - **Kept current:** a different preset, or Off, shows at once; an edit saved in Peace shows (and plays) as soon as AudioFool is switched back to.
- **The artist's name takes the header's own cover's colour** (2026-11-10, session 77, the user's request: as the playback bar's artist does, §6.7, *Cover colour*), by the same rule and fitted the same way, to the seekbar's `accent.playback`, so for the album that's playing the two names are the same colour; with no cover it is `accent.playback`, as the bar's (2026-11-12, the user's call: "The Artist Name color in the top section should match the Artist Name color from the bottom section"; fitted to `accent.blue`, and `accent.blue` without a cover, until then). It's the cover shown beside it, not the playing one, so browsing another album shows that album's colour. A black-and-white cover gives a grey, as in the bar (§6.7, *Cover colour*). The colour is set on the header's line, not in `type.headerArtist`, which the Genius window shares and which stays `accent.blue`. Only the name: the title, year, track count and duration keep the theme's colours, and a playlist's header has no artist line.

### 6.6 Song table

**Columns (11), left to right**, with 12 px between columns:

| Column | Width | Align |
|---|---|---|
| # | 27 px | right (see below) |
| Song | flexible, 1.05 share | left |
| Artist | 88 px | left |
| Album | flexible, 1.0 share | left |
| Time | 44 px | right |
| Disc | 36 px | center |
| Kind | 40 px | left |
| Bitrate | 68 px | right |
| Bit Depth | 70 px | center |
| Sample Rate | 82 px | right |
| Like | 16 px | center (no header label) |

- Header row 32 px, 16 px horizontal padding (lines up with row content), 1 px `panel.divider` bottom border.
- Rows 28 px, 8 px horizontal padding inside a list area with 6 px / 8 px padding.
- Long text truncates with "…" and **no tooltip**. Column widths will be adjusted by hand if a title is too long.
- Bit Depth shows "—" when not applicable (e.g., MP3).

**# column structure:** an 8 px slot for the now-playing triangle, a 3 px gap, then the track number right-aligned in a 16 px space (fits two digits). For albums with 100+ tracks, widen the number space by about 7 px.

**Now-playing triangle:** small right-pointing triangle in `accent.playback` in the 8 px slot of the playing row only. **Solid while playing, outlined while paused.** Every row keeps its track number visible.

**Row states:**

| State | Background | Text |
|---|---|---|
| Normal | transparent | Song `text.primary`, others `text.secondary`, number `text.muted` |
| Hover | `state.hoverOverlay` | unchanged |
| Selected | `state.selectionBg` | number switches to `text.secondary` |
| Now playing | `state.nowPlayingBg` | all text `accent.playbackText`, weight 600 |
| Now playing + selected | `state.nowPlayingBg` | same as now playing |

**Interaction:** single-click selects a row; **double-click plays** it. Prevent double-click from highlighting text.

**Like column** (added 2026-10-07): a 14 px heart (`songTable.likeIcon`), centred, with no header label. Not liked: an outline in `control.iconOff`, `text.muted` on hover. Liked: filled `accent.like`. One click likes or unlikes, like a check box; the click doesn't select the row, and a double-click on the heart doesn't play. Liking adds the song to the end of the Liked playlist (6.9).

### 6.7 Playback bar (104 px)

A panel-styled bar: `panel.bg`, 1 px `panel.border`, 4 px radius, inset top highlight, 24 px horizontal padding. Four zones with 40 px between them, all vertically centered:

**Zone 1 — Now playing** (width set by alignment rule 3; currently 451 px):
- 88 px square art, `art.border`, shadow `0 0 6px rgba(0,0,0,0.25)` (even on all sides — no offset).
- 16 px gap, then four lines, 3 px apart: song title (17 px) / artist (14 px, blue, or the cover's colour) / details line (13 px, `text.muted`): "FLAC · 1,516 kbps · 24 bit · 96 kHz", format · bitrate · bit depth · sample rate as the song table words them, leaving out what the file doesn't report (a lossy file has no bit depth) / format line (13 px, `text.muted`): the quality tier, "Hi-Res Lossless", "CD Quality Lossless", "Lossy" or "DSD", by the rule of Statistics' Audio Quality rows (the user's call; it was "MP3 · 320 kbps · 44.1 kHz", which came back above it as the details line on 2026-10-22). The four lines take 85 px beside the 88 px art.

**Zone 2 — Transport buttons**: Previous, Play/Pause and Next in a row, 16 px apart, then **Repeat over Shuffle** as a vertical stack (10 px apart) 16 px after Next, centred on the row's height. This is also the Tab order. (Until 2026-10-02 the row was Shuffle, Previous, Play/Pause, Next, Repeat at 44 px; the user stacked the two mode buttons and made them smaller.)
- All round, face `control.face`, 1 px `control.faceBorder`. Molded look: `inset 0 -3px 0 rgba(0,0,0,0.12)`, `inset 0 1px 0 rgba(255,255,255,0.8)`, `0 1px 3px rgba(0,0,0,0.25)`.
- Sizes: Previous and Next 44 px; Play/Pause 60 px (shadow `inset 0 -4px 0 …` and `0 2px 5px rgba(0,0,0,0.28)`); **Shuffle and Repeat 32 px** (`playbackBar.modeButtonSize`), same molded look.
- Icons: Previous/Next 20 px (`control.iconNeutral`, or the cover's colour), Play/Pause 26 px, Shuffle 15 px, Repeat 16 px.
- **Play/Pause is `accent.playback`, or the cover's colour** (*Cover colour*, below; always `accent.playback` until 2026-11-10) — triangle when paused, two bars when playing.
- **Shuffle:** `control.iconOff` when off, `control.shuffleOn` when on.
- **Repeat** cycles **off → all → one** on each click: `control.iconOff` when off, `control.repeatOn` for all and one. Repeat-one adds a badge on the button's top-right corner: a 13 px `control.repeatOn` disc overhanging the button by 2 px, holding a "1" (9 px, 700, `control.face`). (A "1" inside the 16 px icon was unreadable at this size.)
- No status lights under the buttons.
- Hover: the face brightens to `control.faceHover`. Pressed: nudges down 1 px.

**Zone 3 — Seekbar** (fills remaining width):
- Elapsed time (12 px, right-aligned in a 36 px space), 14 px gap, track, 14 px gap, total time.
- Track 6 px tall, `slider.track`, subtle inset shadow, fully rounded. Played portion `slider.seekFill`, or the cover's colour (*Cover colour*, below).
- Handle 14 px circle, `slider.thumb` with 1 px `slider.thumbBorder`, small drop shadow.
- Click or drag anywhere on the track to seek.
- **Waveform** (added 2026-10-06, the user's choice): once the playing track's loudness has been read, the 6 px groove gives way to a waveform 60 px tall (`playbackBar.waveformHeight`), as tall as Play/Pause (`playbackBar.playButtonSize`), so its top and bottom are level with that button's (2026-12-07, the user's request; tried first at 74 px, the Repeat-over-Shuffle stack, the same day; 28 px from 2026-10-06, the first 22 px plus 30%), and the seekbar's click strip grows to match. It's a filled shape mirrored about the middle, one RMS level per column, scaled so the loudest moment is full height, and never thinner than `playbackBar.waveformFloor` (2 px), so silence still shows a line. The played part is `slider.seekFill` (or the cover's colour) and the rest is `slider.track`, split where the handle's centre would be. **No handle and no line on the waveform** (the user's call, 2026-10-06): the point where teal meets grey is the only position marker. (A 2 px teal playhead line was tried and removed the same day.) Clicking and dragging anywhere on the strip still seek. Until the levels are ready, or if the file can't be read, the plain groove shows. The volume slider keeps the plain groove.

**Zone 4 — Volume** (240 px):
- Speaker button (44 px clickable area, 17 px icon, `control.iconOff`, the grey of Shuffle and Repeat when off; no face), 8 px gap, volume track.
- Volume track is the **same height and style as the seekbar** and sits on the **same horizontal line** as the seekbar. Filled portion `slider.volumeFill`; handle 12 px.
- **Output readout** sits just under the volume slider, right-aligned, without pushing the slider up. Text:
  - Shared mode: "Shared · 96 kHz / 32-bit (resampled)" — include "(resampled)" when the output rate differs from the file's rate.
  - Bit-Perfect: "Exclusive · 44.1 kHz", and "Exclusive · 176.4 kHz · DSD over PCM" for DSD sent as DoP. No "bit-perfect": the Bit-Perfect chip's dot already says so.
  - With the equalizer on, " · EQ" ends either line: "Exclusive · 44.1 kHz · EQ", "Shared · 48 kHz / 32-bit (resampled) · EQ". Never after "DSD over PCM": DoP is never equalized (session 79).
- **Mute:** clicking the speaker mutes (icon gets an "×", slider shows zero). Clicking again restores the **previous volume**. Dragging the slider while muted unmutes and sets the new level.

**Cover colour** (2026-11-10, session 77, the user's request: as AudioFool-Android's Now Playing does). The playing cover's own colour stands in for the theme's on:

- the **artist's name** (for `accent.playback`: the seekbar's colour exactly, and `accent.playback` with no cover; 2026-11-12, the user's call, as the phone's Now Playing; until then the cover's colour fitted to `accent.blue`, and `accent.blue`);
- **Previous's and Next's icons** (for `control.iconNeutral`): only the icons, so their faces and borders are the theme's and Play/Pause still stands out;
- **Play/Pause's icon** (for `control.playPause`), and in PS2 Dark its **ring and glow** (for `control.playRing` and `shadow.playGlow`, each at its own opacity; clear in PS1, as without a cover; the glow shows only while playing, PS2 Dark spec §7.3);
- the **seekbar's played part**, the waveform's and the plain groove's (for `slider.seekFill`);
- outside the bar, the **album header's EQ panel**: its curve, dots and compact shading (for `accent.playback`; 2026-11-16, session 80, the user's call: the playing cover's, so the curve is the seekbar's colour, §6.5);
- outside the main window, the **Lyrics window's line being sung** (for `accent.playback`; 2026-11-30, the user's call, as the phone's Lyrics screen: the seekbar's colour). A line is lit only while the window's song is the one playing, so the playing cover is that song's (§6.10).
- in the **mini player**, what it is on the bar: the artist's name, Previous's, Play/Pause's and Next's icons, and the progress line's played part (2026-12-07, §6.11).

Nothing else changes: Repeat and Shuffle, the title and the two grey lines, the volume slider, the song table's now-playing row and triangle, and every other window keep the theme's colours. The one other place a cover's colour shows is the album header's artist name, from the header's own cover (§6.5). (The phone also colours Repeat and Shuffle when on, a ring round Play/Pause in Light and the glow at the top; offered, not chosen.)

- **The cover's colour** is the phone's rule, with its numbers (`AudioFool.Core/Art/CoverColor.cs`, ported from AudioFool-Android): the square of the cover the bar shows, scaled to 64 × 64 (the header's the same way, from its own 320 px picture; the bar reads a 128 px one, so for the album that's playing the two can differ by a shade, 1 or 2 in 255 on most real covers). A wide cover shows its left square and a tall one its top square (the art's `Image` fills its square and WPF keeps an overflow's top-left), and the colour is taken from that. Pixels with too little colour say nothing (grey, black, white, off-white; a dark pixel needs less chroma to count than a light one, so a dark brown is brown and a cream is off-white), and nor do black ones (OKLab lightness under 0.15, whatever their tint: a JPEG's black has a faint blue cast that made black covers blue). The rest are counted by hue in OKLab, 10° slices with their neighbours, each pixel by its chroma squared, and the hue with the most wins; the colour is the average of that hue's pixels. So a red logo on a black cover gives red, a blue sky with a small sun blue, a large dull blue beats a small vivid red, and a faint cast over most of a cover loses to a vivid part. **A cover less than 0.5% coloured** (black and white) **gives a grey** at its average lightness, fitted like any colour (below), except that in PS2 Dark it is always `playbackBar.coverAccent.greyOnDark` light (0.9, about `#E0E0E0`). **Only no cover** keeps the theme's own colours. (Brought level with the phone's changes of 2026-11-11 on 2026-11-12, the user's call: the threshold was 2%, black pixels counted, each pixel by its chroma, and a black-and-white cover kept the theme's teal or blue.)
- **Fitted to the theme**: the same hue, at a lightness within `playbackBar.coverAccent.lightnessRange` (0.15 of OKLab's 0 to 1) of the theme colour it stands in for, on the side away from the background: that or darker in PS1 Light, that or lighter in PS2 Dark. So it is never harder to see than the colour the theme was designed with: a navy cover doesn't vanish on Dark, nor a yellow one on Light (it gives a dark gold there). Every element, the artist's name included since 2026-11-12, is fitted to `accent.playback`, so the name is exactly the seekbar's colour. Made lighter, the colour keeps its saturation (a burgundy cover gives a bright red on Dark, not a greyish pink); made darker, its chroma.
- **When it changes**: with the cover, once the new one is read; until then the last cover's picture and colour both stay, so songs of one album don't flash the theme's colour between them. A theme switch fits it to the new theme at once. No animation and no setting.

### 6.8 Status bar (44 px)

Background `window.bg`, 12 px horizontal padding, 12 px text in `text.status`.

**Left, in order:**
1. **Refresh button:** 26 × 26 px, 4 px radius, `status.chipBg`, 1 px `status.chipBorder`, 14 px circular-arrow icon, 6 px extra space after it. Rescans the library.
2. Small 7 px `status.libraryDot` dot. **While the line is a warning or an error** (a song that won't open, a save that failed, the drive not available, a shortcut already taken: anything said through `MainViewModel.ReportProblem`, and the standing "⚠" lines), it takes the theme's "off" colour, `status.lastFmOff` (yellow in Light, red in Dark), with Bit-Perfect's faint `status.dotRing`, and goes back with the line (2026-11-22, the UI/UX review: a green light beside "Can't open …" read as all fine).
3. "499 artists · 2,376 albums · 26,795 tracks · [size] GB" (all live values).

A single click on the dot or the text opens Statistics, whatever the line says at the time (2026-10-22, the user's call; a double-click before that). Only the text itself is the target, not the empty space after it. Hovering either shows the hand pointer and underlines the text in its own colour; no tooltip.

**The × after the text** (2026-10-23, the user's requests): a bare × follows the text in a 26 px hit area (`statusBar.refreshButton`) with no face: the search box's × drawn at the refresh icon's 14 px and stroke, `text.muted`, `text.primary` on hover, hand pointer, no tooltip. It doesn't open Statistics. A line too long for the bar is trimmed with "…" and the × stays beside it.
- **While a Statistics filter is on**, whatever the line says: a click clears the filter, as the title bar's filter chip does, and the line goes back to the totals.
- **After any one-off message**, once nothing is under way (a scan, a check, Keep Best Cover, a PNG conversion or a save): a save's result, a check's result, "12 new or changed, 3 removed" after a scan, a moved music folder, an error. A click puts the line back at rest: the totals, or a search's matches while searching.
- **Never** on the line at rest, which includes the warnings that still hold (settings unreadable, playlists damaged, a drive not available), nor while the library is empty, where the line is the help.

**Library size:** total size of all library files, using **1 GB = 1,024³ bytes** (matches Windows File Explorer), rounded to the nearest whole GB, with a thousands separator above 999 ("1,204 GB"). Recalculate when Refresh runs.

**Right, 10 px apart:**
- **Visualizer** (added 2026-10-19, removed 2026-10-21, back 2026-12-20 with AudioFool's own engine): the same chip, icon only (38 × 26): three bars of different heights, drawn like the refresh icon. Opens the visualizer window, and closes it again, as Ctrl+Shift+F does. Left of the Theme button. Accessible name "Visualizer"; no tooltip.
- **Theme:** 26 px tall chip, 4 px radius, `status.chipBg`/`status.chipBorder`, icon only, switching PS1 Light and PS2 Dark (see `ps2-dark/theme-spec.md` §3.1). (A Last.fm chip stood before it until Last.fm was removed, 2026-12-02.)
- **EQ** (session 79, the user's design): same chip, 7 px dot + "EQ", between Theme and Bit-Perfect. The dot shows state as Bit-Perfect's does: `status.eqOff` when off, `status.eqOn` while a preset plays (the same colours as Bit-Perfect's, so a lit dot reads the same across the bar), with the `status.dotRing`. No On/Off text; the accessible name says "Equalizer: off" or "Equalizer: IER-M9 ChatGPT". A click opens a menu above it in the context-menu style: **Off**, a line, Peace's presets, a line and AudioFool's own folder's (when it has any), a line, **Open EQ Folder…** (a folder icon, as the Libraries menu's Add Folder… has), and **Open Peace…** (an open icon; only when Peace is installed) to edit or add presets; a tick on the one in use, in the box every choice has (WPF-UI's checkable item, as the Libraries menu's folders). Only presets AudioFool plays and that change something are listed. No tooltip; right-click does nothing. **A double-click toggles it** (2026-11-16, session 80, the user's request): on → off; off → the last preset used (remembered across launches, and kept when Off is chosen). The first click opens the menu at once, as a single click does; a second press on the chip within Windows' double-click time closes it and toggles. With no preset used yet a double-click does nothing more than a click; with the last preset's file gone, the status line says "Couldn't find the EQ preset …" and the EQ stays off.
- **Bit-Perfect:** same chip, 7 px dot + "Bit-Perfect". **No "On"/"Off" text** — the dot shows state: `status.bitPerfectOff` when off, `status.bitPerfectOn` when on, with a faint `status.dotRing`. Screen readers should still announce on/off (toggle-button semantics).

### 6.9 Playlists (added 2026-10-07)

- **The button:** a 16 px list-and-note icon in a 24 px target (`artists.playlistsToggle`) at the right end of the ARTISTS header (just left of Shuffle library since 2026-11-16, §6.3), `text.muted`, `text.primary` on hover and while on. No face. No tooltip (the user's call). It turns the Artists panel into the Playlists panel and back.
- **Playlists panel:** the header reads PLAYLISTS (the ARTISTS label stays in place, hidden, so the logo doesn't move). Clicking PLAYLISTS also goes back to Artists; it underlines on hover and keyboard focus, as ARTISTS does. Rows are artist rows: the name, then "N tracks". Liked first and Recently Added second, both pinned (2026-10-07), then the rest most recently modified first; the first time, Liked is selected.
- **Albums panel:** blank (header only) while playlists show, except Recently Added, whose albums it lists in the album rows of 6.4.
- **Header:** the album header's layout. The picture (one chosen, or the first song's cover), the name in the album-title style, then "Modified 2026-10-07", "N tracks" (plus " · N not found" when some aren't in the library), and the duration ("42:36"). No blue line.
- **Song table:** the same columns. # is the song's place in the playlist and isn't edited in place; clicking # restores the playlist's order. A song unliked while Liked shows keeps its row (empty heart, no place) until the playlist is shown again.
- **Drag to reorder** (added 2026-10-07): press a song row and drag past the system drag distance; the selected songs (or the pressed one) move together, keeping their order. A 2 px line (`songTable.dropLine.thickness`) in `text.primary` is drawn between rows where they'll land, across the row fill, over the rows rather than moving them. Holding within a row height of the list's top or bottom edge scrolls; Esc cancels. Only in the playlist's own order: no drag while the table is sorted by another column, and none in the album view. A reorder counts as a change (the Modified date updates and the playlist moves to the top of the list, under the two pinned ones); a drop that leaves the order as it was changes nothing. The play queue isn't touched.
- **Liked** always exists and can't be renamed or deleted.
- **Recently Added** (added 2026-10-07) always exists: every song whose file was created in the last 30 days, from the ticked folders, worked out from the library rather than saved. The Albums panel lists its albums, newest arrival first, each holding only its recent songs; their rows are 82 px (`albums.recentRowHeight`) with three parts: the title (two lines at most, as 6.4), the artist, then "2026 · 12 tracks", the last two in the meta style (the user's request: they come from many artists). The thumbnail stays 56 px, centred; every row in the list is the same height. With no album picked, the Songs panel lists every recent song, album by album in that order and in disc and track order within each, under the playlist header with "Last 30 days" in place of the Modified line and the newest album's cover. Picking an album narrows the table to it under the album header (6.5), "9 of 13 tracks" when only part of it is new; clicking Recently Added's row again shows every song. It can't be renamed, deleted, given a picture, added to, removed from or reordered; # is the track number, edited in place as in an album.
- Typing a search goes back to Artists.

### 6.10 Lyrics window (added 2026-11-30)

The user's request: "Similar to the Android version of AudioFool … right-clicking on a track, there's a Lyrics row … a new window with the lyrics … highlight the row that is currently being sung … clicking on a lyric jumps to that part of the song". No mockup; the phone's Lyrics screen (its spec §5.5) brought to a window. Sizes in `lyrics.*` and `type.lyricLine`; no new colours.

- **Opening:** right-click a song → **Lyrics…** (Ctrl+K, shown in the menu; for the selected song, or the playing one, as Ctrl+G). The song menu's first four rows are in alphabetical order, **Analyze…, Edit Tags…, Genius…, Lyrics…** (the user's call, the same day); the rest of the menu is unchanged.
- **The window** is built as the Genius window: not modal, one at a time (another song switches it), as tall as the screen allows, `lyrics.width` (640) wide, Close at the bottom right and Escape closing it, no visible scrollbar. **It stays on the song it was opened for** (the user's call; the phone's follows the song playing). Header: the Genius window's (the cover at `albumHeader.artSize`, the title in `type.headerTitle`, the artist in `type.headerArtist`, "Album · Year").
- **Lines:** `type.lyricLine` (20/600, line height 1.3), `lyrics.linePaddingX` × `lyrics.linePaddingY` round each, the words lined up with the header's text. A break between verses, or a timed pause, is `lyrics.breakHeight` of space. Untimed lyrics: every line `text.primary`, as written, nothing lit, not clickable.
- **While its song is the one playing** (timed lyrics): the line being sung is in the seekbar's colour (§6.7, *Cover colour*: the playing cover's, `accent.playback` without one) and drawn `lyrics.currentScale` (1.06) times larger from its left edge, over `lyrics.changeMs`; sung lines `text.muted`, lines to come `text.secondary`. Every line is laid out narrow enough to grow, so none rewraps when lit. Nothing is lit before the first line, through a timed pause, or while another song (or none) plays: then every line is `text.secondary`. The line is read from what the speakers play (as the seekbar), every `lyrics.tickMs`.
- **Following:** the list glides to keep the lit line `lyrics.anchor` (0.3) of the way down (it can't go past its ends); the wheel, a touchpad or the keys stop that for `lyrics.followAgainMs` (3 s).
- **A click on a timed line** plays the song from there: a seek when it is the song loaded (playing or paused), otherwise it starts as a double-click would, with the shown list after it, then jumps (the user's call). Hover and press show Statistics' row wash and selection grey (`radius.row`).
- **Under the lyrics:** where they came from, in `type.timeLabel`, `lyrics.sourceTop` below: "Timed lyrics from the song's .lrc file", "Lyrics from the song's tags, without timing", "Timed lyrics from LRCLIB".
- **Instead of lyrics**, a line as the Genius window's message: "Looking for lyrics…", "No lyrics found for this song.", "LRCLIB lists this song as an instrumental.", or "Couldn't look up the lyrics." with the reason under it and a **Try again** link.
- **Where they come from** (the phone's rule): the song's .lrc file beside it; then its tags (an ID3v2 SYLT frame in milliseconds, then USLT, LYRICS, SYNCEDLYRICS, UNSYNCEDLYRICS), timed over plain; then LRCLIB (lrclib.net, no key), told the artist, title, album and length, only when the files have none. Read-only: nothing is written to the music, its folder or the library cache.

### 6.11 Mini player (added 2026-12-07)

The user's request: "Can we create a mini player for this app? It should be similar to this picture, but please include the Album name below the Artist. CTRL+U would be a good keyboard shortcut", with a screenshot of a small dark strip: cover, title, artist, three flat transport icons, a thin progress line. Later the same day: it opens in the main display's bottom-right corner, **every time** (the user's call). Sizes in `miniPlayer.*` and `type.miniTitle`, `type.miniArtist`, `type.miniAlbum`; no new colours.

- **Opening and closing:** **Ctrl+U**, or the logo menu's **Mini Player** (between Listening History and Settings, alphabetical; "Ctrl+U" shown). The main window is hidden, not closed: playback, scans and saves carry on. **Ctrl+U again, a double-click on the mini player, or closing it** (Alt+F4, the taskbar) brings the main window back as it was. Starting AudioFool again (a second copy, or a song opened from Explorer) brings the main window back too.
- **The window:** `miniPlayer.width` (340) wide, as tall as its content; no title bar, not resizable, **always on top**, its own taskbar button (titled as the main window). Rounded corners and the frame Windows draws, as the other windows. A drag anywhere but the buttons and the progress line moves it. It opens `miniPlayer.screenMargin` (16) in from the right and bottom edges of the main display's work area (above the taskbar), every time; where it was dragged is not remembered.
- **Layout:** `panel.bg`, `miniPlayer.paddingX` × `miniPlayer.paddingY` (12 × 10). A row: the cover (`miniPlayer.artSize` 52, `art.border`, `shadow.nowPlayingArt`, the music-note placeholder without one); `miniPlayer.artGap` (12); three lines `miniPlayer.lineGap` (1) apart, each trimmed with "…": **title** (`type.miniTitle`, 14/600, `text.primary`), **artist** (`type.miniArtist`, 12.5/600, `accent.playback`), **album** (`type.miniAlbum`, 12.5/400, `text.muted`); `miniPlayer.textToButtonsGap` (6); **Previous, Play/Pause, Next**. Under the row, `miniPlayer.progressGap` (9) below, the **progress line** across the full inner width.
- **Buttons:** flat icons with no face, as in the user's picture: the playback bar's glyphs, Previous and Next `miniPlayer.icons.previous`/`.next` (16) in `control.iconNeutral` in a `miniPlayer.buttonSize` (32) hit area, Play/Pause `miniPlayer.icons.playPause` (22) in `control.playPause` in a `miniPlayer.playButtonSize` (36) one; a triangle while paused, two bars while playing. No hover colour (as the speaker button). No Shuffle, Repeat or volume.
- **Progress line:** `miniPlayer.progressHeight` (4) tall, `miniPlayer.progressRadius` (2), the groove `slider.track`, the played part `slider.seekFill`. No handle and no times. A click anywhere on its `miniPlayer.progressHitHeight` (12) strip plays from there.
- **Cover colour:** as on the playback bar (§6.7, *Cover colour*): the artist's name, the three icons and the played part take the playing cover's colour, fitted the same way; no ring or glow (no faces). The rest keeps the theme's.
- **Nothing playing:** the note placeholder, empty lines, the progress line all groove; the buttons work as the bar's.
- **Keys in it:** Ctrl+U, and the playback shortcuts only: Space, Ctrl+Left/Right, Ctrl+Up/Down, Ctrl+M, Ctrl+S, Ctrl+E, Ctrl+L, Ctrl+B, Ctrl+T. The ones that open a window or work on the library do nothing there.
- **Theme:** follows a switch while it is open, as every window.

---

## 7. Behavior summary

| Behavior | Rule |
|---|---|
| Play a song | Double-click its row |
| Select a song | Single click |
| Previous | If more than 3 s into the song, restart it; otherwise go to the previous song |
| Next | Next song (random when Shuffle is on) |
| End of album | Repeat off: stop. Repeat all: wrap to first song. Repeat one: replay the same song |
| Mute | Toggle; unmute restores previous volume |
| Bit-Perfect | Toggle; updates the output readout and the dot color |
| Refresh | Rescan library; recalculate counts and size |
| Scrolling | Hidden scrollbars; wheel/trackpad/keyboard still scroll |
| Album title overflow | Two lines max with "…"; tooltip only when truncated |
| Song table overflow | "…", no tooltip |

---

## 8. Accessibility

- Visible keyboard focus: 2 px `accent.playbackText` outline, 2 px offset, on all buttons and rows. Sliders show the focus outline around the track.
- Every icon-only button has an accessible name (Shuffle, Previous track, Play/Pause, Next track, Repeat: off/all/one, Mute/Unmute, Refresh library, Minimize, Maximize, Close).
- Toggle buttons (Shuffle, Mute, Bit-Perfect) expose their pressed state.
- Contrast: text colors above meet ~4.5:1 on their backgrounds; icon colors meet ~3:1. The title-bar yellow is a deliberate stylistic exception.
- Test at Windows display scaling of 125% and 150%. Thin borders and the ≈1.95 px window-button strokes can blur — snap to whole pixels where the framework allows.

---

## 9. What's changing from the current app

Use this as a checklist so nothing from the old theme lingers.

- **Title bar:** logo centered over ARTISTS; search box restyled (panel gray, 4 px corners, focus brightening) and resized to end at the Albums panel; window buttons always colored yellow/blue/red.
- **Panels:** 4 px corners, 6 px gaps, 28 px headers with no counts.
- **Artists:** narrower panel (212 px outer), 42 px two-line rows.
- **Albums:** titles wrap to two lines instead of truncating; old always-on title tooltip removed; titles regular weight; light-mid gray selection.
- **Album header:** adds a track-count line; artist name in blue; duration as "1 hr 6 min" (was "1:06:27").
- **Song table:** same ten columns; tight triangle gutter beside the number (number always visible); distinct selected vs. now-playing styles.
- **Playback bar:** light panel style; round face-style buttons; Play/Pause always teal; shuffle/repeat colored when on; repeat-one "1" badge; larger now-playing art (88 px) and text; controls aligned under the Songs panel; volume aligned with the seekbar at the same thickness.
- **Status bar:** library size added; Bit-Perfect uses a colored dot instead of "OFF" text; buttons have 4 px corners.
- **Removed:** dark title/playback bars, spinning disc, status lights under transport buttons, A–Z jump rail, pink pause color, format tags and Play/Shuffle buttons in the album header.

---

## 10. Assets

- **Logo:** keep the existing PlayStation logo asset (personal-use app). Fits a 40 × 36 px slot.
- **Album art:** from the library as today. The mockup's striped "[ALBUM ART]" boxes are placeholders.
- **Icons:** SVG paths for every icon are in the mockup source (search for `<svg`). All are drawn on a 24-unit grid except the now-playing triangle.
