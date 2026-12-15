package dev.furrow.app.settings

import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertTrue

class SettingsSearchTest {
    @Test fun anEmptySearchListsEverySection() {
        assertEquals(Section.entries, matchingSections(""))
        assertEquals(Section.entries, matchingSections("   "))
    }

    @Test fun aSettingsNameFindsItsSection() {
        assertEquals(listOf(Section.Video), matchingSections("bitrate"))
        assertEquals(listOf(Section.Playback), matchingSections("Discord"))
        assertTrue(Section.Subtitles in matchingSections("subtitle size"))
    }

    @Test fun everyWordMustMatch() {
        assertEquals(emptyList(), matchingSections("bitrate discord"))
    }

    @Test fun everySectionIsInAGroupAndTheGroupsKeepTheirOrder() {
        val listed = SectionGroup.entries.flatMap { g -> Section.entries.filter { it.group == g } }
        assertEquals(Section.entries, listed)
    }
}
