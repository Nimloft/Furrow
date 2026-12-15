package dev.furrow.app.browse

import kotlin.test.Test
import kotlin.test.assertEquals

class CardMetaLineTest {
    @Test fun theBannerLineHasTheYearImdbScoreAndTwoGenres() {
        assertEquals("2018 · IMDb 8.0 · Drama · Action · 2h 5m · TV-MA",
            cardMetaLine(2018, 8.0, listOf("Drama", "Action", "Thriller"), 125, "TV-MA"))
    }

    @Test fun whatIsUnknownIsLeftOut() {
        assertEquals("2021 · 2h 35m · PG-13", cardMetaLine(2021, null, emptyList(), 155, "PG-13"))
        assertEquals("", cardMetaLine(0, 0.0, listOf(" "), null, ""))
    }
}

class PersonFiltersTest {
    @Test fun aPersonsFilmographyFiltersToFilmsOrTv() {
        assertEquals(listOf("all", "movie", "series"), personFilters().map { it.key })
        assertEquals(listOf(null, "movie", "series"), personFilters().map { it.serverMediaType })
    }
}
