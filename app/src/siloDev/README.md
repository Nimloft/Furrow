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

Furrow uses the server’s real navigation inside Menu on desktop screens.
It keeps the account, library links and Silo-specific controls available.
The Home bar has Browse, Plan, Cinema, Downloads and Customise. Plan opens
Tonight's pick, Finish by and Channels. Studio opens full screen.
Use Customise to change row order, visibility, size and card presentation.
Theme uses the selected layout, Clean removes decorative caption styling
and Art only hides recognised captions while retaining playback actions. These
preferences are local to this browser and server. Reset layout in Customise.

Choose Press Play (the default), Cassette, Junction or Panorama under
Customise → Theme or F2 → Theme. This setting follows the Windows dev
profile across servers. Profiles with a retired theme fall back to Press Play.
Press Play pairs its feature with a resume tile. When Continue Watching
starts with the same title, the tile shows a daily Tonight's pick instead.
Cassette puts a framed cover
beside the title. Junction has a desktop rail and a Finish by shortcut.
Panorama overlays a dock of playable thumbnails on the full backdrop.
F2 → Restore Silo appearance returns to the server layout and styling.

### Live theme previews

On Home press F7 or select **Customise → Preview 10 new themes**.
The gallery uses your loaded Home artwork, titles and library destinations.
Use **All 10** to compare layouts, or the arrow keys to step through them.
**Change film** rotates the featured title. The Menu in a single preview
shows its proposed navigation. The other playback and navigation controls
are illustrative. Pick up to three, compare them, then use **Copy three**
to share your choices. Only the pick numbers are saved locally for this
server. Closing the gallery leaves your active theme unchanged.

### Customisation boundaries

- Furrow draws the Windows server setup and download library locally.
  Ctrl+L opens setup, including a theme selector. Ctrl+D opens local
  storage, playback actions and Smart Downloads.
- The desktop drawer reuses the original navigation in place. At widths
  below 760 CSS pixels, during web playback, or where a compatible
  sidebar and main region cannot be found, Silo keeps its navigation.
- The spotlight, resume tile and browsing tools are Furrow controls. The
  shelves, catalogue, profile, search, title actions, forms, menus and
  web player still run on the server's web client. Furrow styles known
  controls and cards and leaves unknown components usable. Server changes
  can require selector updates. Every Silo selector and label Furrow uses
  is listed in hooks.json. Translated labels come from hookLabels.json,
  which `scripts/check-silo-hooks.ps1 -UpdateLabels` regenerates from a
  server. F2 → Troubleshooting → Integration health shows
  which ones the current page provides. Card styling depends on recognised artwork
  and captions. Server artwork, permissions and stream formats are unchanged.
- Hardware video surfaces, operating system windows and native dialogs
  are outside the page stylesheet.

The spotlight excludes Continue Watching and requires an unwatched
status from Silo. Tonight's Pick filters movies in the loaded home rows
by mood, genre, runtime and watch state. Select a result to open its
title page or choose Pick for me to open a random match.
Cinema enlarges the featured art. Use left and right to browse, Esc to
leave, or Trailers to open Silo's title page and look for trailer controls.
The link relies on English labels and available trailers.

### Planning and channels

Finish by estimates what fits before a local deadline at normal speed.
An earlier time means tomorrow. It uses unfinished movies and episodes
with known runtimes in visible Home rows, subtracts saved progress and
looks up following episodes in the same season. Selecting a combination
starts the first episode or opens its details. Silo controls autoplay.

Channels builds looping schedules from visible Home titles with known
runtimes, grouped by type and genre. Select a channel to join in progress.
Page Up and Page Down change channels. Clicking the right stick advances
one channel. Go back to leave. The guide follows the local clock and uses
catalogue runtimes. Silo can record channel viewing in watch history.

Customise → Spoiler Shield masks recognised episode cards and detail
artwork until Silo reports the episode or its predecessor as watched.
Unknown progress is treated conservatively. On a title page, Furrow reads
watch state from the episode list Silo loads for it, and matches the
previous episode within the same season. The shield depends on Silo
markup and metadata. It does not cover every server page or player overlay.
Turning it on also enables Silo's own "Blur unwatched episode images" and
"Hide unwatched episode descriptions" for the profile, which apply in every
Silo app. Turning it off reverts only the switches Furrow enabled.

## Playback

Press F6 or click the left stick to replay the last 15 seconds. What did
they say? is also available in mpv’s More menu and F2 during web playback.
Furrow temporarily enables an available subtitle track and restores the
previous setting at the original playback position. Web playback requires
a browser text track. If no track is available the replay still works.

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

### Smart Downloads

Open an episode, press Ctrl+D and choose **Follow from this episode**.
Confirm to keep up to three unwatched episodes per show, starting with
that episode. Furrow checks on opening Downloads, after local playback
and periodically while browsing. The app must be running and signed in.
Original-quality downloads can use metered data. Silo must permit downloads.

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
Each successful default build replaces the previous dev image. Use -Preview
for a separate build in dist/Furrow-preview while the original executable is
in use, or -Folder name for dist/Furrow-name. All dev builds use the same local dev profile. Close the old window
before launching the new executable. Use -Release -Version 0.9.2 with Inno Setup 6 to build an installer.

## Troubleshooting

F2 → Troubleshooting has Integration health, Copy diagnostics and Open log
folder. The log is Logs\furrow.log in the profile folder, rotated at 1 MiB,
with signed links and tokens redacted. Copy diagnostics adds versions,
settings and hook health, removes the server address, and puts the result
on the clipboard for an issue. To check a server's Silo web client for
missing hooks without opening Furrow, run
`./scripts/check-silo-hooks.ps1 -Server https://…`. See docs/ARCHITECTURE.md.

Run the Windows end-to-end suite from the repository root.

    ./scripts/windows/build-silo-dev.ps1 -Test

The test build starts Furrow in an isolated profile with a local HTTP server.
It exercises WinForms buttons and menus, WebView2 controls and the player's
rendered hit targets. It checks setup, profile navigation, keyboard input,
themes, home layout, filters, channels, playback, subtitle replay, season
downloads, Smart Downloads, resume, progress sync and offline recovery.
The player uses bundled and generated media. Confirmation responses for
download operations are scripted only in the loopback test build.

The run log is in build/reports/tests/furrow/end-to-end.log. CI and release
runs upload it as furrow-end-to-end. Each PASS line describes a step, including
repeated interactions. The completion marker and process exit code must both
indicate success. Add assertions to EndToEnd.cs or EndToEnd.js when adding
controls. The suite uses Silo fixtures and does not enumerate live server or
admin actions, write to the system clipboard or run a real self-update.
Set FURROW_CHECK_OMEGA=1 to additionally load the real test landing page.
No bandwidth test runs automatically. Receiver output, HDR, actual mode
changes and cross-host recovery require live verification.
