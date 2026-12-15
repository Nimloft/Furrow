package dev.furrow.app.settings

import androidx.compose.foundation.background
import dev.furrow.app.input.textEntry
import androidx.compose.material.icons.filled.Close
import androidx.compose.material.icons.outlined.Search
import androidx.compose.foundation.interaction.collectIsFocusedAsState
import androidx.compose.foundation.border
import androidx.compose.ui.input.pointer.PointerIcon
import androidx.compose.ui.input.pointer.pointerHoverIcon
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.clickable
import androidx.compose.foundation.hoverable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.KeyboardArrowDown
import androidx.compose.material.icons.filled.KeyboardArrowUp
import androidx.compose.material.icons.outlined.Visibility
import androidx.compose.material.icons.outlined.VisibilityOff
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import dev.furrow.app.BuildInfo
import dev.furrow.app.XdgPaths
import dev.furrow.app.browse.Pill
import dev.furrow.app.shell.SidebarEntries
import dev.furrow.app.shell.icon
import dev.furrow.app.ui.Furrow
import dev.furrow.app.ui.UiPrefs
import dev.furrow.app.playback.SubtitleColor
import dev.furrow.app.playback.SubtitleStyle
import dev.furrow.app.playback.UpNextCountdownSeconds
import org.siloserver.silo.model.settings.SubtitleBackgroundStylePreset
import org.siloserver.silo.model.settings.SubtitlePositionPreset
import org.siloserver.silo.model.settings.pointSize
import dev.furrow.app.ui.isActive
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import dev.furrow.app.update.InstallType
import dev.furrow.app.update.UpdateState
import dev.furrow.app.update.Updater
import dev.furrow.app.update.openInBrowser
import org.koin.core.Koin
import org.siloserver.silo.model.personal.UserLibrary
import org.siloserver.silo.network.ApiResult
import org.siloserver.silo.network.TokenManager
import org.siloserver.silo.repository.AuthRepository
import org.siloserver.silo.repository.PersonalDataRepository

/** The groups the sections are listed under, as on Silo's other desktop apps. */
internal enum class SectionGroup(val heading: String) { Playback("Playback"), Appearance("Appearance"), Account("Account"), App("App") }

/** A settings page: its name in the list, the line under its title, and the group it's listed in. */
internal enum class Section(val label: String, val description: String, val group: SectionGroup, val keywords: String) {
    Playback("Playback", "What happens before, during and after a video, on this PC.", SectionGroup.Playback,
        "next episode autoplay up next watched movies watchlist intros recaps credits skip audio language audio output sound device speakers exclusive audio wasapi preferred version discord status cover art"),
    Video("Video", "Streaming quality, bitrate and HDR for this PC.", SectionGroup.Playback,
        "streaming quality resolution 4k 1080p maximum bitrate buffering transcode convert hdr dolby vision hardware decoding kwin"),
    Subtitles("Subtitles", "Which subtitles new videos start with, and how they look.", SectionGroup.Playback,
        "subtitles captions appearance size background text color position default subtitles forced subtitle language"),
    Interface("Interface", "How big Furrow is, how it opens, and what the sidebar shows.", SectionGroup.Appearance,
        "size zoom scale text window fullscreen theme music sidebar libraries order"),
    HomeScreen("Home screen", "The rows on Home, and their order, for this profile.", SectionGroup.Appearance,
        "home rows order rename continue watching new episodes first"),
    Posters("Posters", "How posters look and what's written under them.", SectionGroup.Appearance,
        "poster size titles under posters captions shortcut buttons badges quality ratings year"),
    TitlePages("Title pages", "What a title's page shows, and what it keeps hidden.", SectionGroup.Appearance,
        "spoilers spoiler images spoiler descriptions blur age guidance rating"),
    Account("Account", "Your profile and the server you're signed in to.", SectionGroup.Account,
        "profile switch profile manage profiles server switch server sign out"),
    Devices("Devices", "Everywhere your account is signed in.", SectionGroup.Account,
        "devices sessions signed in sign out"),
    About("About", "Furrow's version, updates and licences.", SectionGroup.App,
        "version updates automatic updates logs server licences"),
}

/** The sections a settings search finds: every word typed must appear in a section's name, line or settings. */
internal fun matchingSections(query: String): List<Section> {
    val words = query.lowercase().split(Regex("\\s+")).filter { it.isNotBlank() }
    if (words.isEmpty()) return Section.entries
    return Section.entries.filter { s -> val text = "${s.label} ${s.description} ${s.keywords}".lowercase(); words.all { it in text } }
}

/** Settings: sections on the left, the chosen section's rows on the right. */
@Composable
fun SettingsScreen(koin: Koin, onSwitchProfile: () -> Unit, onSwitchServer: () -> Unit, onSignedOut: () -> Unit, onManageProfiles: () -> Unit = {}) {
    var section by remember { mutableStateOf(Section.Playback) }
    var query by remember { mutableStateOf("") }
    val shown = remember(query) { matchingSections(query) }
    val first = remember { FocusRequester() }
    LaunchedEffect(Unit) { runCatching { first.requestFocus() } }
    Row(Modifier.fillMaxSize().padding(start = 64.dp, top = 56.dp, end = 64.dp)) {
        Column(Modifier.width(280.dp).verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(2.dp)) {
            Text("Settings", color = Furrow.Text, fontSize = 40.sp, fontWeight = FontWeight.Bold, modifier = Modifier.padding(start = 16.dp, bottom = 20.dp))
            SettingsSearch(query) { query = it; matchingSections(it).firstOrNull()?.let { s -> if (section !in matchingSections(it)) section = s } }
            if (shown.isEmpty()) Text("No settings match", color = Furrow.Text3, fontSize = 15.sp, modifier = Modifier.padding(start = 16.dp, top = 18.dp))
            SectionGroup.entries.filter { g -> shown.any { it.group == g } }.forEach { group ->
                Text(group.heading.uppercase(), color = Furrow.Text3, fontSize = 12.sp, fontWeight = FontWeight.SemiBold, letterSpacing = 2.sp,
                    modifier = Modifier.padding(start = 16.dp, top = 22.dp, bottom = 8.dp))
                shown.filter { it.group == group }.forEach { s ->
                    SectionEntry(s.label, s == section, if (s == Section.entries.first()) Modifier.focusRequester(first) else Modifier) { section = s }
                }
            }
        }
        // A hairline between the list and the page, as Furrow's sidebar has.
        Box(Modifier.padding(horizontal = 40.dp).width(1.dp).fillMaxHeight().background(Color.White.copy(alpha = 0.08f)))
        Column(Modifier.weight(1f).widthIn(max = 1100.dp)) {
            Text(section.label, color = Furrow.Text, fontSize = 40.sp, fontWeight = FontWeight.Bold)
            Text(section.description, color = Furrow.Text3, fontSize = 16.sp, modifier = Modifier.padding(top = 6.dp, bottom = 8.dp))
            Box(Modifier.weight(1f)) { when (section) {
                Section.Interface -> InterfaceSection(koin)
                Section.HomeScreen -> HomeRowsSection(koin)
                Section.Posters -> PostersSection(koin)
                Section.TitlePages -> TitlePagesSection(koin)
                Section.Playback -> PlaybackSection(koin)
                Section.Video -> VideoSection(koin)
                Section.Subtitles -> SubtitlesSection(koin)
                Section.Account -> AccountSection(koin, onSwitchProfile, onManageProfiles, onSwitchServer, onSignedOut)
                Section.Devices -> DevicesSection(koin)
                Section.About -> AboutSection(koin)
            } }
        }
    }
}

/** The box over the section list: typing narrows the list to the sections with matching settings. */
@Composable
private fun SettingsSearch(query: String, onChange: (String) -> Unit) {
    val interaction = remember { MutableInteractionSource() }
    val focused by interaction.collectIsFocusedAsState()
    val shape = RoundedCornerShape(10.dp)
    Row(
        Modifier.fillMaxWidth().height(44.dp).clip(shape).background(Color.White.copy(alpha = 0.06f))
            .border(1.dp, if (focused) Furrow.Amber else Color.White.copy(alpha = 0.10f), shape).padding(horizontal = 12.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Icon(Icons.Outlined.Search, null, tint = Furrow.Text3, modifier = Modifier.size(20.dp))
        Spacer(Modifier.width(10.dp))
        Box(Modifier.weight(1f)) {
            if (query.isEmpty()) Text("Search settings", color = Furrow.Text3, fontSize = 15.sp)
            androidx.compose.foundation.text.BasicTextField(
                query, onValueChange = onChange, singleLine = true, interactionSource = interaction,
                textStyle = androidx.compose.ui.text.TextStyle(color = Color.White, fontSize = 15.sp),
                cursorBrush = androidx.compose.ui.graphics.SolidColor(Furrow.Amber),
                modifier = Modifier.fillMaxWidth().textEntry(query, onChange, "Search settings"),
            )
        }
        if (query.isNotEmpty()) Icon(Icons.Filled.Close, "Clear", tint = Furrow.Text2,
            modifier = Modifier.size(20.dp).clip(CircleShape).pointerHoverIcon(PointerIcon.Hand).clickable { onChange("") })
    }
}

@Composable
private fun SectionEntry(label: String, selected: Boolean, modifier: Modifier, onClick: () -> Unit) {
    val interaction = remember { MutableInteractionSource() }
    val active = interaction.isActive()
    // Like the sidebar's entries: a soft fill and an amber bar on the page shown; white when pointed at or focused.
    Box(
        modifier.fillMaxWidth().height(44.dp).clip(RoundedCornerShape(10.dp))
            .background(if (active) Color.White else if (selected) Color.White.copy(alpha = 0.08f) else Color.Transparent)
            .hoverable(interaction).pointerHoverIcon(PointerIcon.Hand).clickable(interaction, indication = null, onClick = onClick).padding(horizontal = 16.dp),
        contentAlignment = Alignment.CenterStart,
    ) {
        if (selected && !active) Box(Modifier.offset(x = (-12).dp).width(3.dp).height(20.dp).clip(CircleShape).background(Furrow.Amber))
        Text(label, color = if (active) Color.Black else if (selected) Furrow.Amber else Furrow.Text2, fontSize = 17.sp, fontWeight = if (selected) FontWeight.SemiBold else FontWeight.Normal)
    }
}

@Composable
internal fun Heading(text: String, sub: String? = null) {
    // Each setting starts below a hairline, its name over a muted line saying what it does.
    Box(Modifier.padding(top = 28.dp, bottom = 22.dp).fillMaxWidth().height(1.dp).background(Color.White.copy(alpha = 0.07f)))
    Text(text, color = Furrow.Text, fontSize = 19.sp, fontWeight = FontWeight.SemiBold)
    sub?.let { Text(it, color = Furrow.Text3, fontSize = 15.sp, lineHeight = 22.sp, modifier = Modifier.padding(top = 4.dp).widthIn(max = 820.dp)) }
    Spacer(Modifier.height(14.dp))
}

@Composable
private fun IconButton(icon: ImageVector, description: String, enabled: Boolean = true, onClick: () -> Unit) {
    val interaction = remember { MutableInteractionSource() }
    val active = interaction.isActive()
    Box(
        Modifier.size(52.dp).clip(CircleShape).background(if (active) Color.White else Color.White.copy(alpha = if (enabled) 0.10f else 0.04f))
            .hoverable(interaction).clickable(interaction, indication = null) { if (enabled) onClick() },
        contentAlignment = Alignment.Center,
    ) { Icon(icon, description, tint = if (active) Color.Black else if (enabled) Color.White else Furrow.Text3, modifier = Modifier.size(28.dp)) }
}

@Composable
private fun InterfaceSection(koin: Koin) {
    val prefs = remember { koin.get<UiPrefs>() }
    val version by prefs.changes.collectAsState()
    var server by remember { mutableStateOf(emptyList<UserLibrary>()) }
    LaunchedEffect(Unit) {
        val personal = koin.get<PersonalDataRepository>()
        (personal.listUserLibraries() as? ApiResult.Success)?.let { server = personal.withoutHidden(it.data) }
    }
    val all = remember(server, version) { SidebarEntries.libraries(server, prefs.sidebar) }
    val size = remember(version) { prefs.interfaceSize }
    Column(Modifier.verticalScroll(rememberScrollState())) {
        Heading("Size", "How big text and posters are. Ctrl + and Ctrl − change it anywhere; Ctrl 0 goes back to Medium.")
        Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
            dev.furrow.app.ui.InterfaceSize.entries.forEach { s -> Pill(s.label, selected = size == s) { prefs.interfaceSize = s } }
        }
        if (!System.getProperty("os.name").startsWith("Windows")) {
            Spacer(Modifier.height(40.dp))
            val windowed = remember(version) { prefs.linuxWindowed }
            Heading("Window", "How Furrow opens. F11 (or F and the fullscreen button while playing) switches between a window and fullscreen at any time. " +
                "In a window, HDR video opens in its own window; Dolby Vision needs fullscreen.")
            Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
                Pill("Normal window", selected = windowed) { prefs.linuxWindowed = true }
                Pill("Fullscreen", selected = !windowed) { prefs.linuxWindowed = false }
            }
        }
        if (System.getProperty("os.name").startsWith("Windows")) {
            Spacer(Modifier.height(40.dp))
            val windowed = remember(version) { prefs.windowsWindowed }
            Heading("Window", "How Furrow opens. F11 (or the player's fullscreen button) switches to borderless fullscreen and back at any time. Takes effect the next time you open Furrow.")
            Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
                Pill("Normal window", selected = windowed) { prefs.windowsWindowed = true }
                Pill("Fullscreen", selected = !windowed) { prefs.windowsWindowed = false }
            }
        }
        Spacer(Modifier.height(40.dp))
        val themeMusic = remember(version) { prefs.themeMusic }
        val themeLoop = remember(version) { prefs.themeMusicLoop }
        Heading("Theme music", "Play a title's theme music softly on its page, when your server has one. It fades out when you leave the page or start watching.")
        Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
            Pill("On", selected = themeMusic) { prefs.themeMusic = true }
            Pill("Off", selected = !themeMusic) { prefs.themeMusic = false }
        }
        if (themeMusic) {
            Spacer(Modifier.height(14.dp))
            Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
                Pill("Play once", selected = !themeLoop) { prefs.themeMusicLoop = false }
                Pill("Loop", selected = themeLoop) { prefs.themeMusicLoop = true }
            }
        }
        Spacer(Modifier.height(40.dp))
        Heading("Sidebar", "Choose which libraries appear in the sidebar, and their order.")
        SidebarEditorList(all) { prefs.sidebar = it }
    }
}

/** Each library with show/hide and move up/down. */
@Composable
fun SidebarEditorList(all: List<dev.furrow.app.shell.SidebarLibrary>, onChange: (List<dev.furrow.app.ui.SidebarLibraryPref>) -> Unit) {
    Column {
        // Keyed by library so focus follows the library when it moves.
        all.forEachIndexed { i, lib -> key(lib.id) {
            Row(
                Modifier.widthIn(max = 900.dp).fillMaxWidth().padding(vertical = 6.dp).clip(RoundedCornerShape(16.dp))
                    .background(Color.White.copy(alpha = 0.05f)).padding(horizontal = 24.dp, vertical = 12.dp),
                verticalAlignment = Alignment.CenterVertically,
            ) {
                Icon(lib.kind.icon(), null, tint = if (lib.visible) Furrow.Text else Furrow.Text3, modifier = Modifier.size(28.dp))
                Text(lib.name, color = if (lib.visible) Furrow.Text else Furrow.Text3, fontSize = 21.sp, modifier = Modifier.padding(start = 20.dp).weight(1f))
                IconButton(if (lib.visible) Icons.Outlined.Visibility else Icons.Outlined.VisibilityOff, if (lib.visible) "Hide" else "Show") {
                    onChange(SidebarEditor.toggle(all, lib.id))
                }
                Spacer(Modifier.width(12.dp))
                IconButton(Icons.Filled.KeyboardArrowUp, "Move up", enabled = i > 0) { onChange(SidebarEditor.move(all, lib.id, -1)) }
                Spacer(Modifier.width(12.dp))
                IconButton(Icons.Filled.KeyboardArrowDown, "Move down", enabled = i < all.lastIndex) { onChange(SidebarEditor.move(all, lib.id, +1)) }
            }
        } }
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun VideoSection(koin: Koin) {
    val prefs = remember { koin.get<UiPrefs>() }
    val version by prefs.changes.collectAsState()
    val mode = remember(version) { prefs.hdrMode }
    val experimentalDv = remember(version) { prefs.experimentalDolbyVision }
    val dvHardware = remember { System.getProperty("os.name").startsWith("Linux") && dev.furrow.app.playback.DvHardware.supported() }
    // The patched KWin signals Dolby Vision on any GPU for a verified monitor.
    val kwinDv = remember { System.getProperty("os.name").startsWith("Linux") && dev.furrow.app.playback.kwinDvLease && dev.furrow.app.playback.DvHardware.verifiedMonitorConnected() }
    val quality = remember(version) { prefs.quality }
    val scope = rememberCoroutineScope()
    Column(Modifier.verticalScroll(rememberScrollState())) {
        Heading("Streaming quality", "Auto plays the original file whenever this PC can, and only asks the server to convert when it must. " +
            "Pick a resolution to always watch at that size or lower (the server converts anything bigger). The player's Quality button changes it for one video.")
        FlowRow(horizontalArrangement = Arrangement.spacedBy(14.dp), verticalArrangement = Arrangement.spacedBy(14.dp)) {
            dev.furrow.app.playback.QualityPrefs.Preferences.forEach { (wire, label) ->
                Pill(label, selected = quality.preference == wire) { prefs.quality = quality.copy(preference = wire) }
            }
        }
        Spacer(Modifier.height(40.dp))
        Heading("Maximum bitrate", "The most the server may send. A file above it is converted to fit, so set this below your connection's speed if videos stop to buffer.")
        FlowRow(horizontalArrangement = Arrangement.spacedBy(14.dp), verticalArrangement = Arrangement.spacedBy(14.dp)) {
            dev.furrow.app.playback.QualityPrefs.Limits.forEach { (kbps, label) ->
                Pill(label, selected = quality.maxBitrateKbps == kbps) { prefs.quality = quality.copy(maxBitrateKbps = kbps) }
            }
        }
        Spacer(Modifier.height(40.dp))
        var buffering by remember { mutableStateOf(dev.furrow.app.playback.hud.BufferingMode.of(prefs.bufferingMode)) }
        Heading("Switch to 1080p when 4K buffers", "If a 4K video keeps stopping to buffer and your server has a 1080p version of it, play that version from the same moment. Nothing is converted, and the player offers Back to 4K.")
        Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
            dev.furrow.app.playback.hud.BufferingMode.entries.forEach { mode ->
                Pill(mode.label, selected = buffering == mode) { buffering = mode; prefs.bufferingMode = mode.wire }
            }
        }
        Spacer(Modifier.height(40.dp))
        Heading("HDR", "Auto plays HDR natively when HDR is turned on for the monitor Furrow is on.")
        Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
            Pill("Auto", selected = mode == "auto") { prefs.hdrMode = "auto" }
            Pill("Always", selected = mode == "on") { prefs.hdrMode = "on" }
            Pill("Never", selected = mode == "off") { prefs.hdrMode = "off" }
        }
        Spacer(Modifier.height(40.dp))
        if (System.getProperty("os.name").startsWith("Linux")) {
            val hardwareDecoding = remember(version) { prefs.linuxHardwareDecoding }
            Heading("Hardware video decoding", "If video has green or distorted colors, choose Off and reopen the video. Software decoding uses more CPU.")
            Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
                Pill("On", selected = hardwareDecoding) { prefs.linuxHardwareDecoding = true }
                Pill("Off", selected = !hardwareDecoding) { prefs.linuxHardwareDecoding = false }
            }
            Spacer(Modifier.height(40.dp))
            Heading("Dolby Vision hardware report", "Help bring Dolby Vision to your GPU and monitor: opens a GitHub issue with their model and capability details (never serial numbers) for you to review and send.")
            Pill("Send hardware report", selected = false) {
                scope.launch(Dispatchers.IO) {
                    val report = dev.furrow.app.playback.DvReport.build(furrowVersion = dev.furrow.app.BuildInfo.VERSION)
                    runCatching { dev.furrow.app.update.openInBrowser(dev.furrow.app.playback.DvReport.issueUrl(report)) }
                }
            }
            Spacer(Modifier.height(40.dp))
        }
        if (System.getProperty("os.name").startsWith("Linux")) KwinDolbyVision(scope)
        // Only where the helper can work (or to turn an earlier choice off).
        if (dvHardware || kwinDv || experimentalDv) {
            Heading("Experimental Dolby Vision", if (kwinDv)
                "Your monitor supports Dolby Vision through Furrow's KDE compositor update, on this GPU over DisplayPort or HDMI. No password needed. Restart Furrow after changing this setting. Full Dolby color accuracy is not verified."
                else "Your Intel Arc A380 and ASUS PG32UCDM support experimental Dolby Vision over DisplayPort. Authorizes only the bundled helper at startup. Restart Furrow after changing this setting. Full Dolby color accuracy is not verified.")
            Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
                Pill("Disabled", selected = !experimentalDv) { prefs.experimentalDolbyVision = false }
                Pill("Enabled", selected = experimentalDv) { prefs.experimentalDolbyVision = true }
            }
            Spacer(Modifier.height(40.dp))
        }
    }
}

/**
 * Installing (or removing) KDE's KWin with Furrow's Dolby Vision patch, where a verified
 * monitor is connected on Arch or Fedora; the helper does the work behind the password prompt.
 */
@Composable
private fun KwinDolbyVision(scope: kotlinx.coroutines.CoroutineScope) {
    var status by remember { mutableStateOf<dev.furrow.app.playback.KwinDvStatus?>(null) }
    var loaded by remember { mutableStateOf(false) }
    var busy by remember { mutableStateOf(false) }
    var message by remember { mutableStateOf<String?>(null) }
    val lease = remember { dev.furrow.app.playback.kwinDvLease }
    LaunchedEffect(Unit) {
        status = kotlinx.coroutines.withContext(Dispatchers.IO) { dev.furrow.app.playback.KwinDvInstall.status() }
        loaded = true
    }
    if (!loaded) return
    val state = dev.furrow.app.playback.kwinDvState(status, lease)
    if (state == dev.furrow.app.playback.KwinDvState.Hidden) return
    fun run(enable: Boolean) {
        busy = true
        message = if (enable) "Installing… your package manager is working, this can take a minute." else "Restoring the standard KWin…"
        scope.launch(Dispatchers.IO) {
            val result = dev.furrow.app.playback.KwinDvInstall.apply(enable)
            message = when (result) {
                is dev.furrow.app.playback.KwinDvResult.Done -> result.message
                dev.furrow.app.playback.KwinDvResult.Cancelled -> null
                is dev.furrow.app.playback.KwinDvResult.Failed -> result.message
            }
            status = dev.furrow.app.playback.KwinDvInstall.status()
            busy = false
        }
    }
    val text = when (state) {
        dev.furrow.app.playback.KwinDvState.CanEnable -> "Your monitor can show Dolby Vision on this GPU, over DisplayPort or HDMI, with a version of KDE's KWin " +
            "that has Furrow's small patch. Furrow installs it from its own repository (your password is needed) and it stays current with your normal system updates. " +
            "Log out and back in afterwards, then turn on Experimental Dolby Vision below."
        dev.furrow.app.playback.KwinDvState.On -> "On: KWin with Furrow's patch is running and stays current with your system updates."
        dev.furrow.app.playback.KwinDvState.OnWithoutUpdates -> "On, from a KWin installed by hand. Add Furrow's repository so it stays current with your system updates."
        dev.furrow.app.playback.KwinDvState.NeedsRelogin -> "Installed. Log out and back in to start using it."
        dev.furrow.app.playback.KwinDvState.Waiting -> "KDE updated KWin before Furrow's Dolby Vision build of it was ready. " +
            "Playback uses normal HDR until it arrives with a normal system update, usually within a few hours."
        dev.furrow.app.playback.KwinDvState.Hidden -> ""
    }
    Heading("Dolby Vision through KDE", text)
    // Without the packaged helper (the portable build) there's nothing to install or remove with.
    if (status != null) Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
        when (state) {
            dev.furrow.app.playback.KwinDvState.CanEnable -> Pill("Install Dolby Vision KWin", selected = false) { if (!busy) run(enable = true) }
            dev.furrow.app.playback.KwinDvState.OnWithoutUpdates -> {
                Pill("Keep it updated", selected = false) { if (!busy) run(enable = true) }
                Pill("Restore standard KWin", selected = false) { if (!busy) run(enable = false) }
            }
            else -> Pill("Restore standard KWin", selected = false) { if (!busy) run(enable = false) }
        }
    }
    message?.let {
        Spacer(Modifier.height(14.dp))
        Text(it, color = Color.White.copy(alpha = 0.75f), fontSize = 16.sp)
    }
    Spacer(Modifier.height(40.dp))
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun PlaybackSection(koin: Koin) {
    val prefs = remember { koin.get<UiPrefs>() }
    val version by prefs.changes.collectAsState()
    val autoplay = remember(version) { prefs.autoplayNext }
    val skipIntro = remember(version) { prefs.autoSkipIntro }
    val skipRecap = remember(version) { prefs.autoSkipRecap }
    val skipCredits = remember(version) { prefs.autoSkipCredits }
    val languages = remember(version) { prefs.languages }
    val device = remember(version) { prefs.audioDevice }
    val exclusiveAudio = remember(version) { prefs.exclusiveAudio }
    val preferredVersion = remember(version) { prefs.preferredVersion }
    var devices by remember { mutableStateOf<List<dev.furrow.app.playback.AudioDevice>?>(null) }
    LaunchedEffect(Unit) { devices = kotlinx.coroutines.withContext(kotlinx.coroutines.Dispatchers.IO) { dev.furrow.app.playback.AudioDevices.list() } }
    Column(Modifier.verticalScroll(rememberScrollState())) {
        Heading("Next episode", "When an episode ends, play the next one after a $UpNextCountdownSeconds-second countdown.")
        Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
            Pill("Automatically", selected = autoplay) { prefs.autoplayNext = true }
            Pill("Ask me", selected = !autoplay) { prefs.autoplayNext = false }
        }
        Spacer(Modifier.height(40.dp))
        val removeWatched = remember(version) { prefs.removeWatchedMovies }
        Heading("Watched movies", "Take a movie off your watchlist once you've watched it or marked it watched. Shows stay on it for their next episodes.")
        Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
            Pill("Remove from watchlist", selected = removeWatched) { prefs.removeWatchedMovies = true }
            Pill("Keep on watchlist", selected = !removeWatched) { prefs.removeWatchedMovies = false }
        }
        Spacer(Modifier.height(40.dp))
        Heading("Intros", "Skip intros by themselves when the server knows where they are.")
        Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
            Pill("Skip automatically", selected = skipIntro) { prefs.autoSkipIntro = true }
            Pill("Show a Skip button", selected = !skipIntro) { prefs.autoSkipIntro = false }
        }
        Spacer(Modifier.height(40.dp))
        Heading("Recaps", "Skip \"Previously on…\" recaps by themselves when the server knows where they are.")
        Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
            Pill("Skip automatically", selected = skipRecap) { prefs.autoSkipRecap = true }
            Pill("Show a Skip button", selected = !skipRecap) { prefs.autoSkipRecap = false }
        }
        Spacer(Modifier.height(40.dp))
        Heading("Credits", "When the credits start, go straight to the next episode (or past the credits of a film).")
        Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
            Pill("Skip automatically", selected = skipCredits) { prefs.autoSkipCredits = true }
            Pill("Show a button", selected = !skipCredits) { prefs.autoSkipCredits = false }
        }
        Spacer(Modifier.height(40.dp))
        Heading("Audio language", "The audio track new videos start with, when the file has one in that language. The Audio menu in the player still switches.")
        FlowRow(horizontalArrangement = Arrangement.spacedBy(14.dp), verticalArrangement = Arrangement.spacedBy(14.dp)) {
            Pill("Server default", selected = languages.audio == null) { prefs.languages = languages.copy(audio = null) }
            dev.furrow.app.playback.SettingsLanguages.forEach { code ->
                Pill(dev.furrow.app.playback.languageName(code), selected = languages.audio == code) { prefs.languages = languages.copy(audio = code) }
            }
        }
        Spacer(Modifier.height(40.dp))
        Heading("Audio output", "Where Furrow plays sound. Applies from the next video.")
        FlowRow(horizontalArrangement = Arrangement.spacedBy(14.dp), verticalArrangement = Arrangement.spacedBy(14.dp)) {
            Pill("System default", selected = device == null) { prefs.audioDevice = null }
            devices?.forEach { d -> Pill(d.description, selected = device == d.name) { prefs.audioDevice = d.name } }
            // A chosen device that isn't connected now: shown so it can be changed back.
            if (device != null && devices != null && devices!!.none { it.name == device }) {
                Pill("Saved device (not connected)", selected = true) { prefs.audioDevice = null }
            }
        }
        if (devices == null) Text("Looking for sound devices…", color = Furrow.Text3, fontSize = 17.sp, modifier = Modifier.padding(top = 10.dp))
        if (System.getProperty("os.name").startsWith("Windows")) {
            Spacer(Modifier.height(40.dp))
            Heading("Exclusive audio", "Furrow takes the sound device for itself during playback, so audio isn't mixed or resampled by Windows. Other apps are silent while a video plays. Applies from the next video.")
            Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
                Pill("Off", selected = !exclusiveAudio) { prefs.exclusiveAudio = false }
                Pill("On", selected = exclusiveAudio) { prefs.exclusiveAudio = true }
            }
        }
        Spacer(Modifier.height(40.dp))
        Heading("Preferred version", "When a title has several copies (4K and 1080p, say) and you haven't picked one with the version button.")
        Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
            Pill("Best quality", selected = preferredVersion != "last") { prefs.preferredVersion = "best" }
            Pill("Last played", selected = preferredVersion == "last") { prefs.preferredVersion = "last" }
        }
        if (dev.furrow.app.desktop.DiscordClientId.isNotBlank()) {
            val discord = remember(version) { prefs.discordPresence }
            Spacer(Modifier.height(40.dp))
            Heading("Discord status", "Show what you're watching on your Discord profile while the Discord app is open on this computer. Your Discord friends can see it. Applies from the next video.")
            Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
                Pill("Off", selected = !discord) { prefs.discordPresence = false }
                Pill("On", selected = discord) { prefs.discordPresence = true }
            }
            if (discord) {
                val coverArt = remember(version) { prefs.discordCoverArt }
                Spacer(Modifier.height(24.dp))
                Heading("Cover art on Discord", "Show the title's poster beside your status. Discord loads it from your server's picture address, so that address is shared with Discord. Needs a server reachable from the internet over HTTPS.")
                Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
                    Pill("Off", selected = !coverArt) { prefs.discordCoverArt = false }
                    Pill("On", selected = coverArt) { prefs.discordCoverArt = true }
                }
            }
        }
        Spacer(Modifier.height(48.dp))
    }
}

@Composable
private fun SubtitlesSection(koin: Koin) {
    val prefs = remember { koin.get<UiPrefs>() }
    val version by prefs.changes.collectAsState()
    val style = remember(version) { prefs.subtitleStyle }
    val languages = remember(version) { prefs.languages }
    Column(Modifier.verticalScroll(rememberScrollState())) {
        DefaultSubtitles(languages) { prefs.languages = it }
        Spacer(Modifier.height(40.dp))
        Heading("Appearance", "How subtitles look on this PC. Changes apply from the next video you play; in the player, Subtitle look changes them as you watch.")
        SubtitlePreview(style)
        Spacer(Modifier.height(32.dp))
        Heading("Size")
        Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
            SubtitleStyle.sizeLabels.forEach { (size, label) -> Pill(label, selected = style.size == size) { prefs.subtitleStyle = style.copy(size = size) } }
        }
        Spacer(Modifier.height(32.dp))
        Heading("Background")
        Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
            SubtitleStyle.backgroundLabels.forEach { (bg, label) -> Pill(label, selected = style.background == bg) { prefs.subtitleStyle = style.copy(background = bg) } }
        }
        Spacer(Modifier.height(32.dp))
        Heading("Text color")
        Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
            SubtitleColor.entries.forEach { c -> Pill(c.label, selected = style.color == c) { prefs.subtitleStyle = style.copy(color = c) } }
        }
        Spacer(Modifier.height(32.dp))
        Heading("Position")
        Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
            SubtitleStyle.positionLabels.forEach { (pos, label) -> Pill(label, selected = style.position == pos) { prefs.subtitleStyle = style.copy(position = pos) } }
        }
        Spacer(Modifier.height(32.dp))
        Pill("Reset to default") { prefs.subtitleStyle = SubtitleStyle() }
        Spacer(Modifier.height(48.dp))
    }
}

/** Which subtitles new videos start with, and in what language. */
@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun DefaultSubtitles(languages: dev.furrow.app.playback.LanguagePrefs, onChange: (dev.furrow.app.playback.LanguagePrefs) -> Unit) {
    val modes = dev.furrow.app.playback.SubtitleModes
    Heading("Default subtitles", "What new videos start with. Server default follows your Silo profile; the Subtitles menu in the player still switches.")
    Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
        Pill("Server default", selected = languages.subtitleMode == null) { onChange(languages.copy(subtitleMode = null)) }
        Pill("Off", selected = languages.subtitleMode == modes.Off) { onChange(languages.copy(subtitleMode = modes.Off)) }
        Pill("On", selected = languages.subtitleMode == modes.On) { onChange(languages.copy(subtitleMode = modes.On)) }
        Pill("Forced only", selected = languages.subtitleMode == modes.Forced) { onChange(languages.copy(subtitleMode = modes.Forced)) }
    }
    if (languages.subtitleMode == modes.On || languages.subtitleMode == modes.Forced) {
        Spacer(Modifier.height(32.dp))
        Heading("Subtitle language")
        FlowRow(horizontalArrangement = Arrangement.spacedBy(14.dp), verticalArrangement = Arrangement.spacedBy(14.dp)) {
            Pill("Same as audio", selected = languages.subtitle == null) { onChange(languages.copy(subtitle = null)) }
            dev.furrow.app.playback.SettingsLanguages.forEach { code ->
                Pill(dev.furrow.app.playback.languageName(code), selected = languages.subtitle == code) { onChange(languages.copy(subtitle = code)) }
            }
        }
    }
}

/** A 16:9 frame with a sample line drawn roughly as mpv will draw it. */
@Composable
private fun SubtitlePreview(style: SubtitleStyle) {
    val textColor = Color(java.lang.Long.parseLong("FF" + style.color.rgb.removePrefix("#"), 16))
    val fontSize = (style.size.pointSize * 0.42).sp
    val shadow = when (style.background) {
        SubtitleBackgroundStylePreset.Shadow -> androidx.compose.ui.graphics.Shadow(Color.Black.copy(alpha = 0.85f), androidx.compose.ui.geometry.Offset(3f, 3f), 4f)
        SubtitleBackgroundStylePreset.Outline -> androidx.compose.ui.graphics.Shadow(Color.Black, androidx.compose.ui.geometry.Offset.Zero, 6f)
        else -> null
    }
    val align = when (style.position) {
        SubtitlePositionPreset.Top -> Alignment.TopCenter
        else -> Alignment.BottomCenter
    }
    val bottomPad = if (style.position == SubtitlePositionPreset.LowerThird) 64.dp else 18.dp
    Box(
        Modifier.widthIn(max = 640.dp).fillMaxWidth().aspectRatio(16f / 9f).clip(RoundedCornerShape(16.dp))
            .background(androidx.compose.ui.graphics.Brush.verticalGradient(listOf(Color(0xFF3A4B5C), Color(0xFF1B2229), Color(0xFF0B0E11)))),
    ) {
        Text(
            "The quick brown fox jumps over the lazy dog.",
            color = textColor, fontSize = fontSize, fontWeight = FontWeight.Medium,
            style = androidx.compose.ui.text.TextStyle(shadow = shadow),
            modifier = Modifier.align(align).padding(top = 18.dp, bottom = bottomPad, start = 24.dp, end = 24.dp)
                .then(if (style.background == SubtitleBackgroundStylePreset.Box) Modifier.background(Color.Black.copy(alpha = 0.75f)).padding(horizontal = 8.dp, vertical = 2.dp) else Modifier),
        )
    }
}

@Composable
private fun AccountSection(koin: Koin, onSwitchProfile: () -> Unit, onManageProfiles: () -> Unit, onSwitchServer: () -> Unit, onSignedOut: () -> Unit) {
    val scope = rememberCoroutineScope()
    val rememberedSettings = remember { koin.get<dev.furrow.app.signin.RememberSignInSettings>() }
    var remembered by remember { mutableStateOf(rememberedSettings.enabled) }
    var saveError by remember { mutableStateOf<String?>(null) }
    Column(verticalArrangement = Arrangement.spacedBy(16.dp)) {
        Heading("Account")
        dev.furrow.app.signin.RememberSignInControl(remembered) { next ->
            if (rememberedSettings.setEnabled(next)) { remembered = next; saveError = null }
            else saveError = dev.furrow.app.signin.signInStorageError()
        }
        saveError?.let { Text(it, color = Furrow.Error, fontSize = 18.sp) }
        Pill("Switch profile", onClick = onSwitchProfile)
        Pill("Manage profiles", onClick = onManageProfiles)
        Pill("Switch server", onClick = onSwitchServer)
        Pill("Sign out") { scope.launch {
            if (signOutAccount(
                logout = { koin.get<AuthRepository>().logout() },
                hasSession = { koin.get<org.siloserver.silo.network.TokenManager>().getRefreshToken() != null },
            )) onSignedOut()
            else saveError = "Sign-out could not clear saved sign-in. Check access to the Furrow data folder and try again."
        } }
    }
}

@Composable
internal fun AboutSection(koin: Koin) {
    var server by remember { mutableStateOf("") }
    LaunchedEffect(Unit) { server = runCatching { koin.get<TokenManager>().getServerUrl() }.getOrDefault("") }
    // Resolved off the UI thread: finding out how Furrow was installed runs commands.
    val updates by produceState<Pair<InstallType, Updater>?>(null) {
        value = withContext(Dispatchers.IO) { runCatching { koin.getOrNull<InstallType>()?.let { it to koin.get<Updater>() } }.getOrNull() }
    }
    val scope = rememberCoroutineScope()
    Column(Modifier.verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(14.dp)) {
        Heading("About")
        Row { Text("Version", color = Furrow.Text2, fontSize = 20.sp, modifier = Modifier.width(200.dp)); Text("${BuildInfo.NAME} ${BuildInfo.VERSION}", color = Furrow.Text, fontSize = 20.sp) }
        Row { Text("Server", color = Furrow.Text2, fontSize = 20.sp, modifier = Modifier.width(200.dp)); Text(server, color = Furrow.Text, fontSize = 20.sp) }
        Row { Text("Logs", color = Furrow.Text2, fontSize = 20.sp, modifier = Modifier.width(200.dp)); Text(XdgPaths.state.toString(), color = Furrow.Text, fontSize = 20.sp) }
        if (System.getProperty("os.name").startsWith("Linux")) {
            val inKeyring = remember { runCatching { koin.get<org.siloserver.silo.platform.SecureStore>().inKeyring }.getOrDefault(false) }
            Row {
                Text("Sign-in saved in", color = Furrow.Text2, fontSize = 20.sp, modifier = Modifier.width(200.dp))
                Text(if (inKeyring) "Your desktop keyring (KDE Wallet or GNOME Keyring)" else "A private file (no desktop keyring answered)",
                    color = Furrow.Text, fontSize = 20.sp)
            }
        }
        updates?.let { (type, updater) ->
            Spacer(Modifier.height(26.dp))
            if (type is InstallType.Development) {
                Heading("Updates", "This copy of Furrow doesn't update itself.")
            } else {
                AboutUpdates(koin.get(), updater) { url -> scope.launch(Dispatchers.IO) { runCatching { openInBrowser(url) } } }
            }
        }
        Spacer(Modifier.height(20.dp))
        Text("Furrow is a Silo client. Silo is a trademark of Silo Media L.L.C.; Furrow is not affiliated with it.", color = Furrow.Text3, fontSize = 17.sp)
        Spacer(Modifier.height(48.dp))
    }
}

/** The About page's update rows: status, Check now, What's new and the Automatic updates choice. */
@Composable
internal fun AboutUpdates(prefs: UiPrefs, updater: Updater, openUrl: (String) -> Unit) {
    val version by prefs.changes.collectAsState()
    val automatic = remember(version) { prefs.automaticUpdates }
    val state by updater.state.collectAsState()
    val latest by updater.latest.collectAsState()
    Column(verticalArrangement = Arrangement.spacedBy(14.dp)) {
        Heading("Updates")
        Row { Text("Status", color = Furrow.Text2, fontSize = 20.sp, modifier = Modifier.width(200.dp)); Text(updateStatusText(state), color = Furrow.Text, fontSize = 20.sp) }
        Row(Modifier.padding(top = 6.dp), horizontalArrangement = Arrangement.spacedBy(14.dp)) {
            Pill("Check now") { updater.checkNow() }
            latest?.let { release -> Pill("What's new") { openUrl(release.notesUrl) } }
        }
        Spacer(Modifier.height(26.dp))
        Heading("Automatic updates", "Download updates in the background, ready to install from the sidebar. When off, Furrow still checks, and downloads an update when you choose it.")
        Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
            Pill("On", selected = automatic) { prefs.automaticUpdates = true }
            Pill("Off", selected = !automatic) { prefs.automaticUpdates = false }
        }
    }
}

/** The About page's one-line update status. */
internal fun updateStatusText(state: UpdateState): String = when (state) {
    UpdateState.Idle -> "Up to date"
    UpdateState.Checking -> "Checking for updates…"
    is UpdateState.Downloading -> "Downloading ${state.version}… ${kotlin.math.round(state.fraction * 100).toInt()}%"
    is UpdateState.Ready -> "Furrow ${state.version} is ready"
    is UpdateState.RestartToFinish -> "Furrow ${state.version} is ready"
    is UpdateState.Available -> "Furrow ${state.version} is available"
    is UpdateState.Failed -> state.reason
}
