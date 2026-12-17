package dev.furrow.app.ui

import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.drawscope.DrawScope
import androidx.compose.ui.graphics.drawscope.inset
import androidx.compose.ui.graphics.painter.Painter

/** The app icon: Headland on a lime rounded square. */
object LogoIcon : Painter() {
    /** The tile and the mark on it, shared with the rendered icon files. */
    val Tile = FurrowLogo.Lime
    val Mark = FurrowLogo.Ink
    const val CornerFraction = 0.22f
    const val InsetFraction = 0.065f

    override val intrinsicSize = Size(256f, 256f)

    override fun DrawScope.onDraw() {
        val d = size.minDimension
        drawRoundRect(Tile, cornerRadius = CornerRadius(d * CornerFraction))
        inset(d * InsetFraction) { FurrowLogo.draw(this, Mark) }
    }
}
