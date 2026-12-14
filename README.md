<p align="center">
  <img src="docs/media/splash.gif" alt="Furrow startup animation" width="720">
</p>

<h1 align="center">Furrow</h1>

<p align="center">
  A fullscreen, couch-friendly desktop app for your <a href="https://siloserver.org">Silo</a> media server.<br>
  For Windows. Free and open source.
</p>

<p align="center">
  <a href="https://github.com/minimalhandle/furrow/releases/latest/download/Furrow-Setup.exe"><b>Download for Windows</b></a>
  &nbsp;·&nbsp;
  <a href="CHANGELOG.md">What's new</a>
</p>

## Why Furrow

- **Full quality, no transcoding.** Your files play as they are, through mpv with hardware decoding.
- **Made for the couch.** Everything works with a remote or arrow keys, Enter and Esc.
- **Everything you use in Silo.** Libraries, collections, watchlist, ratings, profiles, requests, notifications, subtitles, Up next, Skip Intro and Watch Party.
- **Watch offline.** Download titles, episodes or whole seasons, where your server allows it.
- **Updates itself.** New versions are signature-checked and installed with one click.

## Install

### Windows

[Download **Furrow-Setup.exe**](https://github.com/minimalhandle/furrow/releases/latest/download/Furrow-Setup.exe) and run it. Furrow installs in seconds without administrator access and adds itself to the Start menu and desktop. Windows 10 and 11 (x64).

### Fullscreen or a window

Furrow is made for fullscreen, and that's the best experience: it's what HDR
needs, and what the remote-style controls are designed around.

To use it in a window instead, press **F11** at any time (or **F** while a video plays) to switch
between fullscreen and a window. To choose how Furrow opens, go to **Settings → Interface → Window**
and pick **Normal window** or **Fullscreen**.

> **Coming from Silage?** Install Furrow-Setup.exe. On first start Furrow copies your Silage settings and sign-in and moves your downloads across, so you can carry on where you were. Uninstall Silage whenever you like.

## Updates

When a new version is ready, **Update ready** appears in the sidebar, never during playback. Select it to install and restart. You can turn automatic updates off under **Settings → About**.

## Discord status

Furrow can show what you're watching on your Discord profile, with a progress bar, while the
Discord app is open on the same computer. It's off until you turn it on in
**Settings → Playback → Discord status**, since your Discord friends can see it. Trailers never
show. **Cover art on Discord** adds the title's poster; Discord loads it from your server, so it
needs a server reachable from the internet over HTTPS, and Discord sees your server's address.

## Controls

| Key | Browsing | Playing |
|---|---|---|
| Arrows | Move around | Skip 10 s, or move between controls |
| Enter | Open | Show controls / press the focused control |
| Space | — | Play / pause |
| Esc / Backspace | Back; on the home page, Esc asks to quit | Close a menu, then leave the player |
| I | — | Playback info (C copies it to the clipboard) |
| D | — | Dolby Vision off / on, to compare it with HDR10 |
| F11 | Fullscreen / window | Fullscreen / window (F too) |
| Ctrl + / − / 0 | Interface size | — |
| Ctrl Q | Quit Furrow | Quit Furrow |

Media keys work too, and on Windows the system's media overlay shows what's playing with its buttons. The taskbar thumbnail has play controls, and the icon shows the position.

On a text box, a controller's A opens an on-screen keyboard.

**Game controllers** work on the pages and in the player, with Xbox and PlayStation pads:

| Button | Browsing | Playing |
|---|---|---|
| D-pad / left stick | Move around | Skip 10 s, or move between controls |
| A / Cross | Open | Press the focused control |
| B / Circle | Back | Close a menu, then leave the player |
| X / Square, Menu / Options | — | Play / pause |
| Y / Triangle | Search | Next subtitle track |
| Bumpers | — | Skip 10 s |
| Triggers | — | Volume |
| View / Create | — | Playback info |

## Help

- **Something not working?** [Open an issue](https://github.com/minimalhandle/furrow/issues) and attach the logs from the folder shown in **Settings → About**.
- **Windows details:** [docs/WINDOWS.md](docs/WINDOWS.md)
- **Building or contributing:** [CONTRIBUTING.md](CONTRIBUTING.md)

## Credits

Furrow is a fork of [Silage](https://github.com/evman/silage), the Silo desktop client by
evman. Furrow continues the Windows version, which minimalhandle wrote as Silage's Windows
port, as its own project. Silage's development history is in its repository; see
[NOTICE](NOTICE) for copyright.

## License

Furrow is free software under the [GNU AGPL v3.0 or later](LICENSE), like Silage before it. Its `shared` module comes from Silo's open-source [Android client](https://github.com/Silo-Server), also AGPL-3.0.

Furrow is an unofficial client, not affiliated with or endorsed by the Silo project. *Silo* and the Silo logo are trademarks of Silo Media L.L.C.
