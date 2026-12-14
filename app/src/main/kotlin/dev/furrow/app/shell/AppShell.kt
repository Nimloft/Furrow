package dev.furrow.app.shell

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.focus.onFocusChanged
import androidx.compose.foundation.border
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import dev.furrow.app.nav.AppNavigator
import dev.furrow.app.nav.Route
import dev.furrow.app.ui.Furrow
import dev.furrow.app.ui.UiPrefs
import dev.furrow.app.update.UpdateNotice
import dev.furrow.app.update.UpdateOffer
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import org.koin.core.Koin
import org.siloserver.silo.network.ApiResult
import org.siloserver.silo.repository.PersonalDataRepository
import org.siloserver.silo.repository.ProfileRepository

/** Root pages: the sidebar, with the page beside it. */
@Composable
fun AppShell(nav: AppNavigator, koin: Koin, current: Route, content: @Composable () -> Unit) {
    val prefs = remember { koin.get<UiPrefs>() }
    val prefsVersion by prefs.changes.collectAsState()
    // Shown at once from the last page's sidebar, then refreshed.
    val store = remember { koin.get<SidebarStore>() }
    val profile by store.profile.collectAsState()
    val cachedLibraries by store.libraries.collectAsState()
    val folded by store.folded.collectAsState()
    val serverLibraries = cachedLibraries.orEmpty()
    LaunchedEffect(Unit) {
        val personal = koin.get<PersonalDataRepository>()
        (personal.listUserLibraries() as? ApiResult.Success)?.let { store.setLibraries(personal.withoutHidden(it.data)) }
        koin.get<ProfileRepository>().getActiveProfile()?.let { store.setProfile(SidebarProfile(it.name, it.avatarUrl, it.avatar)) }
    }
    val libraries = remember(serverLibraries, prefsVersion) { SidebarEntries.libraries(serverLibraries, prefs.sidebar) }
    LaunchedEffect(Unit) { koin.get<LiveFeatures>().start() }
    val inbox = remember { koin.get<org.siloserver.silo.repository.NotificationsRepository>() }
    val unread by inbox.unreadCount.collectAsState()
    // Older servers, or ones with the inbox switched off, get no bell.
    val capability by inbox.capability.collectAsState()
    val requestsEnabled by remember { koin.get<org.siloserver.silo.model.feature.RequestsFeatureStore>() }.isEnabled.collectAsState()

    // The update entry, resolved off the UI thread: finding out how Furrow was installed runs commands.
    val updates by produceState<UpdateOffer?>(null) {
        value = withContext(Dispatchers.IO) { runCatching { koin.getOrNull<UpdateOffer>() }.getOrNull() }
    }
    val shownUpdate = updates?.shown?.collectAsState()?.value
    val updateNotice = updates?.notice?.collectAsState()?.value
    val currentUpdate = updates?.progress?.collectAsState()?.value
    val update = shownUpdate?.let { state ->
        sidebarUpdateFor(state, currentUpdate)?.let { (title, subtitle) -> SidebarUpdate(title, subtitle) { updates?.select() } }
    }

    // Right-click menus on the page's cards, with a short confirmation for their actions.
    var notice by remember { mutableStateOf<String?>(null) }
    LaunchedEffect(notice) { if (notice != null) { kotlinx.coroutines.delay(2_500); notice = null } }
    val scope = rememberCoroutineScope()
    val menu = remember(current) {
        dev.furrow.app.browse.CardMenu(
            play = { nav.go(Route.Playing(it)) }, playFromStart = { nav.go(Route.Playing(it, fromStart = true)) }, open = { nav.go(Route.Detail(it)) },
            actions = dev.furrow.app.detail.ItemActions(koin.get(), koin.get(), koin.get(),
                removeWatchedMovies = { koin.get<dev.furrow.app.ui.UiPrefs>().removeWatchedMovies }), scope = scope,
            notify = { notice = it }, onWatchlistPage = current == Route.Watchlist,
            goToShow = { series, season, episode -> nav.go(Route.Detail(series, season, episode)) },
        )
    }

    CompositionLocalProvider(dev.furrow.app.browse.LocalCardMenu provides menu) {
        val watchPartyOffered = dev.furrow.app.watchparty.rememberWatchPartyOffered(koin)
        // Also with no server, while there's something saved to play.
        val saved by remember { koin.get<dev.furrow.app.downloads.DesktopDownloads>() }.rows.collectAsState()
        val downloadsOffered = dev.furrow.app.downloads.rememberDownloadsOffered(koin) || saved.isNotEmpty()
        AppShellContent(nav, current, profile, libraries, unread, requestsEnabled, watchPartyOffered = watchPartyOffered, downloadsOffered = downloadsOffered, notificationsAvailable = capability?.inApp?.enabled != false,
            notice = notice, update = update, folded = folded, onToggle = store::toggle, content = content)
        updateNotice?.let { UpdateNoticeDialog(it) { updates?.dismissNotice() } }
    }
}

/** Stateless shell seam: navigation chrome can be exercised without a server. */
@Composable
internal fun AppShellContent(nav: AppNavigator, current: Route, profile: SidebarProfile?, libraries: List<SidebarLibrary>,
    unread: Int = 0, requestsEnabled: Boolean = false, watchPartyOffered: Boolean = false, downloadsOffered: Boolean = false, notificationsAvailable: Boolean = true, notice: String? = null,
    update: SidebarUpdate? = null, folded: Set<SidebarSection> = emptySet(), onToggle: (SidebarSection) -> Unit = {},
    content: @Composable () -> Unit) {
    Box(Modifier.fillMaxSize().background(Furrow.Black)) {
        // A row of its own for Back, so the button never covers the page's title.
        val showBack = nav.liveIds.size > 1 && dev.furrow.app.nav.backButtonSharesShell(current)
        Box(Modifier.fillMaxSize().padding(start = SidebarWidth, top = if (showBack) 84.dp else 0.dp)) { content() }
        if (showBack) dev.furrow.app.nav.BackButton({ nav.back() }, Modifier.padding(start = SidebarWidth + 24.dp, top = 24.dp))
        Sidebar(current, profile, libraries, onGo = nav::go, onProfile = { nav.root(Route.Profiles) }, unread = unread, requestsEnabled = requestsEnabled, watchPartyOffered = watchPartyOffered, downloadsOffered = downloadsOffered, notificationsAvailable = notificationsAvailable, update = update,
            folded = folded, onToggle = onToggle)
        androidx.compose.animation.AnimatedVisibility(notice != null, Modifier.align(androidx.compose.ui.Alignment.BottomCenter).padding(bottom = 48.dp),
            enter = androidx.compose.animation.fadeIn(), exit = androidx.compose.animation.fadeOut()) {
            // Keeps the last text while fading out.
            var shown by remember { mutableStateOf("") }
            if (notice != null) shown = notice
            androidx.compose.material3.Text(shown, color = androidx.compose.ui.graphics.Color.Black, fontSize = 18.sp,
                modifier = Modifier.clip(androidx.compose.foundation.shape.RoundedCornerShape(24.dp)).background(androidx.compose.ui.graphics.Color.White)
                    .padding(horizontal = 24.dp, vertical = 12.dp))
        }
    }
}

/** Why selecting the update entry didn't restart Furrow: a message, and the command to run when there is one. */
@Composable
private fun UpdateNoticeDialog(notice: UpdateNotice, onDismiss: () -> Unit) {
    val ok = remember { androidx.compose.ui.focus.FocusRequester() }
    var okFocused by remember { mutableStateOf(false) }
    androidx.compose.material3.AlertDialog(
        onDismissRequest = onDismiss,
        containerColor = Furrow.Elevated,
        titleContentColor = Furrow.Text,
        textContentColor = Furrow.Text2,
        title = { androidx.compose.material3.Text("Update Furrow") },
        text = {
            androidx.compose.foundation.layout.Column {
                androidx.compose.material3.Text(notice.message)
                notice.command?.let { command ->
                    androidx.compose.foundation.text.selection.SelectionContainer {
                        androidx.compose.material3.Text(command, color = Furrow.Text, fontFamily = androidx.compose.ui.text.font.FontFamily.Monospace,
                            modifier = Modifier.padding(top = 16.dp).clip(androidx.compose.foundation.shape.RoundedCornerShape(8.dp))
                                .background(Furrow.Black).padding(12.dp))
                    }
                }
            }
        },
        confirmButton = {
            androidx.compose.material3.TextButton(
                onClick = onDismiss,
                colors = androidx.compose.material3.ButtonDefaults.textButtonColors(contentColor = Furrow.Text),
                modifier = Modifier.focusRequester(ok).onFocusChanged { okFocused = it.isFocused }
                    .border(2.dp, if (okFocused) Furrow.Amber else androidx.compose.ui.graphics.Color.Transparent, androidx.compose.foundation.shape.RoundedCornerShape(12.dp)),
            ) { androidx.compose.material3.Text("OK") }
            LaunchedEffect(Unit) { runCatching { ok.requestFocus() } }
        },
    )
}
