<p align="center">
  <img src="assets/branding/turn.svg" width="96" height="96" alt="">
</p>
<h1 align="center">Furrow</h1>
<p align="center">A Windows desktop client for your <a href="https://siloserver.org">Silo</a> media server.</p>
<p align="center">
  <strong><a href="https://github.com/Nimloft/Furrow/releases/latest/download/Furrow-Setup.exe">Download for Windows x64</a></strong>
  &nbsp; · &nbsp; <a href="CHANGELOG.md">What’s new in 1.2.0</a>
  &nbsp; · &nbsp; <a href="docs/WINDOWS.md">Windows guide</a>
</p>

Furrow brings your Silo library to the desktop. Browse from the sofa with a gamepad, find a film that fits the time you have, or take a season offline. Your server provides the library, profiles and streaming player. Furrow adds Windows media controls, viewing tools and downloads in one window.

Furrow is free and open source. You’ll need access to a Silo server.

![Furrow Home showing a Nocturne preview above Continue Watching and My Watchlist](docs/media/home.png)

## Get started

1. Install [Furrow-Setup.exe](https://github.com/Nimloft/Furrow/releases/latest/download/Furrow-Setup.exe) on Windows 10 or 11 x64. Furrow uses the [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/).
2. Enter your server address, including `https://` or `http://` and any base path. Sign in and choose your profile.
3. Select a title to start watching. Press **F11** for fullscreen, **F2** for settings or **Shift+F2** for quick tools.

![Furrow’s Connect to Silo screen with the server address field and on-screen keyboard shortcut](docs/media/connect.png)

## Choose what to watch

- **Home** shows a preview when you hover over a card or focus it with the keyboard. Your Silo rows, badges and spoiler preferences carry through.
- **Plan** helps you choose a film or a run of episodes. Set a deadline with **Finish by**, or use **Tonight’s Pick** to narrow the list.
- **Furrow Channels** builds a rolling schedule from your films and Home rows. Join a programme in progress and switch channels with Page Up or Page Down.

## Watch offline

Open a film or episode and press **Ctrl+D**. Save individual titles or supported seasons, pause a transfer or follow a show. **Smart Downloads** keeps up to three unwatched episodes per show within your storage limit.

![Furrow Downloads showing the original-quality download action, Smart Downloads and offline library](docs/media/downloads.png)

Progress syncs when you’re back online with Furrow open. Offline files need a container and codecs supported by WebView2. If a file won’t play locally, stream it through Silo.

## Make playback your own

Press **F2** to manage saved servers, choose a theme, customise shortcuts or enable automatic mini mode. Under **Desktop**, you can minimise Furrow to the tray, turn on notifications and restore the previous page when you return. **Playback** includes offline autoplay, mini player options and a sleep timer. During its final 30 seconds, choose **Keep watching** to cancel an episode timer.

Silo handles audio languages, subtitles, Next Up, Requests and Watch Party where supported. Furrow adds a short dialogue replay, saved moments, episode recaps and a sleep timer. Cinema Automation can enter fullscreen and dim a local WLED light during playback.

![Silo playback settings in Furrow with the desktop settings entry and Omega speed comparison](docs/media/playback.png)

On Omega servers, **Compare speeds** shows latency and live throughput for available routes. You choose whether to switch. If your server has several addresses, turn on **F2 → Servers → Switch when playback keeps buffering** and Furrow tries the others, then a lower quality.

| Shortcut | Action |
| --- | --- |
| Alt+Left | Return to the previous page |
| F2 | Open Furrow settings |
| Shift+F2 | Open quick tools and subtitle controls |
| Ctrl+Shift+I | Toggle playback statistics |
| F4 | Show the on-screen keyboard |
| F6 | Replay 15 seconds with temporary subtitles when available |
| B | Save a moment |
| Ctrl+Shift+S | Set a sleep timer by time or episode count |
| Ctrl+M | Toggle the always-on-top mini player |
| Ctrl+D | Open Downloads |
| Ctrl+L | Change server |
| F11 | Enter or leave fullscreen |

## Updates and upgrades

Open **Settings → Furrow** for the installed version, update status and release notes. Furrow checks at startup and once a day, and downloads updates in the background. It verifies the signed checksums and installer before installation. Choose **Install and restart** when you’re ready.

**Coming from 0.9.0?** Sign in again and download any titles you want offline. The new profile leaves your old settings and media on disk. The standalone profile from 0.9.1 carries over.

[Build and test](app/src/siloDev/README.md) · [Architecture](docs/ARCHITECTURE.md) · [Report an issue](https://github.com/Nimloft/Furrow/issues)

## Privacy

Furrow sends nothing to Nimloft. The [privacy policy](https://nimloft.com/privacy#more-apps) lists everything it connects to.

## How it's made

AI tools write most of the code Nimloft adds to Furrow. The projects it builds on are listed under [Credits](#credits). We decide what each app should do and test it by hand on real PCs, which has taken hundreds of hours across our apps so far. If something doesn't work as it should, open an [issue](https://github.com/Nimloft/Furrow/issues).

## Credits

Furrow is a fork of [Silage](https://github.com/evman/silage), the Silo desktop client by
evman. Furrow continues the Windows version, which minimalhandle wrote as Silage's Windows
port, as its own project. Silage's development history is in its repository; see
[NOTICE](NOTICE) for copyright.

## License

Furrow is free software under the [GNU AGPL v3.0 or later](LICENSE), like Silage before it. Its `shared` module comes from Silo's open-source [Android client](https://github.com/Silo-Server), also AGPL-3.0.

Furrow is an unofficial client, not affiliated with or endorsed by the Silo project. *Silo* and the Silo logo are trademarks of Silo Media L.L.C.
