## Furrow @VERSION@ for Windows

Furrow’s first stable release brings your Silo library to Windows. Browse with a keyboard or gamepad, plan an evening around the time you have and take episodes offline.

[Download Furrow-Setup.exe](https://github.com/minimalhandle/Furrow/releases/download/v@VERSION@/Furrow-Setup.exe) for Windows 10 or 11 x64 with the [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/). Run the installer for your Windows account. SmartScreen may warn because the installer has no Authenticode signature.

### What's new

- Browse Silo’s Home rows in Noir. Focus a card for a preview, jump between sections on title pages and use the Back arrow or Alt+Left to return.
- Open Plan for Tonight’s Pick, Finish by and looping Furrow Channels. Join a programme in progress or switch with Page Up and Page Down.
- Watch in Silo Web with your audio, subtitle, Next Up and spoiler preferences. Requests and Watch Party follow your server permissions.
- Press F6 to replay 15 seconds with temporary subtitles, B to save a moment or Ctrl+Shift+S for the sleep timer. Plan also holds episode recaps.
- Pause for intermission controls. F2 opens cinema automation, optional WLED dimming, appearance options and troubleshooting.
- Press Ctrl+D to save films, episodes and supported seasons. Smart Downloads keeps up to three unwatched episodes per followed show within a storage limit.
- Compare live route speeds and latency on Omega servers. Confirm a switch or review previous results before changing routes.
- Use Windows media controls, gamepad navigation and the F4 on-screen keyboard. Furrow reports its name and version to Silo.
- Open Settings → Furrow for the version, updates and release notes. Furrow checks at startup and verifies the signed checksums and installer before you restart.

### Upgrading from a preview

If you used 0.9.0, enter your server address and sign in again. The standalone profile leaves older settings and downloads on disk. Download titles again to watch them offline. The 0.9.1 standalone profile carries over.

Streaming now uses Silo Web throughout. The mpv option and Vulkan components have been removed. Offline playback requires WebView2 support for the file’s container and codecs.

[Full changelog](https://github.com/minimalhandle/Furrow/blob/v@VERSION@/CHANGELOG.md) · [Windows guide](https://github.com/minimalhandle/Furrow/blob/v@VERSION@/docs/WINDOWS.md)
