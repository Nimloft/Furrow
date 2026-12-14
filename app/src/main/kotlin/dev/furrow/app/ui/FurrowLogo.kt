package dev.furrow.app.ui

import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Rect
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Matrix
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.PathOperation

/**
 * Furrow's mark: a field seen in an F.
 *
 * A heavy F, leaning slightly forward. Below the middle arm, which is the horizon, the stem is a
 * ploughed field: furrows cut across it and run off toward a vanishing point on the horizon far to
 * the right, closer together and narrower as they recede. The arms stay solid, so the letter reads
 * first and the field second.
 *
 * Drawn in a 1440-unit square. At small sizes the furrows would turn to noise, so [path] leaves
 * them out below [FurrowsMinSize] and the mark is the plain F.
 */
object FurrowLogo {
    private const val TOP = 300f
    private const val BOTTOM = 1140f
    private const val LEFT = 430f       // the stem's left edge at the baseline
    private const val LEAN = 70f        // how far the stem leans right from baseline to cap height
    private const val STEM = 220f       // stem width, measured horizontally
    private const val ARM = 200f        // thickness of both arms
    private const val RIGHT = 1060f     // the top arm's end, before the lean
    private const val MID_END = 940f    // the middle arm's end, before the lean
    private const val MID_Y = 600f      // the middle arm's top
    private const val CUT = 60f         // arm ends are cut back on the slant, parallel to the stem

    /** The vanishing point, far beyond the letter on the horizon: the line under the middle arm. */
    private val vanishing = Offset(1600f, MID_Y + ARM + 10f)

    /** Below this size (in px, the smaller side) the mark is drawn without its furrows. */
    const val FurrowsMinSize = 40f

    /** The logo's own bounds within the 1440 square, for centering. */
    val bounds = Rect(LEFT, TOP, RIGHT + LEAN, BOTTOM)

    private fun leanAt(y: Float) = LEAN * (BOTTOM - y) / (BOTTOM - TOP)
    private fun stemLeft(y: Float) = LEFT + leanAt(y)

    private fun letter() = Path().apply {
        val midBottom = MID_Y + ARM
        moveTo(stemLeft(BOTTOM), BOTTOM)
        lineTo(stemLeft(TOP), TOP)
        lineTo(RIGHT + LEAN, TOP)
        lineTo(RIGHT + LEAN - CUT, TOP + ARM)
        lineTo(stemLeft(TOP + ARM) + STEM, TOP + ARM)
        lineTo(stemLeft(MID_Y) + STEM, MID_Y)
        lineTo(MID_END + leanAt(MID_Y), MID_Y)
        lineTo(MID_END + leanAt(MID_Y) - CUT, midBottom)
        lineTo(stemLeft(midBottom) + STEM, midBottom)
        lineTo(stemLeft(BOTTOM) + STEM, BOTTOM)
        close()
    }

    /**
     * The furrows, as (centre, width) where each crosses the stem's left edge, from the baseline up.
     * Measured there, the ridges between them shrink too (90, 70, 55 units), as rows do in perspective.
     */
    private val rows = listOf(1030f to 40f, 924.5f to 31f, 842f to 24f)

    /**
     * Wedges that start left of the letter and narrow to the vanishing point. Every one passes
     * under the middle arm, so they cut only the stem and the letter's arms stay whole.
     */
    private fun furrows(): Path {
        val startX = LEFT - 150f
        fun edge(y: Float): Float = vanishing.y + (y - vanishing.y) * (vanishing.x - startX) / (vanishing.x - LEFT)
        val wedges = Path()
        rows.forEach { (centre, width) ->
            wedges.addPath(Path().apply {
                moveTo(startX, edge(centre - width / 2))
                lineTo(vanishing.x, vanishing.y)
                lineTo(startX, edge(centre + width / 2))
                close()
            })
        }
        return wedges
    }

    private val full by lazy { Path.combine(PathOperation.Difference, letter(), furrows()) }
    private val plain by lazy { letter() }

    /**
     * The logo path scaled so its bounds fit [size] (centered, aspect kept). [furrows] defaults
     * to whether the mark is large enough to show them.
     */
    fun path(size: Size, furrows: Boolean = size.minDimension >= FurrowsMinSize): Path {
        val scale = minOf(size.width / bounds.width, size.height / bounds.height)
        val dx = (size.width - bounds.width * scale) / 2 - bounds.left * scale
        val dy = (size.height - bounds.height * scale) / 2 - bounds.top * scale
        return Path().apply {
            addPath(if (furrows) full else plain)
            transform(Matrix().apply { translate(dx, dy); scale(scale, scale) })
        }
    }
}
