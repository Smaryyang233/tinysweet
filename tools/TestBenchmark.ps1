$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$fixture = Join-Path $root ('.work/benchmark-check-' + [guid]::NewGuid())
Push-Location
try {
    foreach ($scenario in 'current','both','old') {
        $folder = Join-Path $fixture $scenario
        $tools = Join-Path $folder 'tools'
        $game = Join-Path $folder 'Game'
        $new = Join-Path $folder 'artifacts/TinySweet-v0.5.0-win-x64/TinySweet.exe'
        $old = Join-Path $folder 'artifacts/TinySweet-v0.4.0-win-x64/TinySweet.exe'
        New-Item -ItemType Directory -Force $tools,$game | Out-Null
        Copy-Item "$PSScriptRoot/Artifact.ps1","$PSScriptRoot/Benchmark.ps1" -Destination $tools
        Copy-Item "$root/Game/project.godot" -Destination $game
        if ($scenario -ne 'old') { New-Item -ItemType File -Force $new | Out-Null }
        if ($scenario -ne 'current') { New-Item -ItemType File -Force $old | Out-Null }
        foreach ($mode in 'off','on') {
            try {
                $result = & "$tools/Benchmark.ps1" -Mode $mode -ResolveOnly
                if ($scenario -eq 'old' -or $result.executable -ne $new -or $result.buildVersion -ne '0.5.0') {
                    throw "Wrong artifact for $mode"
                }
            } catch {
                if ($scenario -ne 'old' -or $_.Exception.Message -ne "Missing benchmark executable: $new") { throw }
            }
            Write-Output "PASS $mode / $scenario"
        }
    }
} finally {
    Pop-Location
}
