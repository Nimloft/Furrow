## Furrow @VERSION@ for Windows

Furrow 1.2 can switch address when playback keeps buffering, can turn on Windows HDR for HDR titles, and has a new offline player.

[Download Furrow-Setup.exe](https://github.com/Nimloft/Furrow/releases/download/v@VERSION@/Furrow-Setup.exe) for Windows 10 or 11 x64 with the [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/). Run the installer for your Windows account. SmartScreen may warn because the installer has no Authenticode signature.

### What's new

- If your server has several addresses, Furrow can try each one when a stream keeps buffering, then 1080p, then a lower bitrate. Turn it on under F2 → Servers. Sign in to each address once first.
- Turn on Windows HDR automatically for HDR titles, use Night sound for clearer speech and pick the screen for fullscreen under F2 → Playback.
- Downloads include text subtitles, Skip intro and credits, playback speed and timeline previews.
- Choose which version to download, move the download folder and keep using the queue while files transfer. Interrupted downloads recover properly.
- Get a notification when a show has a new episode, and add it to the queue automatically.
- Control Furrow from a phone on the same Wi-Fi, see your viewing stats and back up your settings under F2 → Desktop.
- Plan and Channels now use films from your whole library. Home artwork is sharp as soon as you select a title.
- 4K HDR titles above 80 Mbps or 24 frames a second now play in 4K on PCs that support them, and progress bars show how much you have watched.
- Starting Furrow again shows the window that is already open.

### Updating from 1.1.0 or 1.0.0

Start Furrow and choose **Install and restart** when the verified update is ready. You can also open **Settings → Furrow → Check for updates**. The update keeps your sign-in, settings and downloads.

### Upgrading from a preview

If you used 0.9.0, enter your server address and sign in again. The standalone profile leaves older settings and downloads on disk. Download titles again to watch them offline. The 0.9.1 standalone profile carries over.

Streaming now uses Silo Web throughout. The mpv option and Vulkan components have been removed. Offline playback requires WebView2 support for the file’s container and codecs.

[Full changelog](https://github.com/Nimloft/Furrow/blob/v@VERSION@/CHANGELOG.md) · [Windows guide](https://github.com/Nimloft/Furrow/blob/v@VERSION@/docs/WINDOWS.md)
