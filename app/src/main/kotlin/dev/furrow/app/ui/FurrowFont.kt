package dev.furrow.app.ui

import androidx.compose.material3.Typography
import androidx.compose.ui.text.ExperimentalTextApi
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontStyle
import androidx.compose.ui.text.font.FontVariation
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.platform.Font

/**
 * Plus Jakarta Sans, the font Silo's web client sets for its whole interface, so Furrow reads like it.
 * One variable font file (weights 200 to 800, SIL Open Font License, fonts/OFL-PlusJakartaSans.txt)
 * serves every weight: each is the same file with its weight axis set.
 */
object FurrowFont {
    private const val RESOURCE = "fonts/PlusJakartaSans.ttf"

    /** The weights the app asks for; heavier or lighter than the font goes is drawn at its limit. */
    private val weights = listOf(100, 200, 300, 400, 500, 600, 700, 800, 900)

    /** The axis value a weight is drawn at: the font runs from 200 to 800. */
    internal fun axisWeight(weight: Int): Int = weight.coerceIn(200, 800)

    @OptIn(ExperimentalTextApi::class)
    val family: FontFamily by lazy {
        val bytes = runCatching { FurrowFont::class.java.classLoader.getResourceAsStream(RESOURCE)?.use { it.readBytes() } }.getOrNull()
            ?: return@lazy FontFamily.Default
        FontFamily(weights.map { w ->
            Font("PlusJakartaSans-$w", bytes, FontWeight(w), FontStyle.Normal,
                variationSettings = FontVariation.Settings(FontVariation.weight(axisWeight(w))))
        })
    }

    /** Material's type scale, every style set in [family]; text that names no style takes bodyLarge's. */
    fun typography(): Typography = Typography().let { t ->
        fun TextStyle.f() = copy(fontFamily = family)
        Typography(
            displayLarge = t.displayLarge.f(), displayMedium = t.displayMedium.f(), displaySmall = t.displaySmall.f(),
            headlineLarge = t.headlineLarge.f(), headlineMedium = t.headlineMedium.f(), headlineSmall = t.headlineSmall.f(),
            titleLarge = t.titleLarge.f(), titleMedium = t.titleMedium.f(), titleSmall = t.titleSmall.f(),
            bodyLarge = t.bodyLarge.f(), bodyMedium = t.bodyMedium.f(), bodySmall = t.bodySmall.f(),
            labelLarge = t.labelLarge.f(), labelMedium = t.labelMedium.f(), labelSmall = t.labelSmall.f(),
        )
    }
}
