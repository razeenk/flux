# Changelog

All notable changes to **Flux Player** are documented in this file.

## [1.0.0] - 2026-12-14

### Added
- **Native Windows Desktop Player**: Built with WPF + WinForms HWND hosting and direct `libvlc.dll` P/Invoke bindings, compiled with `csc.exe` via `build.ps1`.
- **Library & Folder Explorer**: Multi-source folder management, recursive subfolder navigation, `General` / `Movies` / `Series` folder categories, real-time `FileSystemWatcher` updates, search, sort (`Name`, `Date`, `Size`), and Favorites filtering.
- **TMDB Integration**: Search and link folders to TMDB Movies or TV Shows, display posters and full-bleed backdrops, parse `SxxExx` / `Season x` / `1x01` filenames, manually override season/episode numbers, and show TMDB episode titles and stills.
- **Previews & Thumbnails**: Background LibVLC `RV32` thumbnail generation, card hover muted playback previews, and timeline hover seek-frame preview popups.
- **Theater, Mini-Player & Pop-Out PiP**: Theater playback view, auto-hiding fullscreen controls and cursor, optional In-App Mini Player card, and always-on-top Pop-Out Picture-in-Picture window.
- **Playback & Queue Controls**: Up Next queue sidebar, Loop (`Off` / `All` / `One`), Shuffle, `0.25x`–`3.0x` playback speed, customizable Hold-to-2x boost (keyboard + mouse hold), `0%`–`125%` volume boost, audio/subtitle track cycling, file properties modal, and Recycle Bin / permanent delete confirmation.
- **Embedded Design System**: Bundled `Inter`, `Archivo Narrow`, and `JetBrains Mono` fonts, custom dark theme tokens, and vector Lucide icons.
