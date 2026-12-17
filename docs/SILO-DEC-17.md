# Silo Dec 17 compatibility review

This review compares the supplied Silo Web release notes with Furrow 0.9.2
for Windows. Furrow streams through Silo Web. The checks
below used local WebView2 fixtures, not a signed-in Dec 17 server.

## Episode browsing

Furrow keeps Silo's inline season picker and episode order. Resizing the
episode track requires no additional catalogue requests. The test switched
seasons without navigating and left missing and upcoming cards disabled.
Season downloads exclude explicitly unavailable entries.

| WebView width in CSS pixels | Complete episode cards in the test |
| ---: | ---: |
| 1,240 | 4 |
| 1,440 | 5 |
| 1,920 | 7 |
| 2,544 | 9 |
| 3,440 | 12 |
| 3,840 | 14 |

Windows scaling and zoom affect the available width. The layout depends
on Silo supplying the inline picker and a recognised episode track.

## Playback in the revised build

The four player improvements use the connected server’s Silo Web client.
Furrow no longer replaces the media element, subtitle renderer or audio track
selection. Open F2 → Silo playback settings before streaming. During playback
F2 → Silo subtitles and search opens Silo’s own menu and invokes search where
recognised. No additional subtitle provider or language list is installed.

For a live server check, disable Next Up and watch an episode to completion.
Compare subtitle brightness on HDR and SDR material. Clear the preferred audio
language and play a multilingual title with a dubbed default. Check subtitle
search with a Serbian, Bosnian or Macedonian profile. These behaviours depend
on server version, available tracks and display support.

## What to keep in Silo

| Dec 17 changes | Furrow behaviour and remaining checks |
| --- | --- |
| Watch Party queue and synchronised start | Party routes stay in Silo Web. The local test verifies routing. Confirm the next episode starts together with two real clients. |
| Your Requests and Recently Requested | Furrow discovers Silo Home rows dynamically. Enable both in Silo and check ordering, visibility and links in Furrow Customise. |
| Profile pictures, imported Plex and Jellyfin ratings, poster counts | Use Silo's profile, import and badge settings. Check the count on an unstarted series in each Furrow caption mode. |
| Transcode seeking, intro and anime markers | Silo owns the stream plan and markers. Check seeking on a slow encode and check the resulting playback position across intro and credits boundaries. |
| Home speed, missing media, corrected matches | Check that a removed episode disappears from Continue Watching and that a corrected match replaces artwork and season data in an already open session. |
| Jellyfin client sign-in, library speed and image subtitle transcoding | These are server or Jellyfin client changes. Furrow uses Silo's own web session. No separate Jellyfin sign-in flow is needed. |
| Mobile website fixes | Silo supplies these. Retest narrow Windows layouts if a server change affects navigation. |
