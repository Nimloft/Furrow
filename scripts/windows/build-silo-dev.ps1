param([switch]$Test, [switch]$BuildNative)
# Standalone dev target. Never invoke the installer or release pipeline here.
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot)
$cache = Join-Path $root 'build/silo-ui'
$out = Join-Path $root 'dist\Furrow-Hybrid-Dev-7'
New-Item -ItemType Directory -Force $cache,$out | Out-Null
$zip = Join-Path $cache 'webview.zip'
$version = '1.0.3537.50'
if (!(Test-Path $zip)) {
    Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg" -OutFile $zip -UseBasicParsing
}
if ((Get-FileHash $zip).Hash -ne '5EA526BBD728ADDA0DA4D31219267E96460494A427E4894C4E09D9F320F4B9AA') {
    throw 'Unexpected WebView2 SDK checksum'
}
$sdk = Join-Path $cache 'sdk'
Expand-Archive $zip $sdk -Force
foreach ($name in 'Core','WinForms') {
    Copy-Item "$sdk/lib/net462/Microsoft.Web.WebView2.$name.dll" $out
}
Copy-Item "$sdk/runtimes/win-x64/native/WebView2Loader.dll" $out
Copy-Item "$sdk/LICENSE.txt","$sdk/NOTICE.txt" $out
$exe = Join-Path $out 'Furrow-Silo-Dev.exe'
$options = @("/target:winexe")
if ($Test) {
    $exe = Join-Path $out "Smoke.exe"
    $options = @("/target:exe", "/define:SMOKE", "$root\app\src\siloDev\Smoke.cs")
}
$winmd = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\UnionMetadata\10.*\Windows.winmd" | Sort-Object FullName -Descending | Select-Object -First 1
if (!$winmd) { throw "Windows 10 SDK metadata is required for media controls" }
& "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /platform:x64 /warnaserror "/out:$exe" "/win32icon:$root\packaging\windows\furrow.ico" "/reference:$out\Microsoft.Web.WebView2.Core.dll" "/reference:$out\Microsoft.Web.WebView2.WinForms.dll" "/reference:$($winmd.FullName)" /reference:System.Runtime.dll /reference:System.Runtime.InteropServices.WindowsRuntime.dll /reference:System.Runtime.WindowsRuntime.dll /reference:System.Web.Extensions.dll "/resource:$root\app\src\siloDev\Overlay.js,Overlay" "/resource:$root\app\src\siloDev\Home.js,Home" "/resource:$root\app\src\siloDev\Furrow.css,Skin" "/resource:$root\assets\branding\generated\logo-1440.png,Logo" "/resource:$root\assets\branding\generated\icon-128.png,Mark" "/resource:$root\app\src\siloDev\Clock.js,Clock" @options "$root\app\src\siloDev\Hud.cs" "$root\app\src\siloDev\Experience.cs" "$root\app\src\siloDev\Output.cs" "$root\app\src\siloDev\Integration.cs" "$root\app\src\siloDev\Player.cs" "$root\app\src\siloDev\Tools.cs" "$root\app\src\siloDev\Furrow.cs"
if ($LASTEXITCODE) { throw 'Furrow Silo dev build failed' }
Write-Output $exe
if ($BuildNative) {
    & "$PSScriptRoot/build-windows.cmd" :app:createDistributable --offline --console=plain
    if ($LASTEXITCODE) { throw 'Native build failed' }
}
$source = Join-Path $root 'app/build/compose/binaries/main/app/furrow'
if (!(Get-Content "$source/app/version.txt" -ErrorAction Stop).EndsWith('-dev')) { throw 'Build a dev image with -BuildNative' }
$native = Join-Path $out 'Native'
New-Item -ItemType Directory -Force $native | Out-Null
foreach ($name in 'app','runtime','furrow.exe') {
    Copy-Item "$source/$name" $native -Recurse -Force
}
foreach ($name in 'libmpv-2.dll','fallback','tools','LICENSE-mpv-GPL.txt','Copyright-mpv.txt') {
    Copy-Item "$root/native/$name" $native -Recurse -Force
}
Copy-Item "$root/native/libmpv-2.dll" $out
Copy-Item "$root/LICENSE","$root/NOTICE" $native
if ($Test) { & $exe; if ($LASTEXITCODE) { throw "Smoke test failed" } }
