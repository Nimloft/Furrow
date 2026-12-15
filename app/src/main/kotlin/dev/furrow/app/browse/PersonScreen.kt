package dev.furrow.app.browse

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.hoverable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.grid.GridItemSpan
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.pointer.PointerIcon
import androidx.compose.ui.input.pointer.pointerHoverIcon
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import dev.furrow.app.nav.rememberEntry
import dev.furrow.app.ui.Artwork
import dev.furrow.app.ui.Furrow
import dev.furrow.app.ui.isActive
import dev.furrow.app.ui.rememberInitialFocus
import kotlinx.coroutines.launch
import org.koin.core.Koin
import org.siloserver.silo.common.i18n.text
import org.siloserver.silo.model.catalog.Person
import org.siloserver.silo.model.catalog.PersonWorksFilter
import org.siloserver.silo.model.catalog.personMetadataBadges
import org.siloserver.silo.model.catalog.personWorksFiltersForTv
import org.siloserver.silo.network.ApiResult
import org.siloserver.silo.network.apiv2.CatalogContinuationV2
import org.siloserver.silo.repository.CatalogRepository

/** The filmography filters Furrow offers: its libraries hold films and series. */
internal fun personFilters(): List<PersonWorksFilter> = personWorksFiltersForTv().filter { it.key in setOf("all", "movie", "series") }

/**
 * A cast or crew member: their portrait, born/age/birthplace, biography, then their movies and
 * series in this library, newest first, filtered to films or TV.
 */
@Composable
fun PersonScreen(koin: Koin, personId: Long, name: String, onOpen: (CardModel) -> Unit) {
    val catalog = remember { koin.get<CatalogRepository>() }
    val scope = rememberCoroutineScope()
    var focused by remember { mutableStateOf<CardModel?>(null) }
    var lastFocused by rememberSaveable { mutableStateOf<String?>(null) }
    var person by remember(personId) { mutableStateOf<Person?>(null) }
    LaunchedEffect(personId) { (catalog.getPerson(personId) as? ApiResult.Success)?.let { person = it.data } }
    val filters = remember { personFilters() }
    var filterKey by rememberSaveable(personId) { mutableStateOf("all") }
    val filter = filters.firstOrNull { it.key == filterKey } ?: filters.first()
    val pager = rememberEntry("person:$personId:${filter.key}") {
        LibraryPager<CatalogContinuationV2> { c -> catalog.getPersonItems(personId, mediaType = filter.serverMediaType, continuation = c, limit = 60).toPage() }
    }
    val state by pager.state.collectAsState()
    LaunchedEffect(pager) { if (pager.state.value.items.isEmpty()) pager.loadMore() }
    val first = rememberInitialFocus(state.items.isNotEmpty())
    Box(Modifier.fillMaxSize()) {
        PageBackdrop(focused)
        PosterGrid(state, { scope.launch { pager.loadMore() } }, { scope.launch { pager.retry() } }, onOpen, { focused = it; lastFocused = it.id },
            emptyText = "Nothing with $name in your library", firstFocus = first, restoreId = lastFocused, header = {
                item(span = { GridItemSpan(maxLineSpan) }) {
                    Column(Modifier.padding(top = 56.dp, bottom = 8.dp)) {
                        PersonHeader(person, name)
                        Box(Modifier.padding(top = 36.dp, bottom = 24.dp).fillMaxWidth().height(1.dp).background(Color.White.copy(alpha = 0.07f)))
                        Row(verticalAlignment = Alignment.CenterVertically) {
                            Text("Filmography", color = Furrow.Text, fontSize = 23.sp, fontWeight = FontWeight.SemiBold, modifier = Modifier.weight(1f))
                            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                                filters.forEach { f -> Pill(f.title, selected = f.key == filter.key) { filterKey = f.key } }
                            }
                        }
                    }
                }
            })
    }
}

/** The portrait, name, born/age/birthplace chips and biography; the name alone until the details arrive. */
@Composable
private fun PersonHeader(person: Person?, name: String) {
    Row {
        if (person?.photoUrl != null) {
            Artwork(person.photoUrl, person.photoThumbhash, name, Modifier.size(180.dp, 240.dp).clip(RoundedCornerShape(12.dp)))
            Spacer(Modifier.width(32.dp))
        }
        Column(Modifier.widthIn(max = 900.dp)) {
            Text(person?.name ?: name, color = Furrow.Text, fontSize = 44.sp, fontWeight = FontWeight.Bold)
            val badges = person?.let { personMetadataBadges(it).map { b -> b.text() } }.orEmpty()
            if (badges.isNotEmpty()) {
                FlowRow(Modifier.padding(top = 12.dp), horizontalArrangement = Arrangement.spacedBy(8.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    badges.forEach { b ->
                        Text(b.uppercase(), color = Furrow.Text2, fontSize = 12.sp, fontWeight = FontWeight.SemiBold, letterSpacing = 1.2.sp,
                            modifier = Modifier.clip(RoundedCornerShape(6.dp)).background(Color.White.copy(alpha = 0.08f)).padding(horizontal = 10.dp, vertical = 5.dp))
                    }
                }
            }
            person?.bio?.trim()?.takeIf { it.isNotEmpty() }?.let { Biography(it) }
        }
    }
}

/** The biography, five lines at first; More shows the rest. */
@Composable
private fun Biography(text: String) {
    var expanded by remember(text) { mutableStateOf(false) }
    var overflows by remember(text) { mutableStateOf(false) }
    Text(text, color = Furrow.Text2, fontSize = 16.sp, lineHeight = 25.sp, maxLines = if (expanded) Int.MAX_VALUE else 5,
        overflow = TextOverflow.Ellipsis, onTextLayout = { if (!expanded) overflows = it.hasVisualOverflow },
        modifier = Modifier.padding(top = 18.dp))
    if (overflows || expanded) {
        val interaction = remember { MutableInteractionSource() }
        val active = interaction.isActive()
        Text(if (expanded) "Less" else "More", color = if (active) Color.Black else Furrow.Amber, fontSize = 15.sp, fontWeight = FontWeight.SemiBold,
            modifier = Modifier.padding(top = 8.dp).clip(RoundedCornerShape(6.dp)).background(if (active) Color.White else Color.Transparent)
                .hoverable(interaction).pointerHoverIcon(PointerIcon.Hand).clickable(interaction, indication = null) { expanded = !expanded }
                .padding(horizontal = 6.dp, vertical = 2.dp))
    }
}
