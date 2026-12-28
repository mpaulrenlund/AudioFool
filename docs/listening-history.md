# Listening History: the record and the sync

AudioFool's own listening history, replacing Last.fm (the user's request, 2026-12-02,
after Last.fm put reading a user's history behind Pro on 2026-12-01). Both apps record
every listen themselves and share them through a private GitHub repository. This file
is the contract between the desktop (`src/AudioFool.Core/History/`) and
AudioFool-Android: **keep the two in step with it.**

## The rules (the user's calls, 2026-12-02)

- **A listen** is one stretch of one song on one device, from when it started to when
  the next song started, playback stopped, or the song jumped back to its first three
  seconds (Repeat One, Previous). Its *heard* time counts only small forward steps of
  the heard position (at most 3 s per tick), so a seek forward is not listening and a
  pause adds nothing (`PlayTracker`'s rules). The same file starting again before it is
  a play continues the listen (an output-mode switch reopens it). Under 1 s heard is not
  recorded.
- **A play** (a "scrobble") is a listen heard for 60 s. A song shorter than about a
  minute is a play when heard to its last 2 s, and never for less than half its length:
  `threshold = length > 0 && length − 2000 < 60000 ? max(length − 2000, length / 2) : 60000` ms.
- **Minutes** count every listen's heard time, plays or not.
- **Periods**: Last Week, Last Month, Last 3 Months are the last 7, 30 and 90 days.
  Year to Date starts at midnight on 1 January, local time. Last Year is the previous
  calendar year, local time. All Time has no start. A year from the desktop's Year menu
  (2026-12-14) is that calendar year, local time; the menu lists the years holding a play.
- Top lists group names loosely (`ListeningMatch.Key`: case, accents, punctuation and
  "&"/"and" don't count) and show the spelling of the latest listen. An album groups on
  album artist (the artist when blank) and album; a song on artist and title.

## The file

One file per device and month, named `<device>-<yyyy-MM>.json` (the month of the
listen's start, in UTC): `desktop-2026-12.json`, `phone-2026-12.json`. Device is
`desktop`, `phone` or `q2`; a name not matching `^[a-z0-9_]+-\d{4}-\d{2}\.json$` is
ignored.

`q2` is the Shanling Q2 player, whose files are `q2-<yyyy-MM>.json` (since 2026-12-27,
uploaded by its own app, a separate project). **Its time heard is an estimate:** the Q2's
log has only start times, so a song counts as heard until the next one starts, capped at
its length.

Recently Played ends a play's line with the device it came from: " · Phone" or " · Q2",
the same words in both apps. Every other device's plays end in nothing.

```json
{
  "version": 1,
  "listens": [
    {
      "at": 1764705600000,
      "device": "desktop",
      "title": "Windowpane",
      "artist": "Opeth",
      "album": "Damnation",
      "albumArtist": "Opeth",
      "lengthMs": 463000,
      "heardMs": 120000
    }
  ]
}
```

- `at`: the song's start, Unix milliseconds UTC. `device` + `at` identify a listen.
- `artist`: the track artist, the album artist when blank. A song with no title goes by
  its file name without the extension. Missing strings are `""`.
- `lengthMs`: 0 when unknown.
- Listens are written oldest first (`at`, then `device`), so the same listens always
  give the same bytes from one app. The two apps need not produce identical bytes.
- **Merging two copies of a file**: every listen in either; for one in both, the one
  with the larger `heardMs`. A listen in progress is saved every 30 s of heard time and
  replaced when it ends, by the same rule.

Locally: desktop `%LOCALAPPDATA%\AudioFool\listens\`, saved the `SafeJsonFile` way
(`.bak` beside each). The sync state is `%LOCALAPPDATA%\AudioFool\listens-sync.json`.

## Imported from Last.fm (device `lastfm`)

The user's Last.fm history up to 2026-12-02 (13,220 scrobbles, 7 Dec 2025 to 2 Dec 2026,
from a lastfm-to-csv export) is in the repository as `lastfm-<yyyy-MM>.json`, imported
by `tools/lastfm-import` (`LastFmImport` in Core):

- Every scrobble is a play. Last.fm kept no listening time, so `heardMs` = `lengthMs` =
  the song's length in the library (83% matched), or the library's average song length.
  **Minutes before 2 Dec 2026 are estimates.** `albumArtist` is blank.
- Scrobbles sharing a second (1,005 pairs) get `at` a millisecond apart, ordered by song,
  so a re-import gives the same times.
- A scrobble AudioFool recorded itself (same song, within 5 minutes) is left out, so a
  newer export can be imported again to pick up the phone's plays until the phone app
  records its own: `lastfm-import --csv <file> --repo <owner/name>` with the token in
  `AF_GITHUB_TOKEN` (`--dry-run` first). `--replace` overwrites the lastfm files instead
  of merging (used once, to fix the first import's merged pairs).

The phone app treats `lastfm` files like any other device's.

## Imported from Spotify (device `spotify`)

The user's Spotify Extended Streaming History (2026-12-14: May 2019 to 4 Dec 2026, nine
`Streaming_History_Audio_*.json` files, 75,284 song streams) is in the repository as
`spotify-<yyyy-MM>.json`, imported by `tools/spotify-import` (`SpotifyImport` in Core):

- Spotify kept the time heard, so a stream is a listen under the rules above:
  `heardMs` = `ms_played`, a play needs a minute, under a second isn't recorded (8,025
  streams). `at` is Spotify's `ts` (when the stream **ended**) less `ms_played`.
  `lengthMs` is the library's length when it holds the song, else 0. `albumArtist` is
  blank (Spotify's `master_metadata_album_artist_name` is the track's artist).
- Only songs: podcasts, audiobooks and the `Streaming_History_Video_*` files are left
  out. Only the names, `ts` and `ms_played` are read; the export's IP addresses,
  countries and devices are not copied.
- A stream another device already holds (same song, start within 5 minutes) is left
  out: Spotify scrobbled to Last.fm from December 2025, so 2,384 of its streams are
  already in as `lastfm` listens, kept with their estimated minutes (the user's call,
  2026-12-14). Streams starting on one millisecond move on a millisecond each, in a
  fixed order, so a re-import gives the same listens and merges to nothing new.
- `spotify-import --dir <export folder> --repo <owner/name>` with the token in
  `AF_GITHUB_TOKEN` (`--dry-run` first). The first import: 64,875 listens, 37,780
  plays, about 147,000 minutes, 92 month files.

Listening History's **Year** word (after All Time) opens a menu of the calendar years
holding a play, newest first (`HistoryPeriods.Years`, `YearRange`; local time, as Last
Year).

## The sync

A private GitHub repository of the user's, folder `listens/`, through the contents API
with a fine-grained token limited to that repository (*Contents: read and write*).
Settings: `HistoryRepo` ("owner/name") and `HistoryToken` (DPAPI-encrypted).

1. List `listens/` (404 = empty).
2. For each file named either there or locally:
   - GitHub's sha differs from the one last seen: download it, merge it in, and upload
     the merged file (over that sha) if GitHub's copy lacked anything.
   - GitHub's sha unchanged: upload only if the local listens changed since the last
     sync (the state keeps a git blob sha of the local file's bytes as last synced).
   - Not on GitHub: upload it.
3. A refused write (409/422: the other device wrote first) ends the sync; the next one
   downloads and merges again. Merging only adds, so nothing is lost in any order.

When: at start, after a play when the last sync is 5 minutes old, and at close (a few
seconds at most). A sync with nothing new is one request. Errors go to `playback.log`
as `history: sync failed: …`.
