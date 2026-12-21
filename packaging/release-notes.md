## Furrow @VERSION@ for Windows

Furrow 1.1 brings more reliable 4K streaming, a frameless mini player and scheduled offline downloads to Windows.

[Download Furrow-Setup.exe](https://github.com/Nimloft/Furrow/releases/download/v@VERSION@/Furrow-Setup.exe) for Windows 10 or 11 x64 with the [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/). Run the installer for your Windows account. SmartScreen may warn because the installer has no Authenticode signature.

### What's new

- Stream compatible 4K HEVC HDR titles without re-encoding the video. Silo may still convert audio. Press Ctrl+Shift+I for playback statistics.
- Press Ctrl+M for a frameless, always-on-top mini player. Press it again or use Esc to restore the window.
- Press F2 and search settings with Ctrl+F. Choose a theme and accent, remap shortcuts or enable tray controls and notifications.
- Queue films and seasons, schedule downloads and limit transfer speed. Queued and Smart Downloads pause on metered networks by default.
- Use Ctrl+D → Travel mode to check saved videos before leaving. Enable offline autoplay to continue through saved episodes.
- Press Ctrl+Shift+S during an episode to stop playback or close Furrow after one to five episodes.
- Library artwork now follows Silo’s image sizing and filtering. Settings text and controls fit better in small windows.

### Updating from 1.0.0

Start Furrow and choose **Install and restart** when the verified update is ready. You can also open **Settings → Furrow → Check for updates**. The update keeps your standalone profile and downloads.

### Upgrading from a preview

If you used 0.9.0, enter your server address and sign in again. The standalone profile leaves older settings and downloads on disk. Download titles again to watch them offline. The 0.9.1 standalone profile carries over.

Streaming now uses Silo Web throughout. The mpv option and Vulkan components have been removed. Offline playback requires WebView2 support for the file’s container and codecs.

[Full changelog](https://github.com/Nimloft/Furrow/blob/v@VERSION@/CHANGELOG.md) · [Windows guide](https://github.com/Nimloft/Furrow/blob/v@VERSION@/docs/WINDOWS.md)
