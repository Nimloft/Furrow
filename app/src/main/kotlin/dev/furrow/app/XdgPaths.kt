package dev.furrow.app

import java.nio.file.Path
import java.nio.file.Paths

/**
 * Linux follows the XDG base directories. The installed Windows app (run through the
 * jpackage launcher) keeps settings and data in `%APPDATA%\Furrow` and state and caches in
 * `%LOCALAPPDATA%\Furrow`; it never reads a `userdata` folder beside the executable.
 * Windows runs without a launcher (development) use `userdata` in the working directory,
 * or in `FURROW_PORTABLE_HOME` when set. Explicit XDG overrides still allow isolated
 * developer/test runs on either OS.
 */
class AppDirs(
    private val osName: String = System.getProperty("os.name").orEmpty(),
    private val env: (String) -> String? = System::getenv,
    private val home: Path = Paths.get(System.getProperty("user.home")),
    private val launcherPath: String? = System.getProperty("jpackage.app-path"),
    private val workingDirectory: Path = Paths.get(System.getProperty("user.dir")),
) {
    enum class Kind(val xdgEnv: String, val xdgFallback: String, val windowsName: String) {
        CONFIG("XDG_CONFIG_HOME", ".config", "Config"),
        DATA("XDG_DATA_HOME", ".local/share", "Data"),
        STATE("XDG_STATE_HOME", ".local/state", "State"),
        CACHE("XDG_CACHE_HOME", ".cache", "Cache"),
    }

    private fun xdgOverride(kind: Kind): Path? = env(kind.xdgEnv)?.takeIf { it.isNotBlank() }?.let(Paths::get)

    /** Pure lookup: never creates or moves files, or imports another copy's settings. */
    fun resolve(kind: Kind): Path {
        xdgOverride(kind)?.let { return it.resolve("furrow") }
        if (!osName.startsWith("Windows")) return home.resolve(kind.xdgFallback).resolve("furrow")

        // jpackage supplies the absolute native launcher path of an installed app.
        val launcher = launcherPath?.takeIf { it.isNotBlank() }?.also {
            require(Paths.get(it).isAbsolute) { "jpackage.app-path must be absolute: $it" }
        }
        if (launcher != null) {
            val roaming = kind == Kind.CONFIG || kind == Kind.DATA
            return appDataBase(roaming).resolve("Furrow").resolve(kind.windowsName)
        }

        // Source runs have no launcher: use the development directory.
        val devDirectory = env("FURROW_PORTABLE_HOME")?.takeIf { it.isNotBlank() }?.let {
            Paths.get(it).also { directory ->
                require(directory.isAbsolute) { "FURROW_PORTABLE_HOME must be absolute" }
            }
        } ?: workingDirectory.toAbsolutePath()
        return devDirectory.resolve("userdata").resolve(kind.windowsName)
    }

    private fun appDataBase(roaming: Boolean): Path =
        env(if (roaming) "APPDATA" else "LOCALAPPDATA")?.takeIf { it.isNotBlank() }?.let(Paths::get)
            ?: home.resolve("AppData").resolve(if (roaming) "Roaming" else "Local")

    /**
     * `%APPDATA%` (roaming) or `%LOCALAPPDATA%`, but only for an installed Windows app with no
     * XDG overrides: the only case where [SilageImport] may read or write real user folders.
     */
    fun installedAppDataBase(roaming: Boolean): Path? {
        if (!osName.startsWith("Windows")) return null
        if (launcherPath.isNullOrBlank() || Kind.entries.any { xdgOverride(it) != null }) return null
        return appDataBase(roaming)
    }

    /** KDE Plasma's display settings, in the user's config dir (not Furrow's). */
    val kwinOutputConfig: Path
        get() = (xdgOverride(Kind.CONFIG) ?: home.resolve(Kind.CONFIG.xdgFallback)).resolve("kwinoutputconfig.json")
}

object XdgPaths {
    private val dirs = AppDirs()

    val config: Path get() = dirs.resolve(AppDirs.Kind.CONFIG)
    val cache: Path get() = dirs.resolve(AppDirs.Kind.CACHE)
    val state: Path get() = dirs.resolve(AppDirs.Kind.STATE)
    val data: Path get() = dirs.resolve(AppDirs.Kind.DATA)

    /** KDE Plasma's display settings, in the user's config dir (not Furrow's). */
    val kwinOutputConfig: Path get() = dirs.kwinOutputConfig
}
