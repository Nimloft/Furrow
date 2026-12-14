package dev.furrow.app.shell

import androidx.compose.ui.input.pointer.pointerHoverIcon
import androidx.compose.ui.input.pointer.PointerIcon
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.hoverable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.FileDownload
import androidx.compose.material.icons.outlined.BookmarkBorder
import androidx.compose.material.icons.outlined.FavoriteBorder
import androidx.compose.material.icons.outlined.History
import androidx.compose.material.icons.outlined.Home
import androidx.compose.material.icons.outlined.AutoAwesome
import androidx.compose.material.icons.outlined.AddCircleOutline
import androidx.compose.material.icons.outlined.Notifications
import androidx.compose.material.icons.outlined.CollectionsBookmark
import androidx.compose.material.icons.outlined.CalendarMonth
import androidx.compose.material.icons.outlined.LibraryMusic
import androidx.compose.material.icons.outlined.Movie
import androidx.compose.material.icons.outlined.Search
import androidx.compose.material.icons.outlined.Settings
import androidx.compose.material.icons.outlined.SystemUpdateAlt
import androidx.compose.material.icons.outlined.Tv
import androidx.compose.material.icons.outlined.VideoLibrary
import androidx.compose.material.icons.outlined.ChevronRight
import androidx.compose.material.icons.outlined.ExpandMore
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import dev.furrow.app.nav.Route
import dev.furrow.app.ui.Furrow
import dev.furrow.app.ui.FurrowWordmark
import dev.furrow.app.ui.isActive
import dev.furrow.app.update.UpdateState


data class SidebarProfile(val name: String, val avatarUrl: String?, val avatarKey: String?)

/** The sidebar's update entry: [title] beside the icon, [subtitle] beneath it. */
data class SidebarUpdate(val title: String, val subtitle: String, val onSelect: () -> Unit)

/**
 * The update entry's title and subtitle for the offered [state]; null when there is nothing to
 * offer. While the updater's [current] state downloads the offer, the subtitle shows its progress.
 */
fun sidebarUpdateFor(state: UpdateState, current: UpdateState? = null): Pair<String, String>? = when {
    state is UpdateState.Ready && current is UpdateState.Downloading ->
        "Update ready" to "Downloading ${current.version}… ${kotlin.math.round(current.fraction * 100).toInt()}%"
    else -> sidebarOffer(state)
}

private fun sidebarOffer(state: UpdateState): Pair<String, String>? = when (state) {
    is UpdateState.Ready -> "Update ready" to "Restart to update to ${state.version}"
    is UpdateState.RestartToFinish -> "Update ready" to "Restart to finish updating to ${state.version}"
    is UpdateState.Available -> "Update available" to "Furrow ${state.version}"
    else -> null
}

fun LibraryKind.icon(): ImageVector = when (this) {
    LibraryKind.Movies -> Icons.Outlined.Movie
    LibraryKind.Shows -> Icons.Outlined.Tv
    LibraryKind.Music -> Icons.Outlined.LibraryMusic
    LibraryKind.Other -> Icons.Outlined.VideoLibrary
}

/** The sidebar's headed sections, each of which folds away under its heading. */
enum class SidebarSection(val heading: String) { Libraries("Libraries"), Discover("Discover"), YourStuff("Your stuff") }

/**
 * The left sidebar, always open beside the page: the wordmark, Home and Search, then the
 * libraries, the discovery pages and the profile's own lists under small headings that fold,
 * with updates, Settings and the profile at the bottom.
 */
@Composable
fun Sidebar(
    current: Route,
    profile: SidebarProfile?,
    libraries: List<SidebarLibrary>,
    onGo: (Route) -> Unit,
    onProfile: () -> Unit,
    /** Unread notifications, shown as a count beside the bell. */
    unread: Int = 0,
    /** The server offers media requests to this profile. */
    requestsEnabled: Boolean = false,
    watchPartyOffered: Boolean = false,
    downloadsOffered: Boolean = false,
    /** The server has an in-app inbox. */
    notificationsAvailable: Boolean = true,
    /** A newer Furrow to install, restart into or download; null shows no entry. */
    update: SidebarUpdate? = null,
    /** The sections folded under their headings. */
    folded: Set<SidebarSection> = emptySet(),
    onToggle: (SidebarSection) -> Unit = {},
) {
    val focusManager = androidx.compose.ui.platform.LocalFocusManager.current
    // Choosing a page hands focus to it, rather than leaving it in the sidebar.
    val go: (Route) -> Unit = { target -> focusManager.clearFocus(); onGo(target) }
    Column(
        Modifier.width(SidebarWidth).fillMaxHeight().background(Furrow.Black)
            .padding(top = 30.dp, bottom = 18.dp, start = 14.dp, end = 14.dp),
    ) {
        FurrowWordmark(Modifier.padding(start = 12.dp, bottom = 26.dp))
        Column(Modifier.weight(1f).verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(2.dp)) {
            Entry(Icons.Outlined.Home, "Home", current == Route.Home) { go(Route.Home) }
            Entry(Icons.Outlined.Search, "Search", current == Route.Search) { go(Route.Search) }

            val shownLibraries = libraries.filter { it.visible }
            if (shownLibraries.isNotEmpty()) {
                Section(SidebarSection.Libraries, folded, current is Route.Library, onToggle) {
                    shownLibraries.forEach { lib ->
                        Entry(lib.kind.icon(), lib.name, current is Route.Library && current.id == lib.id) { go(Route.Library(lib.id, lib.name)) }
                    }
                }
            }
            Section(SidebarSection.Discover, folded, current.inDiscover(), onToggle) {
                Entry(Icons.Outlined.AutoAwesome, "For You", current == Route.ForYou) { go(Route.ForYou) }
                if (requestsEnabled) Entry(Icons.Outlined.AddCircleOutline, "Requests", current == Route.Requests) { go(Route.Requests) }
                Entry(Icons.Outlined.CalendarMonth, "Calendar", current == Route.Calendar) { go(Route.Calendar) }
                if (notificationsAvailable) {
                    Entry(Icons.Outlined.Notifications, "Notifications", current == Route.Notifications, count = unread,
                        description = if (unread > 0) "Notifications ($unread)" else "Notifications") { go(Route.Notifications) }
                }
            }
            Section(SidebarSection.YourStuff, folded, current.inYourStuff(), onToggle) {
                Entry(Icons.Outlined.FavoriteBorder, "Favorites", current == Route.Favorites) { go(Route.Favorites) }
                Entry(Icons.Outlined.BookmarkBorder, "Watchlist", current == Route.Watchlist) { go(Route.Watchlist) }
                if (watchPartyOffered) Entry(dev.furrow.app.watchparty.WatchPartyIcon, "Watch Party", current is Route.WatchParty) { go(Route.WatchParty()) }
                Entry(Icons.Outlined.CollectionsBookmark, "Collections", current == Route.Collections || current is Route.Collection) { go(Route.Collections) }
                Entry(Icons.Outlined.History, "History", current == Route.History) { go(Route.History) }
                if (downloadsOffered) Entry(Icons.Outlined.FileDownload, "Downloads", current == Route.Downloads) { go(Route.Downloads) }
            }
        }
        Spacer(Modifier.height(10.dp))
        if (update != null) {
            UpdateEntry(update) { focusManager.clearFocus(); update.onSelect() }
            Spacer(Modifier.height(6.dp))
        }
        Entry(Icons.Outlined.Settings, "Settings", current == Route.Settings) { go(Route.Settings) }
        ProfileEntry(profile, onProfile)
    }
}

/** The sidebar's width; pages start beside it. */
val SidebarWidth = 264.dp

private fun Route.inDiscover(): Boolean = this == Route.ForYou || this == Route.Requests || this == Route.Calendar || this == Route.Notifications

private fun Route.inYourStuff(): Boolean = this == Route.Watchlist || this == Route.Favorites || this == Route.History ||
    this == Route.Collections || this is Route.Collection || this == Route.Downloads || this is Route.WatchParty

/**
 * A small spaced-capitals heading with a chevron, and its entries unless [section] is folded.
 * A folded section that holds the current page marks its heading in amber, so the page is
 * never lost from view.
 */
@Composable
private fun Section(section: SidebarSection, folded: Set<SidebarSection>, holdsCurrent: Boolean, onToggle: (SidebarSection) -> Unit,
    entries: @Composable () -> Unit) {
    val isFolded = section in folded
    val interaction = remember { MutableInteractionSource() }
    val active = interaction.isActive()
    val fg = when {
        active -> Furrow.Text
        isFolded && holdsCurrent -> Furrow.Amber
        else -> Furrow.Text3
    }
    Row(
        Modifier.padding(top = 18.dp, bottom = 4.dp).fillMaxWidth().height(30.dp).clip(RoundedCornerShape(8.dp))
            .background(if (active) Color.White.copy(alpha = 0.08f) else Color.Transparent)
            .hoverable(interaction).pointerHoverIcon(PointerIcon.Hand)
            .clickable(interaction, indication = null) { onToggle(section) }
            .padding(start = 10.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Icon(if (isFolded) Icons.Outlined.ChevronRight else Icons.Outlined.ExpandMore, null, tint = fg, modifier = Modifier.size(16.dp))
        Text(section.heading.uppercase(), color = fg, fontSize = 12.sp, fontWeight = FontWeight.SemiBold, letterSpacing = 2.sp,
            maxLines = 1, modifier = Modifier.padding(start = 6.dp))
    }
    if (!isFolded) entries()
}

/**
 * One page in the sidebar. Focus or the pointer turns it white with black text, so it can be
 * followed from across the room; the current page gets a soft fill and an amber bar.
 */
@Composable
private fun Entry(icon: ImageVector, label: String, selected: Boolean,
    /** A count shown at the end of the entry (unread notifications); none when 0. */
    count: Int = 0,
    /** The icon's description, when it says more than [label]. */
    description: String = label,
    onClick: () -> Unit) {
    val interaction = remember { MutableInteractionSource() }
    val active = interaction.isActive()
    val fg = if (active) Color.Black else if (selected) Color.White else Furrow.Text2
    Box(
        Modifier.fillMaxWidth().height(44.dp).clip(RoundedCornerShape(10.dp))
            .background(if (active) Color.White else if (selected) Color.White.copy(alpha = 0.08f) else Color.Transparent)
            .hoverable(interaction).pointerHoverIcon(PointerIcon.Hand)
            .clickable(interaction, indication = null, onClick = onClick),
        contentAlignment = Alignment.CenterStart,
    ) {
        if (selected && !active) Box(Modifier.align(Alignment.CenterStart).width(3.dp).height(22.dp).clip(CircleShape).background(Furrow.Amber))
        Row(Modifier.fillMaxWidth().padding(start = 14.dp, end = 10.dp), verticalAlignment = Alignment.CenterVertically) {
            Icon(icon, description, tint = fg, modifier = Modifier.size(22.dp))
            Text(label, color = fg, fontSize = 17.sp, fontWeight = if (selected) FontWeight.SemiBold else FontWeight.Normal,
                maxLines = 1, overflow = TextOverflow.Ellipsis, modifier = Modifier.weight(1f).padding(start = 14.dp, end = 6.dp))
            if (count > 0) Box(
                Modifier.heightIn(min = 22.dp).widthIn(min = 22.dp).clip(CircleShape).background(Furrow.Amber).padding(horizontal = 6.dp),
                contentAlignment = Alignment.Center,
            ) { Text(if (count > 99) "99+" else count.toString(), color = Color.Black, fontSize = 12.sp, fontWeight = FontWeight.Bold) }
        }
    }
}

/** [Entry]'s shape for the update, in amber, with what selecting it does beneath. */
@Composable
private fun UpdateEntry(update: SidebarUpdate, onClick: () -> Unit) {
    val interaction = remember { MutableInteractionSource() }
    val active = interaction.isActive()
    val fg = if (active) Color.Black else Furrow.Amber
    Row(
        Modifier.fillMaxWidth().clip(RoundedCornerShape(10.dp))
            .background(if (active) Color.White else Furrow.Amber.copy(alpha = 0.12f))
            .hoverable(interaction).pointerHoverIcon(PointerIcon.Hand)
            .clickable(interaction, indication = null, onClick = onClick)
            .padding(start = 14.dp, end = 10.dp, top = 9.dp, bottom = 9.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Icon(Icons.Outlined.SystemUpdateAlt, update.title, tint = fg, modifier = Modifier.size(22.dp))
        Column(Modifier.padding(start = 14.dp)) {
            Text(update.title, color = fg, fontSize = 17.sp, fontWeight = FontWeight.SemiBold, maxLines = 1, overflow = TextOverflow.Ellipsis)
            Text(update.subtitle, color = if (active) Color.Black.copy(alpha = 0.65f) else Furrow.Text2, fontSize = 13.sp,
                maxLines = 1, overflow = TextOverflow.Ellipsis)
        }
    }
}

/** The profile at the foot of the sidebar: picture and name; selecting it switches profile. */
@Composable
private fun ProfileEntry(profile: SidebarProfile?, onClick: () -> Unit) {
    val interaction = remember { MutableInteractionSource() }
    val active = interaction.isActive()
    Row(
        Modifier.padding(top = 6.dp).fillMaxWidth().clip(RoundedCornerShape(10.dp))
            .background(if (active) Color.White else Color.Transparent)
            .hoverable(interaction).pointerHoverIcon(PointerIcon.Hand).clickable(interaction, indication = null, onClick = onClick)
            .padding(horizontal = 9.dp, vertical = 7.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        dev.furrow.app.ui.ProfileAvatar(profile?.name ?: "", profile?.avatarUrl, Modifier.size(32.dp))
        Column(Modifier.padding(start = 12.dp)) {
            Text(profile?.name ?: "", color = if (active) Color.Black else Furrow.Text, fontSize = 16.sp, fontWeight = FontWeight.SemiBold,
                maxLines = 1, overflow = TextOverflow.Ellipsis)
            Text("Switch profile", color = if (active) Color.Black.copy(alpha = 0.6f) else Furrow.Text3, fontSize = 12.sp, maxLines = 1)
        }
    }
}
