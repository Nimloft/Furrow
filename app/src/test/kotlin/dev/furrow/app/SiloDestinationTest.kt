package dev.furrow.app

import dev.furrow.app.nav.Route
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNull

class SiloDestinationTest {
    @Test fun handoff() {
        val server = "https://silo/base"
        assertEquals(Route.Playing("movie:1"), siloDestination("play:movie:1", "$server/", server))
        assertEquals(Route.Detail("abc"), siloDestination("detail:abc", server, server))
        assertEquals(Route.Downloads, siloDestination("downloads", null, null))
        assertEquals(Route.Settings, siloDestination("settings", null, null))
        assertNull(siloDestination("play:id", server, "$server/other"))
        assertNull(siloDestination("play:id", null, null))
        assertNull(siloDestination("play:../file", server, server))
        assertNull(siloDestination("play:https://other", server, server))
    }
}
