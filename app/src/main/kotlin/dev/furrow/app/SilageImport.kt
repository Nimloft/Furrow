package dev.furrow.app

import java.nio.file.FileVisitResult
import java.nio.file.Files
import java.nio.file.Path
import java.nio.file.SimpleFileVisitor
import java.nio.file.StandardCopyOption
import java.nio.file.StandardOpenOption
import java.nio.file.attribute.AclFileAttributeView
import java.nio.file.attribute.BasicFileAttributes
import java.time.Instant

/**
 * Furrow is the renamed Windows version of Silage. On the first start of an installed Furrow,
 * this copies `%APPDATA%\Silage` and `%LOCALAPPDATA%\Silage` to the Furrow folders, so settings,
 * the device id, the remembered sign-in and the window layout carry over. Silage's own folders
 * stay as they were, except its downloads, which are moved rather than copied so they don't
 * take twice the disk space.
 *
 * - Runs only for an installed app with no XDG overrides ([AppDirs.installedAppDataBase]), so
 *   development and test runs never touch real folders.
 * - Never overwrites: a Furrow folder that already exists means the import is done (or Furrow
 *   was used before), and nothing is read from Silage.
 * - Atomic per folder: the copy goes to `Furrow.importing-<pid>` and is renamed into place only
 *   when complete, so a crash halfway leaves no half-imported Furrow folder. Leftovers from a
 *   process that is no longer running are deleted on the next start.
 * - Copies each file's ACL, so the owner-only session file stays owner-only. The sign-in itself
 *   is DPAPI-encrypted for the same Windows user, and Furrow keeps Silage's entropy to read it.
 * - Skips `%LOCALAPPDATA%\Silage\Cache` (images and the update download area, rebuilt anyway).
 */
class SilageImport(
    private val dirs: AppDirs = AppDirs(),
    private val log: (String) -> Unit = ::appendToLog,
    private val pid: Long = ProcessHandle.current().pid(),
) {
    // Written only after both folders are done: logging creates the Furrow state folder, which
    // would otherwise stop %LOCALAPPDATA%\Silage from being imported.
    private val messages = mutableListOf<String>()
    private fun note(message: String) { messages += message }

    fun run() {
        for (roaming in listOf(true, false)) {
            val base = dirs.installedAppDataBase(roaming) ?: break
            runCatching { importInto(base, roaming) }
                .onFailure { note("Silage import into $base failed, starting without it: $it") }
        }
        messages.forEach(log)
    }

    private fun importInto(base: Path, roaming: Boolean) {
        val old = base.resolve(OLD)
        val new = base.resolve(NEW)
        if (!Files.isDirectory(base)) return
        removeAbandonedAttempts(base)
        if (Files.exists(new) || !Files.isDirectory(old)) return

        val tmp = base.resolve("$NEW$TMP_SUFFIX$pid")
        val skip = if (roaming) setOf(old.resolve(DOWNLOADS)) else setOf(old.resolve("Cache"))
        try {
            copyTree(old, tmp, skip)
            Files.move(tmp, new, StandardCopyOption.ATOMIC_MOVE)
        } catch (e: Exception) {
            deleteTree(tmp)
            // Another Furrow started at the same moment and won: its copy is just as good.
            if (Files.isDirectory(new)) return
            throw e
        }
        note("Imported Silage's settings from $old into $new")
        if (roaming) moveDownloads(old.resolve(DOWNLOADS), new.resolve(DOWNLOADS))
    }

    /** Same volume, so a rename: instant, and the files keep their ACLs. */
    private fun moveDownloads(from: Path, to: Path) {
        if (!Files.isDirectory(from) || Files.exists(to)) return
        runCatching {
            Files.createDirectories(to.parent)
            Files.move(from, to, StandardCopyOption.ATOMIC_MOVE)
        }.onFailure {
            note("Could not move Silage's downloads from $from, they stay there: $it")
            return
        }
        // Offline subtitles are listed in each record.json by their full path.
        Files.walk(to).use { paths ->
            paths.filter { it.fileName.toString() == RECORD }.forEach { record ->
                runCatching {
                    val text = Files.readString(record)
                    val fixed = text.replace(jsonEscaped(from), jsonEscaped(to)).replace(from.toString(), to.toString())
                    if (fixed != text) Files.writeString(record, fixed)
                }.onFailure { note("Could not update $record after moving downloads: $it") }
            }
        }
        note("Moved Silage's downloads from $from to $to")
    }

    private fun removeAbandonedAttempts(base: Path) {
        Files.newDirectoryStream(base, "$NEW$TMP_SUFFIX*").use { stream ->
            for (dir in stream) {
                val owner = dir.fileName.toString().removePrefix("$NEW$TMP_SUFFIX").toLongOrNull()
                if (owner == null || owner == pid || ProcessHandle.of(owner).isPresent) continue
                deleteTree(dir)
            }
        }
    }

    companion object {
        private const val OLD = "Silage"
        private const val NEW = "Furrow"
        private const val TMP_SUFFIX = ".importing-"
        private const val DOWNLOADS = "Data/downloads"
        private const val RECORD = "record.json"

        private fun jsonEscaped(path: Path) = path.toString().replace("\\", "\\\\")

        private fun appendToLog(message: String) {
            System.err.println("furrow: $message")
            runCatching {
                val file = XdgPaths.state.resolve("furrow.log")
                Files.createDirectories(file.parent)
                Files.writeString(file, "${Instant.now()} [silage-import] $message\n",
                    StandardOpenOption.CREATE, StandardOpenOption.APPEND)
            }
        }

        internal fun copyTree(from: Path, to: Path, skip: Set<Path>) {
            Files.walkFileTree(from, object : SimpleFileVisitor<Path>() {
                override fun preVisitDirectory(dir: Path, attrs: BasicFileAttributes): FileVisitResult {
                    if (dir in skip) return FileVisitResult.SKIP_SUBTREE
                    Files.createDirectories(to.resolve(from.relativize(dir).toString()))
                    return FileVisitResult.CONTINUE
                }

                // After the contents, so a strict folder ACL can't block copying into it.
                override fun postVisitDirectory(dir: Path, exc: java.io.IOException?): FileVisitResult {
                    if (exc != null) throw exc
                    copyAcl(dir, to.resolve(from.relativize(dir).toString()))
                    return FileVisitResult.CONTINUE
                }

                override fun visitFile(file: Path, attrs: BasicFileAttributes): FileVisitResult {
                    if (file in skip) return FileVisitResult.CONTINUE
                    val target = to.resolve(from.relativize(file).toString())
                    Files.copy(file, target, StandardCopyOption.COPY_ATTRIBUTES)
                    copyAcl(file, target)
                    return FileVisitResult.CONTINUE
                }
            })
        }

        private fun copyAcl(from: Path, to: Path) {
            val source = Files.getFileAttributeView(from, AclFileAttributeView::class.java) ?: return
            val target = Files.getFileAttributeView(to, AclFileAttributeView::class.java) ?: return
            target.acl = source.acl
        }

        internal fun deleteTree(path: Path) {
            if (!Files.exists(path)) return
            runCatching { path.toFile().deleteRecursively() }
        }
    }
}
