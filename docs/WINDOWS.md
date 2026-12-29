# Furrow for Windows x64

[Download Furrow-Setup.exe](https://github.com/Nimloft/Furrow/releases/latest/download/Furrow-Setup.exe) for Windows 10 or 11 x64. Furrow installs for your Windows account. Windows may display a SmartScreen warning because the EXE has no Authenticode signature.

### Upgrading from 0.9.0

Enter your Silo address and sign in once in the new interface. Furrow uses a new profile. Older settings and offline files stay on disk and aren't imported. Download titles again to use them in this version. The app needs the [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/).

### Connecting a development build

Open **dist/Furrow-dev/Furrow-Silo-Dev.exe**. Press **Ctrl+L** to enter
your Silo address, including the protocol and any base path, then connect
and sign in inside Furrow. If Home already shows your library, the
development build is connected. The development and installed builds
have separate Windows profiles. Credentials do not belong in the repository.

### Switch when playback keeps buffering

If one Silo server has several addresses, such as direct and CDN:

1. Connect to each address once, sign in and choose the same profile. Finish on the address you want to use normally.
2. Open **F2 → Servers**, turn on **Switch when playback keeps buffering** and include the others.

If a stream keeps buffering, Furrow changes one thing at a time and continues from the same position:

1. The next address. On Omega that is Direct, CDN, then CDN 2. Other servers follow the order you included them.
2. 1080p, if the title is playing in 4K.
3. A 1080p transcode at 6 Mbps, then 3 Mbps.

A short message says what changed. Furrow stays on whatever works for the rest of the title. The next title starts at normal quality, and addresses that buffered are left alone for 30 minutes. If nothing is left, Silo can lower the quality further. An address must answer before Furrow moves to it, and nothing changes while your connection is down or while a title downloads.

Silo decides which qualities a title offers, so a server without transcoding only changes address. A quality you choose in Silo’s player is never changed. To return to full quality, choose one there or reopen the title.

Furrow does not test speeds by itself. It checks once that each address reaches the same server and profile. **Test speeds now** uses Silo’s own speed test, up to 20 MB for each address, and is not available on metered connections. Results appear on the same page as each address finishes. Silo allows only a few tests in ten minutes. If one cannot run, the page says why and the address stays available for buffering. An address you have not signed in to takes about 25 seconds to report that. For the next 12 hours titles open on another address when it is at least 20% faster in a way playback can use. An Omega comparison from the last day counts too.

After playback Furrow returns to your usual address, where downloads and moments are kept. The next episode stays on the address already playing. Watch Party, channels, recap replays and titles with an automatic Intermission timer stay as they are. **Ctrl+Shift+I** shows which address is playing.

Each address in **F2 → Servers** shows results from your speed tests and has three choices:

- **Choose automatically** uses it when needed.
- **Always play from here** uses that address whenever it works.
- **Avoid during busy hours** leaves it out between the hours you set, 18:00 to 23:00 at first.

**Download from the fastest address too** is on by default and needs a speed test. Your usual address still keeps the download list. If the faster address fails, the download continues from the usual one.

### Omega routes

On detected Omega servers choose **Menu → Compare speeds** or **Settings → Playback → Connection → Compare speeds** for live route speeds and ping. Use **Shift+F2 → Omega routes and recovery** or **Ctrl+Shift+R** during playback to review saved results. Choose **Select** and confirm to change routes. You may need to sign in again.

### 4K HDR playback

**F2 → Playback → Prefer segmented streaming for 4K HDR** is on by default. Reopen a title after changing it. Furrow checks WebView2 for HEVC Main 10 HDR10 and AAC support through Media Source Extensions. For recognised 2160p HEVC HDR versions on compatible Silo v3 servers, Furrow asks for HLS to avoid interrupted progressive byte-range requests. It tells Silo the highest limits WebView2 confirms, up to 160 Mbps and 60 frames a second. Turn the switch off to return to Silo’s default negotiation.

Open **… → Playback info** in Silo to see the actual video resolution, play method and codecs. Direct Streaming can preserve 4K video while Silo converts audio to AAC or maps Dolby Vision to its HDR10 base. Silo still applies server rules, quality settings and connection limits. On Auto it sends 4K only when your measured speed is about 25% above the file’s bitrate. Silo also remembers the version you last played, so choose the 4K version on the title page if a title resumes in 1080p. The switch leaves downloads and Watch Party playback alone.

### Playback tools

- Press **Ctrl+M** during streaming or offline playback for a resizable, always-on-top mini player. Drag the centre of the top edge to move it and the corners to resize it. **Esc** or **Ctrl+M** restores the previous window. Furrow remembers the mini player's size and location as long as it still fits on a connected screen.
- During an episode, open **Ctrl+Shift+S** and choose **Stop playback** or **Stop and close Furrow**, then one to five episodes. The current episode counts. In the final 30 seconds, **Keep watching** cancels the timer. Moving directly to another episode counts as finishing the previous one. Leaving the online player or closing Downloads during offline playback cancels the episode timer.
- Open **Plan** for saved moments and episode recaps. Press **B** to save a timestamp or pause for bookmarks and intermission controls. Moments and recap data stay in this device’s Silo browser storage for the current profile. Clearing site data removes them, so use **Export moments** to keep a backup file and **Import moments** to restore it. Previously On keeps one recap per show.
- **F2 → Playback → Cinema automation** controls fullscreen and optional WLED dimming. Furrow tries to restore brightness on exit.
- Press **F11** or move the pointer to the top edge and select **Exit fullscreen**.
- In Downloads, **Pause download** keeps the partial file. **Cancel download** discards it and stops the queue. Completed downloads stay on disk.

Press **F11** for frameless fullscreen. Move the pointer during playback to reveal the top controls for seeking, pausing and exiting. Outside playback, move it to the top edge.

Downloads cache a small poster when available. Partial files show download progress and saved videos show viewing progress.

### Desktop settings

Press **F2** to open settings. Use **Ctrl+F** to search across sections and edit matching controls. Clear the search to return to the selected page. Changes apply immediately unless an editor has a Save button. **Shift+F2** opens the quick tools menu.

- **Playback** controls mini mode, offline autoplay, the sleep timer and cinema automation. The mini player’s controls appear when you move the pointer and hide after two seconds. Turn on edge snapping or 16:9 resizing, or choose an opacity from 50 to 100 percent.
- **Desktop** lets you minimise to the Windows notification area while transfers continue. Double-click the tray icon or start Furrow again to restore the window, or right-click the icon for playback and exit. Closing the window still exits. Optional alerts cover transfers, verified updates and sleep timers. Windows notification settings can silence these alerts.
- **Desktop** also controls startup. Furrow remembers window placement. Turn on page restoration to reopen supported library and title pages. Playback restoration opens a Silo watch route and uses Silo’s saved position. Party links, query parameters and offline playback are excluded.
- **Appearance** offers Noir (OLED black), Slate, Light and Follow Windows, plus four accent colours and a custom RGB or hex picker. Apply saves the previewed colour. Compact density fits more rows in settings and Downloads. Reduce motion skips panel transitions. Choose the interface scale or turn off Furrow styling to return to Silo’s look.
- **Downloads** sets the daily queue window and speed limit. **Shortcuts** configures player keys and optional global controls. When enabled, Ctrl+Shift+F7 rewinds ten seconds, Ctrl+Shift+F8 toggles playback and Ctrl+Shift+F9 advances ten seconds.
- **Servers** lists up to twenty recently connected addresses. Selecting one opens that server. Forget removes an address from the list and keeps sign-in data. Use Silo’s sign-out control to end a session.
- **About** shows the version, update status, release notes and Nimloft links.

Press **Ctrl+Shift+I** during playback to toggle resolution, estimated media bitrate, dropped frames, available codec details, buffered time and connection information. Availability depends on the player and WebView2. Network estimates describe the browser connection. Use Compare speeds on Omega servers for a direct route test.

### Playback preferences

- **Mini player on app switch** shrinks playing video when you switch away and restores the window when you return. Paused playback stays in place. You can still open mini mode manually.
- **Autoplay downloaded episodes** plays the next saved episode in the same season. A missing or unavailable episode stops the queue. The sleep timer takes priority.
- **Shortcuts → Edit keyboard shortcuts** lets you change mini player, Downloads, sleep timer, dialogue replay, on-screen keyboard and fullscreen. Select a shortcut, press a new key combination and choose **Save**. Use **Restore defaults** and **Save** to reset. F2 always opens settings.

Both playback options start off. These settings apply to this Windows app profile.

### Download progress

On a title page press **Ctrl+D → Add to queue**, or use **Queue season** on an episode. The queue belongs to the current server, device and profile. Pause it to reorder waiting titles with **Move up** or remove them with **Unqueue**. The **Download current title** and **Download whole season** commands start immediately. A whole season goes to the front of the queue and ignores the schedule and metered network setting. If an episode fails, the rest continue and Furrow retries it.

You can play saved titles, add to the queue and reorder it while a title downloads. **Choose version** appears on title pages and lists the files Silo offers. Seasons and Smart Downloads use the quality set in **F2 → Downloads**.

### Offline player

- **Subtitles** saved with a title appear in the list at the top right. Press **C** to change them, or **Y** on a gamepad. Furrow saves up to 12 text tracks (SRT, WebVTT and ASS as plain text). Image subtitles such as PGS are not supported.
- **Skip intro**, **Skip recap** and **Skip credits** appear when Silo has the times. Press **S**, or **A** on a gamepad. When credits run to the end and autoplay is on, the button opens the next episode.
- **Options** sets subtitle size, position and timing, and Night sound. Press **G** to show subtitles earlier, **H** for later and **N** for Night sound.
- Point at the timeline to preview a scene. Lighter sections mark the intro and credits. Press **Space** to pause, the arrow keys to seek and change volume, **M** to mute and **F** for fullscreen.
- A title watched to at least 95% starts again from the beginning.
- **Speed** runs from 0.75× to 2× with natural pitch. Press **<** or **>**. Furrow remembers the speed and subtitle language.

Titles downloaded with an earlier version get subtitles and skip points the next time Downloads refreshes while signed in.

**F2 → Downloads → Season and Smart quality** applies to whole seasons and Smart Downloads. If a title has no file at that quality, Furrow takes the next lower one, or the closest higher one if there is none. If Silo does not list resolutions, it takes Silo’s first file.

### Download folder

**F2 → Downloads → Change download folder** moves saved files to a “Furrow Downloads” folder in the location you choose. Pause transfers and stop offline playback first. Furrow copies to another drive before deleting the originals, and you can stop the move at any time. Network paths are not supported. Drives formatted as FAT32 cannot hold files over 4 GB. Keep an external drive connected while you use Downloads.

Queued starts follow local time. Equal start and end hours mean all day. An overnight window can run from 22:00 to 06:00. Furrow must be open and signed in. A transfer already running can finish after the window closes. Failed items retry after 30 and 60 seconds, then wait for a manual retry. Smart Downloads carries on with your other shows if one cannot be checked. The speed setting limits average file transfer speed, including immediate and Smart downloads. A change applies from that moment.

Open **Ctrl+D** to see saved manual and Smart downloads, partial files and free disk space. Two or more episodes of a show are grouped together. **Remove watched** deletes titles you have watched to at least 95% after their progress syncs. During a transfer Furrow shows average speed since the last start or resume. When the file size is known it also shows percentage and estimated time remaining for the current file.

### Before travelling

Open **Ctrl+D → Travel mode** to check each saved video. Furrow compares file sizes and asks WebView2 to load the first frame without changing playback progress. This check can catch missing files and unsupported formats. It cannot verify every frame or audio track. Resume incomplete downloads and test audio before leaving.

**Ctrl+D → Smart Downloads → Metered networks** controls automatic transfers for the current profile. Furrow pauses by default if Windows reports a metered connection, roaming, a data limit or unknown cost. Smart Downloads retries on its next refresh. Manual downloads, streaming and progress sync can still use data.

### Desktop controls in 1.2.0

- Use Silo’s sidebar, search, Home rows and profile settings. The Noir toolbar adds Moments, Plan and Downloads.
- Press **Ctrl+Shift+S** or use **F2 → Playback → Sleep timer**. Choose a duration and whether to close Furrow after playback stops.
- Use **Shift+F2 → Restore Silo appearance** to disable Noir.
- On supported title pages, use the top bar to jump to sections like Cast & Crew. On small screens the shortcuts collapse to keep the player controls accessible.
- Open **Plan** for Tonight’s Pick, Finish by (plan around a deadline) and Channels. They use films from your library as well as your Home rows. In Channels, join a programme already in progress and use Page Up or Page Down to surf.
- Press F6 to replay 15 seconds with temporary subtitles. Follow a show from an episode in Ctrl+D to keep three unwatched episodes offline within your Smart Downloads limit.
- Open **Shift+F2 → Silo playback settings** before playback. On supporting servers, Silo handles Next Up, separate HDR and SDR subtitle brightness, and original audio when no preference is set. Use Silo’s profile settings for preferred languages.
- During playback, **Shift+F2 → Silo subtitles and search** opens the Silo controls. Select search in the subtitle menu if it does not open automatically.
- Offline playback requires a WebView2-supported container and codecs. For incompatible files, reconnect and play through Silo.
- Download movies, episodes and supported seasons with Ctrl+D. Offline progress syncs in the background within about a minute of reconnecting.
- Use Silo’s profile settings for unwatched episode images and descriptions. Open Silo’s own Requests and Watch Party from Menu where available. Furrow leaves recognised party routes in Silo’s player.
- If something looks wrong, **Shift+F2 → Troubleshooting** shows Integration health and copies redacted diagnostics for an issue report.
- Use a gamepad, the F4 on-screen keyboard and Windows taskbar controls in the main window. Omega users can compare routes in Playback settings.
- Furrow checks for updates at launch and once a day, downloads them in the background and verifies the signed checksums. Choose **Install and restart** when ready or open **F2 → About → Check for updates**.

[Full changelog](https://github.com/Nimloft/Furrow/blob/v1.2.0/CHANGELOG.md)

### Picture, sound and screens

These options are in **F2 → Playback**.

- **Turn on Windows HDR for HDR titles** works on a screen that Windows lists as HDR capable. The screen can go black for a moment. HDR stays on between episodes and turns off about five seconds after you leave the player. If HDR was already on, Furrow leaves it on. If Windows does not turn it off, Furrow tries again every 30 seconds while open. After a crash Furrow turns HDR off the next time it starts.
- **Night sound** lifts speech and softens loud scenes, in stereo. Some streams come from a host that does not let Furrow process the sound. They play normally and the title bar says so. Furrow tries again with the next title.
- The Windows volume mixer lists Furrow by name and icon a few seconds after sound starts. Apps that list sound by program file still show msedgewebview2.exe.
- **Fullscreen on** picks a screen. If it is not connected, Furrow uses the screen it is on.

### Phone remote

Open **F2 → Desktop → Phone remote** and scan the code with your phone. Both devices need the same Wi-Fi. If Windows asks, allow Furrow on private networks.

The remote is off until you open it. It stops when you choose **Turn off** or close Furrow, and each start has a new code. Scan again if the PC changes network. **Next** opens the next episode, or moves ten seconds forward when there is none. Anyone with the code can press the remote's buttons, so share it only with people you trust. Requests are signed with the code, which is never sent over the network. The connection is not encrypted, so the title and position could be read by someone else on the same network. The remote cannot open files, settings or your Silo session.

### New episode alerts

Open an episode, press **Ctrl+D** and choose **Tell me about new episodes**. Furrow checks once an hour while it is open and you are not watching. In **Smart Downloads** you can stop alerts or turn on **Download new episodes**.

### Viewing stats

**F2 → Desktop → Viewing stats** counts time spent playing in Furrow, online and offline. The numbers start with this version and stay on this PC. Turn off **Keep viewing stats on this PC** to stop, or choose **Delete these stats**.

### Backup and test report

**F2 → Desktop → Save a backup** writes settings, shortcuts, server addresses and the open profile’s moments to one readable file. It has no sign-ins or downloads. **Restore a backup** replaces the settings and adds the saved servers and moments. This PC’s window position and download folder stay the same. Open your Silo profile first to include moments.

**Copy a test report** copies versions, address speeds, download counts and recent log lines, with server addresses and sign-in details removed. Read it before you share it.

## Local data

Furrow installs under %LOCALAPPDATA%\Programs\Furrow. The standalone
profile, WebView2 session, downloads and update cache are under
%LOCALAPPDATA%\Furrow\Standalone. Removing all Furrow data during
uninstall also removes older Furrow profiles and their downloads. It does
not remove a download folder you chose yourself.

[Player, keyboard, gamepad and build details](../app/src/siloDev/README.md)

## Previous versions

[Windows guide for 0.9.0](https://github.com/Nimloft/Furrow/blob/f00e812a50c9162c20cbaffc6f765c59997194a2/docs/WINDOWS.md)
