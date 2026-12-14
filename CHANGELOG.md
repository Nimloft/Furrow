# Changelog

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
