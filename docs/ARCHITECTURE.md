# How Furrow is put together

## The app users get: `app/src/siloDev`

Since 0.9.1, Furrow for Windows is a small C# WinForms shell
(`app/src/siloDev/*.cs`, built by `scripts/windows/build-silo-dev.ps1` with the
.NET Framework compiler). It hosts the connected server's own Silo web client in
WebView2 and adds Furrow on top:

- **Injected scripts and styles** (`Home.js`, `Controls.js`, `Studio.js`,
  `ThemeLab.js`, `Omega.js`, `Offline.js`, `Overlay.js`, `Furrow.css`) build the
  Furrow Home, Plan, Studio, themes, gamepad navigation and downloads on top of
  Silo's pages.
- **Native pieces** in C#: embedded mpv playback and its controls, Downloads
  storage, the gamepad, taskbar and media controls, signed updates and diagnostics.
- **Bridge.** Web messages and host objects are disabled. Scripts signal the shell
  with `window.open('#furrow-…')`. The shell reads results with `ExecuteScriptAsync`.
  Silo's session headers stay inside the page and are never handed to native code.

### Silo hooks

Everything Furrow relies on in Silo's markup (class names, routes, English labels)
is listed once in `app/src/siloDev/hooks.json`. Scripts look these up through
`window.frHooks` (`Hooks.js`) instead of hard-coding selectors. When you add a
feature that depends on Silo markup, add its hook there first.

- In the app: **F2 → Troubleshooting → Integration health** shows which hooks the
  current page provides and when each was last seen.
- Against a server: `./scripts/check-silo-hooks.ps1 -Server https://…` reads the
  server's public web client bundle and fails if a required marker is missing.
  The **Silo hook check** workflow runs it weekly when the `SILO_HOOK_CHECK_URL`
  repository variable is set.

`Hooks.js` also runs the one shared, frame-batched `MutationObserver`.
Scripts subscribe with `frHooks.observe(fn)` rather than each observing the
whole document.

### Diagnostics

The shell writes `Logs/furrow.log` (rotated at 1 MiB) in its profile folder. Signed
URLs and tokens are redacted before writing. **F2 → Troubleshooting → Copy
diagnostics** gathers versions, settings, hook health and the recent log for an
issue, with the server address removed.

## The Kotlin tree: `app/src/main`, `player`, `shared`

This is the Compose Desktop client that shipped as Furrow 0.9.0 (and before that
as Silage's Windows port). It no longer ships. It is kept because:

- it renders Furrow's branding. `assets/branding/generated/*`,
  `packaging/windows/furrow.ico` and `docs/media/splash.gif` come from
  `ui/FurrowLogo.kt`, `ui/LogoIcon.kt` and `splash/*`;
- CI tests it in its own workflow (`kotlin.yml`) whenever Kotlin or Gradle
  files change, so the renderers keep working.

The standalone build only reads the committed files. It never runs Gradle. To
change the logo or splash:

1. Edit `FurrowLogo.kt` / `LogoIcon.kt` / `splash/*` (and `assets/branding/headland.svg`,
   the mark used inside the web UI, to match).
2. Run `gradlew :app:runLogoRender -Pout=build/branding`. It writes `logo-1440.png`,
   `icon-*.png`, `furrow.ico` and `splash.gif`. Copy them over the committed files
   listed above.
3. Rebuild with `scripts/windows/build-silo-dev.ps1` and check the splash and icons.

Do not add new product features to the Kotlin tree. Whether to retire it
completely (and keep only the rendered assets) is an open decision.
