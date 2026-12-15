package dev.furrow.app.browse

import org.siloserver.silo.model.catalog.boxSetCard
import org.siloserver.silo.model.catalog.BrowseItem
import org.siloserver.silo.model.section.SectionItem

/** One card in a row or grid, plus what the marquee shows when it is focused. */
data class CardModel(
    val id: String,
    val title: String,
    val caption: String?,
    val imageUrl: String?,
    val thumbhash: String?,
    val landscape: Boolean,
    val progress: Float?,
    val watched: Boolean,
    val backdropUrl: String?,
    val backdropThumbhash: String?,
    val logoUrl: String?,
    val overview: String?,
    val metaLine: String,
    /** The content id to open (the detail page) or play. */
    val openTarget: String,
    /** The catalog type (movie, series, episode…), for the right-click menu; null for collections and requests. */
    val kind: String? = null,
    /** The Home row it sits in (continue_watching, next_up…), for "Remove from Continue Watching". */
    val homeRow: String? = null,
    /** The anchors a Home dismissal needs: when the progress was saved, and the episode's series. */
    val progressUpdatedAt: String? = null,
    val seriesId: String? = null,
    /** An episode's season, so "Go to show" opens the show on it. */
    val seasonNumber: Int? = null,
    /** Why the server put it in Continue Watching: "in_progress", or "next_up" for the next episode of a show. */
    val itemSource: String? = null,
    /** Whether the title is on the profile's watchlist (the server's user state), for the right-click menu. */
    val inWatchlist: Boolean = false,
    /** What the poster badges show (resolution, ratings…); null when the item carries none. */
    val badges: org.siloserver.silo.overlays.OverlayData? = null,
    /** Whether the title is one of the profile's favorites, for the poster's shortcut button. */
    val favorite: Boolean = false,
    /** For an episode the profile hasn't started: spoiler settings may hide its picture and description. */
    val unwatchedEpisode: Boolean = false,
    /** Whether the picture shown is a still from the episode itself; null when the server doesn't say. */
    val imageIsStill: Boolean? = null,
    /** A third line under wide cards: how much is left ("13 min left"), or "Next episode". */
    val detail: String? = null,
    /** The caption is a poster's year and kind ("2021 · SERIES"), set in small spaced capitals. */
    val captionIsYearAndKind: Boolean = false,
    /** A series or season's episodes watched and not yet watched, when the server sent them. */
    val watchedCount: Int? = null,
    val unplayedCount: Int? = null,
)

/** "13 min left", "1h 5m left"; null without a position partway through. */
fun timeLeft(position: Double?, duration: Double?): String? {
    if (position == null || duration == null || position <= 0 || duration <= 0 || position >= duration) return null
    val minutes = kotlin.math.ceil((duration - position) / 60).toInt().coerceAtLeast(1)
    return if (minutes >= 60) "${minutes / 60}h ${minutes % 60}m left" else "$minutes min left"
}

/** What a series or movie poster says under its title: the year, and "Series" for a show. */
internal fun yearAndKind(type: String, year: Int): String? =
    listOfNotNull(year.takeIf { it > 0 }?.toString(), "Series".takeIf { type in setOf("series", "show") }).joinToString(" · ").ifBlank { null }

/** The picture is blurred when the profile hides unwatched episodes' pictures. */
fun CardModel.hidesImage(prefs: org.siloserver.silo.model.settings.EpisodeSpoilerPrefs): Boolean =
    unwatchedEpisode && prefs.hidesImage(true, imageIsStill)

/** The description is withheld when the profile hides unwatched episodes' descriptions. */
fun CardModel.hidesOverview(prefs: org.siloserver.silo.model.settings.EpisodeSpoilerPrefs): Boolean =
    unwatchedEpisode && prefs.hidesOverview(true)

fun isProgressRow(sectionType: String): Boolean =
    sectionType in setOf("continue_watching", "in_progress", "next_up", "up_next")

/** The line over Home's banner: "2018 · IMDb 8.0 · Drama · Action · 2h 5m · TV-MA", leaving out what's unknown. */
internal fun cardMetaLine(year: Int, imdb: Double?, genres: List<String>, runtime: Int?, rating: String?): String =
    (listOfNotNull(year.takeIf { it > 0 }?.toString(), imdb?.takeIf { it > 0 }?.let { "IMDb " + String.format(java.util.Locale.ROOT, "%.1f", it) }) +
        genres.filter { it.isNotBlank() }.take(2) + listOfNotNull(formatRuntime(runtime), rating?.takeIf { it.isNotBlank() })).joinToString(" · ")

/**
 * The episodes left to show in a poster's corner, as on Silo's other apps: a series or season
 * the profile has started and not finished; one not started too when [unstarted] is on
 * (the profile's "Episode counts on unstarted shows"). Null for a watched title or a wide card.
 */
fun CardModel.episodesLeft(watched: Boolean, unstarted: Boolean): Int? {
    if (watched || landscape) return null
    val left = unplayedCount ?: return null
    if (left <= 0) return null
    return left.takeIf { (watchedCount ?: 0) > 0 || unstarted }
}

/** "2h 35m", "48m". */
fun formatRuntime(minutes: Int?): String? = minutes?.takeIf { it > 0 }?.let { if (it >= 60) "${it / 60}h ${it % 60}m" else "${it}m" }

private fun progressOf(position: Double?, duration: Double?): Float? =
    if (position != null && duration != null && position > 0 && duration > 0) (position / duration).coerceIn(0.0, 1.0).toFloat() else null

private fun card(
    id: String, type: String, title: String, seriesTitle: String?, season: Int?, episode: Int?, year: Int,
    runtime: Int?, rating: String?, overview: String?, position: Double?, duration: Double?,
    posterUrl: String?, posterThumbhash: String?, backdropUrl: String?, backdropThumbhash: String?, logoUrl: String?,
    played: Boolean, landscape: Boolean, inWatchlist: Boolean = false,
    badges: org.siloserver.silo.overlays.OverlayData? = null, favorite: Boolean = false, imageIsStill: Boolean? = null,
    episodeLabels: String? = null, airDate: String? = null, imdb: Double? = null, genres: List<String> = emptyList(),
): CardModel {
    val isEpisode = type == "episode" && seriesTitle != null
    val image = if (landscape) backdropUrl ?: posterUrl else posterUrl
    val hash = if (landscape && backdropUrl != null) backdropThumbhash else posterThumbhash
    return CardModel(
        id = id,
        title = if (isEpisode) seriesTitle else title,
        caption = if (type == "episode") episodeLabel(season, episode, episodeLabels, airDate)?.let {
            if (isEpisode && title.isNotBlank()) "$it · $title" else it
        } ?: title.takeIf { isEpisode } else yearAndKind(type, year),
        imageUrl = image,
        thumbhash = hash,
        landscape = landscape,
        progress = progressOf(position, duration),
        watched = played,
        backdropUrl = backdropUrl,
        backdropThumbhash = backdropThumbhash,
        logoUrl = logoUrl,
        overview = overview,
        metaLine = cardMetaLine(year, imdb, genres, runtime, rating),
        openTarget = id,
        kind = type,
        inWatchlist = inWatchlist,
        badges = badges,
        favorite = favorite,
        unwatchedEpisode = type == "episode" && org.siloserver.silo.model.settings.EpisodeSpoilers.isUnwatched(played, null, position),
        imageIsStill = imageIsStill,
        detail = if (landscape) timeLeft(position, duration) else null,
        captionIsYearAndKind = type != "episode",
    )
}

fun SectionItem.toCard(landscape: Boolean): CardModel = card(
    contentId, type, title, seriesTitle, seasonNumber, episodeNumber, year, runtime, contentRating, overview,
    positionSeconds, durationSeconds, posterUrl, posterThumbhash, backdropUrl, backdropThumbhash, logoUrl,
    userState?.played == true, landscape, inWatchlist = userState?.inWatchlist == true,
    badges = org.siloserver.silo.overlays.OverlayDataExtractor.fromSectionItem(this), favorite = userState?.isFavorite == true,
    imageIsStill = org.siloserver.silo.model.settings.EpisodeSpoilers.selectedImageIsStill(this).takeIf { landscape } ?: posterIsEpisodeStill,
    episodeLabels = episodeLabels, airDate = airDate, imdb = ratingImdb, genres = genres,
).let { c ->
    c.copy(watchedCount = userState?.watchedCount, unplayedCount = userState?.unplayedCount, progressUpdatedAt = progressUpdatedAt, seriesId = seriesId, seasonNumber = seasonNumber, itemSource = itemSource,
        detail = c.detail ?: "Next episode".takeIf { landscape && itemSource == "next_up" })
}

fun BrowseItem.toCard(): CardModel = boxSetCard?.toCard() ?: card(
    contentId, type, title, seriesTitle, seasonNumber, episodeNumber, year, runtime, contentRating, overview,
    positionSeconds, durationSeconds, posterUrl, posterThumbhash, backdropUrl, backdropThumbhash, logoUrl = null,
    played = userState?.played == true, landscape = false, inWatchlist = userState?.inWatchlist == true,
    badges = org.siloserver.silo.overlays.OverlayDataExtractor.fromBrowseItem(this), favorite = userState?.isFavorite == true,
    imageIsStill = posterIsEpisodeStill,
    episodeLabels = episodeLabels, airDate = airDate, imdb = ratingImdb, genres = genres,
).copy(seriesId = seriesId, seasonNumber = seasonNumber, watchedCount = userState?.watchedCount, unplayedCount = userState?.unplayedCount)
