package dev.furrow.app.splash

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.offset
import androidx.compose.material3.Text
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.sp
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.unit.dp
import androidx.compose.ui.input.pointer.pointerInput
import dev.furrow.app.ui.FurrowLogo

/** Draw Headland until the app is ready. */
@Composable
fun SplashScreen(ready: Boolean, onFinished: () -> Unit) {
    val timeline = remember { SplashTimeline() }
    val isReady by rememberUpdatedState(ready)
    var frame by remember { mutableStateOf(timeline.frame(0, null)) }
    LaunchedEffect(Unit) {
        val t0 = withFrameMillis { it }
        var readyAt: Long? = null
        while (true) {
            val now = withFrameMillis { it } - t0
            if (isReady && readyAt == null) readyAt = now
            frame = timeline.frame(now, readyAt)
            if (frame.finished) break
        }
        onFinished()
    }

    SplashArt(frame, Modifier.fillMaxSize().pointerInput(Unit) {
        awaitPointerEventScope { while (true) awaitPointerEvent().changes.forEach { it.consume() } }
    })
}

/** One moment of the splash, as [SplashTimeline] describes it (also rendered for the README's GIF). */
@Composable
internal fun SplashArt(frame: SplashFrame, modifier: Modifier = Modifier) {
    BoxWithConstraints(modifier.graphicsLayer { alpha = frame.screenAlpha }.background(FurrowLogo.Lime)) {
        val side = minOf(maxHeight * .46f, maxWidth * .46f)
        Canvas(Modifier.align(Alignment.Center).offset(y = -side * .21f).size(side)) {
            FurrowLogo.draw(this, progress = frame.progress)
        }
        Text("Furrow", color = FurrowLogo.Ink, fontSize = (side.value * .38f).sp,
            fontWeight = FontWeight.Black, letterSpacing = (-side.value * .010f).sp,
            modifier = Modifier.align(Alignment.Center).offset(y = side * .51f)
                .graphicsLayer { alpha = frame.textAlpha; translationY = frame.textRise * 12.dp.toPx() })
    }
}
