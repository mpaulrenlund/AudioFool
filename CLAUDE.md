# AudioFool

A personal Windows 11 music player. **C# / .NET 10 / WPF**, with WPF-UI for Fluent
controls (two themes, PS1 Light and PS2 Dark; see `design/`), ManagedBass for audio and
TagLibSharp for metadata.


## Read these first

- **[HANDOFF.md](HANDOFF.md)** — where things live, what is open, what is waiting on the
  user, and the next steps. Start here.
- The `docs/` files, each only when it applies:
  - [docs/verifying.md](docs/verifying.md) — before any visual check or UI test.
  - [docs/traps.md](docs/traps.md) — before running shell commands that build, test or
    touch AppData.
  - [docs/architecture.md](docs/architecture.md) — before changing playback, the library
    cache, tagging, the themes or the title bar.
  - [docs/build-and-release.md](docs/build-and-release.md) — if `tools\ship.ps1` fails,
    or for a release.
- **[README.md](README.md)** — how the app works: output modes, DSD, the library cache,
  portable-drive handling, keyboard shortcuts.
- [HISTORY.md](HISTORY.md) — what each past session changed, oldest first. Not needed
  at the start of a session; look things up there when you need the background.

**Keep HANDOFF.md small.** It stays under 15 KB and holds only where things live, what is
open, what is waiting on the user, and the next steps. When something is finished and
confirmed by the user, move its text to HISTORY.md or the matching `docs/` file in the
same session.

## Three things to know before touching anything

**1. Publishing does not update the app the user runs.**
`dotnet publish` writes to `C:\MusicPlayer\publish\`. The shortcuts launch
`%LOCALAPPDATA%\Programs\AudioFool\`. Always finish by copying publish output over the
installed copy, or your change appears to do nothing. `tools\ship.ps1` does all of it;
the manual commands are in docs/build-and-release.md.

**2. Do not drive the mouse or keyboard to test the UI.**
The user works on this machine. Moving the pointer, sending keystrokes to the focused
window, or pulling windows to the foreground interrupts them — this stopped a previous
session. Use UI Automation (sets values without stealing focus) and `PrintWindow` for
screenshots, calling `SetProcessDPIAware()` first. Details in docs/verifying.md.

**3. The music library lives on a removable drive.**
`D:\Music`, an external SSD, ~26,000 tracks. Drive letters can change and the folder may
be absent at startup. Both are handled (`LibraryRelocator`; unreachable folders are
carried over rather than treated as deleted). Never write code that assumes a stable
absolute path, and never let a missing folder be interpreted as a deleted library.

## Shell notes

`dotnet` is not on PATH in a fresh shell — prefix with
`$env:PATH = "C:\Program Files\dotnet;$env:PATH"`. Never combine that assignment with a
`Remove-Item` in one PowerShell call; the sandbox guard misreads it as deleting
`C:\Program` and blocks the command.

## Verify, don't assume

Playback, DSD correctness and drive behaviour have all been verified by driving the real
app or a headless probe against `AudioFool.Core` — not by reasoning about the code. Keep
that standard. `dotnet test` runs the unit tests over `AudioFool.Core`.
They cover the logic, not the windows: anything visual is checked with
ThemeLab or the installed app, as docs/verifying.md describes.

**Run verification passes in a subagent** (the user's call, 2026-11-11): ThemeLab
renders in both themes, screenshot comparisons, pixel counts, headless probes and
playback.log digs. Give it the docs/ section (usually docs/verifying.md) that describes the check, and have it
bring back only pass or fail, the measurements that matter and the file paths. Open a
picture in the main conversation only when a check failed or the user needs to see it.


## The themes

AudioFool has two themes, switchable while it runs: **PS1 Light** (the original,
inspired by the PlayStation 1) and **PS2 Dark** (matte black with a blue glow). The
status bar's Theme button and Ctrl+T switch between them; the choice is saved in
settings.json, and the app opens in Dark when nothing has been saved.

- **`design/theme-spec.md`**: source of truth for every size, layout rule and behavior,
  and for the PS1 Light colors. Read it before any UI work.
- **`design/theme-tokens.json`**: the PS1 Light token set.
- **`design/ps2-dark/theme-spec.md`**: only what differs in PS2 Dark (colors, shadows,
  three effects, theme switching).
- **`design/ps2-dark/theme-tokens.dark.json`**: the PS2 Dark token set.
- **`design/progress.md`**: every design decision and what each session verified. Read the Decisions section before UI work; add to it when you change the UI.
- `design/mockup/` and `design/screenshots/`: visual references for PS1; `design/ps2-dark/screenshots/` has both themes. The mockup file is design-tool output; read it for icon shapes, but don't try to run it.

If the spec and the mockup disagree, the spec wins. If the spec is silent on something, ask rather than guess.

### Rules that must not slip

- **Use the central theme.** All colors, font sizes, spacing, and corner radii come from the theme resources built from the token files. No hard-coded values in individual screens.
  - The JSON is embedded and loaded at startup (`src/AudioFool/Theming/TokenResources.cs`); each resource is named by its JSON path. Colours, text styles, radii and shadows: `{DynamicResource color.panel.bg}`, `{DynamicResource type.albumTitle}`. Numbers, converted to the property's type: `{theme:Token albums.rowHeight}`. Paddings and margins: `{theme:Thickness X=songTable.listPaddingX, Y=songTable.listPaddingY}`. `xmlns:theme="clr-namespace:AudioFool.Theming"`. The full mapping is in `design/progress.md`.
  - Changing a value means editing the token file and rebuilding; never copy a value into XAML.
- **Both token files keep the same keys.** A new token goes into both files in the
  same change. Sizes, spacing and other non-color values are identical in both; only
  `color.*` and `shadow.*` differ. The parity test enforces this.
- **Every color reference must follow a theme switch.** Use DynamicResource for
  `color.*` and `shadow.*` (never StaticResource), and don't hold on to a brush read
  in code: look it up when you draw.
- **Check both themes.** Any visual change is rendered with ThemeLab in Light and Dark.
- **No visible scrollbars.** Hide them; lists must still scroll with the mouse wheel, trackpad, and keyboard.
- **Song rows: single-click selects, double-click plays.**
- **Keep the existing PlayStation logo asset** (`PlayStation-Logo-1994.png`). Don't replace or redraw it.
- **The playback color means playback** (`accent.playback`: teal in Light, blue in Dark): play/pause, the seekbar, the now-playing row, and the artist name in the playback bar and the album header, which match the seekbar (the user's calls, 2026-11-12). **The Genius window's artist name keeps its own color** (`accent.blue`). Don't add colors outside the roles in the two specs.
  - **The one exception is a cover's own colour:** fitted to the theme, the playing cover's colour replaces the theme's on the playback bar's artist name, Previous, Play/Pause (with its ring and glow in Dark), Next and the seekbar (spec §6.7, *Cover colour*), and the album header's cover's colour, fitted the same way, replaces it on the header's artist name (spec §6.5). Both through `theme:CoverAccent`; the user's requests, 2026-11-10. The header's EQ panel's curve takes the *playing* cover's colour, as the seekbar (§6.5, the user's call, 2026-11-16), and so does the Lyrics window's line being sung (§6.10, the user's call, 2026-11-30). A black-and-white cover gives a neutral grey (bright on Dark); only no cover keeps the theme's colours (2026-11-12, as the phone). Everything else keeps the theme's colours.
- **Album titles** wrap to two lines max, then "…"; tooltip only when truncated.

### How we work on the UI

- Before editing, describe the plan and wait for approval.
- Stay within the change asked for; don't restyle other parts of the UI.
- For visual checks, render with ThemeLab or publish and install with `tools\ship.ps1` (docs/build-and-release.md), then capture the app with `PrintWindow`. Never drive the mouse or keyboard.
- When done, list what changed and anything that differs from the spec, update the spec if the user's request changed what it says, and add the decision to `design/progress.md`.
- Work on `main`, no branch (the user's call, 2026-10-01). WPF-UI's own colour keys aren't overridden: a stock control that shows gets its colours from tokens, on the control or in its style.
