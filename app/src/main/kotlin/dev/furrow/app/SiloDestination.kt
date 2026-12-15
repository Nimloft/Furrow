package dev.furrow.app

import dev.furrow.app.nav.Route

internal fun siloDestination(action: String, expected: String?, active: String?): Route? {
    when (action) {
        "settings" -> return Route.Settings
        "downloads" -> return Route.Downloads
    }
    if (expected.isNullOrBlank() || active.isNullOrBlank() ||
        expected.trimEnd('/') != active.trimEnd('/')) return null
    val id = action.substringAfter(':', "")
    if (!id.matches(Regex("[A-Za-z0-9_][A-Za-z0-9_.:-]{0,199}"))) return null
    return when (action.substringBefore(':')) {
        "detail" -> Route.Detail(id)
        "play" -> Route.Playing(id)
        else -> null
    }
}
