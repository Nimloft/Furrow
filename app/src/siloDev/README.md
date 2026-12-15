# Furrow Dev for Windows x64

Open `dist/Furrow-dev/Furrow-Silo-Dev.exe` after closing earlier
dev copies. The browser profile is under `%LOCALAPPDATA%\Furrow-Silo-Dev`.
Keep the adjacent DLLs. This is a local development
image without an installer or automatic updates.

The installed build uses %LOCALAPPDATA%\Furrow\Standalone and checks for
signed updates at startup. Use F2 to check manually or install a ready
update. Installation restarts Furrow. The installer uses the same app
identity as 0.9.0, but the new profile needs a fresh Silo sign-in.

## Home

Furrow adds its own featured panel and navigation above Silo's home rows.
Use Customise to change row order, visibility, size and corners. These
preferences are local to this browser and server. Reset layout in Customise.

Choose Noir, Lagoon or Velvet under Customise → Colour theme or F2 →
Colour theme. This setting follows the Windows dev profile across servers.
F2 → Restore Silo appearance returns to the server layout and styling.

The spotlight excludes Continue Watching and requires an unwatched
status from Silo. Tonight's Pick filters movies in the loaded home rows
by mood, genre, runtime and watch state. Select a result to open its
title page or choose Pick for me to open a random match.
Cinema enlarges the featured art. Use left and right to browse, Esc to
leave, or Trailers to open Silo's title page and look for trailer controls.
The link relies on English labels and available trailers.

## Playback

Silo's player is the default. WebView2 uses available GPU acceleration.
Server-side hardware transcoding depends on the server configuration.
F2 offers a manual handoff for one title. To always use mpv, select
F2 > mpv output > Use mpv instead of Silo by default.
The playback start endpoint can return 201. The client uses Silo's plan,
the active video or a confirmed media request. No cookies or bearer
headers are forwarded. Signed URLs stay in memory. The web plan can
still limit formats and quality for some titles.

F3 toggles Playback Inspector. During mpv playback it shows delivery,
video and audio details, decoder, source and output transfer functions,
frame drops, bitrate, read speed and cache. Those readings are not proof
that an external receiver or display is reproducing HDR or surround sound.

Move the pointer to reveal the player controls. Space toggles playback.
Use the timeline to seek, the circular arrows for −10 and +30 seconds,
or the left and right keys for ten seconds in either direction. Audio
and Subtitles list tracks available in the native stream. Choose Off
to hide subtitles. More includes the inspector and Switch to web player.
Esc dismisses a menu, the inspector or fullscreen before leaving playback.

Skip intro uses the current item's Silo markers. Up next appears during
credits or the final 30 seconds when Silo exposes its English Next episode
button. Auto-advance depends on Silo. The web session reports progress
from the native clock. Furrow translates between stream time origins
if Silo replans the browser stream while the original continues in mpv.

F2 > Direct Play Guarantee asks before handing off a remux, transcode or
unknown plan. It cannot stop the server preparing that plan. Adaptive
buffering varies the target from 30 to 120 seconds under a 384 MiB limit.
F2 > mpv output controls automatic mpv, fullscreen refresh matching,
receiver passthrough, exclusive output and PCM layout. Use Display profile
to save those audio and refresh settings for the current Windows display.
Hardware decoding and HDR signalling are automatic where supported.

F11 toggles fullscreen, Ctrl+L changes server, Ctrl+R reloads, Alt+Left
goes back and Ctrl+Q quits. Cross-origin login redirects and popups are
restricted in the Silo view.

## Downloads and Windows controls

Open a movie or episode, then select Downloads, press Ctrl+D or use F2.
Furrow uses Silo's current profile and device. It requests original quality
when creating downloads. On episode pages, Download whole season checks
server support and confirms the episode count before starting. Episodes
transfer one at a time. Re-select the season after pausing to finish the rest.
Partial transfers resume if the server supports ranges and supplies a
validator. Otherwise the file starts again.

Saved media stays in the Windows dev profile under Downloads, grouped
by server, profile and device. Earlier companion files are not imported.
If the saved server fails to connect, choose Downloads on the connection
screen to open the last saved library for that server. Local playback
uses the integrated mpv player. Reopen Downloads once connected to send
pending progress to Silo. Online removal also removes the Silo entry.

Use the D-pad or left stick to move, A to select, B to go back and Y for
search while browsing. View opens Downloads while browsing. Press A on
a text field or press F4 to show the keyboard. During playback, X pauses
or resumes, shoulders seek and triggers adjust volume. Hover over the
Windows taskbar icon for rewind, play or pause, and next episode or
forward. The taskbar also shows playback progress.

## Omega routes

On an Omega server open Settings > Playback or F2 > Test Omega routes.
The user starts the test in a private WebView2 view. After a full test
Furrow offers the recommended Silo route and keeps five recent results
locally. F2 > Omega routes and recovery opens the saved results. During
playback use More > Omega routes or Ctrl+Shift+R. Repeated buffering highlights the
route control. Switching requires confirmation. A different origin may
require another sign-in. After reaching Home, Furrow offers to reopen the
same item at the saved position via mpv. This assumes the hosts share
catalog IDs and the selected profile can access that title. The previous
route is available from F2 in the same session.

## Build and test

Run `./scripts/windows/build-silo-dev.ps1` on Windows x64 with the
Windows SDK, .NET Framework compiler and libmpv dependencies available.
Each successful default build replaces the previous dev image. Use -Release -Version 0.9.1 with Inno Setup 6 to build an installer. Use -Test
for an isolated loopback session, fixture UI tests and mpv runtime checks.
Set FURROW_CHECK_OMEGA=1 to additionally load the real test landing page.
No bandwidth test runs automatically. Receiver output, HDR, actual mode
changes and cross-host recovery require live verification.
