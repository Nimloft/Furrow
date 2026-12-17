package dev.furrow.app.ui

import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.tween
import androidx.compose.foundation.border
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.interaction.collectIsFocusedAsState
import androidx.compose.foundation.interaction.collectIsHoveredAsState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.scale
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Shape
import androidx.compose.ui.unit.dp

/** The Windows shell passes six RGB values to its child. Standalone builds retain their own defaults. */
object Furrow {
    private val palette = System.getenv("FURROW_THEME_RGB")?.split(",")
        ?.takeIf { it.size == 6 && it.all { rgb -> rgb.matches(Regex("#[0-9a-fA-F]{6}")) } }
        ?.map { Color(0xFF000000L or it.drop(1).toLong(16)) }
    val Black = palette?.get(0) ?: Color(0xFF000000)
    val Surface = palette?.get(1) ?: Color(0xFF0A0A0A)
    val Elevated = palette?.get(2) ?: Color(0xFF15171C)
    val Text = palette?.get(3) ?: Color(0xFFEDEDED)
    val Text2 = palette?.get(4) ?: Text.copy(alpha = 0.60f)
    val Text3 = palette?.get(4)?.copy(alpha = 0.82f) ?: Text.copy(alpha = 0.38f)
    val Hairline = Text.copy(alpha = 0.12f)
    val Amber = palette?.get(5) ?: Color(0xFFE8B86E)
    val Error = Color(0xFFB00020)
}

/** Whether a component is focused (keyboard) or hovered (mouse): both get the focus look. */
@Composable
fun MutableInteractionSource.isActive(): Boolean {
    val focused by collectIsFocusedAsState()
    val hovered by collectIsHoveredAsState()
    return focused || hovered
}

/** The focused-card look: a gentle lift (scale 1.04) and a thin, slightly soft white ring. */
@Composable
fun Modifier.focusCard(active: Boolean, shape: Shape): Modifier {
    val scale by animateFloatAsState(if (active) 1.04f else 1f, tween(150))
    return this.scale(scale).then(if (active) Modifier.border(2.dp, Color.White.copy(alpha = 0.9f), shape) else Modifier)
}
