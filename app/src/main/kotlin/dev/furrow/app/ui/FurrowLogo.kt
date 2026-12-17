package dev.furrow.app.ui

import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.PathMeasure
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.StrokeJoin
import androidx.compose.ui.graphics.drawscope.DrawScope
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.graphics.drawscope.withTransform

/** 06A Headland. Coordinates match the 120-unit master in assets/branding. */
object FurrowLogo {
    val Lime = Color(0xFFCFEB48)
    val Ink = Color(0xFF16280B)
    val Signal = Color(0xFF137457)
    val Core = Color(0xFFF8FFE6)
    private val strokes = listOf(
        11f to Path().apply {
            moveTo(14f,98f); lineTo(14f,44f); quadraticTo(14f,17f,42f,17f)
            lineTo(96f,17f); quadraticTo(106f,17f,106f,27f); quadraticTo(106f,37f,96f,37f)
            lineTo(48f,37f); quadraticTo(32f,37f,32f,54f); lineTo(32f,97f)
        },
        10f to Path().apply { moveTo(33f,60f); lineTo(85f,60f) },
        10f to Path().apply { moveTo(33f,97f); quadraticTo(42f,70f,85f,60f) },
        8f to Path().apply { moveTo(53f,102f); quadraticTo(60f,82f,87f,69f) },
        7f to Path().apply { moveTo(75f,103f); quadraticTo(78f,91f,94f,78f) }
    )

    fun draw(scope: DrawScope, color: Color = Ink, signal: Color = Signal, core: Color = Core, progress: Float = 1f) = with(scope) {
        val side = size.minDimension
        withTransform({
            translate((size.width-side)/2, (size.height-side)/2)
            scale(side/120f, side/120f, Offset.Zero)
        }) {
            strokes.forEachIndexed { i, (width, path) ->
                val t = ((progress - i*.08f)/.56f).coerceIn(0f,1f)
                if (t > 0f) {
                    val visible = if (t == 1f) path else {
                        val measure = PathMeasure()
                        measure.setPath(path, false)
                        Path().also { measure.getSegment(0f, measure.length*(1-(1-t)*(1-t)), it, true) }
                    }
                    drawPath(visible, color, style = Stroke(width, cap = StrokeCap.Round, join = StrokeJoin.Round))
                }
            }
            val light = ((progress-.65f)/.35f).coerceIn(0f,1f)
            drawCircle(signal, 12f*light, Offset(90f,60f))
            drawCircle(core, 5f*light, Offset(90f,60f))
        }
    }
}
