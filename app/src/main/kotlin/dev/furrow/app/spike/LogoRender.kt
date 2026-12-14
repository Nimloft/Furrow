@file:OptIn(androidx.compose.ui.ExperimentalComposeUiApi::class)

package dev.furrow.app.spike

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.ImageComposeScene
import androidx.compose.ui.unit.Density
import androidx.compose.ui.unit.dp
import androidx.compose.ui.graphics.drawscope.translate
import dev.furrow.app.splash.SplashArt
import dev.furrow.app.splash.SplashTimeline
import dev.furrow.app.ui.FurrowLogo
import dev.furrow.app.ui.LogoIcon
import org.jetbrains.skia.EncodedImageFormat
import java.awt.image.BufferedImage
import java.io.ByteArrayInputStream
import java.io.ByteArrayOutputStream
import java.io.File
import java.nio.ByteBuffer
import java.nio.ByteOrder
import javax.imageio.IIOImage
import javax.imageio.ImageIO
import javax.imageio.ImageTypeSpecifier
import javax.imageio.metadata.IIOMetadataNode

/**
 * `./gradlew :app:runLogoRender --args=DIR` writes every branding image from [FurrowLogo]:
 * the amber logo on black (`logo-1440.png`), the app icon at each size (`icon-*.png`), the Windows
 * icon (`furrow.ico`) and the README's startup animation (`splash.gif`).
 */
fun main(args: Array<String>) {
    val out = File(args.firstOrNull() ?: "build/logo").apply { mkdirs() }
    fun render(width: Int, height: Int = width, content: @androidx.compose.runtime.Composable () -> Unit): ByteArray {
        val scene = ImageComposeScene(width, height, Density(1f), content = content)
        return try { scene.render().encodeToData(EncodedImageFormat.PNG)!!.bytes } finally { scene.close() }
    }

    File(out, "logo-1440.png").writeBytes(render(1440) {
        Box(Modifier.fillMaxSize().background(Color.Black)) {
            // Same placement as the design frame: the path is drawn in 1440 units.
            Canvas(Modifier.fillMaxSize()) {
                val b = FurrowLogo.bounds
                val p = FurrowLogo.path(androidx.compose.ui.geometry.Size(b.width, b.height))
                translate(b.left, b.top) { drawPath(p, dev.furrow.app.ui.Furrow.Amber) }
            }
        }
    })

    val icons = listOf(512, 256, 128, 64, 48, 32, 24, 16).associateWith { s ->
        render(s) {
            Box(Modifier.fillMaxSize().clip(RoundedCornerShape((s * LogoIcon.CornerFraction).dp)).background(LogoIcon.Tile).padding((s * LogoIcon.InsetFraction).dp)) {
                Canvas(Modifier.fillMaxSize()) { drawPath(FurrowLogo.path(size), LogoIcon.Mark) }
            }
        }
    }
    icons.filterKeys { it >= 48 }.forEach { (s, png) -> File(out, "icon-$s.png").writeBytes(png) }
    File(out, "furrow.ico").writeBytes(ico(icons.filterKeys { it <= 256 }))

    File(out, "splash.gif").writeBytes(splashGif(::render))
    println("wrote ${out.absolutePath}")
}

/** A Windows icon holding each image as PNG (supported since Windows Vista). */
private fun ico(images: Map<Int, ByteArray>): ByteArray {
    val sorted = images.toSortedMap()
    val header = ByteBuffer.allocate(6 + 16 * sorted.size).order(ByteOrder.LITTLE_ENDIAN)
    header.putShort(0).putShort(1).putShort(sorted.size.toShort())
    var offset = header.capacity()
    for ((size, png) in sorted) {
        val b = if (size >= 256) 0 else size // 0 means 256
        header.put(b.toByte()).put(b.toByte()).put(0).put(0)
        header.putShort(1).putShort(32).putInt(png.size).putInt(offset)
        offset += png.size
    }
    return ByteArrayOutputStream().apply { write(header.array()); sorted.values.forEach(::write) }.toByteArray()
}

/** The startup animation, as the app plays it, ending in its fade to the app (here black). */
private fun splashGif(render: (Int, Int, @androidx.compose.runtime.Composable () -> Unit) -> ByteArray): ByteArray {
    val width = 720
    val height = 405
    val stepMs = 40L
    val timeline = SplashTimeline()
    val readyAt = 2600L
    val frames = generateSequence(0L) { it + stepMs }
        .map { it to timeline.frame(it, readyAt) }
        .takeWhile { (_, f) -> !f.finished }
        .map { (_, f) -> render(width, height) { Box(Modifier.fillMaxSize().background(Color.Black)) { SplashArt(f, Modifier.fillMaxSize()) } } }
        .map { ImageIO.read(ByteArrayInputStream(it)).let { img -> BufferedImage(width, height, BufferedImage.TYPE_INT_RGB).apply { graphics.drawImage(img, 0, 0, null) } } }
        .toList()

    val writer = ImageIO.getImageWritersBySuffix("gif").next()
    val bytes = ByteArrayOutputStream()
    ImageIO.createImageOutputStream(bytes).use { stream ->
        writer.output = stream
        writer.prepareWriteSequence(null)
        frames.forEachIndexed { i, image ->
            val type = ImageTypeSpecifier.createFromRenderedImage(image)
            val meta = writer.getDefaultImageMetadata(type, null)
            val format = meta.nativeMetadataFormatName
            val root = meta.getAsTree(format) as IIOMetadataNode
            fun node(name: String) = (0 until root.length).map { root.item(it) as IIOMetadataNode }.firstOrNull { it.nodeName == name }
                ?: IIOMetadataNode(name).also(root::appendChild)
            node("GraphicControlExtension").apply {
                setAttribute("disposalMethod", "none")
                setAttribute("userInputFlag", "FALSE")
                setAttribute("transparentColorFlag", "FALSE")
                // Hold the last (black) frame a moment before the loop starts again.
                setAttribute("delayTime", (if (i == frames.lastIndex) 100 else stepMs / 10).toString())
                setAttribute("transparentColorIndex", "0")
            }
            if (i == 0) {
                node("ApplicationExtensions").appendChild(IIOMetadataNode("ApplicationExtension").apply {
                    setAttribute("applicationID", "NETSCAPE")
                    setAttribute("authenticationCode", "2.0")
                    userObject = byteArrayOf(1, 0, 0) // loop forever
                })
            }
            meta.setFromTree(format, root)
            writer.writeToSequence(IIOImage(image, null, meta), null)
        }
        writer.endWriteSequence()
    }
    return bytes.toByteArray()
}
