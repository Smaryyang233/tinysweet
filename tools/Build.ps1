$ErrorActionPreference = 'Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)
$root = (Get-Location).Path
$editor = Join-Path $root '.work/engine/Godot_v4.5.1-stable_mono_win64'
$godot = Join-Path $editor 'Godot_v4.5.1-stable_mono_win64_console.exe'
$templates = Join-Path $editor 'editor_data/export_templates/4.5.1.stable.mono'
$files = @{
    'windows_release_x86_64.exe' = '9186c4aa21d659035a6bcc33bea644d7399dda42ac24f9e0d3a9e5965e92e00f'
    'windows_release_x86_64_console.exe' = '1ea8916a72abe00f09302b702dd1704ae27996e22bac8e2cd3f4de7dc773eb01'
}
foreach ($file in $files.Keys) {
    if ((Get-FileHash (Join-Path $templates $file)).Hash -ne $files[$file]) { throw "Template mismatch: $file" }
}
function Assert-Result {
    if ($LASTEXITCODE -ne 0) { throw "Build step failed: $LASTEXITCODE" }
}
$env:NUGET_PACKAGES = Join-Path $root '.work/packages'
$out = Join-Path $root 'artifacts/TinySweet-v0.3.1-win-x64'
New-Item -ItemType Directory -Force -Path $out | Out-Null
if (!(Test-Path "$editor/_sc_")) { New-Item -ItemType File -Path "$editor/_sc_" | Out-Null }
dotnet run --project Tests -c Release
Assert-Result
dotnet build Game/TinySweet.csproj
Assert-Result
& $godot --headless --path Game --import
Assert-Result
& $godot --headless --path Game --quit-after 10 -- test-controls
Assert-Result
& $godot --headless --path Game --export-release 'Windows Desktop' '../artifacts/TinySweet-v0.3.1-win-x64/TinySweet.exe'
Assert-Result
$env:TINYSWEET_NOTICES = Join-Path $out 'Godot-Licenses.txt'
& $godot --headless --path Game --script ../tools/Notices.gd
Assert-Result
$runtime = Join-Path $env:NUGET_PACKAGES 'microsoft.netcore.app.runtime.win-x64/8.0.12'
Copy-Item -LiteralPath "$runtime/LICENSE.TXT","$runtime/THIRD-PARTY-NOTICES.TXT",'PLAY.txt' -Destination $out -Force
Write-Output "Ready: $out/TinySweet.exe"
