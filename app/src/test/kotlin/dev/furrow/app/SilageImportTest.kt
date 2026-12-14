package dev.furrow.app

import java.nio.file.Files
import java.nio.file.Path
import kotlin.test.AfterTest
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertTrue

class SilageImportTest {
    private val home: Path = Files.createTempDirectory("furrow-import")
    private val roaming = home.resolve("AppData/Roaming")
    private val local = home.resolve("AppData/Local")
    private val logged = mutableListOf<String>()

    @AfterTest fun cleanup() { home.toFile().deleteRecursively() }

    private fun dirs(launcher: String? = home.resolve("Programs/Furrow/furrow.exe").toString(), env: Map<String, String> = emptyMap()) =
        AppDirs(osName = "Windows 11", env = (mapOf("APPDATA" to roaming.toString(), "LOCALAPPDATA" to local.toString()) + env)::get,
            home = home, launcherPath = launcher, workingDirectory = home.resolve("work"))

    private fun import(dirs: AppDirs = dirs(), pid: Long = 4242) = SilageImport(dirs, log = { logged += it }, pid = pid).run()

    private fun write(path: Path, text: String) { Files.createDirectories(path.parent); Files.writeString(path, text) }

    private fun silage() {
        write(roaming.resolve("Silage/Config/ui.json"), "ui")
        write(roaming.resolve("Silage/Config/device-id"), "device")
        write(roaming.resolve("Silage/Data/session.json"), "session")
        val downloads = roaming.resolve("Silage/Data/downloads")
        val sub = downloads.resolve("srv/prof/title/subtitle-0.srt")
        write(sub, "subs")
        write(downloads.resolve("srv/prof/title/record.json"),
            """{"subtitles":[{"path":"${sub.toString().replace("\\", "\\\\")}"}]}""")
        write(local.resolve("Silage/State/furrow.log"), "old log")
        write(local.resolve("Silage/Cache/images/a.png"), "img")
    }

    @Test fun copiesSettingsAndStateAndLeavesSilageInPlace() {
        silage()
        import()
        assertEquals("ui", Files.readString(roaming.resolve("Furrow/Config/ui.json")))
        assertEquals("device", Files.readString(roaming.resolve("Furrow/Config/device-id")))
        assertEquals("session", Files.readString(roaming.resolve("Furrow/Data/session.json")))
        assertEquals("old log", Files.readString(local.resolve("Furrow/State/furrow.log")))
        assertTrue(Files.exists(roaming.resolve("Silage/Config/ui.json")), "Silage keeps its own settings")
        assertTrue(Files.exists(roaming.resolve("Silage/Data/session.json")))
        assertTrue(logged.any { "Imported" in it }, logged.toString())
    }

    @Test fun skipsTheCache() {
        silage()
        import()
        assertFalse(Files.exists(local.resolve("Furrow/Cache")))
        assertTrue(Files.exists(local.resolve("Silage/Cache/images/a.png")))
    }

    @Test fun movesDownloadsAndPointsTheirRecordsAtTheNewFolder() {
        silage()
        import()
        val moved = roaming.resolve("Furrow/Data/downloads/srv/prof/title")
        assertEquals("subs", Files.readString(moved.resolve("subtitle-0.srt")))
        assertFalse(Files.exists(roaming.resolve("Silage/Data/downloads")), "moved, not copied")
        val record = Files.readString(moved.resolve("record.json"))
        assertTrue(moved.resolve("subtitle-0.srt").toString().replace("\\", "\\\\") in record, record)
        assertFalse("Silage" in record, record)
    }

    @Test fun neverTouchesAnExistingFurrowFolder() {
        silage()
        write(roaming.resolve("Furrow/Config/ui.json"), "furrow's own")
        import()
        assertEquals("furrow's own", Files.readString(roaming.resolve("Furrow/Config/ui.json")))
        assertFalse(Files.exists(roaming.resolve("Furrow/Data")))
        assertTrue(Files.exists(roaming.resolve("Silage/Data/downloads")), "downloads stay with Silage")
        // The local folder is separate and still imported.
        assertEquals("old log", Files.readString(local.resolve("Furrow/State/furrow.log")))
    }

    @Test fun runsOnlyOnce() {
        silage()
        import()
        write(roaming.resolve("Silage/Config/ui.json"), "changed in Silage later")
        import()
        assertEquals("ui", Files.readString(roaming.resolve("Furrow/Config/ui.json")))
    }

    @Test fun doesNothingWithoutSilage() {
        import()
        assertFalse(Files.exists(roaming.resolve("Furrow")))
        assertFalse(Files.exists(local.resolve("Furrow")))
        assertTrue(logged.isEmpty(), logged.toString())
    }

    @Test fun sourceRunsAndXdgOverridesNeverTouchRealFolders() {
        silage()
        import(dirs(launcher = null))
        import(dirs(env = mapOf("XDG_STATE_HOME" to home.resolve("isolated").toString())))
        import(AppDirs(osName = "Linux", env = mapOf<String, String>()::get, home = home))
        assertFalse(Files.exists(roaming.resolve("Furrow")))
        assertFalse(Files.exists(local.resolve("Furrow")))
    }

    @Test fun removesAHalfFinishedCopyFromAProcessThatIsGone() {
        silage()
        val abandoned = roaming.resolve("Furrow.importing-${Long.MAX_VALUE}")
        write(abandoned.resolve("Config/ui.json"), "half")
        import()
        assertFalse(Files.exists(abandoned))
        assertEquals("ui", Files.readString(roaming.resolve("Furrow/Config/ui.json")))
    }

    @Test fun leavesACopyInProgressByARunningProcess() {
        silage()
        val running = roaming.resolve("Furrow.importing-${ProcessHandle.current().pid()}")
        write(running.resolve("Config/ui.json"), "in progress")
        import(pid = 4242)
        assertTrue(Files.exists(running))
    }
}
