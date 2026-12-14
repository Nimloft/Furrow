package dev.furrow.app

import kotlin.test.Test
import kotlin.test.assertEquals

class WmClassTest {
    /** The desktop entry's StartupWMClass=furrow must match the window, or the taskbar shows no icon. */
    @Test fun theWindowClassIsFurrow() {
        if (java.awt.GraphicsEnvironment.isHeadless() || !System.getProperty("os.name").startsWith("Linux")) return
        WmClass.set("furrow")
        val f = Class.forName("sun.awt.X11.XToolkit").getDeclaredField("awtAppClassName").apply { isAccessible = true }
        assertEquals("furrow", f.get(null))
    }
}
