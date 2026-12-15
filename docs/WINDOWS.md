# Furrow for Windows x64

[Download Furrow-Setup.exe](https://github.com/minimalhandle/Furrow/releases/latest/download/Furrow-Setup.exe) for Windows 10 or 11 x64. Furrow installs for your Windows account. Windows may display a SmartScreen warning because the EXE has no Authenticode signature.

### Upgrading from 0.9.0

Enter your Silo address and sign in once in the new interface. Furrow uses a new profile. Older settings and offline files stay on disk and aren't imported. Download titles again to use them in this version. The app needs the [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/).

### What's new

- Furrow now loads your server's Silo interface and adds a custom home screen, three colour themes, Tonight’s Pick and Cinema Mode.
- Silo is the default player. Choose mpv from F2 for hardware decoding, HDR, audio passthrough and display controls. F3 opens Playback Inspector.
- Download movies, episodes and supported seasons with Ctrl+D. Open Downloads after reconnecting to sync offline progress.
- Use a gamepad, the F4 on-screen keyboard and Windows taskbar controls in the main window. Omega users can compare routes in Playback settings.
- Furrow checks for updates at launch, downloads them in the background and verifies the signed checksums. Choose **Install and restart** when ready or open **F2 → Check for updates**.

[Full changelog](https://github.com/minimalhandle/Furrow/blob/v0.9.1/CHANGELOG.md)

## Local data

Furrow installs under %LOCALAPPDATA%\Programs\Furrow. The standalone
profile, WebView2 session, downloads and update cache are under
%LOCALAPPDATA%\Furrow\Standalone. Removing all Furrow data during
uninstall also removes older Furrow profiles and their downloads.

[Player, keyboard, gamepad and build details](../app/src/siloDev/README.md)

## Previous versions

[Windows guide for 0.9.0](https://github.com/minimalhandle/Furrow/blob/v0.9.0/docs/WINDOWS.md)

## Playback dependencies

mpv development archive (generic x86_64, not x86_64-v3):
https://github.com/shinchiro/mpv-winbuild-cmake/releases/download/20261016/mpv-dev-x86_64-20261016-git-a2cd83c56d.7z
SHA256: 0142058a8d20930f1c086d0c16a593f9e27a8b3fe9d1f4bb3b2ee4a2d5ec994b
`libmpv-2.dll` SHA256: 0fc3d4a64453fc65b801a687cede8196899788a81a4cd082a9ea477fc418b10f
Build scripts: https://github.com/shinchiro/mpv-winbuild-cmake
mpv source: https://github.com/mpv-player/mpv/tree/a2cd83c56d

mpv's GPL license and copyright notice are shipped beside `furrow.exe`.

Vulkan loader fallback (x64), with its runtime license included:
https://sdk.lunarg.com/sdk/download/1.4.341.0/windows/VulkanRT-X64-1.4.341.0-Components.zip
Archive SHA256: 20571dcc8292b80a47d68bbbfa4094d87044041f50f4e2e1f326a01e3732b226
`vulkan-1.dll` SHA256: 98bc6e33b384f83e8cc36174ce1ba81357611d0cbe03462e1ca58d0663034039
