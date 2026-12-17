<p align="center">
  <img src="docs/media/splash.gif" alt="Furrow startup animation" width="720">
</p>

<h1 align="center">Furrow</h1>

<p align="center">
  A fullscreen, couch-friendly desktop app for your <a href="https://siloserver.org">Silo</a> media server.<br>
  For Windows. Free and open source.
</p>

<p align="center">
  <a href="https://github.com/minimalhandle/Furrow/releases/latest/download/Furrow-Setup.exe"><b>Download for Windows</b></a>
  &nbsp;·&nbsp;
  <a href="CHANGELOG.md">What's new</a>
</p>

## What's in Furrow

- Browse your server’s current Silo interface with a custom Home, four distinct layouts, Cinema Mode and Tonight’s Pick.
- Use Silo’s player by default or choose integrated mpv for hardware decoding, HDR and audio passthrough.
- Download movies, episodes and supported seasons. Reopen Downloads online to sync offline progress.
- Plan with Finish by, watch live-style Furrow Channels and hide upcoming episode spoilers.
- Press F6 for a 15-second replay with temporary subtitles, or follow a series for Smart Downloads.
- Use a gamepad, Windows media controls and the on-screen keyboard.

## Install and update

[Download Furrow-Setup.exe](https://github.com/minimalhandle/Furrow/releases/latest/download/Furrow-Setup.exe) for Windows 10 or 11 x64 with the [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/). Run the installer and sign in to your Silo server. The new interface has its own profile. Settings and downloads from 0.9.0 remain on disk and are not imported.

Furrow checks for updates on startup and downloads them in the background. It verifies the signed checksum list and checks the installer before launching it. Choose **Install and restart** or use **F2 → Check for updates**.

## Quick controls

| Shortcut | Action |
|---|---|
| F2 | Furrow tools, player preferences and updates |
| F3 | Playback Inspector |
| F4 | On-screen keyboard for a text field |
| F6 | Replay dialogue with subtitles |
| Page Up / Page Down | Change Furrow channel |
| F11 | Toggle fullscreen |
| Ctrl+D | Downloads |
| Ctrl+L | Change server |

[Windows guide](docs/WINDOWS.md) · [Build and test](app/src/siloDev/README.md) · [Architecture](docs/ARCHITECTURE.md) · [Report an issue](https://github.com/minimalhandle/Furrow/issues)

## Credits

Furrow is a fork of [Silage](https://github.com/evman/silage), the Silo desktop client by
evman. Furrow continues the Windows version, which minimalhandle wrote as Silage's Windows
port, as its own project. Silage's development history is in its repository; see
[NOTICE](NOTICE) for copyright.

## License

Furrow is free software under the [GNU AGPL v3.0 or later](LICENSE), like Silage before it. Its `shared` module comes from Silo's open-source [Android client](https://github.com/Silo-Server), also AGPL-3.0.

Furrow is an unofficial client, not affiliated with or endorsed by the Silo project. *Silo* and the Silo logo are trademarks of Silo Media L.L.C.
