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

### Omega Hub and Library Radar

On an Omega server, choose **Menu → Omega Hub**. The overview shows the current route. Choose **Compare speeds** to open Omega’s existing speed test or **Routes & recovery** to review saved recommendations.

Open **Stream Monitor** in the Hub to see the household playback sessions visible to your Silo profile. Furrow refreshes every 15 seconds while the panel is visible. Use **Refresh** for an immediate update. The monitor keeps device and playback details in memory while open.

Select the three- or five-stream limit shown in your [Omega account](https://omegamedia.cc/connection-limits/). Furrow remembers that choice locally per profile and route. The displayed count includes paused sessions, which may still occupy slots. Remaining slots are estimates because other Omega services share the allowance and some Silo sign-ins can see only their own playback. If Silo refuses access, the panel clears the count and shows the error. Use the primary household profile and complete any verification in Silo.

Choose **Start tracking** to use the currently loaded library as a baseline. Radar compares up to 5,000 titles from Silo home rows and season responses and keeps the latest 200 updates on this device, separately for each Silo profile and route. Opening a different route starts a separate history.

- **First seen** marks movies and shows new to Radar. It does not establish when Omega added them.
- **4K upgrades** requires a lower resolution previously observed for the same title and a subsequent 4K source.
- **Shows** lets you follow a loaded series. **Check now** compares numbered episodes with the last complete scan. Gaps are possible missing numbers within a season. Specials, future releases and missing entire seasons cannot be inferred reliably.
- **Requests** tracks titles you enter manually. A match needs the same title and, if entered, the same year. This list does not submit requests or access your Omega account history.

### Studio

Open **Studio** beside Menu on Furrow home after selecting a Silo profile.

- **Furrow Mixes** builds shelves from loaded titles, ratings and local history. **Watch Together Picks** lets each viewer vote in turn and mark seen films. It respects everyone's time limits and leaves out films everyone has watched.
- **Furrow Shuffle** loads seasons from Silo on demand. Select episodes from one or more shows and save a named playlist. The queue skips marked intros and credits and avoids the last five picks when the pool allows it. Reopen Shuffle to stop automatic playback.
- **Franchise Navigator** reads collection names and ordering fields when supplied. Add films, shows and missing titles to a timeline. Enter story and recommended positions to define your own order. Unknown positions sort last.
- **Previously On** builds a short replay from continuous sections of your most recent episode. It samples watched intervals of at least five seconds and includes available subtitle text. Like other playback, replays can update Silo progress.
- **Smart Intermission** displays remaining time and a revised finish on pause. Set minutes to zero to disable automatic resume. **Director's View** uses **F9** for scene details and credits when supplied by Silo.
- **My Moments** stores timestamps and available thumbnails when you press **B**. Add notes or jump back from Studio. **Furrow Insights** shows monthly and annual reports from up to 3,000 local sessions. Load full seasons in Shuffle for completion counts.
- **Cinema Automation** applies to native playback, including downloads. Fullscreen and audio profiles are optional. Enter a WLED controller's private IPv4 address to dim a powered-on light to brightness 25 during playback. Furrow attempts to restore its brightness on exit. A crash or unavailable controller can prevent restoration.

Studio history, notes, subtitle samples, thumbnails and playlists use the Silo site's local browser storage, separated by profile and device. Clearing site data deletes them. Cinema settings are per Windows app profile. Offline download playback does not feed Studio history. No external metadata subscription is required.

### What's new

- Furrow now loads your server's Silo interface and adds a custom home screen, four themes, Tonight’s Pick and Cinema Mode.
- Choose Press Play (default), Cassette, Junction or Panorama from F2 → Theme. Use Menu for the server’s original navigation and profile. Customise controls captions and Spoiler Shield.
- Open **Plan** for Tonight’s Pick, Finish by (plan around a deadline) and Channels. In Channels, join a programme already in progress and use Page Up or Page Down to surf.
- Press F6 to replay 15 seconds with temporary subtitles. Follow a show from an episode in Ctrl+D to keep three unwatched episodes offline within your Smart Downloads limit.
- Silo is the default player. Choose mpv from F2 for hardware decoding, HDR, audio passthrough and display controls. F3 opens Playback Inspector.
- Download movies, episodes and supported seasons with Ctrl+D. Open Downloads after reconnecting to sync offline progress.
- Spoiler Shield (Customise) hides future episodes on Home and title pages and turns on Silo’s own spoiler settings for your profile.
- If something looks wrong, **F2 → Troubleshooting** shows Integration health and copies redacted diagnostics for an issue report.
- Use a gamepad, the F4 on-screen keyboard and Windows taskbar controls in the main window. Omega users can compare routes in Playback settings.
- Furrow checks for updates at launch, downloads them in the background and verifies the signed checksums. Choose **Install and restart** when ready or open **F2 → Check for updates**.

[Full changelog](https://github.com/minimalhandle/Furrow/blob/v0.9.2/CHANGELOG.md)

## Local data

Furrow installs under %LOCALAPPDATA%\Programs\Furrow. The standalone
profile, WebView2 session, downloads and update cache are under
%LOCALAPPDATA%\Furrow\Standalone. Removing all Furrow data during
uninstall also removes older Furrow profiles and their downloads.

[Player, keyboard, gamepad and build details](../app/src/siloDev/README.md)

## Previous versions

[Windows guide for 0.9.0](https://github.com/minimalhandle/Furrow/blob/v0.9.0/docs/WINDOWS.md)

## Playback dependencies

mpv development archive (generic x86_64, not x86_64-v3):
https://github.com/shinchiro/mpv-winbuild-cmake/releases/download/20261016/mpv-dev-x86_64-20261016-git-a2cd83c56d.7z
SHA256: 0142058a8d20930f1c086d0c16a593f9e27a8b3fe9d1f4bb3b2ee4a2d5ec994b
`libmpv-2.dll` SHA256: 0fc3d4a64453fc65b801a687cede8196899788a81a4cd082a9ea477fc418b10f
Build scripts: https://github.com/shinchiro/mpv-winbuild-cmake
mpv source: https://github.com/mpv-player/mpv/tree/a2cd83c56d

mpv's GPL license and copyright notice are shipped beside `furrow.exe`.

Vulkan loader fallback (x64), with its runtime license included:
https://sdk.lunarg.com/sdk/download/1.4.341.0/windows/VulkanRT-X64-1.4.341.0-Components.zip
Archive SHA256: 20571dcc8292b80a47d68bbbfa4094d87044041f50f4e2e1f326a01e3732b226
`vulkan-1.dll` SHA256: 98bc6e33b384f83e8cc36174ce1ba81357611d0cbe03462e1ca58d0663034039
