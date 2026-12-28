# Changelog

## Unreleased

### Several addresses

- **F2 → Servers → Switch when playback keeps buffering** is for one Silo server with several addresses, such as direct and CDN. It is off by default.
- When a stream keeps buffering, Furrow tries the next address, then 1080p, then a lower-bitrate 1080p transcode. It continues from the same position and stays on whatever works for the rest of the title. On Omega the order is Direct, CDN, CDN 2.
- Furrow never tests speeds by itself. **Test speeds now** runs a test when you want one, and titles then open on the fastest address for 12 hours.
- Every address keeps its own sign-in. Connect to each one once and choose the same profile. Furrow checks that both match before using an address, and plays on your usual address if another one fails.
- Choose **Always play from here** or **Avoid during busy hours** for each address.
- Downloads can come from the fastest address too. If that fails, the download continues from your usual address.

### Downloads

- Play saved titles, add to the queue and reorder it while another title downloads. The queue also keeps going while you watch a download.
- **Download whole season** now uses the queue. A failed episode is retried and the rest continue. Pausing or closing Furrow keeps its place.
- Progress made offline syncs to Silo in the background, with Downloads closed.
- **Choose version** lists the files Silo has for a title so you can save a smaller or higher-quality one.
- **F2 → Downloads → Change download folder** moves saved files to another folder or drive. The originals stay until the copy is complete.
- Episodes are grouped by show. **Remove watched** clears finished titles once their progress has synced.
- Gamepad triggers change the volume of a downloaded title.
- Text subtitles are saved with a download and shown offline. Press **C**, or **Y** on a gamepad, to change them. Image subtitles such as PGS are not supported.
- **Skip intro**, **Skip recap** and **Skip credits** work offline when Silo has the times. Press **S**, or **A** on a gamepad.
- Play downloads at 0.75× to 2× without changing the pitch. Press **<** or **>** to change speed.
- **F2 → Downloads → Season and Smart quality** picks 4K, 1080p, 720p or the smallest file for whole seasons and Smart Downloads.

### Plan, recaps and moments

- Tonight’s Pick, Finish by and Channels use films from the whole library, not only the Home rows. Large libraries use a sample of about 1,000 films. Home rows are used if the library cannot be read.
- **Previously On** keeps a recap for each show you watch, up to 40.
- Export saved moments to a file and import them on another PC or after a reset.

- The offline player has new controls. Point at the timeline for a small preview picture, and see where the intro and credits are.
- Set subtitle size, position and timing under **Options**. Press **G** or **H** to move subtitles by a quarter of a second. Timing is saved for each title.
- The PC stays awake while files download. **Sleep this PC when downloads finish** gives a one minute warning first.
- **Tell me about new episodes** sends a Windows notification for a show and can add new episodes to the queue. Furrow checks once an hour while open.

### Picture, sound and Windows

- **Turn on Windows HDR for HDR titles** switches HDR on before playback and off afterwards. It is off by default.
- **Night sound** lifts speech and softens loud scenes. It plays in stereo and leaves streams alone if it cannot process their sound.
- **Fullscreen on** picks the screen Furrow uses for fullscreen, such as a TV.
- Windows volume and lock screen controls show the title and artwork.
- Right-click Furrow on the taskbar to continue the last title or open Downloads or Plan.
- **Phone remote** controls Furrow from a phone on the same Wi-Fi. Scan the code to connect. It is off until you open it, stops with Furrow and uses a new code each time.
- **Viewing stats** shows hours watched, top shows and top films for the month, the year or all time. It stays on your PC and you can turn it off or delete it.

### Artwork

- The large Home preview uses high-resolution artwork for every film and show. Titles that already had a summary used the small card image and looked blurry.
- Artwork for the cards on screen loads in the background, so it is sharp as soon as you select one. This is skipped when the browser is set to save data.

### Backup and test report

- **F2 → Desktop → Save a backup** keeps settings, shortcuts, server addresses and the open profile’s moments in one file. Sign-ins and downloads are not included.
- **Copy a test report** collects address speeds, download counts, versions and recent errors. Server addresses and sign-in details are removed.

### Updates

- Furrow checks for updates once a day while open, as well as at startup.

### Fixes

- Starting Furrow again shows the window that is already open, or hidden in the notification area, instead of opening a second copy.
- A download interrupted after its last byte now finishes. It used to stop with “Silo returned 416” every time. Files that were complete when Furrow closed are kept.
- A saved title is no longer reported as stopped when Silo misses the final message.
- Pausing while subtitles are being saved also pauses the queue.
- Subtitles and skip points are saved after connection problems, however many there were.
- A new episode is not missed when the queue cannot be saved, and an episode you already have is not downloaded again.
- Smart Downloads continues with your other shows when one is unavailable or the storage limit is reached.
- Downloads removed from Silo elsewhere can be removed in Furrow.
- If a title has no file at your chosen quality or lower, Furrow takes the closest higher one instead of Silo’s first.
- A downloaded title you have finished starts from the beginning. Offline subtitles move up while the controls are showing.
- HDR is turned off on a later try if Windows refuses the first time. Night sound works again after a stream that did not allow it.
- Viewing stats include a title when its first lookup fails.
- The phone remote keeps working after many page loads and shows a new code when the PC’s address changes.
- Global shortcuts stay enabled when another app holds a key as Furrow starts.
- Restoring a backup made with standard appearance settings resets them.

## 1.1.0 — 21 December 2026

### Windows and settings

- Press **F2** for Playback, Desktop, Appearance, Downloads, Shortcuts, Servers and About. **Ctrl+F** searches across sections and lets you change settings in the results. **Shift+F2** opens quick tools, including troubleshooting.
- Choose Noir, Slate, Light or Follow Windows. Pick a preset accent or preview a custom colour with RGB sliders or a hex code. Compact and Comfortable spacing are independent of Silo zoom. Settings use toggle switches and panel transitions respect Reduce motion.
- Furrow remembers window placement and up to 20 recent servers. Choose whether to reopen a library page or resume a title on startup. Saved routes exclude query strings and Watch Party links. Forgetting a server leaves its sign-in data intact.
- Optionally minimise to the Windows notification area, control playback from the tray and receive download, update and sleep timer alerts.
- Remap six shortcuts with conflict checks and a Restore defaults option. Optional global shortcuts let you rewind, play or pause and skip forward while another app has focus.

### Playback

- Compatible 4K HEVC HDR titles now prefer segmented HLS delivery to avoid repeated WebView2 byte-range failures. Furrow checks HDR10 and AAC support before requesting this route. Silo can copy the 4K video while converting audio. Server policies, bitrate limits and Watch Party behaviour still apply. Turn the preference off under **F2 → Playback**.
- Press **Ctrl+M** during streaming or offline playback for a frameless, resizable, always-on-top mini player. Press it again or use **Esc** to restore the window. Furrow remembers the mini player’s size and position. Optional settings include automatic mini mode when switching apps, edge snapping, a 16:9 aspect lock and adjustable opacity.
- Mini player and fullscreen controls hide when idle. Move the pointer to reveal playback controls. The return button for offline playback also hides automatically.
- Press **Ctrl+Shift+I** for live resolution, estimated bitrate, dropped frames, buffer duration and available codec and connection details.
- **Ctrl+Shift+S** can stop playback or close Furrow after one to five episodes, including the current episode. The final 30 seconds offer a Keep watching button. Episode counting handles Next Up transitions and offline playback.
- Optional offline autoplay continues to the next saved episode and stops at a gap or the end of the season.

### Downloads

- Queue titles and seasons per server and profile. Pause, reorder or remove waiting items, schedule daily or overnight start windows and retry failed transfers. The queue retries failures twice automatically while Furrow is open with the matching profile.
- Set a speed limit for manual, queued and Smart Downloads. Queued and Smart Downloads pause on metered networks by default, with a per-profile opt-in.
- Downloads show cached poster artwork when available, transfer speed, estimated time remaining, disk usage and free space. Partial files show download progress and saved videos show viewing progress.
- **Ctrl+D → Travel mode** checks file sizes and tests the first frame of saved videos without changing watch progress.

### Artwork and interface fixes

- Library cards use Silo’s image sizes, quality, responsive sources and filtering. This avoids grain from shrinking oversized originals and preserves spoiler masking. Furrow’s large Home preview still requests high-resolution artwork.
- Fixed overlapping text on switches, stale settings search layouts, low-contrast custom accents, dark scrollbars in Light mode and mini-player colours after theme changes.
- Kept the server address and connection controls visible above the on-screen keyboard in small windows. Improved narrow layouts for Downloads, speed tests, Plan and Moments.
- Suppressed the zero-time pause overlay when playback fails or reaches the end.

### Publisher, updates and verification

- Windows and the installer identify **Nimloft** as the publisher. About places the [Nimloft](https://nimloft.com/) and [Donate](https://ko-fi.com/nimloft) links on one line alongside the version and platform.
- Verified signed updates from [Nimloft/Furrow](https://github.com/Nimloft/Furrow/releases). The release workflow checks the installed executable’s company, Windows publisher and website.
- Updated the Windows guide, build documentation, release notes and build inputs. Expanded automated checks for settings across themes and densities, playback negotiation, desktop controls, download recovery, artwork and layout regressions.

## 1.0.0 — 17 December 2026

Furrow’s first stable Windows release brings together the 0.9.0 and 0.9.1 previews and the 0.9.2 development work. These notes describe what ships in 1.0.0 and explain what changed during the previews.

### Installation and upgrades

- Furrow continues the Windows port of [Silage](https://github.com/evman/silage) as a separate project. It has its own per-user installer, uninstall entry, update key and release channel. Linux packages and the KDE Dolby Vision helper stayed with Silage. Discord status is hidden.
- The first preview used a Kotlin desktop interface and could migrate Silage settings, sign-in, layout and downloads. From 0.9.1, a standalone Windows shell loads the connected server’s Silo interface in WebView2. It needs neither Java nor the native companion. Server interface changes appear without a new desktop build.
- **Upgrading from 0.9.0** requires signing in again and downloading any titles you want offline. Older settings and media remain on disk. The standalone profile from 0.9.1 carries over. Ctrl+L changes servers.
- Release builds check for updates on startup and download them in the background. Furrow checks the Ed25519 signature on the checksum list and verifies the installer again before running it. Choose **Install and restart** when ready.

### Windows controls

- F2 opens the desktop tools. F11 toggles fullscreen. Use F4 or select a text field with A for the on-screen keyboard. Gamepad navigation skips the accessibility link, which remains available with Tab.
- Windows taskbar previews provide seek, play, pause and next-episode controls. The taskbar shows playback progress.
- Returning users go straight to their saved server. The startup animation honours Reduce motion. Restore Silo’s appearance from F2.

### Windows desktop and Home
- Added Settings → Furrow for version information, updates and release notes. Use the title bar arrow or Alt+Left to go back.
- Cinema Automation, Integration Health and desktop prompts share the dark window frame. Mouse clicks clear controller focus outlines.
- Furrow sends its app name and version to Silo and keeps the existing device ID.
- Adjusted the sidebar wordmark and softened oversized episode stills when displayed as small cards.
- Downloads and live Omega charts now open over Silo using its typography and colours. Downloads still works offline.
- Fixed the white frame around maximised windows.
- Added a dark Windows title bar with a fullscreen button. F11 restores the frame.
- Furrow retries once if WebView2 crashes during startup. A repeat crash
  offers a restart button instead of leaving a blank window.
- Extended the animated logo reveal and kept the reduced-motion option.
- Fixed clipped title navigation and kept the skip link visible only for Tab navigation.
- Fullscreen now shows an exit button on entry and at the top edge. F11
  restores the window within the desktop work area.
- Cancel download stops the queue and discards the partial transfer.
  Pause keeps the partial file for later.
- Restored the Silage-style black Home screen. Hover over a poster or focus it
  with the keyboard to see artwork, runtime and a summary. Episode previews
  use series artwork. Silo still controls the shelves and playback.
- The desktop sidebar expands on hover or keyboard focus.
- Removed the theme preview gallery. The new Turn logo appears in the Windows icon, title bar and sidebar. It animates from the first visible
  splash frame and stays still with Reduce motion enabled.
- Home and title pages share icon buttons with a consistent height.
- On recognised Silo title pages, the desktop layout gives the poster, plot
  and controls more room. Cast & Crew, Also in and More Like This now align
  with the full episode row on wide displays. Jump to sections from the
  toolbar. Silo still handles playback, ratings, audio and subtitles.
- Episode rows fit more complete cards on wide screens while keeping Silo’s
  inline season selector and missing or upcoming episodes in place.
  Season downloads skip entries marked unavailable.
- Silo’s sidebar, libraries, search, profile controls, Home rows and badges
  stay in place. Removed the duplicate drawer, Browse picker, spotlight,
  resume card, Cinema Mode and row editor. A compact toolbar provides
  Plan, Moments and Downloads.

### Native Silo features
- Use Silo’s profile settings to blur unwatched episode images and hide their
  descriptions. Furrow no longer covers cards with opaque placeholders or
  changes those settings. Existing Silo preferences remain in effect.
- Requests and Watch Party stay in Silo, including their permissions, forms
  and dialogs. The separate Omega request tracker and Studio voting screen
  from earlier development builds have been removed.
- Silo Web is the only streaming player. Its profile settings govern Next
  Up, separate HDR and SDR subtitle brightness, preferred or original audio
  and subtitle search on supported servers. Access Silo settings and
  subtitles through F2.
- Removed mpv, its playback overlay, output profiles, stream interception
  and the Vulkan fallback. Downloads use HTML video in WebView2. Some
  formats previously supported by mpv may need online playback.
- Next episode, Subtitles and the Omega speed test now recognise
  translated labels across Silo’s supported languages.

### Plan and Channels

- Tonight’s Pick filters films from loaded Home rows by mood, genre, runtime and watch status. Choose a title or let Furrow pick one.
- Plan brings together Tonight’s Pick, Finish by and Furrow Channels.
- Finish by suggests unfinished films or consecutive episodes that fit a
  deadline, accounting for saved progress. Set a local time or add 30, 60,
  90 or 120 minutes. An earlier time means tomorrow. See estimated end times
  and start the first item directly.
- Channels creates looping schedules from visible Home rows, grouped by media
  type and genre. The guide shows what’s on now, progress and the next title.
  Join in progress, let the schedule advance or change channels with Page Up,
  Page Down or a right stick click. Viewing can update Silo history.

### Desktop playback tools
- Retired Furrow Studio, its playlists, timelines, mixes, scene panel and
  viewing reports. Silo handles queues, credits and viewing history.
- Find saved moments and episode recaps under Plan. Pause to save a moment
  or set an intermission. Open cinema automation with F2.
- **Previously On** replays sections you actually watched from the last
  episode. Replays can change your Silo resume point.
- **Sleep timer** stops playback after 5 to 180 minutes. Optionally close
  Furrow when the timer ends. Open it with Ctrl+Shift+S or F2. The timer lasts for the current session.
- **Smart Intermission** shows time remaining and the revised finish time on
  pause. Set an optional automatic resume timer up to 120 minutes.
- **My Moments** (B on the keyboard) saves a timestamp and a frame where
  available. Add notes, revisit moments or delete them.
- **Cinema Automation** can enter fullscreen and dim a local WLED
  device during playback. Furrow attempts to restore its brightness on exit.

### Playback and offline viewing

- Open Downloads with Ctrl+D to save movies, episodes and supported seasons. Resume transfers and watch saved files without a server connection. Reopen Downloads online to sync pending progress.
- Episode downloads use both series and episode IDs and start at the saved Silo position. Transfers support files larger than 2 GiB.
- **What did they say?** replays 15 seconds with temporary subtitles and
  restores the prior setting when playback catches up. Press F6 or click the
  left stick, or use F2. Replay works without
  subtitles if no suitable track is available.
- **Smart Downloads** keeps up to three unwatched episodes per followed show.
  Open an episode, press Ctrl+D and follow from there. Furrow checks when
  Downloads opens, after local playback and periodically while signed in.
  Original-quality transfers can use metered data.
- The storage view shows usage, followed shows, transfer status and saved
  copies. Choose a limit of 5, 10, 20 (default), 50, 100 or 200 GiB per
  profile and device. Lowering it keeps existing files.
- Pause, resume or refresh Smart Downloads. Watched Smart copies are removed
  after sync and server confirmation. Keep converts a copy to a manual
  download. Stop following keeps existing copies.

### Omega routes

- Furrow keeps five recent results and can offer to resume the same title after switching. A different server address may require sign-in.
- Compare speeds runs the official Omega route test inside Furrow. See
  live Direct, CDN and CDN2 speed graphs, ping and the recommendation.
  You can cancel, retry or confirm a route switch.
- On detected Omega servers, choose Compare speeds in the sidebar or use the
  matching Connection row in Playback settings. Removed Omega Hub, Stream
  Monitor, Library Radar and show tracking.
- Review saved results and confirm route changes inside Furrow from F2 or
  Ctrl+Shift+R during playback.

### Performance, reliability and troubleshooting
- Downloads use 4 MiB blocks and decode them off the interface thread.
  Home also processes catalogue JSON in the background, skips unnecessary
  episode responses and reuses links on unchanged shelves.
- Furrow requests original artwork or the largest supported width for
  posters, backdrops, photos, logos and episode stills. Signed image links
  stay intact. High-resolution artwork can use more bandwidth and memory.
- Shared page observation batches updates by frame. Controller polling slows when disconnected or inactive.
- A failed WebView2 renderer reloads automatically. Furrow reports unexpected
  errors and logs browser failures, missing Silo controls, transfer speeds,
  navigation issues and playback failures. Taskbar permission errors are
  handled without interrupting playback.
- F2 → Troubleshooting includes Integration health, Open log folder and Copy
  diagnostics. Reports include versions, settings, recent logs, detected
  controls and crash report counts. Logs rotate at 1 MiB and redact signed
  links and tokens. Copied reports omit the server address.

### Development and release checks
- Added isolated Windows end-to-end coverage for WebView2, native controls,
  Moments, Omega, styling, playback, progress sync, downloads and recovery.
  Tests wait for page conditions. CI and release jobs keep logs and new crash
  dumps on failure. Kotlin tests run on Kotlin or Gradle changes or by hand.
- Added shared Silo integration definitions, translated labels, a weekly
  compatibility workflow and `scripts/check-silo-hooks.ps1 -UpdateLabels`.
- Added named builds with `-Folder`, separate `-Preview` output, consistent
  line endings and [architecture notes](docs/ARCHITECTURE.md).
- Release jobs verify the signed candidate on a clean runner and check both
  installer hashes before publishing and promoting the same build.

### Changes during the previews

- The early desktop design introduced the field-shaped F, labelled sidebar, large Home banner and cards with year, type or remaining time. The original title pages showed rating links, seasons, cast portraits and separate links for shows and episodes. The current interface uses Silo’s own navigation and title data with Furrow’s Turn mark and Noir styling.
- The standalone preview tried an unwatched spotlight, fullscreen Cinema Mode, trailers, a row editor, poster sizing and several colour palettes. The final layout uses Silo’s Home settings and a single optional desktop theme.
- The optional mpv player in 0.9.1 handled native progress, seeking, audio, subtitles, markers, HDR, hardware decoding, refresh matching and receiver output. The switch to Silo Web retired those native controls and their display and audio profiles. See [the Windows guide](docs/WINDOWS.md) for playback requirements.

[Earlier Silage history](https://github.com/evman/silage/blob/main/CHANGELOG.md) · [0.9.0 and 0.9.1 preview notes](https://github.com/Nimloft/Furrow/blob/ae844cb9e5a228896fa5d76fb97209d71f08a4e3/CHANGELOG.md)
