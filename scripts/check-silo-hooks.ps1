<#
Checks that a Silo server's web client still contains what Furrow hooks into.

Furrow styles and drives Silo's own web interface, so a Silo release that renames
a class or a label can quietly break a Furrow feature. This reads the hook list
in app/src/siloDev/hooks.json, downloads the server's public web client bundle
(no sign-in needed, nothing is sent but GET requests for its own assets) and
reports any hook whose marker no longer appears.

    ./scripts/check-silo-hooks.ps1 -Server https://silo.example.com

Exit code 0: every required marker found. 1: a required marker is missing.
2: the bundle could not be read. The in-app view of the same list is
F2 → Troubleshooting → Integration health.

-UpdateLabels also rewrites app/src/siloDev/hookLabels.json with every
language's text for the Silo labels that hooks.json names.
#>
param([Parameter(Mandatory)][string]$Server, [int]$MaxAssets = 1500, [switch]$UpdateLabels)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12 -bor [Net.SecurityProtocolType]'Tls13'

$root = Split-Path $PSScriptRoot
$hooks = Get-Content -Raw (Join-Path $root 'app/src/siloDev/hooks.json') | ConvertFrom-Json
$base = [Uri]($Server.TrimEnd('/') + '/')
if ($base.Scheme -notin 'http', 'https' -or $base.UserInfo) { throw 'Use an http(s) server address without credentials.' }

function Get-Text([Uri]$url) {
    $response = Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 30 -MaximumRedirection 0 -Headers @{ 'User-Agent' = 'Furrow hook check' }
    if ($response.Content -is [byte[]]) { return [Text.Encoding]::UTF8.GetString($response.Content) }
    return [string]$response.Content
}

try { $html = Get-Text $base } catch { Write-Error "Could not load $base : $($_.Exception.Message)"; exit 2 }

# Follow same-origin scripts and stylesheets, then chunks the scripts import.
$queue = [Collections.Generic.Queue[Uri]]::new()
$seen = [Collections.Generic.HashSet[string]]::new()
$pattern = '(?:src|href)\s*=\s*["'']([^"''#?]+\.(?:m?js|css))'
foreach ($m in [regex]::Matches($html, $pattern)) {
    $u = [Uri]::new($base, $m.Groups[1].Value)
    if ($u.Authority -eq $base.Authority -and $seen.Add($u.AbsoluteUri)) { $queue.Enqueue($u) }
}
$corpus = [Text.StringBuilder]::new($html)
$read = 0; $skipped = 0
while ($queue.Count -and $read -lt $MaxAssets) {
    $u = $queue.Dequeue()
    try { $text = Get-Text $u; $read++ } catch { $skipped++; continue }
    [void]$corpus.Append("`n").Append($text)
    if ($u.AbsolutePath -match '\.m?js$') {
        foreach ($m in [regex]::Matches($text, '["''`]((?:\.{1,2}/|/)?[\w./-]+\.(?:m?js|css))["''`]')) {
            # ./x.js and ../x.js are module-relative. Bundlers write bare assets/x.js
            # for preloads, relative to the site root.
            $path = $m.Groups[1].Value
            $next = if ($path -match '^\.{1,2}/') { [Uri]::new($u, $path) } else { [Uri]::new($base, $path.TrimStart('/')) }
            if ($next.Authority -eq $base.Authority -and $seen.Add($next.AbsoluteUri)) { $queue.Enqueue($next) }
        }
    }
}
if ($read -eq 0) { Write-Error 'The server returned no web client scripts. Is this a Silo web client address?'; exit 2 }

$bundle = $corpus.ToString()

if ($UpdateLabels) {
    # Silo ships one compiled message file per language. Collect every literal
    # leading text for the message keys the hooks name, for Hooks.js to match.
    $labels = [ordered]@{}
    foreach ($key in ($hooks | Where-Object labels | ForEach-Object labels | Sort-Object -Unique)) {
        $texts = [Collections.Generic.List[string]]::new()
        $pattern = '"' + [regex]::Escape($key) + '":\[\{"type":0,"value":"((?:[^"\\]|\\.)*)"'
        foreach ($m in [regex]::Matches($bundle, $pattern)) {
            $text = ('"' + $m.Groups[1].Value + '"' | ConvertFrom-Json).Trim()
            if ($text -and -not $texts.Contains($text)) { $texts.Add($text) }
        }
        if (-not $texts.Count) { Write-Warning "No translations found for $key" }
        $labels[$key] = @($texts | Sort-Object)
    }
    $file = Join-Path $root 'app/src/siloDev/hookLabels.json'
    $json = "{`n" + (($labels.Keys | ForEach-Object { "  " + (ConvertTo-Json $_) + ": " + (ConvertTo-Json -Compress @($labels[$_])) }) -join ",`n") + "`n}"
    [IO.File]::WriteAllText($file, $json.Replace("`r`n", "`n") + "`n", [Text.UTF8Encoding]::new($false))
    Write-Output "Wrote $(($labels.Values | ForEach-Object Count | Measure-Object -Sum).Sum) labels for $($labels.Count) keys to app/src/siloDev/hookLabels.json."
}
$missing = @()
$rows = foreach ($hook in $hooks) {
    $found = $bundle.IndexOf($hook.marker, [StringComparison]::OrdinalIgnoreCase) -ge 0
    if (-not $found -and -not $hook.optional) { $missing += $hook.name }
    [pscustomobject]@{
        Hook   = $hook.name
        Marker = $hook.marker
        Status = if ($found) { 'found' } elseif ($hook.optional) { 'missing (optional)' } else { 'MISSING' }
        UsedBy = $hook.feature
    }
}
$rows | Format-Table -AutoSize | Out-String -Width 200 | Write-Output
Write-Output "Read $read web client files from $($base.Authority)$(if ($skipped) { " ($skipped could not be loaded)" })."
if ($env:GITHUB_STEP_SUMMARY) {
    $lines = @('### Silo hook check', '', '| Hook | Status | Used by |', '|---|---|---|')
    $lines += $rows | ForEach-Object { "| $($_.Hook) | $($_.Status) | $($_.UsedBy) |" }
    Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY -Value $lines
}
if ($missing) { Write-Error ("Silo no longer contains: " + ($missing -join ', ')); exit 1 }
