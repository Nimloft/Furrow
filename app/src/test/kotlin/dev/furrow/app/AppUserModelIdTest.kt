package dev.furrow.app

import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertTrue

class AppUserModelIdTest {
    /** The installer's shortcuts carry the same ID, so the taskbar groups the window under them. */
    @Test fun appUserModelIdIsSetOnlyOnWindows() {
        val calls = mutableListOf<String>()
        val fakeShell32: (String) -> Int = { id -> calls += id; 0 }

        assertFalse(WindowsChrome.setAppUserModelId(osName = "Linux", setId = fakeShell32))
        assertEquals(emptyList(), calls)

        assertTrue(WindowsChrome.setAppUserModelId(osName = "Windows 11", id = WindowsChrome.APP_USER_MODEL_ID, setId = fakeShell32))
        assertEquals(listOf("dev.furrow.Furrow"), calls)
    }

    @Test fun aFailingCallIsReportedNotThrown() {
        assertFalse(WindowsChrome.setAppUserModelId(osName = "Windows 10", setId = { 0x80070057.toInt() }))
        assertFalse(WindowsChrome.setAppUserModelId(osName = "Windows 10", setId = { throw UnsatisfiedLinkError("no shell32") }))
    }

    /** A dev build shouldn't borrow the installed Furrow's taskbar icon. */
    @Test fun devBuildsGetTheirOwnTaskbarId() {
        assertEquals("dev.furrow.Furrow", WindowsChrome.appUserModelId("0.9.0"))
        assertEquals("dev.furrow.Furrow.Dev", WindowsChrome.appUserModelId("0.9.0-dev"))
    }
}
