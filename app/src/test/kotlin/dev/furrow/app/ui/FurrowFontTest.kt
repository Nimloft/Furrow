package dev.furrow.app.ui

import androidx.compose.ui.text.font.FontFamily
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNotEquals
import kotlin.test.assertNotNull

class FurrowFontTest {
    @Test fun theFontAndItsLicenceShipWithTheApp() {
        assertNotNull(javaClass.classLoader.getResource("fonts/PlusJakartaSans.ttf"))
        assertNotNull(javaClass.classLoader.getResource("fonts/OFL-PlusJakartaSans.txt"))
        assertNotEquals<FontFamily>(FontFamily.Default, FurrowFont.family)
    }

    @Test fun everyStyleUsesIt() {
        val t = FurrowFont.typography()
        listOf(t.displayLarge, t.headlineMedium, t.titleSmall, t.bodyLarge, t.labelSmall).forEach { assertEquals(FurrowFont.family, it.fontFamily) }
    }

    @Test fun weightsOutsideTheFontAreDrawnAtItsLimits() {
        assertEquals(200, FurrowFont.axisWeight(100))
        assertEquals(600, FurrowFont.axisWeight(600))
        assertEquals(800, FurrowFont.axisWeight(900))
    }
}
