# Shortcuts, Settings & TMDB Guide

## Keyboard & Mouse Controls

### Playback & Navigation
| Input | Action |
| :--- | :--- |
| `Space` or `K` | Play / Pause |
| `Double-click video` | Toggle Fullscreen |
| `Click video` | Play / Pause (if not held for 2x) |
| `←` / `→` | Seek `-5s` / `+5s` |
| `J` / `L` | Seek `-10s` / `+10s` |
| `0` – `9` (or NumPad `0` – `9`) | Jump to `0%` – `90%` of duration |
| `P` / `N` | Previous / Next video in queue |
| `Shift + L` | Cycle Loop mode (`Off` → `All` → `One`) |

### Speed & Audio
| Input | Action |
| :--- | :--- |
| `<` / `>` (`Shift + ,` / `Shift + .`) | Decrease / Increase speed (`0.25x` – `3.0x`) |
| Hold `S` (or custom bound key) | Temporary `2.0x` playback speed while held |
| Hold Left Mouse on video (`>220ms`) | Temporary `2.0x` playback speed while held |
| `↑` / `↓` | Volume `+5%` / `-5%` (max `125%`) |
| `M` | Mute / Unmute |

### Window & UI
| Input | Action |
| :--- | :--- |
| `F` | Toggle Fullscreen |
| `Q` | Toggle Up Next queue sidebar (in Theater view) |
| `Shift + P` | Toggle Pop-Out Picture-in-Picture window |
| `Esc` | Close active modal, navigate back in Library, or exit Fullscreen |

---

## TMDB Integration Setup

1. Create or sign in to an account at [The Movie Database (TMDB)](https://www.themoviedb.org/) and obtain a **v3 API Key**.
2. Open **Settings** in Flux Player, paste your key under **TMDB Integration**, and click **Save**.
3. On any folder card in the library, open its `⋮` context menu and choose **Sync with TMDB** (or set the folder category to `Movies` / `Series`).
4. Search for the movie or TV show and select a match to attach posters, backdrops, and episode metadata.

### Episode Filename Parsing
Flux Player detects season and episode numbers automatically from patterns such as:
- `S01E02` (in filename or parent path)
- `Season 1` / `Season 01`
- `1x02`
- `Episode 02`

If automatic detection doesn't match your naming convention, use **Assign Season / Episode** from the video card menu to manually bind a file.

---

## Configuration & Cache Files

All user preferences and caches are stored locally in `%LocalAppData%\VeloPlayer\`:

| File / Folder | Purpose |
| :--- | :--- |
| `settings.ini` | Theme/behavior flags (`LastFolder`, `Hold2xKey`, `Volume`, `Muted`, `Loop`, `Shuffle`, `QueueOpen`, `Sort`, `AutoHideNav`, `InAppPip`, `TmdbApiKey`, `ShowTmdbEpisodeNames`) |
| `sources.txt` | List of library source folder paths |
| `favorites.txt` | Favorited video file paths |
| `folder_categories.txt` | Per-folder category overrides (`General`, `Movies`, `Series`) |
| `tmdb_folders.json` | Folder-to-TMDB metadata mappings |
| `manual_episodes.txt` | Manual season/episode overrides (`filePath\|season\|episode`) |
| `tmdb_cache/` | Cached TMDB season JSONs and poster/backdrop/still images |
| `startup.jit` | .NET multi-core JIT startup profile |
