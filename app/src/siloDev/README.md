# Furrow Hybrid Dev 7 for Windows x64

Open `dist/Furrow-Hybrid-Dev-7/Furrow-Silo-Dev.exe` after closing earlier
dev copies. The browser profile is under `%LOCALAPPDATA%\Furrow-Silo-Dev`.
Keep the adjacent DLLs and Native directory. This is a local development
image without an installer or updater.

## Home

Furrow adds its own featured panel and navigation above Silo's home rows.
Use Customise to change their order, visibility, size, corners and palette.
Home preferences are local to this browser and server. Reset layout in
Customise. F2 can independently disable Furrow home or the Dusk theme.

Tonight's Pick filters the visible home rows with loaded metadata by
mood, genre, runtime and watch state. It does not search the entire server.
Cinema enlarges the featured art. Use left and right to browse, Esc to
leave, or Trailers to open Silo's title page and look for trailer controls.
The link relies on English labels and available trailers.

## Playback

Silo Play prefers in-window libmpv. F2 also offers a manual handoff.
The playback start endpoint can return 201. The client uses Silo's plan,
the active video or a confirmed media request. No cookies or bearer
headers are forwarded. Signed URLs stay in memory. The web plan can
still limit formats and quality compared to the native companion.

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
goes back and Ctrl+Q quits. The native companion for downloads and other
legacy features has separate sign-in. Cross-origin login redirects and
popups are restricted in the Silo view.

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

Run `./scripts/windows/build-silo-dev.ps1 -BuildNative` with the portable
JDK, Windows 10 SDK, Gradle cache and native dependencies prepared.
Omit -BuildNative to reuse the existing local dev companion. Use -Test
for an isolated loopback session, fixture UI tests and mpv runtime checks.
Set FURROW_CHECK_OMEGA=1 to additionally load the real test landing page.
No bandwidth test runs automatically. Receiver output, HDR, actual mode
changes and cross-host recovery require live verification.
