# How Furrow is put together

## The app users get: `app/src/siloDev`

Since 0.9.1, Furrow for Windows is a small C# WinForms shell
(`app/src/siloDev/*.cs`, built by `scripts/windows/build-silo-dev.ps1` with the
.NET Framework compiler). It hosts the connected server's own Silo web client in
WebView2 and adds Furrow on top:

- **Injected scripts and styles** (`Home.js`, `Controls.js`, `Moments.js`,
  `Offline.js`, `Overlay.js`, `Furrow.css`) build the
  Plan, Moments, Noir styling, gamepad navigation and downloads on top of
  Silo's pages.
- **Native pieces** in C#: Downloads
  storage, the gamepad, taskbar and media controls, signed updates and diagnostics.
- **Bridge.** Web messages and host objects are disabled on Silo pages. A separate
  local WebView2 document plays downloads with HTML video and reports
  progress to the shell. Only that document has a download folder mapping. Scripts signal the shell
  with `window.open('#furrow-…')`. The shell reads results with `ExecuteScriptAsync`.
  Silo's session headers stay inside the page and are never handed to native code.

### Several addresses for one server

`Routes.cs` measures each included address in a hidden Silo page that uses the
sign-in saved for that address. `Routes.js` holds Silo's playback start request
while the whole watch page moves to the chosen address. Media URLs are never
rewritten and session headers never leave their page. Only the route and Silo's
history state travel, in a URL fragment. `homeServer` is set while playback is
away from the usual address, and `Home` always names the usual one. Use `Home`
for anything saved.

`Streaming.js` holds the start of an HDR title while `Displays.cs` turns on HDR,
then reloads the page so Silo measures the display again. No session exists yet.

Downloads can use another address too. The usual address registers the download
and records its status. A hidden page on the faster address fetches the file and
names the registration's device. Any failure continues from the partial file on
the usual address.

### Native Silo features

Use Silo’s existing navigation, permissions, dialogs and settings whenever
the server provides a feature. Apply the shared colour variables without
replacing Silo’s controls. Requests, Watch Party and spoiler preferences
belong to Silo. Keep party detection in Player.cs and Hooks.js consistent
so channels and Moments never take over a recognised party route.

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

This tree contains the former Compose Desktop client. Its historical branding
and splash renderer are retained for reference. The standalone Windows app
uses the Turn mark and builds without Gradle.

1. Edit `assets/branding/turn.svg` and match the native `TurnMark` curves in
   `app/src/siloDev/Furrow.cs`. The startup animation uses the same curves.
2. Run `scripts/windows/render-turn.ps1` to refresh the PNGs in
   `assets/branding/generated` and the multi-size `packaging/windows/furrow.ico`.
3. Rebuild with `scripts/windows/build-silo-dev.ps1` and check the splash and icons.

Do not add new product features to the Kotlin tree. Whether to retire it
completely (and keep only the rendered assets) is an open decision.
