package dev.furrow.app.shell

import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.test.*
import androidx.compose.ui.test.v2.runComposeUiTest
import dev.furrow.app.nav.AppNavigator
import dev.furrow.app.nav.Route
import kotlin.test.Test
import kotlin.test.assertEquals

@OptIn(ExperimentalTestApi::class)
class SidebarSectionsTest {
    private val movies = SidebarLibrary(1, "Movies", LibraryKind.Movies, visible = true)
    private val hidden = SidebarLibrary(2, "Home videos", LibraryKind.Other, visible = false)

    private fun ComposeUiTest.shell(store: SidebarStore, nav: AppNavigator = AppNavigator(Route.Home)) {
        setContent {
            val folded by store.folded.collectAsState()
            MaterialTheme { AppShellContent(nav, Route.Home, null, listOf(movies, hidden), folded = folded, onToggle = store::toggle) { Text("Page") } }
        }
    }

    @Test fun visibleLibrariesAreListedUnderTheirHeading() = runComposeUiTest {
        val nav = AppNavigator(Route.Home)
        shell(SidebarStore(), nav)
        onNodeWithText("LIBRARIES", useUnmergedTree = true).assertIsDisplayed()
        onAllNodesWithContentDescription("Home videos").assertCountEquals(0)
        onNodeWithContentDescription("Movies").performClick()
        assertEquals(Route.Library(1, "Movies"), nav.route.value)
    }

    @Test fun aHeadingFoldsItsSectionAndTheStoreRemembersIt() = runComposeUiTest {
        val store = SidebarStore()
        shell(store)
        onNodeWithContentDescription("Watchlist").assertExists()
        onNodeWithText("YOUR STUFF", useUnmergedTree = true).performClick()
        onAllNodesWithContentDescription("Watchlist").assertCountEquals(0)
        assertEquals(setOf(SidebarSection.YourStuff), store.folded.value)
        onNodeWithText("YOUR STUFF", useUnmergedTree = true).performClick()
        onNodeWithContentDescription("Watchlist").assertExists()
    }

    @Test fun theProfileSitsAtTheFootAndOpensProfiles() = runComposeUiTest {
        val nav = AppNavigator(Route.Home)
        setContent { MaterialTheme { AppShellContent(nav, Route.Home, SidebarProfile("Sam", null, null), emptyList()) { Text("Page") } } }
        val settings = onNodeWithContentDescription("Settings").getUnclippedBoundsInRoot()
        onNodeWithText("Sam", useUnmergedTree = true).assertIsDisplayed()
        val profile = onNodeWithText("Sam", useUnmergedTree = true).getUnclippedBoundsInRoot()
        kotlin.test.assertTrue(profile.top >= settings.bottom, "the profile is below Settings")
        onNodeWithText("Switch profile", useUnmergedTree = true).performClick()
        assertEquals(Route.Profiles, nav.route.value)
    }
}
