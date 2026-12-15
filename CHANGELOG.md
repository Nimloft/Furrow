# Changelog

## Unreleased

### Windows dev build

- Furrow now loads the connected server’s Silo interface in WebView2.
  Server UI updates appear without rebuilding Furrow. The dev profile
  remembers the server and web sign-in. Ctrl+L changes servers.
- The animated Furrow logo covers startup while Silo loads. Returning
  users go straight to the saved server without the address form flashing.
- F2 opens Furrow tools for appearance, playback and the native companion.
  Downloads and other companion features still use a separate sign-in.
- Local builds replace `dist/Furrow-dev` after a successful build. Smoke
  tests use a temporary directory and leave the installed dev image alone.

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
  Furrow home and the Dusk theme can each be switched off.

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

### Native companion

- Added settings search, updated profile screens, expanded biographies
  and filmography filters, and refined title actions and card captions.
  Added tests for navigation, settings search and card metadata.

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
