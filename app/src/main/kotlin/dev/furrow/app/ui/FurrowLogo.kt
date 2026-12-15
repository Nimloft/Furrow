package dev.furrow.app.ui

import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Rect
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Matrix
import androidx.compose.ui.graphics.Path
import kotlin.math.pow

/**
 * Furrow's mark: an F built from ploughed rows.
 *
 * Seven furrows run left to right, thin and close at the top (far away) and thicker toward the
 * bottom (near), each bowing over a gentle crest and ending in a rounded tip. The two top rows run
 * the full width, making the F's top arm; the fourth reaches part way, making its middle arm; the
 * rest stop at the stem. The stem's left edge leans in toward the horizon.
 *
 * Drawn in a 1440-unit square.
 */
object FurrowLogo {
    private const val ROWS = 7
    private const val RATIO = 0.84f     // each row up is this much thinner than the one below it
    private const val GAP = 0.42f       // the gap above a row, as a share of its thickness
    private const val TOP = 300f
    private const val BOTTOM = 1140f
    private const val LEFT = 400f       // the stem's left edge at the baseline
    private const val LEAN = 90f        // how far that edge moves right by the top
    private const val RIGHT = 1080f     // where the full-width rows (the top arm) end
    private const val MID = 900f        // where the middle arm ends
    private const val STEM = 250f       // how far the stem's rows reach past the left edge
    private const val BOW = 30f         // how high a full-width row's crest rises

    /** Rows (counted from the top) that run the full width: the top arm. */
    private val topArm = setOf(0, 1)

    /** The row that reaches part way: the middle arm. */
    private const val MIDDLE_ARM = 3

    /** The logo's own bounds within the 1440 square, for centering. */
    val bounds = Rect(LEFT, TOP, RIGHT, BOTTOM)

    /** A row's top and bottom, from the top row down. */
    internal fun rows(): List<Pair<Float, Float>> {
        // Thickness t at the bottom, t·r above it and so on, each with a gap of GAP·thickness above.
        var sum = 0f
        for (k in 0 until ROWS) sum += RATIO.pow(k) * (1 + GAP)
        sum -= RATIO.pow(ROWS - 1) * GAP
        val t0 = (BOTTOM - TOP) / sum
        var y = BOTTOM
        val out = mutableListOf<Pair<Float, Float>>()
        for (k in 0 until ROWS) {
            val t = t0 * RATIO.pow(k)
            out += (y - t) to y
            y -= t * (1 + GAP)
        }
        return out.reversed()
    }

    private fun leftEdge(y: Float) = LEFT + LEAN * (BOTTOM - y) / (BOTTOM - TOP)

    private fun logo(): Path = Path().apply {
        rows().forEachIndexed { i, (y0, y1) ->
            val a = leftEdge(y1)
            val b = leftEdge(y0)
            val end = when (i) {
                in topArm -> RIGHT
                MIDDLE_ARM -> MID
                else -> a + STEM
            }
            val crest = (a + end) / 2
            val bow = BOW * (end - a) / (RIGHT - LEFT)
            val cap = (y1 - y0) / 2
            // Along the top, over the crest, round the tip and back along the bottom.
            moveTo(b, y0)
            quadraticTo(crest, y0 - bow * 2, end - cap, y0)
            arcTo(Rect(Offset(end - cap, y0 + cap), cap), -90f, 180f, false)
            quadraticTo(crest, y1 - bow * 2, a, y1)
            close()
        }
    }

    private val full by lazy { logo() }

    /** The logo path scaled so its bounds fit [size] (centered, aspect kept). */
    fun path(size: Size): Path {
        val scale = minOf(size.width / bounds.width, size.height / bounds.height)
        val dx = (size.width - bounds.width * scale) / 2 - bounds.left * scale
        val dy = (size.height - bounds.height * scale) / 2 - bounds.top * scale
        return Path().apply {
            addPath(full)
            transform(Matrix().apply { translate(dx, dy); scale(scale, scale) })
        }
    }
}
