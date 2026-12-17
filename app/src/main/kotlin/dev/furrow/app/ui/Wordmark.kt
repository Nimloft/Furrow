package dev.furrow.app.ui

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.size
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp

@Composable
fun FurrowMark(modifier: Modifier = Modifier, color: Color = FurrowLogo.Lime) {
    Canvas(modifier) { FurrowLogo.draw(this, color) }
}

/** The mark beside the name, as the sidebar shows it. */
@Composable
fun FurrowWordmark(modifier: Modifier = Modifier, markSize: Dp = 30.dp) {
    Row(modifier, verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
        FurrowMark(Modifier.size(markSize))
        Text("Furrow", color = Furrow.Text, fontSize = 21.sp, fontWeight = FontWeight.ExtraBold, letterSpacing = (-1).sp, maxLines = 1)
    }
}
