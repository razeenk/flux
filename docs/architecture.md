# Architecture & Internals

Flux Player (`VeloPlayer` namespace, `FluxPlayer.exe`) is structured as a self-contained `.NET Framework 4.x` WPF application without external NuGet dependencies or XAML compilation passes. All UI elements, styles, and vector icons are constructed in code (`App.cs`, `MainWindow.cs`, `WebplayerTheme.cs`, `PipAndHud.cs`).

## Core Components

### 1. Application Bootstrap (`src/App.cs`)
- Enables multi-core JIT profile optimization (`ProfileOptimization`) stored at `%LocalAppData%\VeloPlayer\startup.jit`.
- Calls `VlcBootstrap.EnsureInitialized` before creating the UI to locate `libvlc.dll` and configure `SetDllDirectory` + `VLC_PLUGIN_PATH`.
- Parses optional CLI folder/file path arguments and registers it as a library source.
- Applies global dark WPF styles (`ScrollBar`, `Slider`, `Button`, `ContextMenu`, `MenuItem`, `ToolTip`, `CheckBox`) matching the dark cinema theme.

### 2. LibVLC Interop (`src/LibVlcInterop.cs`)
- Direct `DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)` P/Invoke declarations for:
  - Instance & media lifecycle (`libvlc_new`, `libvlc_media_new_path`, `libvlc_media_parse_with_options`)
  - Media player control (`libvlc_media_player_set_hwnd`, play/pause/stop, seek by time/position, playback rate)
  - Audio & subtitle track enumeration/selection (`libvlc_audio_*`, `libvlc_video_*_spu*`, volume up to `125%`)
  - Raw frame callbacks (`libvlc_video_set_callbacks`, `libvlc_video_set_format` with `RV32`) for off-screen frame capture.

### 3. Background Thumbnail & Preview Pipelines
- **`ThumbnailService` (`src/ThumbnailService.cs`)**: Single background worker thread using an isolated headless `LibVlcInstance` (`--no-audio --quiet --no-osd --ignore-config`) rendering `480x270` `RV32` frames into a `WriteableBitmap` / frozen `BitmapSource`. Supports `ReleaseFileLock` so files can be safely deleted without handle contention.
- **`HoverPlaybackController` (`src/HoverAndSeekPreview.cs`)**: After a `180ms` card hover dwell timer, streams muted `480x270` frames onto the hovered `VideoItem.HoverFrame` property.
- **`SeekPreviewController` (`src/HoverAndSeekPreview.cs`)**: Renders seekbar hover frame previews into a `Popup` above the timeline scrubber.

### 4. Theater, HUD & PiP (`src/PipAndHud.cs`, `src/MainWindow.cs`)
- **`HudOverlayWindow`**: Click-through (`WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW`) transparent WPF window synced over the main window to display the `2.0x >>` boost indicator and transient toast notifications without WinForms HWND airspace issues.
- **`PopOutPipWindow`**: Borderless resizable always-on-top Picture-in-Picture window with hover overlay controls.
- **In-App Mini Player**: Docked floating border card hosting a `WindowsFormsHost` + `PipControlsOverlayWindow` when returning to Home while media is active.

### 5. TMDB Metadata & Caching (`src/TmdbService.cs`)
- Configures modern TLS (`TLS 1.2` / `TLS 1.3`) via `ServicePointManager` and `AppContext` switches.
- Queries TMDB v3 (`/search/multi`, `/tv/{id}`, `/tv/{id}/season/{season}`) asynchronously on `ThreadPool` workers using user-supplied API keys.
- Caches season JSON payloads and downloaded poster/backdrop/still images (`w500` / `original`) under `%LocalAppData%\VeloPlayer\tmdb_cache\`.
- Parses episode numbers from filenames and relative paths (`SxxExx`, `Season x`, `1x01`, `Episode x`) with manual override support.

### 6. Build Pipeline (`build.ps1`)
- Invokes `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe` targeting `x64` (`winexe`, `/optimize+`).
- Embeds `assets/icon.ico`, `assets/icon.png`, and all `.ttf` font files in `assets/fonts/` as managed assembly resources under the `VeloPlayer.` prefix.
