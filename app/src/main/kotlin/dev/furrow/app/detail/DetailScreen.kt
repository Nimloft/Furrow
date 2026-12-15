package dev.furrow.app.detail

import androidx.compose.runtime.DisposableEffect
import org.siloserver.silo.common.i18n.text
import androidx.compose.ui.input.pointer.pointerHoverIcon
import androidx.compose.ui.input.pointer.PointerIcon
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.background
import androidx.compose.animation.animateContentSize
import androidx.compose.material.icons.filled.Bookmark
import androidx.compose.material.icons.filled.MoreVert
import androidx.compose.material.icons.filled.Shuffle
import androidx.compose.material.icons.filled.Star
import androidx.compose.material.icons.outlined.StarBorder
import androidx.compose.material.icons.filled.CheckCircle
import androidx.compose.material.icons.filled.Favorite
import androidx.compose.material.icons.outlined.BookmarkBorder
import androidx.compose.material.icons.outlined.CheckCircle
import androidx.compose.material.icons.outlined.FavoriteBorder
import androidx.compose.material.icons.outlined.Info
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import kotlinx.coroutines.launch
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.hoverable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyRow
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Check
import androidx.compose.material.icons.filled.PlayArrow
import androidx.compose.material.icons.filled.Replay
import androidx.compose.material.icons.outlined.Layers
import androidx.compose.foundation.layout.heightIn
import androidx.compose.ui.input.key.onPreviewKeyEvent
import dev.furrow.app.nav.BackInput
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.blur
import androidx.compose.ui.draw.clip
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.text.font.FontStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import dev.furrow.app.browse.Pill
import dev.furrow.app.browse.displayLabel
import dev.furrow.app.browse.toCard
import dev.furrow.app.home.ErrorState
import dev.furrow.app.ui.ArrowRow
import dev.furrow.app.ui.Artwork
import dev.furrow.app.ui.Furrow
import dev.furrow.app.ui.focusCard
import dev.furrow.app.ui.isActive
import dev.furrow.app.ui.rememberInitialFocus
import org.koin.core.Koin
import androidx.compose.runtime.saveable.rememberSaveable
import org.siloserver.silo.model.catalog.EpisodeListItem
import org.siloserver.silo.model.catalog.ItemDetail
import org.siloserver.silo.model.catalog.Season
import org.siloserver.silo.model.catalog.initialSeasonDisplayPlan
import org.siloserver.silo.model.catalog.trailerRailEntries
import org.siloserver.silo.network.ApiResult
import org.siloserver.silo.network.apiv2.CatalogItemCollection
import org.siloserver.silo.catalog.filter.CatalogFacet
import org.siloserver.silo.repository.CatalogRepository
import org.siloserver.silo.model.download.effectiveDefault
import androidx.compose.material.icons.outlined.FileDownload
import androidx.compose.material.icons.outlined.CollectionsBookmark
import androidx.compose.material.icons.outlined.LiveTv
import androidx.compose.material.icons.outlined.Movie

/** What a movie's download is called with no server. */
private fun movieSpec(contentId: String, file: Int, title: String, year: Int?) =
    dev.furrow.app.downloads.DownloadSpec(contentId, file, title, year?.toString(), year = year)

/** What an episode's download is called with no server. */
private fun episodeSpec(seriesId: String, seriesTitle: String, e: EpisodeListItem, file: Int) = dev.furrow.app.downloads.DownloadSpec(
    e.contentId, file, e.title ?: e.displayLabel(), "$seriesTitle · ${e.displayLabel()}",
    seriesTitle = seriesTitle, seriesContentId = seriesId, seasonNumber = e.seasonNumber, episodeNumber = e.episodeNumber,
)

/** The Download button's words: what it would download, or how that's going. */
private fun downloadLabel(saved: dev.furrow.app.downloads.LocalDownload?, next: EpisodeListItem?): String = when {
    saved?.finished == true -> "Downloaded"
    saved != null -> if (saved.total > 0) "Downloading ${(saved.bytes * 100 / saved.total)}%" else "Downloading…"
    next != null -> "Download ${next.displayLabel()}"
    else -> "Download"
}

/** Movie, episode or series detail. [onPlay] gets a content id, whether to start over, and the chosen copy. */
@Composable
fun DetailScreen(koin: Koin, contentId: String, onPlay: (String, Boolean, Int?) -> Unit, onPerson: (Long, String) -> Unit = { _, _ -> },
    /** Hosts a Watch Party with this title. */
    onWatchTogether: (org.siloserver.silo.viewmodel.WatchPartyItem) -> Unit = {},
    onShuffle: (contentId: String, shuffleId: String) -> Unit = { _, _ -> },
    onTrailer: (dev.furrow.app.nav.Trailer) -> Unit = {},
    /** Opens another title's page (from More like this). */
    onOpen: (contentId: String) -> Unit = {},
    /** An episode's page linking back: opens its show, on a season and at an episode when given. */
    onOpenShow: (seriesId: String, season: Int?, episode: String?) -> Unit = { _, _, _ -> },
    /** A show's season to open on, and an episode of it to scroll to and mark ("Go to show"). */
    initialSeason: Int? = null,
    focusEpisode: String? = null,
    libraryId: Int? = null,
    onCollection: (CatalogItemCollection) -> Unit = {},
    onStudioNetwork: (String, CatalogFacet) -> Unit = { _, _ -> }) {
    val catalog = remember { koin.get<CatalogRepository>() }
    val watchPartyOffered = dev.furrow.app.watchparty.rememberWatchPartyOffered(koin)
    var item by remember(contentId) { mutableStateOf<ItemDetail?>(null) }
    var error by remember(contentId) { mutableStateOf<String?>(null) }
    // Theme music (when it's on in Settings): plays while this page is on screen, fades when it leaves.
    val themeMusic = remember { koin.get<dev.furrow.app.playback.DesktopThemeMusic>() }
    val themePage = remember(contentId) { Any() }
    LaunchedEffect(themePage, item?.themes) { themeMusic.show(themePage, item?.themes) }
    DisposableEffect(themePage) { onDispose { themeMusic.hide(themePage) } }
    var seasons by remember(contentId) { mutableStateOf(emptyList<Season>()) }
    var season by rememberSaveable(contentId) { mutableStateOf(initialSeason) }
    var episodes by remember(contentId) { mutableStateOf(emptyList<EpisodeListItem>()) }
    var attempt by remember { mutableStateOf(0) }
    // Bumped after marking an episode watched, to reload the season's episodes.
    var episodesVersion by remember { mutableStateOf(0) }

    LaunchedEffect(contentId, attempt) {
        error = null
        when (val r = catalog.getItemDetail(contentId)) {
            is ApiResult.Success -> item = r.data
            is ApiResult.Error -> error = r.message
            is ApiResult.NetworkError -> error = "Can't reach the server."
        }
        val d = item ?: return@LaunchedEffect
        if (d.type == "series" || d.type == "show") {
            (catalog.getSeasons(contentId) as? ApiResult.Success)?.data?.seasons?.let { list ->
                val plan = list.initialSeasonDisplayPlan(null)
                seasons = plan.seasons
                // A season asked for (or picked earlier) the show doesn't list falls back to the usual one.
                if (season == null || plan.seasons.none { it.seasonNumber == season }) season = plan.selectedSeasonNumber
            }
        }
    }
    LaunchedEffect(contentId, season, episodesVersion) {
        val s = season ?: return@LaunchedEffect
        (catalog.getEpisodes(contentId, s, fresh = episodesVersion > 0) as? ApiResult.Success)?.data?.episodes?.let { episodes = it }
    }

    val d = item
    val profileUi = dev.furrow.app.settings.LocalProfileUi.current
    when {
        error != null && d == null -> ErrorState(error!!) { attempt++ }
        d == null -> Box(Modifier.fillMaxSize(), contentAlignment = Alignment.Center) { CircularProgressIndicator(color = Furrow.Text) }
        else -> DetailContent(koin, d.toDetailModel(profileUi.spoilers, profileUi.showAdvisoryAge), d, seasons, season,
            episodes.map { if (it.episodeLabels == null && d.episodeLabels != null) it.copy(episodeLabels = d.episodeLabels) else it },
            onSeason = { season = it; episodes = emptyList() }, onPlay = onPlay, contentId = contentId,
            onPerson = onPerson, onEpisodesChanged = { episodesVersion++ }, onShuffle = onShuffle, onTrailer = onTrailer, onOpen = onOpen, onOpenShow = onOpenShow, focusEpisode = focusEpisode,
            watchPartyOffered = watchPartyOffered, onWatchTogether = onWatchTogether, libraryId = libraryId,
            onCollection = onCollection, onStudioNetwork = onStudioNetwork)
    }
}

@Composable
private fun DetailContent(
    koin: Koin,
    m: DetailModel,
    item: ItemDetail,
    seasons: List<Season>,
    season: Int?,
    episodes: List<EpisodeListItem>,
    onSeason: (Int) -> Unit,
    onPlay: (String, Boolean, Int?) -> Unit,
    contentId: String,
    onPerson: (Long, String) -> Unit,
    onEpisodesChanged: () -> Unit,
    onShuffle: (contentId: String, shuffleId: String) -> Unit,
    onTrailer: (dev.furrow.app.nav.Trailer) -> Unit,
    onOpen: (contentId: String) -> Unit,
    onOpenShow: (seriesId: String, season: Int?, episode: String?) -> Unit,
    focusEpisode: String?,
    libraryId: Int?,
    onCollection: (CatalogItemCollection) -> Unit,
    onStudioNetwork: (String, CatalogFacet) -> Unit,
    watchPartyOffered: Boolean = false,
    onWatchTogether: (org.siloserver.silo.viewmodel.WatchPartyItem) -> Unit = {},
) {
    val downloadsOffered = dev.furrow.app.downloads.rememberDownloadsOffered(koin)
    val downloads = remember { koin.get<dev.furrow.app.downloads.DesktopDownloads>() }
    // Read so the Download button follows the transfer.
    val downloadRows by downloads.rows.collectAsState()
    var downloadProblem by remember(contentId) { mutableStateOf<String?>(null) }
    fun downloadQuality() = koin.get<org.siloserver.silo.repository.DownloadsRepository>().capability.value
        .effectiveDefault(org.siloserver.silo.model.download.DownloadQuality.fromWire(koin.get<dev.furrow.app.ui.UiPrefs>().downloadQuality))
    val listState = androidx.compose.foundation.lazy.rememberLazyListState()
    // The season's episodes, as a sideways row of cards.
    val episodeRowState = androidx.compose.foundation.lazy.rememberLazyListState()
    // "Go to show": once the season's episodes are in, scroll the page down to the seasons and episodes.
    var scrolledToEpisode by rememberSaveable(contentId) { mutableStateOf(false) }
    LaunchedEffect(episodes, focusEpisode) {
        if (focusEpisode == null || scrolledToEpisode) return@LaunchedEffect
        if (episodes.none { it.contentId == focusEpisode }) return@LaunchedEffect
        scrolledToEpisode = true
        listState.animateScrollToItem(SeasonsItemIndex)
    }
    // Titles like this one, as Silo's web client shows them: loaded after the page itself.
    // A movie in a box set (a franchise) gets a row of the set's films, in release order.
    var boxSet by remember(contentId, libraryId) { mutableStateOf<org.siloserver.silo.model.catalog.CatalogBoxSetDetail?>(null) }
    LaunchedEffect(contentId, libraryId) {
        val personal = koin.get<org.siloserver.silo.repository.PersonalDataRepository>()
        (org.siloserver.silo.viewmodel.loadMovieBoxSet(koin.get<CatalogRepository>(), personal, item, libraryId) as? ApiResult.Success)?.let { boxSet = it.data }
    }
    var collections by remember(contentId, libraryId) { mutableStateOf(emptyList<CatalogItemCollection>()) }
    LaunchedEffect(contentId, libraryId, item.type) {
        if (item.type in setOf("movie", "series", "show")) {
            (koin.get<CatalogRepository>().getItemCollections(contentId, libraryId) as? ApiResult.Success)?.let { collections = it.data }
        }
    }
    var similar by remember(contentId) { mutableStateOf(emptyList<dev.furrow.app.browse.CardModel>()) }
    LaunchedEffect(contentId) {
        if (!showsMoreLikeThis(item.type)) return@LaunchedEffect
        val recommendations = koin.get<org.siloserver.silo.repository.RecommendationRepository>()
        val owner = runCatching { recommendations.captureSimilarAuthority() }.getOrNull() ?: return@LaunchedEffect
        runCatching {
            recommendations.loadSimilarCards(contentId, owner, stillCurrent = { true }) { items -> similar = moreLikeThis(items, contentId) }
        }
    }
    // A YouTube trailer waiting for its helper programs to be downloaded (first time only).
    var settingUpTrailer by remember { mutableStateOf<dev.furrow.app.nav.Trailer?>(null) }
    // Only a series shuffles from its page (movies have nothing to pick between).
    val shuffle = if (m.isSeries) dev.furrow.app.playback.rememberShuffleStart(koin, org.siloserver.silo.model.shuffle.ShuffleScopeKind.SERIES, contentId, onShuffle) else null
    val actions = remember { ItemActions(koin.get(), koin.get(), koin.get(), removeWatchedMovies = { koin.get<dev.furrow.app.ui.UiPrefs>().removeWatchedMovies }) }
    val scope = rememberCoroutineScope()
    val watchlist = remember(contentId) { OptimisticToggle(null) { actions.setWatchlist(contentId, it) } }
    val favorite = remember(contentId) { OptimisticToggle(null) { actions.setFavorite(contentId, it) } }
    // Series are marked watched episode by episode; movies and episodes as a whole. A movie marked
    // watched leaves the watchlist when Settings says so, and its bookmark button follows.
    val watched = remember(contentId) {
        OptimisticToggle(if (m.isSeries) null else item.userData?.played == true) { on ->
            if (!on) actions.setWatched(contentId, false)
            else actions.setWatched(contentId, true).also { ok ->
                if (ok) scope.launch { if (actions.tidyWatchlist(contentId, item.type)) watchlist.load(false) }
            }
        }
    }
    var rating by remember(contentId) { mutableStateOf(item.userRating) }
    var ratingFailed by remember(contentId) { mutableStateOf(false) }
    LaunchedEffect(contentId) {
        watchlist.load(actions.inWatchlist(contentId))
        favorite.load(actions.isFavorite(contentId))
    }
    // The copy to play (in practice, which library): last played, else best.
    // For a series, the kind picked (e.g. "4K · HDR") carries to other episodes.
    var preferredShort by rememberSaveable(contentId) { mutableStateOf<String?>(null) }
    var preferredFileId by rememberSaveable(contentId) { mutableStateOf<Int?>(null) }
    var picking by remember { mutableStateOf(System.getenv("FURROW_DEV_OPEN_VERSIONS") == "1") }
    // The info dialog: details, full cast and crew, and the file that would play.
    var showingInfo by remember { mutableStateOf(false) }
    // A "Mark season watched" write in flight.
    var markingSeason by remember { mutableStateOf(false) }
    val next = if (m.isSeries) nextEpisode(episodes) else null
    val options = remember(item, next) {
        (if (m.isSeries) next?.files?.map { it.toOption() } else item.versions.map { it.toOption() }).orEmpty().sortedBest()
    }
    val lastFile = if (m.isSeries) next?.userData?.lastFileId else item.userData?.lastFileId
    // The copy last played wins only under Settings → Video → Preferred version: Last played.
    val preferLast = remember { koin.get<dev.furrow.app.ui.UiPrefs>().preferredVersion == "last" }
    val selected = chooseVersion(options, preferredShort, lastFile.takeIf { preferLast }, preferredFileId)
    fun episodeFile(e: EpisodeListItem): Int? = chooseVersion(e.files.map { it.toOption() }, preferredShort, e.userData?.lastFileId?.takeIf { preferLast }, preferredFileId)?.fileId
    // A series' Play button appears once its episodes load; focus it then, once per visit
    // (picking another season keeps focus on the season pills).
    // Not when opened at an episode: focusing Play would scroll back to the top.
    val playFocus = rememberInitialFocus(focusEpisode == null && (!m.isSeries || next != null))

    Box(Modifier.fillMaxSize().background(Furrow.Black)) {
        // The backdrop fills the page, darkened toward the text on the left and into black at the
        // bottom, where the rows below the heading scroll over it.
        Artwork(m.backdropUrl, m.backdropThumbhash, "", Modifier.fillMaxSize().then(if (m.blurBackdrop) Modifier.blur(40.dp) else Modifier),
            showTitleTile = false, alignment = Alignment.TopCenter)
        Box(Modifier.fillMaxSize().background(Brush.horizontalGradient(0f to Color.Black.copy(alpha = 0.94f), 0.30f to Color.Black.copy(alpha = 0.78f), 0.55f to Color.Black.copy(alpha = 0.20f), 0.75f to Color.Transparent)))
        Box(Modifier.fillMaxSize().background(Brush.verticalGradient(0.40f to Color.Transparent, 0.80f to Color.Black.copy(alpha = 0.85f), 1f to Color.Black)))
        // Scrolled past the heading, the backdrop sinks into the dark so the episodes and rows read clearly.
        val sunk by remember(listState) { derivedStateOf { backdropDim(listState.firstVisibleItemIndex, listState.firstVisibleItemScrollOffset) } }
        Box(Modifier.fillMaxSize().graphicsLayer { alpha = sunk }.background(Color.Black))

        LazyColumn(Modifier.fillMaxSize(), state = listState, contentPadding = PaddingValues(bottom = 96.dp)) {
            item {
                Column(Modifier.padding(start = 64.dp, top = 100.dp, end = 64.dp).widthIn(max = 860.dp), verticalArrangement = Arrangement.spacedBy(16.dp)) {
                    // An episode names its show and season above its title, each opening the show's page.
                    showTrail(item)?.let { trail ->
                        ShowTrailLinks(trail, onShow = { onOpenShow(trail.seriesId, null, null) },
                            onSeason = { onOpenShow(trail.seriesId, trail.season, item.contentId) })
                    }
                    if (m.logoUrl != null) {
                        Artwork(m.logoUrl, null, m.title, Modifier.padding(bottom = 10.dp).height(150.dp).widthIn(max = 560.dp).fillMaxWidth(), contentScale = ContentScale.Fit, showTitleTile = false, alignment = Alignment.CenterStart)
                    } else {
                        Text(m.title, color = Color.White, fontSize = 62.sp, fontWeight = FontWeight.ExtraBold, lineHeight = 66.sp, letterSpacing = (-0.5).sp,
                            modifier = Modifier.padding(bottom = 6.dp))
                    }
                    if (m.metaLine.isNotBlank()) Text(m.metaLine, color = Furrow.Text2, fontSize = 18.sp, fontWeight = FontWeight.Medium)
                    if (m.ratings.isNotEmpty()) RatingsLine(m.ratings)
                    m.tagline?.let { Text(it, color = Furrow.Text, fontSize = 19.sp, fontStyle = FontStyle.Italic) }
                    m.overview?.let { Text(it, color = Furrow.Text.copy(alpha = 0.9f), fontSize = 18.sp, lineHeight = 28.sp, maxLines = 3, overflow = TextOverflow.Ellipsis,
                        modifier = Modifier.widthIn(max = 780.dp)) }
                    Spacer(Modifier.height(10.dp))
                    // The buttons may be wider than the text column above them: squeezed, a chip's label wrapped letter by letter.
                    Row(Modifier.wrapContentWidth(Alignment.Start, unbounded = true), horizontalArrangement = Arrangement.spacedBy(12.dp),
                        verticalAlignment = Alignment.CenterVertically) {
                        // The main things stay in the row, as on Silo's other desktop apps; the rest is under More.
                        if (m.isSeries) {
                            if (next != null) {
                                val resume = next.userData.resumePosition() != null
                                PrimaryButton(Icons.Filled.PlayArrow, playEpisodeLabel(resume, next.displayLabel(), next.episodeNumber, startsSeries = next == episodes.firstOrNull() && season == seasons.firstOrNull { !it.isSpecials }?.seasonNumber),
                                    Modifier.focusRequester(playFocus)) { onPlay(next.contentId, false, selected?.fileId) }
                                if (resume) ToggleChip(Icons.Filled.Replay, "Start ${next.displayLabel()} over", on = false) { onPlay(next.contentId, true, selected?.fileId) }
                            }
                        } else {
                            PrimaryButton(Icons.Filled.PlayArrow, m.playLabel, Modifier.focusRequester(playFocus)) { onPlay(contentId, false, selected?.fileId) }
                            if (m.canPlayFromStart) ToggleChip(Icons.Filled.Replay, "Play from beginning", on = false) { onPlay(contentId, true, selected?.fileId) }
                        }
                        ActionButton(Icons.Outlined.Info, "Info") { showingInfo = true }
                        val more = buildList {
                            watchlist.value?.let { on ->
                                add(MoreAction(if (on) Icons.Filled.Bookmark else Icons.Outlined.BookmarkBorder, if (on) "Remove from watchlist" else "Add to watchlist") { scope.launch { watchlist.toggle() } })
                            }
                            if (watchPartyOffered) (if (m.isSeries) next?.contentId?.let { it to "episode" } else contentId to "movie")?.let { (id, type) ->
                                add(MoreAction(dev.furrow.app.watchparty.WatchPartyIcon, "Start a Watch Party") {
                                    onWatchTogether(org.siloserver.silo.viewmodel.WatchPartyItem(id, type, m.title, fileId = selected?.fileId.takeIf { !m.isSeries }))
                                })
                            }
                            if (downloadsOffered) {
                                val saved = downloadRows.firstOrNull { it.sidecar.record.mediaFileId == selected?.fileId }
                                val spec = selected?.fileId?.let { file -> if (m.isSeries) next?.let { episodeSpec(contentId, m.title, it, file) } else movieSpec(contentId, file, m.title, item.year) }
                                if (spec != null) add(MoreAction(androidx.compose.material.icons.Icons.Outlined.FileDownload, downloadLabel(saved, next)) {
                                    if (saved == null) scope.launch { downloadProblem = downloads.request(spec, downloadQuality()) }
                                })
                            }
                            if (options.size > 1 && selected != null) add(MoreAction(Icons.Outlined.Layers, "Versions (${options.size})") { picking = true })
                            shuffle?.let { start -> add(MoreAction(Icons.Filled.Shuffle, "Shuffle", onClick = start)) }
                        }
                        favorite.value?.let { on ->
                            ToggleChip(if (on) Icons.Filled.Favorite else Icons.Outlined.FavoriteBorder, if (on) "Favorite" else "Add to favorites", on) { scope.launch { favorite.toggle() } }
                        }
                        watched.value?.let { on ->
                            ToggleChip(if (on) Icons.Filled.CheckCircle else Icons.Outlined.CheckCircle, if (on) "Watched" else "Mark as watched", on) { scope.launch { watched.toggle() } }
                        }
                        StarRating(rating) { stars ->
                            val before = rating
                            val next = nextRating(before, stars)
                            rating = next
                            ratingFailed = false
                            scope.launch { if (!actions.setRating(contentId, next)) { rating = before; ratingFailed = true } }
                        }
                        if (more.isNotEmpty()) MoreMenu(more)
                    }
                    if (options.size == 1 && selected != null) {
                        Text("Available version: ${selected.detail}", color = Furrow.Text3, fontSize = 15.sp)
                    }
                    downloadProblem?.let { Text("Couldn't start the download: $it", color = Furrow.Error, fontSize = 17.sp) }
                    if (watchlist.failed || favorite.failed || watched.failed || ratingFailed) {
                        Text("Couldn't save that change on the server. Try again.", color = Furrow.Error, fontSize = 17.sp)
                    }
                }
            }
            if (m.isSeries && seasons.isNotEmpty()) {
                item {
                    SectionTitle("Seasons", Modifier.padding(top = 56.dp))
                    ArrowRow(contentPadding = PaddingValues(horizontal = 64.dp, vertical = 10.dp), horizontalArrangement = Arrangement.spacedBy(20.dp), arrowOffsetY = 0.dp) {
                        items(seasons, key = { it.contentId }) { s ->
                            SeasonCard(s, selected = s.seasonNumber == season) { onSeason(s.seasonNumber) }
                        }
                    }
                    ArrowRow(contentPadding = PaddingValues(horizontal = 64.dp), horizontalArrangement = Arrangement.spacedBy(12.dp), modifier = Modifier.padding(top = 18.dp, bottom = 16.dp)) {
                        if (downloadsOffered && episodes.isNotEmpty()) item(key = "download-season") {
                            Pill("Download season") {
                                scope.launch {
                                    episodes.forEach { e -> episodeFile(e)?.let { file ->
                                        if (downloads.forFile(file) == null) downloads.request(episodeSpec(contentId, m.title, e, file), downloadQuality())?.let { downloadProblem = it }
                                    } }
                                }
                            }
                        }
                        // The whole season at once (the server marks every episode of it).
                        val current = seasons.firstOrNull { it.seasonNumber == season }
                        if (current != null && episodes.isNotEmpty()) item(key = "mark-season") {
                            val allWatched = seasonAllWatched(episodes)
                            Pill(if (markingSeason) "Saving…" else if (allWatched) "Mark season unwatched" else "Mark season watched") {
                                if (!markingSeason) scope.launch {
                                    markingSeason = true
                                    if (actions.setWatched(current.contentId, !allWatched)) onEpisodesChanged()
                                    markingSeason = false
                                }
                            }
                        }
                    }
                }
                if (episodes.isNotEmpty()) item(key = "episodes") {
                    // "Go to show" brings its episode into view, with the one before it showing too.
                    LaunchedEffect(episodes, focusEpisode) {
                        val i = episodes.indexOfFirst { it.contentId == focusEpisode }
                        if (i >= 0) episodeRowState.scrollToItem(episodeRowStart(i))
                    }
                    Row(Modifier.fillMaxWidth().padding(top = 28.dp, end = 64.dp), verticalAlignment = Alignment.Bottom) {
                        SectionTitle("Episodes", Modifier.weight(1f))
                        Text(if (episodes.size == 1) "1 total" else "${episodes.size} total", color = Furrow.Text3, fontSize = 14.sp,
                            modifier = Modifier.padding(bottom = 18.dp))
                    }
                    val spoilers = dev.furrow.app.settings.LocalProfileUi.current.spoilers
                    ArrowRow(state = episodeRowState, contentPadding = PaddingValues(horizontal = 64.dp, vertical = 10.dp),
                        horizontalArrangement = Arrangement.spacedBy(20.dp), arrowOffsetY = 50.dp) {
                        items(episodes, key = { it.contentId }) { e ->
                            val row = e.toRow(spoilers)
                            // Right-click: play from the beginning, catch up to this episode (earlier seasons too), or flip just this one.
                            androidx.compose.foundation.ContextMenuArea(items = {
                                val watchedNow = e.userData?.played == true
                                listOfNotNull(
                                    row.progress?.let { androidx.compose.foundation.ContextMenuItem("Play from beginning") { onPlay(e.contentId, true, episodeFile(e)) } },
                                    androidx.compose.foundation.ContextMenuItem("Mark watched up to here") {
                                        scope.launch {
                                            val targets = upToHereTargets(seasons, season, episodes, e.contentId)
                                            var changed = false
                                            targets.forEach { id -> if (actions.setWatched(id, true)) changed = true }
                                            if (changed) onEpisodesChanged()
                                        }
                                    },
                                    androidx.compose.foundation.ContextMenuItem(if (watchedNow) "Mark as unwatched" else "Mark as watched") {
                                        scope.launch { if (actions.setWatched(e.contentId, !watchedNow)) onEpisodesChanged() }
                                    },
                                )
                            }) {
                                EpisodeCard(row, highlighted = e.contentId == focusEpisode,
                                    onToggleWatched = { now -> actions.setWatched(e.contentId, now).also { if (it) onEpisodesChanged() } },
                                    onPlay = { onPlay(e.contentId, false, episodeFile(e)) }) {
                                    onOpen(e.contentId)
                                }
                            }
                        }
                    }
                }
            }
            boxSet?.takeIf { it.items.isNotEmpty() }?.let { set ->
                item {
                    val cards = remember(set) {
                        listOf(set.boxSet.toCard()) + set.items.map { it.toCard().let { c -> if (c.openTarget == contentId) c.copy(caption = "This film") else c } }
                    }
                    Box(Modifier.padding(top = 56.dp)) {
                        dev.furrow.app.browse.CardRow("Box set · ${set.boxSet.title}", cards,
                            onOpen = { if (it.openTarget != contentId) onOpen(it.openTarget) }, onFocus = {})
                    }
                }
            }
            // Collections, studios and networks share one compact row of chips: the collections'
            // own posters are mostly generic list art, which made a full poster row look busy.
            val links = alsoInLinks(collections, item.studios, item.networks)
            if (links.isNotEmpty()) item(key = "also-in") {
                Column(Modifier.padding(top = 48.dp), verticalArrangement = Arrangement.spacedBy(14.dp)) {
                    Text("Also in", color = Furrow.Text, fontSize = 23.sp, fontWeight = FontWeight.SemiBold,
                        modifier = Modifier.padding(horizontal = 64.dp))
                    // Wrapped rather than a scrolling row: collections arrive after the studios, and a
                    // scrolling row kept its place on the studio chip, pushing the new chips off its left edge.
                    FlowRow(Modifier.padding(horizontal = 64.dp), horizontalArrangement = Arrangement.spacedBy(10.dp),
                        verticalArrangement = Arrangement.spacedBy(10.dp)) {
                        links.forEach { link ->
                            key(link.key) {
                                LinkChip(link.kind.icon(), link.label, link.detail) {
                                    when (val target = link.target) {
                                        is AlsoInTarget.Collection -> onCollection(target.collection)
                                        is AlsoInTarget.Facet -> onStudioNetwork(link.label, target.facet)
                                    }
                                }
                            }
                        }
                    }
                }
            }
            val trailers = trailerRailEntries(item)
            if (trailers.isNotEmpty()) {
                item {
                    TrailerRail(trailers, onPlayLocal = { id, file -> onPlay(id, false, file) },
                        onPlayRemote = { entry ->
                        val trailer = dev.furrow.app.nav.Trailer(youtubeWatchUrl(entry.video.siteKey), entry.title.text())
                        if (dev.furrow.app.playback.TrailerTools.ready()) onTrailer(trailer) else settingUpTrailer = trailer
                    })
                }
            }
            if (m.cast.isNotEmpty()) {
                item {
                    SectionTitle("Cast", Modifier.padding(top = 56.dp))
                    ArrowRow(contentPadding = PaddingValues(horizontal = 64.dp, vertical = 8.dp), horizontalArrangement = Arrangement.spacedBy(16.dp), arrowOffsetY = 0.dp) {
                        items(m.cast) { c -> CastView(c, onOpen = c.personId?.let { id -> { onPerson(id, c.name) } }) }
                    }
                }
            }
            if (similar.isNotEmpty()) {
                item {
                    Box(Modifier.padding(top = 56.dp)) {
                        dev.furrow.app.browse.CardRow("More like this", similar, onOpen = { onOpen(it.openTarget) }, onFocus = {})
                    }
                }
            }
        }
        if (showingInfo) {
            val file = item.versions.firstOrNull { it.fileId == selected?.fileId } ?: item.versions.firstOrNull()
            TitleInfoDialog(m.title, remember(item, file) { titleInfoSections(item, file) }, onDismiss = { showingInfo = false })
        }
        settingUpTrailer?.let { trailer ->
            TrailerSetupDialog(onReady = { settingUpTrailer = null; onTrailer(trailer) }, onCancel = { settingUpTrailer = null })
        }
        if (selected != null) {
            VersionPicker(options, selected.fileId, onPick = {
                preferredFileId = it.fileId; preferredShort = it.short; picking = false
            }, onDismiss = { picking = false }, visible = picking, returnFocus = playFocus)
        }
    }
}

/** The title page's main button: amber, the one thing to press; white while focused or hovered. */
@Composable
private fun PrimaryButton(icon: ImageVector, label: String, modifier: Modifier = Modifier, onClick: () -> Unit) {
    val interaction = remember { MutableInteractionSource() }
    val active = interaction.isActive()
    Row(
        modifier.height(ButtonHeight).clip(RoundedCornerShape(ButtonHeight / 2))
            .background(if (active) Color.White else Furrow.Amber)
            .hoverable(interaction).pointerHoverIcon(PointerIcon.Hand).clickable(interaction, indication = null, onClick = onClick)
            .padding(start = 18.dp, end = 26.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Icon(icon, null, tint = Color.Black, modifier = Modifier.size(28.dp))
        Spacer(Modifier.width(8.dp))
        Text(label, color = Color.Black, fontSize = 18.sp, fontWeight = FontWeight.Bold, maxLines = 1, softWrap = false)
    }
}

/** What the series' play button says: where it picks up, or that it starts the show. */
internal fun playEpisodeLabel(resume: Boolean, label: String, episodeNumber: Int, startsSeries: Boolean): String = when {
    resume -> "Resume $label"
    startsSeries -> "Start from Episode $episodeNumber"
    else -> "Play $label"
}

/** How dark the backdrop gets: clear at the top, deepening over the first 700 px of scrolling to 80%. */
internal fun backdropDim(firstVisibleIndex: Int, firstVisibleOffset: Int): Float =
    0.8f * if (firstVisibleIndex > 0) 1f else (firstVisibleOffset / 700f).coerceIn(0f, 1f)

/** Every button in the title page's row shares this height. */
private val ButtonHeight = 54.dp

/** A quieter button beside [PrimaryButton]: dark glass with a hairline edge; white while focused or hovered. */
@Composable
internal fun ActionButton(icon: ImageVector, label: String, modifier: Modifier = Modifier, onClick: () -> Unit) {
    val interaction = remember { MutableInteractionSource() }
    val active = interaction.isActive()
    val shape = RoundedCornerShape(ButtonHeight / 2)
    Row(
        modifier.height(ButtonHeight).clip(shape)
            .background(if (active) Color.White else Color.White.copy(alpha = 0.10f))
            .then(if (active) Modifier else Modifier.border(1.dp, Color.White.copy(alpha = 0.10f), shape))
            .hoverable(interaction).pointerHoverIcon(PointerIcon.Hand).clickable(interaction, indication = null, onClick = onClick)
            .padding(start = 18.dp, end = 24.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Icon(icon, null, tint = if (active) Color.Black else Color.White, modifier = Modifier.size(24.dp))
        Spacer(Modifier.width(10.dp))
        Text(label, color = if (active) Color.Black else Color.White, fontSize = 17.sp, fontWeight = FontWeight.SemiBold, maxLines = 1, softWrap = false)
    }
}

/** IMDb, TMDB and other outside ratings: each source's name in its own colour, then its score. */
@Composable
private fun RatingsLine(ratings: List<org.siloserver.silo.model.catalog.DisplayRating>) {
    Row(horizontalArrangement = Arrangement.spacedBy(20.dp), verticalAlignment = Alignment.CenterVertically) {
        ratings.forEach { r ->
            Row(verticalAlignment = Alignment.CenterVertically, modifier = Modifier.semantics(mergeDescendants = true) {}) {
                Text(r.name, color = ratingColor(r.source, r.name), fontSize = 15.sp, fontWeight = FontWeight.ExtraBold, letterSpacing = 0.5.sp)
                Spacer(Modifier.width(7.dp))
                Text(r.display, color = Furrow.Text, fontSize = 16.sp, fontWeight = FontWeight.SemiBold)
            }
        }
    }
}

/** The colour each ratings source is known by; neutral for any other. */
internal fun ratingColor(source: String, name: String): Color = when {
    source == "imdb" -> Color(0xFFF5C518)
    source == "tmdb" -> Color(0xFF01B4E4)
    "tomato" in name.lowercase() || source.startsWith("rt") -> Color(0xFFFA320A)
    else -> Furrow.Text2
}

/**
 * A round icon button for an on/off setting (watchlist, favorite, watched).
 * Its label slides out while it's hovered or focused; [on] fills it amber-on-white.
 */
@Composable
private fun ToggleChip(icon: ImageVector, label: String, on: Boolean, onClick: () -> Unit) {
    val interaction = remember { MutableInteractionSource() }
    val active = interaction.isActive()
    val shape = RoundedCornerShape(ButtonHeight / 2)
    Row(
        Modifier.height(ButtonHeight).widthIn(min = ButtonHeight).clip(shape)
            .background(if (active) Color.White else Color.White.copy(alpha = 0.10f))
            .then(if (active) Modifier else Modifier.border(1.dp, Color.White.copy(alpha = 0.10f), shape))
            .semantics { contentDescription = label }
            .hoverable(interaction).pointerHoverIcon(PointerIcon.Hand).clickable(interaction, indication = null, onClick = onClick)
            .animateContentSize()
            .padding(horizontal = 15.dp),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.Center,
    ) {
        Icon(icon, null, tint = when { active -> Color.Black; on -> Furrow.Amber; else -> Color.White }, modifier = Modifier.size(24.dp))
        if (active) {
            Spacer(Modifier.width(10.dp))
            Text(label, color = Color.Black, fontSize = 16.sp, fontWeight = FontWeight.SemiBold, maxLines = 1, softWrap = false, modifier = Modifier.padding(end = 8.dp))
        }
    }
}

/** One entry in the title page's More menu. */
internal class MoreAction(val icon: ImageVector, val label: String, val onClick: () -> Unit)

/** The round ⋮ button at the end of the title page's row, with the actions that don't need a button of their own. */
@Composable
private fun MoreMenu(actions: List<MoreAction>) {
    var open by remember { mutableStateOf(false) }
    Box {
        ToggleChip(Icons.Filled.MoreVert, "More", on = false) { open = true }
        androidx.compose.material3.DropdownMenu(open, onDismissRequest = { open = false },
            containerColor = Color(0xFF16171B), shape = RoundedCornerShape(12.dp),
            border = androidx.compose.foundation.BorderStroke(1.dp, Color.White.copy(alpha = 0.10f))) {
            actions.forEach { a ->
                androidx.compose.material3.DropdownMenuItem(
                    text = { Text(a.label, color = Furrow.Text, fontSize = 16.sp) },
                    leadingIcon = { Icon(a.icon, null, tint = Furrow.Text2, modifier = Modifier.size(22.dp)) },
                    onClick = { open = false; a.onClick() },
                    modifier = Modifier.pointerHoverIcon(PointerIcon.Hand),
                )
            }
        }
    }
}

internal enum class AlsoInKind { Collection, Studio, Network }

internal sealed interface AlsoInTarget {
    data class Collection(val collection: CatalogItemCollection) : AlsoInTarget
    data class Facet(val facet: CatalogFacet) : AlsoInTarget
}

internal data class AlsoInLink(val key: String, val kind: AlsoInKind, val label: String, val detail: String?, val target: AlsoInTarget)

/** The "Also in" chips: the title's collections first, then its studios and networks, without repeats. */
internal fun alsoInLinks(collections: List<CatalogItemCollection>, studios: List<String>, networks: List<String>): List<AlsoInLink> {
    fun names(list: List<String>) = list.map(String::trim).filter(String::isNotEmpty).distinct()
    val fromCollections = collections.distinctBy { "${it.source}:${it.id}" }.map {
        AlsoInLink("collection:${it.source}:${it.id}", AlsoInKind.Collection, it.title,
            it.itemCount?.let { n -> if (n == 1) "1 title" else "$n titles" }, AlsoInTarget.Collection(it))
    }
    val fromStudios = names(studios).map { AlsoInLink("studio:$it", AlsoInKind.Studio, it, "Studio", AlsoInTarget.Facet(CatalogFacet.Studio)) }
    val fromNetworks = names(networks).map { AlsoInLink("network:$it", AlsoInKind.Network, it, "Network", AlsoInTarget.Facet(CatalogFacet.Network)) }
    return fromCollections + fromStudios + fromNetworks
}

private fun AlsoInKind.icon(): ImageVector = when (this) {
    AlsoInKind.Collection -> Icons.Outlined.CollectionsBookmark
    AlsoInKind.Studio -> Icons.Outlined.Movie
    AlsoInKind.Network -> Icons.Outlined.LiveTv
}

/** A compact link: icon, name and a muted detail. Inverts to white on hover or focus, like [Pill]. */
@Composable
private fun LinkChip(icon: ImageVector, label: String, detail: String?, onClick: () -> Unit) {
    val interaction = remember { MutableInteractionSource() }
    val active = interaction.isActive()
    Row(
        Modifier.height(48.dp).clip(RoundedCornerShape(24.dp))
            .background(if (active) Color.White else Color.White.copy(alpha = 0.08f))
            .semantics { contentDescription = listOfNotNull(label, detail).joinToString(", ") }
            .hoverable(interaction).pointerHoverIcon(PointerIcon.Hand).clickable(interaction, indication = null, onClick = onClick)
            .padding(start = 16.dp, end = 20.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Icon(icon, null, tint = if (active) Color.Black else Furrow.Text2, modifier = Modifier.size(20.dp))
        Spacer(Modifier.width(10.dp))
        Text(label, color = if (active) Color.Black else Furrow.Text, fontSize = 17.sp, maxLines = 1, softWrap = false)
        detail?.let {
            Text("  ·  $it", color = if (active) Color.Black.copy(alpha = 0.6f) else Furrow.Text2.copy(alpha = 0.7f),
                fontSize = 15.sp, maxLines = 1, softWrap = false)
        }
    }
}

/** How wide an episode card is; its still is 16:9. */
private val EpisodeCardWidth = 320.dp

/**
 * One episode as a card in the season's row: its still (with progress, and a tick once watched),
 * then "S01E01 · Pilot", the air date and runtime, and a short summary. Clicking opens the episode's
 * page; pointed at, the still shows a play button and a watched toggle; right-click has the rest.
 */
@Composable
private fun EpisodeCard(e: EpisodeRow, highlighted: Boolean, onToggleWatched: suspend (Boolean) -> Boolean, onPlay: () -> Unit, onClick: () -> Unit) {
    val interaction = remember { MutableInteractionSource() }
    val active = interaction.isActive()
    val shape = RoundedCornerShape(10.dp)
    val watched = remember(e.id, e.watched) { OptimisticToggle(e.watched, onToggleWatched) }
    val scope = rememberCoroutineScope()
    val on = watched.value == true
    Column(Modifier.width(EpisodeCardWidth)) {
        Box(
            Modifier.size(EpisodeCardWidth, EpisodeCardWidth * 9f / 16f).focusCard(active, shape)
                // The episode "Go to show" came from.
                .then(if (highlighted && !active) Modifier.border(2.dp, Furrow.Amber, shape) else Modifier)
                .clip(shape)
                .hoverable(interaction).pointerHoverIcon(PointerIcon.Hand).clickable(interaction, indication = null, onClick = onClick),
        ) {
            Artwork(e.stillUrl, e.stillThumbhash, e.title, Modifier.fillMaxSize().then(if (e.blurStill) Modifier.blur(28.dp) else Modifier))
            e.progress?.let { p ->
                Box(Modifier.align(Alignment.BottomStart).fillMaxWidth().height(5.dp).background(Color.Black.copy(alpha = 0.55f))) {
                    Box(Modifier.fillMaxWidth(p).fillMaxHeight().background(Furrow.Amber))
                }
            }
            if (active) {
                val play = remember { MutableInteractionSource() }
                val playActive = play.isActive()
                Box(Modifier.align(Alignment.Center).size(56.dp).clip(CircleShape)
                    .background(if (playActive) Furrow.Amber else Color.Black.copy(alpha = 0.7f))
                    .hoverable(play).pointerHoverIcon(PointerIcon.Hand).clickable(play, indication = null, onClick = onPlay),
                    contentAlignment = Alignment.Center) {
                    Icon(Icons.Filled.PlayArrow, if (e.progress != null) "Resume" else "Play", tint = if (playActive) Color.Black else Color.White, modifier = Modifier.size(34.dp))
                }
                Box(Modifier.align(Alignment.TopEnd).padding(8.dp)) {
                    dev.furrow.app.browse.QuickActionButton(if (on) Icons.Filled.CheckCircle else Icons.Outlined.CheckCircle,
                        if (on) "Mark as unwatched" else "Mark as watched", on, size = 32.dp) { scope.launch { watched.toggle() } }
                }
            } else if (on) {
                Box(Modifier.align(Alignment.TopEnd).padding(8.dp).size(24.dp).clip(CircleShape).background(Color.Black.copy(alpha = 0.7f)),
                    contentAlignment = Alignment.Center) { Icon(Icons.Filled.Check, null, tint = Furrow.Amber, modifier = Modifier.size(16.dp)) }
            }
        }
        Spacer(Modifier.height(12.dp))
        Text(e.headline(), color = if (active) Color.White else Furrow.Text, fontSize = 16.sp, fontWeight = FontWeight.SemiBold,
            maxLines = 1, overflow = TextOverflow.Ellipsis)
        e.details()?.let { Text(it, color = Furrow.Text3, fontSize = 13.sp, maxLines = 1, modifier = Modifier.padding(top = 2.dp)) }
        e.overview?.let {
            Text(it, color = Furrow.Text2, fontSize = 13.sp, lineHeight = 19.sp, maxLines = 3, overflow = TextOverflow.Ellipsis,
                modifier = Modifier.padding(top = 8.dp))
        }
    }
}

/** The show and season an episode belongs to, for the links above its title. */
internal data class ShowTrail(val seriesId: String, val show: String, val season: Int?, val seasonLabel: String?)

/** An episode's way back to its show; null for anything else, or when the server doesn't say which show. */
internal fun showTrail(item: ItemDetail): ShowTrail? {
    if (item.type != "episode") return null
    val id = item.seriesId?.takeIf { it.isNotBlank() } ?: return null
    val season = item.seasonNumber
    return ShowTrail(id, item.seriesTitle?.takeIf { it.isNotBlank() } ?: "Show", season,
        season?.let { if (it == 0) "Specials" else "Season $it" })
}

/** "MobLand  ›  Season 2": each part a link to the show, the season one landing on this episode. */
@Composable
private fun ShowTrailLinks(trail: ShowTrail, onShow: () -> Unit, onSeason: () -> Unit) {
    Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(6.dp)) {
        TrailLink(trail.show, onShow)
        trail.seasonLabel?.let {
            Text("›", color = Furrow.Text3, fontSize = 17.sp)
            TrailLink(it, onSeason)
        }
    }
}

@Composable
private fun TrailLink(text: String, onClick: () -> Unit) {
    val interaction = remember { MutableInteractionSource() }
    val active = interaction.isActive()
    Text(text, color = if (active) Color.Black else Furrow.Text2, fontSize = 17.sp, fontWeight = FontWeight.Medium, maxLines = 1,
        overflow = TextOverflow.Ellipsis,
        modifier = Modifier.clip(RoundedCornerShape(6.dp)).background(if (active) Color.White else Color.Transparent)
            .hoverable(interaction).pointerHoverIcon(PointerIcon.Hand).clickable(interaction, indication = null, onClick = onClick)
            .padding(horizontal = 6.dp, vertical = 2.dp))
}

/** A heading over one of the title page's rows, set like Home's row titles. */
@Composable
internal fun SectionTitle(text: String, modifier: Modifier = Modifier) {
    Text(text, color = Furrow.Text, fontSize = 23.sp, fontWeight = FontWeight.SemiBold,
        modifier = modifier.padding(start = 64.dp, bottom = 16.dp))
}

/** "Season 1 · Specials" as the page and the season cards name them. */
internal fun seasonName(s: Season): String = s.title ?: if (s.seasonNumber == 0) "Specials" else "Season ${s.seasonNumber}"

/** "8 episodes"; null when the server doesn't say. */
internal fun episodeCountLabel(count: Int): String? = when {
    count <= 0 -> null
    count == 1 -> "1 episode"
    else -> "$count episodes"
}

/** One season: its poster with the name and episode count beneath; the season shown below is ringed in amber. */
@Composable
private fun SeasonCard(s: Season, selected: Boolean, onClick: () -> Unit) {
    val interaction = remember { MutableInteractionSource() }
    val active = interaction.isActive()
    val shape = RoundedCornerShape(10.dp)
    Column(
        Modifier.width(150.dp).hoverable(interaction).pointerHoverIcon(PointerIcon.Hand)
            .clickable(interaction, indication = null, onClick = onClick),
    ) {
        Box(
            Modifier.size(150.dp, 225.dp).focusCard(active, shape)
                .then(if (selected && !active) Modifier.border(2.dp, Furrow.Amber, shape) else Modifier).clip(shape),
        ) {
            Artwork(s.posterUrl, s.posterThumbhash, seasonName(s), Modifier.fillMaxSize())
            if (s.userData?.played == true) {
                Box(Modifier.align(Alignment.TopEnd).padding(8.dp).size(24.dp).clip(CircleShape).background(Color.Black.copy(alpha = 0.7f)),
                    contentAlignment = Alignment.Center) { Icon(Icons.Filled.Check, null, tint = Furrow.Amber, modifier = Modifier.size(16.dp)) }
            }
        }
        Spacer(Modifier.height(10.dp))
        Text(seasonName(s), color = if (selected) Furrow.Amber else if (active) Color.White else Furrow.Text, fontSize = 16.sp,
            fontWeight = FontWeight.SemiBold, maxLines = 1, overflow = TextOverflow.Ellipsis)
        episodeCountLabel(s.episodeCount)?.let { Text(it, color = Furrow.Text3, fontSize = 13.sp, maxLines = 1) }
    }
}

/** A cast member's portrait card; with [onOpen], clicking opens their other titles. */
@Composable
private fun CastView(c: CastCard, onOpen: (() -> Unit)?) {
    val interaction = remember { MutableInteractionSource() }
    val active = onOpen != null && interaction.isActive()
    val shape = RoundedCornerShape(10.dp)
    Column(
        Modifier.width(128.dp).then(
            if (onOpen != null) Modifier.hoverable(interaction).pointerHoverIcon(PointerIcon.Hand).clickable(interaction, indication = null, onClick = onOpen) else Modifier,
        ),
    ) {
        Box(Modifier.size(128.dp, 170.dp).focusCard(active, shape).clip(shape)) { Artwork(c.photoUrl, c.photoThumbhash, c.name, Modifier.fillMaxSize()) }
        Spacer(Modifier.height(10.dp))
        Text(c.name, color = if (active) Color.White else Furrow.Text, fontSize = 15.sp, fontWeight = FontWeight.Medium, maxLines = 1, overflow = TextOverflow.Ellipsis)
        c.role?.let { Text(it, color = Furrow.Text3, fontSize = 13.sp, maxLines = 1, overflow = TextOverflow.Ellipsis) }
    }
}

/** The list of copies to choose from, over a dim scrim; Esc or Back closes it. */
@Composable
internal fun VersionPicker(options: List<VersionOption>, selectedId: Int, onPick: (VersionOption) -> Unit, onDismiss: () -> Unit,
    visible: Boolean, returnFocus: FocusRequester) {
    var opened by remember { mutableStateOf(false) }
    LaunchedEffect(visible) {
        if (visible) opened = true
        else if (opened) { returnFocus.requestFocus(); opened = false }
    }
    if (!visible) return
    val first = remember { FocusRequester() }
    LaunchedEffect(Unit) { runCatching { first.requestFocus() } }
    Box(
        Modifier.fillMaxSize().background(Color.Black.copy(alpha = 0.6f)).onPreviewKeyEvent { e ->
            if (BackInput.isBack(e)) { onDismiss(); true } else false
        },
        contentAlignment = Alignment.Center,
    ) {
        // Clicking the dimmed page behind the list closes it.
        Box(Modifier.fillMaxSize().pointerInput(onDismiss) { detectTapGestures { onDismiss() } })
        Column(
            Modifier.width(820.dp).clip(RoundedCornerShape(18.dp)).background(Color(0xF2171717))
                .border(1.dp, Color.White.copy(alpha = 0.08f), RoundedCornerShape(18.dp))
                // A click on the list's own edges must not fall through to the page behind.
                .pointerInput(Unit) { detectTapGestures { } }.padding(vertical = 14.dp),
        ) {
            Text("VERSION", color = Furrow.Text3, fontSize = 15.sp, letterSpacing = 2.sp, modifier = Modifier.padding(horizontal = 28.dp, vertical = 12.dp))
            options.forEach { o ->
                val interaction = remember { MutableInteractionSource() }
                val active = interaction.isActive()
                val isSelected = o.fileId == selectedId
                Row(
                    Modifier.fillMaxWidth().heightIn(min = 64.dp)
                        .then(if (isSelected) Modifier.focusRequester(first) else Modifier)
                        .background(if (active) Color.White else if (isSelected) Color.White.copy(alpha = 0.08f) else Color.Transparent)
                        .hoverable(interaction).clickable(interaction, indication = null) { onPick(o) }
                        .padding(horizontal = 28.dp),
                    verticalAlignment = Alignment.CenterVertically,
                ) {
                    Box(Modifier.size(10.dp).clip(CircleShape).background(if (isSelected) Furrow.Amber else Color.Transparent))
                    Spacer(Modifier.width(20.dp))
                    Text(o.detail, color = if (active) Color.Black else if (isSelected) Color.White else Furrow.Text2, fontSize = 20.sp,
                        fontWeight = if (isSelected) FontWeight.SemiBold else FontWeight.Normal, maxLines = 1, overflow = TextOverflow.Ellipsis)
                }
            }
        }
    }
}

/** Movies and shows get a More like this row; episodes and other kinds don't. */
internal fun showsMoreLikeThis(type: String?): Boolean = type?.lowercase() in setOf("movie", "series", "show")

/** The server's similar titles as poster cards, without the title whose page this is. */
/** Choosing the stars already given takes the rating away. */
internal fun nextRating(current: Int?, chosen: Int): Int? = if (current == chosen) null else chosen

/** Your rating: five stars in a pill beside the buttons, each a stop for the keyboard and a controller. */
@Composable
private fun StarRating(rating: Int?, onChoose: (Int) -> Unit) {
    val shape = RoundedCornerShape(ButtonHeight / 2)
    Row(
        Modifier.height(ButtonHeight).clip(shape).background(Color.White.copy(alpha = 0.10f))
            .border(1.dp, Color.White.copy(alpha = 0.10f), shape).padding(horizontal = 10.dp),
        verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(2.dp),
    ) {
        (1..5).forEach { stars ->
            val interaction = remember { MutableInteractionSource() }
            val active = interaction.isActive()
            val filled = stars <= (rating ?: 0)
            Icon(
                if (filled) Icons.Filled.Star else Icons.Outlined.StarBorder,
                contentDescription = "$stars of 5 stars",
                tint = if (active) Color.White else if (filled) Furrow.Amber else Furrow.Text3,
                modifier = Modifier.size(32.dp).clip(CircleShape)
                    .background(if (active) Color.White.copy(alpha = 0.18f) else Color.Transparent)
                    .hoverable(interaction)
                    .clickable(interaction, indication = null) { onChoose(stars) }.padding(3.dp),
            )
        }
    }
}

internal fun moreLikeThis(items: List<org.siloserver.silo.model.catalog.BrowseItem>, contentId: String): List<dev.furrow.app.browse.CardModel> =
    items.filter { it.contentId != contentId }.distinctBy { it.contentId }.map { it.toCard() }

/** Where the seasons sit in the page's list: after the heading. "Go to show" scrolls here, so the episodes show beneath. */
internal const val SeasonsItemIndex = 1

/** The first card to show in the episode row for the season's episode [episodeIndex]: the one before it, so what came before shows too. */
internal fun episodeRowStart(episodeIndex: Int): Int = (episodeIndex - 1).coerceAtLeast(0)

