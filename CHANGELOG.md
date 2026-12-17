# Changelog

## 0.9.2 — 2026-12-17

- Spoiler Shield now covers the episode row on Silo title pages. It used to
  look for markup Silo never produces, so only Home cards were masked.
- Turning on Spoiler Shield also turns on Silo's own "Blur unwatched episode
  images" and "Hide unwatched episode descriptions" for your profile, so
  Silo's other apps and pages Furrow does not reach are covered too. Turning
  it off restores only the switches Furrow changed.
- Next episode, Subtitles, Trailers and the Omega speed test are recognised in
  every language Silo supports, not only English.
- If a WebView2 page renderer crashes, Furrow reloads the page instead of
  leaving a blank window. Browser failures, missing Silo hooks, download speed
  and previously silent errors are written to the log, and Copy diagnostics
  counts WebView2 crash reports.
- Home's bar is down to Browse, Plan, Cinema, Downloads and Customise. Plan
  holds Tonight's pick, Finish by and Channels. Studio now opens full screen
  with larger text.
- In Press Play, the tile beside the banner shows a daily Tonight's pick when
  Continue Watching already starts with the same title.
- Downloads move 4 MiB blocks and decode them off the interface thread, so
  large files transfer faster and the window stays responsive.
- F2 → Troubleshooting: Integration health shows which parts of Silo's web
  client Furrow found. Copy diagnostics gathers versions, settings and the
  recent log for an issue. Furrow now keeps a redacted log and reports
  unexpected errors instead of closing.
- Furrow's scripts share one page observer, and the gamepad is polled slowly
  until a controller connects.
- For contributors: `scripts/check-silo-hooks.ps1` (with `-UpdateLabels`), a
  weekly Silo hook check workflow, `build-silo-dev.ps1 -Folder` and
  docs/ARCHITECTURE.md. The Kotlin client's tests run only when Kotlin or
  Gradle files change.

## 0.9.1 — 2026-12-15

### Standalone Windows app

- Furrow now loads the connected server’s Silo interface in WebView2.
  Server UI updates appear without rebuilding Furrow. The new profile
  remembers the server and web sign-in. Ctrl+L changes servers.
- The animated Furrow logo covers startup while Silo loads. Returning
  users go straight to the saved server without the address form flashing.
- F2 opens Furrow tools for appearance, playback, downloads and keyboard.
  The Windows app runs in one window using the current Silo sign-in.
  It no longer bundles the native companion or needs a Java runtime.
- The new profile requires a first sign-in. Earlier settings and offline
  files stay on disk and are not imported.
- Restored automatic update checks on startup, background downloads and
  one-click installation with restart. F2 includes Check for updates.
  Furrow verifies the Ed25519 signature on the checksum list and checks
  the installer against it again immediately before running it.

### Home and discovery

- Added a Furrow home screen, navigation and a clickable Furrow logo.
  The featured banner requests 1920-pixel backdrops and only shows
  unwatched titles. It excludes Continue Watching across rows, including
  shows that also appear in the watchlist.
- Browse upcoming spotlight titles using poster previews. New navigation
  icons, section markers and a wider cinematic backdrop distinguish Home.
- Tonight’s Pick lists movies from loaded home rows. Filter by mood,
  genre, runtime and watch status, then open a movie or use Pick for me.
- Cinema Mode shows fullscreen artwork, keyboard navigation and access
  to trailers where Silo provides them.
- Customise lets you reorder and hide rows, choose a colour palette and
  change poster shape and size. Large posters now have room for captions.
- Updated the typography, icons, splash screen and branding. Removed gold
  hover outlines and fixed the black background behind the logo on hover.
  Choose Noir, Lagoon or Velvet from Customise or F2 to theme the shell,
  Silo interface, player controls, downloads and keyboard. F2 also restores
  the server appearance.

### Playback

- Silo's built-in player is now the default. WebView2 can use local GPU
  acceleration. The server controls hardware transcoding.
- Choose mpv in F2 for one title or set it as the preferred player.
  Furrow opens mpv in the same window using the existing playback session.
  Fixed stream detection for HTTP 201 responses, signed streams and
  in-page navigation. A badge explains browser fallback.
- Added auto-hiding playback controls, seeking, volume, embedded audio
  and subtitle menus, Skip Intro and Up Next. Silo supplies markers and
  episode navigation. More includes a switch to the web player.
- Synced native progress with Silo, accounting for different stream
  start times when Silo changes its browser playback plan.
- Added hardware decoding, HDR output, fullscreen refresh matching,
  display profiles, exclusive WASAPI output and fixed channel layouts.
  Receiver passthrough supports AC-3, E-AC-3, DTS, DTS-HD and TrueHD.
- Added Windows media controls and media keys. F3 opens Playback Inspector
  with delivery, decoder, display, audio, network and buffer details.
- Direct Play Guarantee asks before accepting converted or unverified
  playback. Adaptive buffering adjusts the cache target from 30 to 120
  seconds based on bitrate and stalls.

### Omega

- On Omega servers, Settings → Playback includes a route test beneath
  Silo’s speed test. Furrow reads the recommended Silo address, keeps
  five recent results and asks before switching routes.
- Ctrl+Shift+R opens route recovery. Furrow can offer to resume the same
  title after a switch. A different server address may require sign-in.

### Windows controls and downloads

- Open Downloads from navigation or Ctrl+D. Save movies, episodes and
  supported seasons, pause and resume transfers and play saved files
  offline. Reopen Downloads online to sync pending playback progress.
  Existing companion downloads stay in their previous location.
- Episode downloads now use both the series and episode IDs, start at
  the saved Silo position and handle files larger than 2 GiB.
- Gamepad navigation skips the hidden accessibility link. Tab still
  reveals it above the page, clear of the Furrow logo.
- Added gamepad navigation, playback shortcuts and an on-screen keyboard
  for server entry, sign-in, search and other text fields. Use F4 or
  select a field with A.
- Windows taskbar thumbnails now offer seek, play or pause and next
  episode controls. Taskbar progress follows Silo and mpv playback.

## 0.9.0 — 2026-12-14 (Furrow)

- First release of Furrow, which continues Silage's Windows version as its own
  project at github.com/minimalhandle/Furrow.
- On first start Furrow copies Silage's settings, sign-in and window layout, and
  moves its downloads, from `%APPDATA%\Silage` and `%LOCALAPPDATA%\Silage`. Silage
  is otherwise left as it is.
- Furrow installs as a separate app (`Furrow-Setup.exe`, its own uninstall entry)
  and updates from its own releases, signed with its own key.
- Linux packages, the KDE Dolby Vision helper and the Linux release pipeline are
  removed. Discord status is hidden until Furrow has its own Discord application.
- A new look: a new logo and app icon (a field in an F), a labelled sidebar with
  foldable Libraries, Discover and Your stuff sections, a bigger Home banner, and
  card captions that say a title's year and kind or how much is left.
- Title pages are rebuilt: a full-width backdrop, IMDb and TMDB ratings, an amber
  play button ("Start from Episode 1"), season posters, a row of episode cards
  (each opens its own page), and portrait cast cards. An episode's page links
  back to its show and season.
- On an episode's card, the show name opens the show and the episode line opens
  the episode.
- Text is set in Plus Jakarta Sans, the font of Silo's web client.

## Earlier versions

Furrow 0.9.0 includes everything in Silage 0.8.0 for Windows. For releases
before that, see [Silage's changelog](https://github.com/evman/silage/blob/main/CHANGELOG.md).
