# Furrow for Windows x64

[Download Furrow-Setup.exe](https://github.com/minimalhandle/Furrow/releases/latest/download/Furrow-Setup.exe) for Windows 10 or 11 x64. Furrow installs for your Windows account. Windows may display a SmartScreen warning because the EXE has no Authenticode signature.

### Upgrading from 0.9.0

Enter your Silo address and sign in once in the new interface. Furrow uses a new profile. Older settings and offline files stay on disk and aren't imported. Download titles again to use them in this version. The app needs the [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/).

### Connecting a development build

Open **dist/Furrow-dev/Furrow-Silo-Dev.exe**. Press **Ctrl+L** to enter
your Silo address, including the protocol and any base path, then connect
and sign in inside Furrow. If Home already shows your library, the
development build is connected. The development and installed builds
have separate Windows profiles. Credentials do not belong in the repository.

### Omega routes

On detected Omega servers choose **Menu → Compare speeds** or **Settings → Playback → Connection → Compare speeds** for live route speeds and ping. Use **F2 → Omega routes and recovery** or **Ctrl+Shift+R** during playback to review saved results. Choose **Select** and confirm to change routes. You may need to sign in again.

### Playback tools

- Open **Plan** for saved moments and episode recaps. Press **B** to save a timestamp or pause for bookmarks and intermission controls. Moments and recap data stay in this device’s Silo browser storage for the current profile. Clearing site data removes them.
- **F2 → Cinema automation** controls fullscreen and optional WLED dimming. Furrow tries to restore brightness on exit.
- Press **F11** or move the pointer to the top edge and select **Exit fullscreen**.
- In Downloads, **Pause download** keeps the partial file. **Cancel download** discards it and stops the queue. Completed downloads stay on disk.

### Desktop controls in 1.0.0

- Use Silo’s sidebar, search, Home rows and profile settings. The Noir toolbar adds Moments, Plan and Downloads.
- Press **Ctrl+Shift+S** or use **F2 → Sleep timer**. Choose a duration and whether to close Furrow after playback stops.
- Use **F2 → Restore Silo appearance** to disable Noir.
- On supported title pages, use the top bar to jump to sections like Cast & Crew. On small screens the shortcuts collapse to keep the player controls accessible.
- Open **Plan** for Tonight’s Pick, Finish by (plan around a deadline) and Channels. In Channels, join a programme already in progress and use Page Up or Page Down to surf.
- Press F6 to replay 15 seconds with temporary subtitles. Follow a show from an episode in Ctrl+D to keep three unwatched episodes offline within your Smart Downloads limit.
- Open **F2 → Silo playback settings** before playback. On supporting servers, Silo handles Next Up, separate HDR and SDR subtitle brightness, and original audio when no preference is set. Use Silo’s profile settings for preferred languages.
- During playback, **F2 → Silo subtitles and search** opens the Silo controls. Select search in the subtitle menu if it does not open automatically.
- Offline playback requires a WebView2-supported container and codecs. For incompatible files, reconnect and play through Silo.
- Download movies, episodes and supported seasons with Ctrl+D. Open Downloads after reconnecting to sync offline progress.
- Use Silo’s profile settings for unwatched episode images and descriptions. Open Silo’s own Requests and Watch Party from Menu where available. Furrow leaves recognised party routes in Silo’s player.
- If something looks wrong, **F2 → Troubleshooting** shows Integration health and copies redacted diagnostics for an issue report.
- Use a gamepad, the F4 on-screen keyboard and Windows taskbar controls in the main window. Omega users can compare routes in Playback settings.
- Furrow checks for updates at launch, downloads them in the background and verifies the signed checksums. Choose **Install and restart** when ready or open **F2 → Check for updates**.

[Full changelog](https://github.com/minimalhandle/Furrow/blob/v1.0.0/CHANGELOG.md)

## Local data

Furrow installs under %LOCALAPPDATA%\Programs\Furrow. The standalone
profile, WebView2 session, downloads and update cache are under
%LOCALAPPDATA%\Furrow\Standalone. Removing all Furrow data during
uninstall also removes older Furrow profiles and their downloads.

[Player, keyboard, gamepad and build details](../app/src/siloDev/README.md)

## Previous versions

[Windows guide for 0.9.0](https://github.com/minimalhandle/Furrow/blob/v0.9.0/docs/WINDOWS.md)
