package dev.furrow.app.splash

import kotlin.math.PI
import kotlin.math.cos

/** One frame of the startup animation. */
data class SplashFrame(
    val progress: Float,
    /** Opacity of the whole splash; it fades out over the app. */
    val screenAlpha: Float,
    val finished: Boolean,
    /** The name follows the logo in. */
    val textAlpha: Float = 0f,
    /** How far below its resting place the name is, 0..1 (it drifts up). */
    val textRise: Float = 0f,
)

/** The rows draw in sequence, then the completed lockup holds until the app is ready. */
class SplashTimeline(
    private val introMs: Long = 900,
    private val fadeMs: Long = 350,
    private val minimumVisibleMs: Long = 1_500,
) {
    private fun ease(x: Float) = (1 - cos(PI * x.coerceIn(0f, 1f)).toFloat()) / 2

    fun frame(elapsedMs: Long, readyAtMs: Long?): SplashFrame {
        val intro = (elapsedMs.toFloat() / introMs).coerceIn(0f, 1f)
        val outStart = readyAtMs?.let { maxOf(it, introMs, minimumVisibleMs) }
        val out = if (outStart == null) 0f else ((elapsedMs - outStart).toFloat() / fadeMs).coerceIn(0f, 1f)
        return SplashFrame(
            progress = intro,
            screenAlpha = 1 - ease(out),
            finished = outStart != null && elapsedMs >= outStart + fadeMs,
            textAlpha = ease((intro - 0.5f) / 0.45f),
            textRise = 1 - ease((intro - 0.5f) / 0.5f),
        )
    }
}
