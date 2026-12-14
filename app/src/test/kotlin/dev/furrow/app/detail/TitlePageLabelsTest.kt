package dev.furrow.app.detail

import org.siloserver.silo.model.catalog.ItemDetail
import org.siloserver.silo.model.catalog.Season
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNull

class TitlePageLabelsTest {
    @Test fun aSeriesShowsTheYearsItRan() {
        assertEquals("2018–2023", yearsOnAir(2018, "2023-07-14"))
        assertEquals("2018", yearsOnAir(2018, "2018-11-30"))
        assertEquals("2018", yearsOnAir(2018, null))
        assertNull(yearsOnAir(0, "2023-07-14"))
        val m = ItemDetail(contentId = "s", type = "series", title = "Jack Ryan", year = 2018, lastAirDate = "2023-07-14", seasonCount = 4).toDetailModel()
        assertEquals("2018–2023 · 4 seasons", m.metaLine)
    }

    @Test fun outsideRatingsReachTheModel() {
        val m = ItemDetail(contentId = "s", type = "series", title = "Jack Ryan", ratingImdb = 8.0, ratingTmdb = 7.7).toDetailModel()
        assertEquals(listOf("IMDb" to "8.0", "TMDB" to "7.7"), m.ratings.map { it.name to it.display })
    }

    @Test fun thePlayButtonSaysWhereItPicksUp() {
        assertEquals("Start from Episode 1", playEpisodeLabel(resume = false, label = "S1 E1", episodeNumber = 1, startsSeries = true))
        assertEquals("Play S2 E4", playEpisodeLabel(resume = false, label = "S2 E4", episodeNumber = 4, startsSeries = false))
        assertEquals("Resume S1 E1", playEpisodeLabel(resume = true, label = "S1 E1", episodeNumber = 1, startsSeries = true))
    }

    @Test fun theBackdropDarkensAsThePageScrolls() {
        assertEquals(0f, backdropDim(0, 0))
        assertEquals(0.4f, backdropDim(0, 350), 0.001f)
        assertEquals(0.8f, backdropDim(0, 5000))
        assertEquals(0.8f, backdropDim(3, 0))
    }

    @Test fun seasonCardsNameTheSeasonAndCountItsEpisodes() {
        assertEquals("Season 2", seasonName(Season(contentId = "s2", seasonNumber = 2)))
        assertEquals("Specials", seasonName(Season(contentId = "s0", seasonNumber = 0)))
        assertEquals("Book One", seasonName(Season(contentId = "b1", seasonNumber = 1, title = "Book One")))
        assertEquals("8 episodes", episodeCountLabel(8))
        assertEquals("1 episode", episodeCountLabel(1))
        assertNull(episodeCountLabel(0))
    }

    @Test fun episodeCardsLeadWithTheCodeAndTitleThenTheAirDateAndRuntime() {
        val e = org.siloserver.silo.model.catalog.EpisodeListItem(contentId = "e1", seasonNumber = 1, episodeNumber = 1, title = "Pilot",
            airDate = "2018-08-31", runtime = 65).toRow()
        assertEquals("S01E01 · Pilot", e.headline())
        assertEquals("31 Aug 2018 · 1h 5m", e.details())
        assertEquals("S12E103", episodeCode(12, 103))
        assertNull(airedLabel("not a date"))
        assertNull(airedLabel(null))
    }

    @Test fun anEpisodeLinksBackToItsShowAndSeason() {
        val ep = ItemDetail(contentId = "e4", type = "episode", title = "Blank Curtain", seriesId = "mobland", seriesTitle = "MobLand", seasonNumber = 2)
        assertEquals(ShowTrail("mobland", "MobLand", 2, "Season 2"), showTrail(ep))
        assertEquals("Specials", showTrail(ep.copy(seasonNumber = 0))?.seasonLabel)
        assertNull(showTrail(ep.copy(seasonNumber = null))?.seasonLabel)
        assertNull(showTrail(ep.copy(seriesId = null)))
        assertNull(showTrail(ItemDetail(contentId = "s", type = "series", title = "MobLand", seriesId = "mobland")))
    }
}
