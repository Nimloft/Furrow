param([switch]$Test,[switch]$Release,[switch]$Preview,[string]$Version='1.1.0',[ValidatePattern('^[A-Za-z0-9][A-Za-z0-9-]{0,40}$')][string]$Folder)
if ($Version -notmatch '^\d+\.\d+\.\d+$' -or ($Test -and $Release) -or (($Preview -or $Folder) -and ($Test -or $Release)) -or ($Preview -and $Folder)) { throw 'Invalid build mode or version' }
$ErrorActionPreference = 'Stop'
# Both GitHub workflows run this as a separate required step before packaging.
if (!$Test -and !$env:GITHUB_ACTIONS) {
    & $PSCommandPath -Test -Version $Version
}
$root = Split-Path (Split-Path $PSScriptRoot)
$cache = Join-Path $root 'build/silo-ui'
$dist = Join-Path $root 'dist'
$devFolder = if ($Folder) { "Furrow-$Folder" } elseif ($Preview) { 'Furrow-preview' } else { 'Furrow-dev' }
$target = Join-Path $dist $devFolder
$run = [Guid]::NewGuid().ToString('N')
$out = Join-Path $root "build/dev-stage-$run"
$previous = Join-Path $root "build/dev-old-$run"

function Assert-DevFolder([string]$Path, [string]$Expected) {
    $item = Get-Item -LiteralPath $Path -Force
    if (!$item.PSIsContainer -or $item.FullName -ne [IO.Path]::GetFullPath($Expected) -or
        ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw "Unexpected folder: $Path" }
}
New-Item -ItemType Directory -Force $cache,$dist | Out-Null
Assert-DevFolder $dist (Join-Path $root 'dist')
Assert-DevFolder (Join-Path $root 'build') (Join-Path $root 'build')
New-Item -ItemType Directory $out | Out-Null
try {
$zip = Join-Path $cache 'webview.zip'
$webviewVersion = '1.0.3537.50'
if (!(Test-Path $zip)) {
    Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$webviewVersion/microsoft.web.webview2.$webviewVersion.nupkg" -OutFile $zip -UseBasicParsing
}
if ((Get-FileHash $zip).Hash -ne '5EA526BBD728ADDA0DA4D31219267E96460494A427E4894C4E09D9F320F4B9AA') {
    throw 'Unexpected WebView2 SDK checksum'
}
$bc = Join-Path $cache 'bc.zip'
if (!(Test-Path $bc)) {
    Invoke-WebRequest 'https://api.nuget.org/v3-flatcontainer/bouncycastle.cryptography/2.6.2/bouncycastle.cryptography.2.6.2.nupkg' -OutFile $bc
}
if ((Get-FileHash $bc).Hash -ne '623936FB1FD171579C706390390711282898CF2C759A5167852E5AB82208F8CB') { throw 'Unexpected Bouncy Castle checksum' }
Expand-Archive $bc "$cache/bc" -Force
Copy-Item "$cache/bc/lib/net461/BouncyCastle.Cryptography.dll" $out
Copy-Item "$cache/bc/LICENSE.md" "$out/LICENSE-BouncyCastle.md"
$metadata = Join-Path $out 'Version.cs'
Set-Content $metadata ('[assembly:System.Reflection.AssemblyVersion("' + $Version + '.0")][assembly:System.Reflection.AssemblyProduct("Furrow")][assembly:System.Reflection.AssemblyCompany("Nimloft")]')
$sdk = Join-Path $cache 'sdk'
Expand-Archive $zip $sdk -Force
foreach ($name in 'Core','WinForms') {
    Copy-Item "$sdk/lib/net462/Microsoft.Web.WebView2.$name.dll" $out
}
Copy-Item "$sdk/runtimes/win-x64/native/WebView2Loader.dll" $out
Copy-Item "$sdk/LICENSE.txt","$sdk/NOTICE.txt" $out
$exe = Join-Path $out 'Furrow-Silo-Dev.exe'
$options = @("/target:winexe")
if ($Release) {
    $exe = Join-Path $out 'furrow.exe'
    $options += '/define:RELEASE'
}
if ($Test) {
    $exe = Join-Path $out "Smoke.exe"
    $options = @("/target:exe", "/define:SMOKE", "$root\app\src\siloDev\Smoke.cs", "$root\app\src\siloDev\EndToEnd.cs", "/resource:$root\app\src\siloDev\StreamingTests.js,StreamingTests", "/resource:$root\app\src\siloDev\EndToEnd.js,EndToEnd", "/resource:$root\app\src\siloDev\MomentsTests.js,MomentsTests")
}
$winmd = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\UnionMetadata\10.*\Windows.winmd" | Sort-Object FullName -Descending | Select-Object -First 1
if (!$winmd) { throw "Windows 10 SDK metadata is required for media controls" }
& "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /platform:x64 "/lib:$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\WPF" /reference:PresentationFramework.dll /reference:PresentationCore.dll /reference:WindowsBase.dll /reference:System.Xaml.dll /reference:System.Net.Http.dll "/reference:$out\BouncyCastle.Cryptography.dll" "/resource:$root\app\src\main\resources\update-key.pub,UpdateKey" /warnaserror "/out:$exe" "/win32icon:$root\packaging\windows\furrow.ico" "/reference:$out\Microsoft.Web.WebView2.Core.dll" "/reference:$out\Microsoft.Web.WebView2.WinForms.dll" "/reference:$($winmd.FullName)" /reference:System.Runtime.dll /reference:System.Runtime.InteropServices.WindowsRuntime.dll /reference:System.Runtime.WindowsRuntime.dll /reference:System.Web.Extensions.dll "/resource:$root\packaging\release-notes.md,ReleaseNotes" "/resource:$root\app\src\siloDev\Overlay.js,Overlay" "/resource:$root\app\src\siloDev\Hooks.js,Hooks" "/resource:$root\app\src\siloDev\hooks.json,HookList" "/resource:$root\app\src\siloDev\hookLabels.json,HookLabels" "/resource:$root\app\src\siloDev\Home.js,Home" "/resource:$root\app\src\siloDev\Moments.js,Moments" "/resource:$root\app\src\siloDev\Furrow.css,Skin" "/resource:$root\assets\branding\turn.svg,Logo" "/resource:$root\assets\branding\turn-compact.svg,CompactLogo" "/resource:$root\app\src\siloDev\Panels.js,Panels" "/resource:$root\packaging\windows\furrow.ico,TurnIcon" "/resource:$root\app\src\siloDev\Controls.js,Controls" "/resource:$root\app\src\siloDev\Streaming.js,Streaming" "/resource:$root\app\src\siloDev\Offline.js,Offline" "/resource:$root\app\src\siloDev\Routes.js,Routes" "/resource:$root\app\src\siloDev\LocalPlayer.html,LocalPlayer" "/resource:$root\app\src\siloDev\Night.js,Night" "/resource:$root\app\src\siloDev\Remote.html,Remote" @options $metadata "$root\app\src\siloDev\Visuals.cs" "$root\app\src\siloDev\WindowsDesktop.cs" "$root\app\src\siloDev\SettingsPages.cs" "$root\app\src\siloDev\DownloadQueue.cs" "$root\app\src\siloDev\DownloadFolder.cs" "$root\app\src\siloDev\OfflineSync.cs" "$root\app\src\siloDev\Routes.cs" "$root\app\src\siloDev\OfflineExtras.cs" "$root\app\src\siloDev\Backup.cs" "$root\app\src\siloDev\Displays.cs" "$root\app\src\siloDev\Power.cs" "$root\app\src\siloDev\Viewing.cs" "$root\app\src\siloDev\EpisodeAlerts.cs" "$root\app\src\siloDev\Remote.cs" "$root\app\src\siloDev\Qr.cs" "$root\app\src\siloDev\DesktopPreferences.cs" "$root\app\src\siloDev\Cinema.cs" "$root\app\src\siloDev\Updates.cs" "$root\app\src\siloDev\Taskbar.cs" "$root\app\src\siloDev\Controller.cs" "$root\app\src\siloDev\Downloads.cs" "$root\app\src\siloDev\NativeViews.cs" "$root\app\src\siloDev\Themes.cs" "$root\app\src\siloDev\Experience.cs" "$root\app\src\siloDev\Integration.cs" "$root\app\src\siloDev\Player.cs" "$root\app\src\siloDev\Tools.cs" "$root\app\src\siloDev\Diagnostics.cs" "$root\app\src\siloDev\Furrow.cs"
if ($LASTEXITCODE) { throw 'Furrow Silo dev build failed' }

Remove-Item -LiteralPath $metadata
Copy-Item "$root/LICENSE","$root/NOTICE" $out
if ($Test) {
    $reports = Join-Path $root 'build/reports/tests/furrow'
    New-Item -ItemType Directory -Force $reports | Out-Null
    $log = Join-Path $reports 'end-to-end.log'
    # Windows PowerShell treats native stderr as errors. Keep failure details in the log.
    $ErrorActionPreference = 'Continue'
    & $exe 2>&1 | ForEach-Object { "$_" } | Tee-Object -FilePath $log
    $code = $LASTEXITCODE
    $ErrorActionPreference = 'Stop'
    $count = @(Select-String -Path $log -Pattern '^PASS ').Count
    $passed = $code -eq 0 -and (Select-String -Path $log -Pattern '^PASS end-to-end complete$' -Quiet)
    $summary = "Furrow end-to-end checks passed: $count (complete: $passed)"
    if ($env:GITHUB_STEP_SUMMARY) { Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY -Value $summary }
    if (!$passed) { throw "End-to-end tests failed. See $log" }
    return
}
if ($Release) {
    if ((Get-Item $exe).VersionInfo.FileVersion -ne "$Version.0") { throw 'Wrong build version' }
    $probe = Start-Process $exe -ArgumentList '--check' -WindowStyle Hidden -Wait -PassThru
    if ($probe.ExitCode -ne 0) { throw "Standalone playback check failed ($($probe.ExitCode))" }
    $iscc = (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source
    if (!$iscc) { $iscc = Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6/ISCC.exe' }
    & $iscc /Q "/DVersion=$Version" "/DAppDir=$out" "/O$dist" "$root/packaging/windows/furrow.iss"
    if ($LASTEXITCODE) { throw 'Installer build failed' }
    Copy-Item "$dist/Furrow-$Version-Setup.exe" "$dist/Furrow-Setup.exe" -Force
    return
}
# Replace only the generated dev image. Preserve the current build on failure.
Assert-DevFolder $out (Join-Path $root "build/dev-stage-$run")
if (Test-Path -LiteralPath $target) {
    Assert-DevFolder $target (Join-Path $dist $devFolder)
    if (!(Test-Path -LiteralPath "$target/Furrow-Silo-Dev.exe") -and
        !(Test-Path -LiteralPath "$target/furrow.exe")) { throw "Unrecognised dev folder: $target" }
    if (Get-ChildItem -LiteralPath $target -Force -Recurse | Where-Object {
        ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $_.Name -eq 'userdata'
    } | Select-Object -First 1) { throw 'Dev image contains user data or a linked path.' }
    [IO.Directory]::Move($target,$previous)
}
try {
    [IO.Directory]::Move($out,$target)
} catch {
    if (Test-Path -LiteralPath $previous) {
        Assert-DevFolder $previous (Join-Path $root "build/dev-old-$run")
        [IO.Directory]::Move($previous,$target)
    }
    throw
}
if (Test-Path -LiteralPath $previous) {
    Assert-DevFolder $previous (Join-Path $root "build/dev-old-$run")
    Remove-Item -LiteralPath $previous -Recurse -Force
}
Write-Output (Join-Path $target 'Furrow-Silo-Dev.exe')
} finally {
    if (Test-Path -LiteralPath $out) {
        Assert-DevFolder $out (Join-Path $root "build/dev-stage-$run")
        # WebView2 can hold the test profile briefly after the test process exits.
        # Never let cleanup replace the real result.
        for ($try = 1; ; $try++) {
            try { Remove-Item -LiteralPath $out -Recurse -Force -ErrorAction Stop; break }
            catch [System.IO.IOException], [System.UnauthorizedAccessException] {
                if (!(Test-Path -LiteralPath $out)) { break }
                if ($try -ge 10) { Write-Warning "Could not remove $out. Delete it later."; break }
                Start-Sleep -Milliseconds 500
            }
        }
    }
}
