package dev.furrow.app.browse

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.hoverable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyRow
import androidx.compose.foundation.lazy.itemsIndexed
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Check
import androidx.compose.material.icons.automirrored.filled.ArrowForward
import androidx.compose.material.icons.automirrored.filled.KeyboardArrowRight
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.tween
import androidx.compose.foundation.interaction.collectIsHoveredAsState
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.focus.focusProperties
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.draw.blur
import dev.furrow.app.settings.LocalProfileUi
import kotlinx.coroutines.launch
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.focus.onFocusChanged
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.pointer.pointerHoverIcon
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import dev.furrow.app.ui.ArrowRow
import dev.furrow.app.ui.Artwork
import dev.furrow.app.ui.Furrow
import dev.furrow.app.ui.focusCard
import dev.furrow.app.ui.isActive

private val CardShape = RoundedCornerShape(10.dp)

/** A poster (2:3) or landscape (16:9) card with its title underneath. */
@Composable
fun MediaCard(
    card: CardModel,
    width: Dp,
    onOpen: () -> Unit,
    onFocus: () -> Unit,
    modifier: Modifier = Modifier,
    focusRequester: FocusRequester? = null,
) {
    val interaction = remember { MutableInteractionSource() }
    val active = interaction.isActive()
    LaunchedEffect(active) { if (active) onFocus() }
    val height = if (card.landscape) width * 9f / 16f else width * 1.5f
    // Right-click: Play / Open / Watchlist / Watched, where the page offers it.
    val menu = LocalCardMenu.current
    if (menu != null && card.kind != null) {
        androidx.compose.foundation.ContextMenuArea(items = { menu.items(card) }) { CardBody(card, width, height, active, interaction, onOpen, modifier, focusRequester, menu) }
    } else {
        CardBody(card, width, height, active, interaction, onOpen, modifier, focusRequester, null)
    }
}

@Composable
private fun CardBody(card: CardModel, width: Dp, height: Dp, active: Boolean, interaction: MutableInteractionSource, onOpen: () -> Unit,
    modifier: Modifier, focusRequester: FocusRequester?, menu: CardMenu?) {
    val ui = LocalProfileUi.current
    val scope = rememberCoroutineScope()
    // The shortcut buttons show their change at once; the page reloads later.
    var watched by remember(card.id, card.watched) { mutableStateOf(card.watched) }
    var favorite by remember(card.id, card.favorite) { mutableStateOf(card.favorite) }
    val quick = ui.quickActionsEnabled && menu != null && card.kind in setOf("movie", "series", "show", "episode", "season")
    val blur = card.hidesImage(ui.spoilers)
    Column(modifier.width(width)) {
        Box(
            Modifier.size(width, height)
                .then(if (focusRequester != null) Modifier.focusRequester(focusRequester) else Modifier)
                .focusCard(active, CardShape)
                .clip(CardShape)
                .hoverable(interaction)
                .pointerHoverIcon(androidx.compose.ui.input.pointer.PointerIcon.Hand)
                .clickable(interaction, indication = null, onClick = onOpen),
        ) {
            Artwork(card.imageUrl, card.thumbhash, card.title, Modifier.fillMaxSize().then(if (blur) Modifier.blur(28.dp) else Modifier))
            BadgeLayer(card, ui, watchedMarkShown = watched, hasProgressBar = card.progress != null)
            card.progress?.let { p ->
                // Thicker on wide cards (Continue Watching), where the progress is the point.
                Box(Modifier.align(Alignment.BottomStart).fillMaxWidth().height(if (card.landscape) 7.dp else 5.dp).background(Color.Black.copy(alpha = 0.55f))) {
                    Box(Modifier.fillMaxWidth(p).fillMaxHeight().background(Furrow.Amber))
                }
            }
            if (watched) {
                Box(
                    Modifier.align(Alignment.TopEnd).padding(8.dp).size(26.dp).clip(CircleShape).background(Color.Black.copy(alpha = 0.7f)),
                    contentAlignment = Alignment.Center,
                ) { Icon(Icons.Filled.Check, null, tint = Furrow.Amber, modifier = Modifier.size(18.dp)) }
            } else card.episodesLeft(watched, ui.unstartedEpisodeCounts)?.let { left ->
                // The episodes still to watch, in the corner where a watched title has its check.
                Text(left.toString(), color = Color.Black, fontSize = 14.sp, fontWeight = FontWeight.Bold,
                    modifier = Modifier.align(Alignment.TopEnd).padding(8.dp).heightIn(min = 26.dp).widthIn(min = 26.dp)
                        .clip(RoundedCornerShape(13.dp)).background(Furrow.Amber).padding(horizontal = 7.dp, vertical = 3.dp),
                    textAlign = androidx.compose.ui.text.style.TextAlign.Center)
            }
            if (quick && active) {
                QuickActionRow(
                    ui.quickActions, favorite, watched,
                    onFavorite = { val to = !favorite; favorite = to; scope.launch { if (!menu!!.quickFavorite(card.id, to)) favorite = !to } },
                    onWatched = { val to = !watched; watched = to; scope.launch { if (!menu!!.quickWatched(card.id, to, card.kind)) watched = !to } },
                    modifier = Modifier.align(Alignment.BottomEnd).padding(start = 8.dp, end = 8.dp, bottom = if (card.progress != null) 14.dp else 8.dp),
                )
            }
        }
        // Under each card: the title and details. Wide cards (Continue Watching) always show them, since
        // the episode matters there; posters show them only while selected unless Settings → Posters says
        // otherwise. The space stays reserved, so rows don't jump as the selection moves.
        val textAlpha by animateFloatAsState(if (captionShown(card.landscape, LocalPosterTitlesAlways.current, active)) 1f else 0f, tween(150))
        // An episode's card names its show and the episode: each opens its own page, as on Silo's web
        // client: the show at this episode's season, or the episode itself. Only while the words show.
        val links = textAlpha > 0.5f && menu != null
        val showLink = card.seriesId?.takeIf { links && card.kind == "episode" }?.let { series -> { menu!!.goToShow(series, card.seasonNumber, card.id) } }
        val episodeLink = if (showLink != null) { { menu!!.open(card.id) } } else null
        Column(Modifier.graphicsLayer { alpha = textAlpha }) {
            Spacer(Modifier.height(10.dp))
            CaptionText(card.title, showLink, color = if (active) Color.White else Furrow.Text, fontSize = 17.sp, fontWeight = FontWeight.Medium)
            card.caption?.let {
                if (card.captionIsYearAndKind) {
                    Text(it.uppercase(), color = Furrow.Text3, fontSize = 12.sp, fontWeight = FontWeight.Medium, letterSpacing = 1.6.sp,
                        maxLines = 1, overflow = TextOverflow.Ellipsis, modifier = Modifier.padding(top = 2.dp))
                } else CaptionText(it, episodeLink, color = Furrow.Text2, fontSize = 14.sp)
            }
            card.detail?.let { Text(it, color = Furrow.Text3, fontSize = 13.sp, maxLines = 1, overflow = TextOverflow.Ellipsis) }
        }
    }
}

/** One line under a card; with [onClick], a link that turns white and underlines while pointed at. */
@Composable
private fun CaptionText(text: String, onClick: (() -> Unit)?, color: Color, fontSize: androidx.compose.ui.unit.TextUnit,
    fontWeight: FontWeight? = null) {
    if (onClick == null) {
        Text(text, color = color, fontSize = fontSize, fontWeight = fontWeight, maxLines = 1, overflow = TextOverflow.Ellipsis)
        return
    }
    val hover = remember { MutableInteractionSource() }
    val hovered by hover.collectIsHoveredAsState()
    Text(text, color = if (hovered) Color.White else color, fontSize = fontSize, fontWeight = fontWeight, maxLines = 1, overflow = TextOverflow.Ellipsis,
        textDecoration = if (hovered) androidx.compose.ui.text.style.TextDecoration.Underline else null,
        modifier = Modifier.hoverable(hover).pointerHoverIcon(androidx.compose.ui.input.pointer.PointerIcon.Hand)
            .clickable(hover, indication = null, onClick = onClick))
}

/** Settings → Posters → Titles under posters: true shows every poster's title, false only the selected one's. */
val LocalPosterTitlesAlways = staticCompositionLocalOf { false }

/** Whether a card's title and details show underneath it right now. */
internal fun captionShown(landscape: Boolean, always: Boolean, active: Boolean): Boolean = landscape || always || active

/** Explore-all cards (see HomeScreen) end a row and open its full page. */
internal fun isExploreAll(card: CardModel): Boolean = card.id.startsWith("explore-all:")

/** The slim tile that ends a row in place of a full card: an arrow and "Explore all". */
@Composable
private fun SeeAllTile(height: Dp, onOpen: () -> Unit, onFocus: () -> Unit) {
    val interaction = remember { MutableInteractionSource() }
    val active = interaction.isActive()
    LaunchedEffect(active) { if (active) onFocus() }
    Column(
        Modifier.size(120.dp, height).focusCard(active, CardShape).clip(CardShape)
            .background(if (active) Color.White else Color.White.copy(alpha = 0.06f))
            .hoverable(interaction).pointerHoverIcon(androidx.compose.ui.input.pointer.PointerIcon.Hand)
            .clickable(interaction, indication = null, onClick = onOpen),
        horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.Center,
    ) {
        Icon(Icons.AutoMirrored.Filled.ArrowForward, null, tint = if (active) Color.Black else Furrow.Text, modifier = Modifier.size(32.dp))
        Spacer(Modifier.height(10.dp))
        Text("Explore all", color = if (active) Color.Black else Furrow.Text, fontSize = 16.sp, fontWeight = FontWeight.Medium)
    }
}

/** "EXPLORE ALL ›" at the right end of a row's title line, for the mouse (the keyboard reaches the tile at the row's end). */
@Composable
private fun SeeAllLink(onClick: () -> Unit) {
    val interaction = remember { MutableInteractionSource() }
    val hovered by interaction.collectIsHoveredAsState()
    Row(
        Modifier.clip(RoundedCornerShape(16.dp)).hoverable(interaction)
            .pointerHoverIcon(androidx.compose.ui.input.pointer.PointerIcon.Hand)
            .clickable(interaction, indication = null, onClick = onClick).focusProperties { canFocus = false }
            .padding(horizontal = 10.dp, vertical = 4.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Text("EXPLORE ALL", color = if (hovered) Color.White else Furrow.Text3, fontSize = 13.sp, fontWeight = FontWeight.SemiBold, letterSpacing = 1.6.sp)
        Icon(Icons.AutoMirrored.Filled.KeyboardArrowRight, null, tint = if (hovered) Color.White else Furrow.Text3, modifier = Modifier.size(18.dp))
    }
}

/** A titled horizontal row of cards. */
@Composable
fun CardRow(
    title: String,
    cards: List<CardModel>,
    onOpen: (CardModel) -> Unit,
    onFocus: (CardModel) -> Unit,
    firstCardFocus: FocusRequester? = null,
    /** The card [firstCardFocus] attaches to; the first card when null. */
    focusCardId: String? = null,
) {
    val landscape = cards.firstOrNull()?.landscape == true
    val scale = LocalProfileUi.current.presentation.posterSize.posterScale
    val width = (if (landscape) 400.dp else 200.dp) * scale
    val seeAll = cards.lastOrNull()?.takeIf(::isExploreAll)
    Column(Modifier.fillMaxWidth()) {
        Row(Modifier.padding(start = 64.dp, end = 64.dp, bottom = 14.dp), verticalAlignment = Alignment.CenterVertically) {
            Text(title, color = Furrow.Text, fontSize = 23.sp, fontWeight = FontWeight.SemiBold, maxLines = 1, overflow = TextOverflow.Ellipsis,
                modifier = Modifier.weight(1f))
            if (seeAll != null) { Spacer(Modifier.width(12.dp)); SeeAllLink { onOpen(seeAll) } }
        }
        // ‹ › buttons for the mouse; centred on the artwork rather than artwork plus caption.
        ArrowRow(contentPadding = PaddingValues(horizontal = 64.dp, vertical = 12.dp), horizontalArrangement = Arrangement.spacedBy(24.dp), arrowOffsetY = 26.dp) {
            itemsIndexed(cards, key = { _, c -> c.id }) { i, card ->
                if (isExploreAll(card)) {
                    SeeAllTile(if (landscape) width * 9f / 16f else width * 1.5f, onOpen = { onOpen(card) }, onFocus = { onFocus(card) })
                } else MediaCard(
                    card, width = width,
                    onOpen = { onOpen(card) }, onFocus = { onFocus(card) },
                    focusRequester = if (if (focusCardId != null) card.id == focusCardId else i == 0) firstCardFocus else null,
                )
            }
        }
    }
}
