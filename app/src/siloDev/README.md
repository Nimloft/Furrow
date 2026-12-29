# Furrow Dev for Windows x64

Open `dist/Furrow-dev/Furrow-Silo-Dev.exe` after closing earlier
dev copies. The browser profile is under `%LOCALAPPDATA%\Furrow-Silo-Dev`.
Keep the adjacent DLLs. This is a local development
image without an installer or automatic updates.

The installed build uses %LOCALAPPDATA%\Furrow\Standalone and checks for
signed updates at startup and once a day. Use F2 → About to check manually or install a ready
update. Installation restarts Furrow. The installer uses the same app
identity as 0.9.0, but the new profile needs a fresh Silo sign-in.

## Silo Web and desktop tools

Furrow keeps the connected server's navigation, Home rows, account settings,
Requests, Watch Party and player. Noir adds warm dark surfaces, a compact
toolbar, full-width title sections and more episode cards on larger displays.
F2 → Appearance lets you restore Silo's appearance or bring Noir back.

Plan offers Tonight's Pick, Finish by and Channels, saved moments and episode recaps. Press Ctrl+Shift+S to stop playback on a timer
and optionally close Furrow.

## Playback

Streaming.js uses Silo's version metadata and the WebView2 MediaSource HDR10 probe to
request segmented 4K HEVC playback for compatible v3 sessions. The on-by-default
switch is under F2 → Playback. Silo still picks tracks, applies quality and bitrate
limits, and handles recovery. No media URLs or authentication details are retained
by the negotiation code.

Shift+F2 → Silo playback settings opens the server’s own preferences. Silo applies
Next Up, HDR and SDR subtitle brightness and preferred or original language
according to the connected profile and server version. Shift+F2 → Silo subtitles
and search opens the player’s own controls during playback. If the search
command isn't recognised, use search in the Silo subtitle menu.

F6 replays 15 seconds with temporary captions where available. Press B for
a moment. Silo owns playback timing, credits, queues, intro skipping and party synchronisation. No external player or playback DLL is required.

## Downloads and Windows controls

Open a movie or episode, then select Downloads, press Ctrl+D or use F2 → Downloads.
Furrow uses Silo's current profile and device. It requests original quality
when creating downloads. On episode pages, Download whole season checks
server support and confirms the episode count before starting. Episodes
transfer one at a time through the queue, which retries failures and resumes
after a pause or restart. Cancelling removes the remaining episodes.
Partial transfers resume if the server supports ranges and supplies a
validator. Otherwise the file starts again.

`frOffline.start` owns the single transfer slot and cancels the previous job.
Use `frOffline.ask` for lookups and progress sync that must not end a transfer.
Records can change during playback, so update them with `UpdateRecord`.
`OfflineExtras.cs` saves subtitles (`<id>.<n>.cues`) and skip points beside a
download. `LocalPlayer.html` is the offline player.
`Displays.cs` covers screens and HDR, `Audio.cs` the name in the volume mixer, `Power.cs` sleep, `Viewing.cs` now playing,
stats and the taskbar menu, and `EpisodeAlerts.cs` new episodes. `Remote.cs`
serves `Remote.html` on the local network with a signed, fixed set of commands.
Keep that list free of anything that reads or changes files, settings or accounts.
`DownloadFolder.cs` moves the shelf and `OfflineSync.cs` sends offline progress.

### Smart Downloads

Open an episode, press Ctrl+D and choose **Follow from this episode**.
Confirm to keep up to three unwatched episodes per show, starting with
that episode. Furrow checks on opening Downloads, after local playback
and periodically while browsing. The app must be running and signed in.
Manual downloads can use metered data. Smart Downloads requires an unmetered connection by default. Silo must permit downloads.

The Smart limit button cycles through 5, 10, 20 (default), 50, 100 and
200 GiB for the current profile and device. Reducing it keeps existing
files and limits future transfers. Watched Smart copies are removed after
progress sync and server confirmation. **Keep** converts a copy to a manual
download. **Stop following** keeps existing files. Pause or refresh from
Downloads. Manually removing a followed episode can trigger a new download
on refresh if it is still unwatched.

### Storage and controls

Saved media stays in the Windows dev profile under Downloads, grouped
by server, profile and device. Earlier companion files are not imported.
If the saved server fails to connect, choose Downloads on the connection
screen to open the last saved library for that server. Local playback
uses WebView2 HTML video and requires compatible codecs. Reopen Downloads once connected to send
pending progress to Silo. Online removal also removes the Silo entry.

Use the D-pad or left stick to move, A to select, B to go back and Y for
search while browsing. View opens Downloads while browsing. Press A on
a text field or press F4 to show the keyboard. During playback, X pauses
or resumes, shoulders seek and triggers adjust volume. Hover over the
Windows taskbar icon for rewind, play or pause, and next episode or
forward. The taskbar also shows playback progress.

## Omega routes

On an Omega server open Settings > Playback or Shift+F2 > Test Omega routes.
Choose Compare speeds to start a private test inside the main window.
Furrow plots live speed and shows ping for Direct, CDN and CDN2. After a full test
Furrow offers the recommended Silo route and keeps five recent results
locally. Shift+F2 > Omega routes and recovery opens the saved results. During
playback use Ctrl+Shift+R. After changing routes Silo may require a new
sign-in and uses its saved progress.

## Build and test

Run `./scripts/windows/build-silo-dev.ps1` on Windows x64 with the
Windows SDK, WebView2 runtime and .NET Framework compiler available.
Each successful default build replaces the previous dev image. Use -Preview
for a separate build in dist/Furrow-preview while the original executable is
in use, or -Folder name for dist/Furrow-name. All dev builds use the same local dev profile. Close the old window
before launching the new executable. Use -Release -Version 1.2.0 with Inno Setup 6 to build an installer.

## Troubleshooting

Shift+F2 → Troubleshooting has Integration health, Copy test report and Open log
folder. The log is Logs\furrow.log in the profile folder, rotated at 1 MiB,
with signed links and tokens redacted. Copy test report adds versions,
settings and hook health, removes the server address, and puts the result
on the clipboard for an issue. To check a server's Silo web client for
missing hooks without opening Furrow, run
`./scripts/check-silo-hooks.ps1 -Server https://…`. See docs/ARCHITECTURE.md.

Local builds run the Windows end-to-end suite before packaging. CI and release
workflows run it as a separate required step. To run just the tests from the repository root, use

    ./scripts/windows/build-silo-dev.ps1 -Test

The test build starts Furrow in an isolated profile with a local HTTP server.
It exercises WinForms buttons and menus, WebView2 controls and HTML media. It checks setup, profile navigation, keyboard input,
Noir, Furrow settings, title bar navigation from studio results back to a show,
home layout, filters, channels, playback, subtitle replay, season
downloads, Smart Downloads, resume, progress sync and offline recovery.
The player uses bundled and generated media. Confirmation responses for
download operations are scripted only in the loopback test build.

The run log is in build/reports/tests/furrow/end-to-end.log. CI and release
runs upload it as furrow-end-to-end. Each PASS line describes a step, including
repeated interactions. The completion marker and process exit code must both
indicate success. Add assertions to EndToEnd.cs or EndToEnd.js when adding
controls. The suite uses Silo fixtures and does not enumerate live server or
admin actions, write to the system clipboard or run a real self-update.
Set FURROW_CHECK_OMEGA=1 to run a live bandwidth test against Omega's
public speed test service. The default suite uses local examples. HDR, actual mode
changes and cross-host recovery require live verification.
