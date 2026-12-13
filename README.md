<p align="center">
  <img src="assets/icon.png" alt="Flux Player Icon" width="96" height="96" />
</p>

<h1 align="center">Flux Player</h1>

<p align="center">
  A fast, dark-themed native Windows desktop video player built with C# / WPF and LibVLC.
</p>

<p align="center">
  <a href="https://github.com/razeenk/flux/releases"><img src="https://img.shields.io/github/v/release/razeenk/flux?style=flat-square&color=E8A33D" alt="Latest Release" /></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-blue?style=flat-square" alt="MIT License" /></a>
  <img src="https://img.shields.io/badge/platform-Windows%20x64-lightgrey?style=flat-square" alt="Windows x64" />
  <img src="https://img.shields.io/badge/runtime-.NET%20Framework%204.x%20%2B%20LibVLC-informational?style=flat-square" alt=".NET Framework 4.x + LibVLC" />
</p>

---

## Overview

**Flux Player** (`FluxPlayer.exe`) is a lightweight, zero-NuGet Windows desktop media player compiled directly with the built-in .NET Framework 4.x C# compiler (`csc.exe`) and powered by **LibVLC** via P/Invoke. It combines a streaming-style folder library browser, live video hover previews, timeline seek thumbnails, optional TMDB metadata enrichment, and distraction-free theater and Picture-in-Picture playback.

## Features

- **Multi-Source Library & Folder Explorer**
  - Add multiple local folder sources with automatic real-time `FileSystemWatcher` refresh.
  - Browse nested subfolders, categorize folders as `General`, `Movies`, or `Series`, search by title, and sort by Name, Date, or Size.
  - Mark videos as **Favorites** (`★`) and filter by favorites or individual source roots.
- **TMDB Integration (Optional)**
  - Add your own TMDB API key in **Settings** to match folders to Movies or TV Series.
  - Displays poster artwork, full-bleed blurred/faded backdrops, episode numbering (`SxxExx`, `Season x`, `1x01`), manual season/episode assignment, and TMDB episode titles & stills.
- **Rich Video Previews**
  - Background LibVLC thumbnail extraction for video cards.
  - **Hover-to-Preview**: Hover over any video card to preview live muted playback directly on the card.
  - **Timeline Seek Preview**: Hover across the theater seek bar to see a live frame preview and timestamp tooltip.
- **Theater, Mini-Player & Pop-Out PiP**
  - Hardware-accelerated LibVLC HWND rendering in Theater and Fullscreen modes with auto-hiding controls and cursor.
  - **In-App Mini Player**: Optionally shrink active playback into a draggable/resizable floating card when returning to the Home library.
  - **Pop-Out PiP (`Shift + P`)**: Detach playback into a dedicated always-on-top Picture-in-Picture window.
- **Playback Controls & Queue**
  - Up Next queue sidebar (`Q`) with Play Next, Add to Queue, drag/reorder/remove, Shuffle, and Loop modes (`Off`, `All`, `One`).
  - Playback speed control from `0.25x` to `3.0x`, plus **Hold-to-2x** speed boost (hold `S`, a custom hotkey, or left-click & hold on the video).
  - Audio boost up to `125%`, plus MKV/MP4 audio track and subtitle track cycling.
  - Safe file deletion (Recycle Bin or permanent delete confirmation) and media Properties inspector.

## Requirements

- **OS**: Windows 10 or Windows 11 (64-bit)
- **Runtime**: .NET Framework 4.x (pre-installed on Windows 10/11)
- **VLC Media Player (64-bit)**: Required for `libvlc.dll` and codecs — [Download VLC](https://www.videolan.org/vlc/) (installed to `C:\Program Files\VideoLAN\VLC`)

> Supported video containers: `.mp4` and `.mkv`.

## Installation & Usage

### Pre-built Binary (Recommended)

1. Download the latest `FluxPlayer.exe` (or `FluxPlayer-<version>-win-x64.zip`) from the [Releases](https://github.com/razeenk/flux/releases) page.
2. Ensure 64-bit VLC media player is installed.
3. Run `FluxPlayer.exe`, or pass a folder/video path via command line:
   ```powershell
   .\FluxPlayer.exe "D:\Videos\Movies"
   ```

### Building from Source

Flux Player requires **no Visual Studio, MSBuild, or NuGet packages**. It compiles directly with the Windows `.NET Framework 4.0` C# compiler:

```powershell
git clone https://github.com/razeenk/flux.git
cd flux
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

This embeds the application icon and bundled fonts (`Inter`, `Archivo Narrow`, `JetBrains Mono`) and outputs `FluxPlayer.exe` in the repository root.

## Keyboard Shortcuts

| Shortcut | Action |
| :--- | :--- |
| `Space` / `K` | Play / Pause |
| `F` | Toggle Fullscreen |
| `Q` | Toggle Playlist / Queue sidebar (Theater) |
| `M` | Mute / Unmute |
| `↑` / `↓` | Volume Up / Down (`5%` steps, up to `125%`) |
| `←` / `→` | Seek backward / forward `5s` |
| `J` / `L` | Seek backward / forward `10s` |
| `Shift + L` | Cycle Loop mode (`Off` → `All` → `One`) |
| `P` / `N` | Previous / Next video in queue |
| `<` / `>` (`Shift + ,` / `Shift + .`) | Decrease / Increase playback speed (`0.25x`) |
| `S` (Hold) or Custom Key | Temporary `2x` speed boost (also Mouse Hold on video) |
| `0` – `9` | Seek to `0%` – `90%` |
| `Shift + P` | Toggle Pop-Out PiP window |
| `Esc` | Close modal / Go back in Library / Exit Fullscreen |

## Documentation

- [Architecture & Internals](docs/architecture.md)
- [Shortcuts, Settings & TMDB Guide](docs/shortcuts-and-settings.md)
- [Changelog](CHANGELOG.md)

## Project Structure

```text
flux/
├── .github/workflows/release.yml  # Automated Windows x64 build & GitHub Release workflow
├── assets/
│   ├── fonts/                     # Embedded Inter, Archivo Narrow, JetBrains Mono fonts
│   ├── icon.ico                   # Win32 application icon
│   └── icon.png                   # High-resolution app icon
├── docs/
│   ├── architecture.md            # Technical architecture and LibVLC integration
│   └── shortcuts-and-settings.md  # Controls, settings storage, and TMDB setup
├── src/
│   ├── App.cs                     # Entry point, JIT profile optimization, global WPF styles
│   ├── MainWindow.cs              # Main UI shell, library explorer, theater view, modals
│   ├── Models.cs                  # Data models, layout metrics, INI/text settings persistence
│   ├── LibVlcInterop.cs           # P/Invoke bindings and VLC bootstrapper
│   ├── ThumbnailService.cs        # Background LibVLC RV32 thumbnail extractor
│   ├── HoverAndSeekPreview.cs     # Card hover preview & seekbar frame preview controllers
│   ├── PipAndHud.cs               # Transparent HUD overlay & Pop-Out PiP window
│   ├── TmdbService.cs             # TMDB v3 API client, episode parser, and disk/memory cache
│   └── WebplayerTheme.cs          # Dark cinema color tokens, embedded font loader, Lucide SVG icons
├── build.ps1                      # Zero-dependency x64 build script via csc.exe
├── CHANGELOG.md                   # Release history
└── LICENSE                        # MIT License
```

## License

This project is licensed under the [MIT License](LICENSE).
