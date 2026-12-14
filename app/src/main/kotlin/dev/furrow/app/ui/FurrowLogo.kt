package dev.furrow.app.ui

import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Rect
import androidx.compose.ui.geometry.RoundRect
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.PathOperation
import kotlin.math.hypot

/**
 * Furrow's mark: a bold F whose two arms are ploughed furrows, bands that bow gently
 * like a ridge of turned earth, with rounded ends. Drawn in a 1440-unit square.
 */
object FurrowLogo {
    private const val T = 150f            // stroke thickness of the stem and the arms
    private const val STEM_X = 430f       // left edge of the stem

    /** The logo's own bounds within the 1440 square, for centering. */
    val bounds = Rect(STEM_X, 280f, 1010f, 1160f)

    /**
     * A band of thickness [T] along the cubic curve [p0]→[p3], with a round end at [p3].
     * The start is buried in the stem. The centre curve is sampled and offset along its
     * normals, which stays smooth at any size for these gentle waves.
     */
    private fun furrow(p0: Offset, p1: Offset, p2: Offset, p3: Offset, samples: Int = 96): Path {
        fun at(t: Float): Offset {
            val u = 1 - t
            return p0 * (u * u * u) + p1 * (3 * u * u * t) + p2 * (3 * u * t * t) + p3 * (t * t * t)
        }
        fun normalAt(t: Float): Offset {
            val u = 1 - t
            val d = (p1 - p0) * (3 * u * u) + (p2 - p1) * (6 * u * t) + (p3 - p2) * (3 * t * t)
            val len = hypot(d.x, d.y)
            return Offset(-d.y / len, d.x / len)
        }
        val h = T / 2
        val ts = (0..samples).map { it / samples.toFloat() }
        return Path().apply {
            ts.forEachIndexed { i, t -> (at(t) + normalAt(t) * h).let { if (i == 0) moveTo(it.x, it.y) else lineTo(it.x, it.y) } }
            val n = normalAt(1f)
            val start = Math.toDegrees(kotlin.math.atan2(n.y.toDouble(), n.x.toDouble())).toFloat()
            arcTo(Rect(p3, h), start, -180f, false)
            ts.reversed().forEach { t -> (at(t) - normalAt(t) * h).let { lineTo(it.x, it.y) } }
            close()
        }
    }

    private fun logo(): Path {
        val stem = Path().apply {
            addRoundRect(RoundRect(Rect(STEM_X, bounds.top, STEM_X + T, bounds.bottom), CornerRadius(T / 2)))
        }
        val mid = STEM_X + T / 2
        val top = bounds.top + T / 2
        // Two furrows running over gentle ground: each rises, dips, and ends rounded.
        val upper = furrow(Offset(mid, top), Offset(660f, top - 95f), Offset(800f, top + 95f), Offset(bounds.right - T / 2, top))
        val lower = furrow(Offset(mid, 690f), Offset(620f, 690f - 80f), Offset(730f, 690f + 80f), Offset(860f, 690f))
        return Path.combine(PathOperation.Union, Path.combine(PathOperation.Union, stem, upper), lower)
    }

    /** The logo path scaled so its bounds fit [size] (centered, aspect kept). */
    fun path(size: Size): Path {
        val scale = minOf(size.width / bounds.width, size.height / bounds.height)
        val dx = (size.width - bounds.width * scale) / 2 - bounds.left * scale
        val dy = (size.height - bounds.height * scale) / 2 - bounds.top * scale
        return Path().apply {
            addPath(logo())
            transform(androidx.compose.ui.graphics.Matrix().apply { translate(dx, dy); scale(scale, scale) })
        }
    }
}
