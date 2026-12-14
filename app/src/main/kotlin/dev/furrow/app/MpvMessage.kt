package dev.furrow.app

import dev.furrow.player.MpvRuntime
import dev.furrow.player.MpvStatus

/** What to tell the user when mpv can't be used. */
data class MpvProblem(val title: String, val body: String, val command: String)

fun mpvProblem(status: MpvStatus): MpvProblem? = when (status) {
    is MpvStatus.Ok -> null
    is MpvStatus.Missing -> MpvProblem(
        "Furrow needs mpv",
        "Furrow plays video with mpv ${MpvRuntime.MINIMUM_TEXT} or newer, which isn't installed.",
        status.hint,
    )
    is MpvStatus.TooOld -> MpvProblem(
        "Your mpv is too old",
        "Furrow needs mpv ${MpvRuntime.MINIMUM_TEXT} or newer; this system has ${status.version}.",
        status.hint,
    )
}

/** `furrow --check` output. */
fun mpvCheckLine(status: MpvStatus): String = when (val p = mpvProblem(status)) {
    null -> "mpv OK: ${(status as MpvStatus.Ok).version}"
    else -> "${p.body}\nInstall it with: ${p.command}"
}
