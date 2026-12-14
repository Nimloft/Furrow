package dev.furrow.app.detail

import org.siloserver.silo.model.catalog.BrowseItem
import kotlin.test.Test
import kotlin.test.assertEquals

class MoreLikeThisTest {
    @Test fun moviesAndShowsGetTheRowButEpisodesDont() {
        assertEquals(listOf(true, true, true, false, false), listOf("movie", "series", "Show", "episode", null).map(::showsMoreLikeThis))
    }

    @Test fun theTitleItselfAndRepeatsAreLeftOut() {
        val items = listOf("a", "self", "b", "a").map { BrowseItem(contentId = it, type = "movie", title = it.uppercase()) }
        val cards = moreLikeThis(items, "self")
        assertEquals(listOf("a", "b"), cards.map { it.id })
        assertEquals("a", cards.first().openTarget)
        assertEquals(false, cards.first().landscape)
    }

    @Test fun goToShowStartsTheEpisodeRowOneBeforeIt() {
        assertEquals(0, episodeRowStart(0))
        assertEquals(0, episodeRowStart(1))
        assertEquals(3, episodeRowStart(4))
        // 0 is the page heading, then the seasons with the episodes under them.
        assertEquals(1, SeasonsItemIndex)
    }
}
