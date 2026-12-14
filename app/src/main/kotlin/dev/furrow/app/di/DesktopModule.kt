package dev.furrow.app.di

import dev.furrow.app.BuildInfo
import dev.furrow.app.XdgPaths
import dev.furrow.app.update.GitHubReleaseSource
import dev.furrow.app.update.InstallType
import dev.furrow.app.update.ReleaseSource
import dev.furrow.app.update.UpdateApplier
import dev.furrow.app.update.UpdateOffer
import dev.furrow.app.update.UpdateVerifier
import dev.furrow.app.update.Updater
import dev.furrow.app.update.Version
import dev.furrow.app.update.detectInstallType
import dev.furrow.app.update.httpDownloader
import dev.furrow.app.update.installedVersionFile
import dev.furrow.app.update.openInBrowser
import dev.furrow.app.update.readVersionFile
import dev.furrow.app.update.systemPackageOwner
import java.nio.file.Files
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import org.koin.dsl.module
import org.siloserver.silo.network.AndroidServerRegistry
import org.siloserver.silo.network.DeviceMetadataProvider
import org.siloserver.silo.network.DurableLoginAuthorityProvider
import org.siloserver.silo.network.EncryptedTokenManagerImpl
import org.siloserver.silo.network.ServerRegistry
import org.siloserver.silo.network.TokenManager
import org.siloserver.silo.network.apiv2.PlaybackV2Api
import org.siloserver.silo.platform.BlobStore
import org.siloserver.silo.platform.FilePlaybackJournalStore
import org.siloserver.silo.platform.PersistentPreferences
import org.siloserver.silo.platform.SecureBlobStore
import org.siloserver.silo.platform.SharedPreferences
import org.siloserver.silo.platform.UnavailableMembershipPort
import org.siloserver.silo.repository.port.MembershipPort
import org.siloserver.silo.repository.PlaybackJournalStore
import org.siloserver.silo.repository.SequencedPlayback
import org.siloserver.silo.viewmodel.HomeViewModel
import java.util.UUID

/**
 * Desktop bindings. Load AFTER sharedModules(): same-type bindings here
 * replace upstream's in-memory defaults (TokenManagerImpl), exactly as the
 * Android TV app's module does.
 */
val desktopModule = module {
    single { org.siloserver.silo.platform.RememberedSessionStore(XdgPaths.data.resolve("session.json")) }
    single<BlobStore> {
        if (System.getProperty("os.name").startsWith("Windows")) get<org.siloserver.silo.platform.RememberedSessionStore>()
        else org.siloserver.silo.platform.LinuxSessionStore(get<org.siloserver.silo.platform.SecureStore>())
    }
    // Linux: the desktop keyring when one answers, else an owner-only file (Settings → About says which).
    single<org.siloserver.silo.platform.SecureStore> {
        SecureBlobStore.create(XdgPaths.data.resolve("session.json"),
            dev.furrow.app.desktop.SecretServiceKeyring.system(log = System.err::println))
    }
    single { dev.furrow.app.signin.RememberSignInSettings(get(), get()) }
    single<SharedPreferences> { PersistentPreferences(get()) }
    single<ServerRegistry> { AndroidServerRegistry(get(), get()) }
    single { EncryptedTokenManagerImpl(get(), get(), get()) }
    single<TokenManager> { get<EncryptedTokenManagerImpl>() }
    single<DurableLoginAuthorityProvider> { get<EncryptedTokenManagerImpl>() }
    single<DeviceMetadataProvider> { DesktopDeviceMetadataProvider(XdgPaths.config.resolve("device-id")) }
    // Playback session plumbing, mirroring android-shared's playerInfraModule.
    single<PlaybackJournalStore> { FilePlaybackJournalStore(XdgPaths.state.resolve("playback-v2")) }
    single { PlaybackV2Api(get(), get()) }
    single { dev.furrow.app.playback.DesktopThemeMusic(get(), get(), get(), get()) }
    single { SequencedPlayback(get(), get(), get(), get()) { UUID.randomUUID().toString() } }
    // Plan 2 replaces this with a durable outbox when favorite/watchlist UI arrives.
    single<MembershipPort> { UnavailableMembershipPort }
    // Home opens on its last rows from disk, then refreshes from the server.
    single<org.siloserver.silo.repository.port.HomeCachePort> { dev.furrow.app.home.FileHomeCache(XdgPaths.cache.resolve("home")) }
    factory { HomeViewModel(get(), get(), homeCache = get()) }
    single { dev.furrow.app.ui.UiPrefs(XdgPaths.config.resolve("ui.json")) }
    single { dev.furrow.app.settings.ProfileUiStore(get()) }
    single { dev.furrow.app.shell.SidebarStore() }
    single { org.siloserver.silo.network.apiv2.HistoryRemovalV2Api(get(), get(), get()) }
    single { org.siloserver.silo.network.apiv2.LoginSessionsV2Api(get(), get(), get()) }
    // Updates (see dev.furrow.app.update). Resolve these off the UI thread: detecting the install type runs commands.
    // Watch Party: the shared code owns rooms and sync; these are its platform pieces.
    single {
        val tokens = get<TokenManager>()
        org.siloserver.silo.watchtogether.WatchPartyAvailabilityRepository(
            roomCapabilities = { scope -> get<org.siloserver.silo.network.api.WatchTogetherApi>().capabilities(scope) },
            playbackCapabilities = { scope -> get<PlaybackV2Api>().capabilities(scope) },
            authScopeProvider = { tokens.snapshotCurrentScope() },
        )
    }
    single {
        val prefs = get<SharedPreferences>()
        val durable = get<DurableLoginAuthorityProvider>()
        org.siloserver.silo.watchtogether.RecentWatchParties(
            // With the rest of the signed-in session; it holds a room code, never a room token.
            storage = object : org.siloserver.silo.watchtogether.RecentWatchPartyStorage {
                override fun read() = prefs.getString("watch_party.recent", null)
                override fun write(value: String?) { prefs.edit().putString("watch_party.recent", value).commit() }
            },
            owner = {
                durable.snapshotDurableLoginAuthority()?.let { a ->
                    a.scope.profileId?.let { org.siloserver.silo.watchtogether.RecentPartyOwner(a.scope.serverId, a.loginId, it) }
                }
            },
        )
    }
    single(createdAtStart = true) {
        val room = get<org.siloserver.silo.repository.WatchTogetherRepository>()
        org.siloserver.silo.watchtogether.WatchPartyRecentsRecorder(
            get(), room.roomSnapshot, room.ended, CoroutineScope(SupervisorJob() + Dispatchers.Default), get(), room.closedByThisDevice,
        )
    }
    single { dev.furrow.app.watchparty.PartyPlayerMemory() }
    single { dev.furrow.app.server.SiloExtras(get(), get()) }
    single<org.siloserver.silo.repository.port.DownloadDeletionPort> { dev.furrow.app.downloads.FileDownloadDeletions(XdgPaths.state.resolve("download-deletions.json"), get(), get()) }
    single { dev.furrow.app.downloads.DesktopDownloads(get(), get(), get(), XdgPaths.data.resolve("downloads")) }
    single { dev.furrow.app.AppExit() }
    single<InstallType> {
        detectInstallType(
            osName = System.getProperty("os.name"), version = BuildInfo.VERSION, launcherPath = System.getProperty("jpackage.app-path"),
            env = System::getenv, owner = ::systemPackageOwner, isWritable = { Files.isWritable(it) },
        )
    }
    single<ReleaseSource> { GitHubReleaseSource() }
    single {
        val type = get<InstallType>()
        val prefs = get<dev.furrow.app.ui.UiPrefs>()
        Updater(
            running = Version.parse(BuildInfo.VERSION), type = type, source = get(), download = httpDownloader(),
            verifier = UpdateVerifier.bundled(), cacheDir = XdgPaths.cache,
            installedVersion = { installedVersionFile(type)?.let(::readVersionFile) },
            autoDownload = { prefs.automaticUpdates },
            scope = CoroutineScope(SupervisorJob() + Dispatchers.IO),
        )
    }
    single { UpdateApplier.forThisProcess(get(), exit = get<dev.furrow.app.AppExit>()::quit) }
    single { UpdateOffer(get(), get(), ::openInBrowser, CoroutineScope(SupervisorJob() + Dispatchers.IO)) }
    single { dev.furrow.app.shell.LiveFeatures(get(), get(), get()) { where, t -> dev.furrow.app.CrashLog().record(where, t) } }
}
