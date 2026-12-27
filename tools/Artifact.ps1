function Get-TinySweetArtifact {
    $root = Split-Path -Parent $PSScriptRoot
    $project = Get-Content -LiteralPath (Join-Path $root 'Game/project.godot') -Raw
    if ($project -notmatch '(?m)^config/version="([0-9]+[.][0-9]+[.][0-9]+)"') {
        throw 'Missing project version'
    }
    $version = $Matches[1]
    $folder = Join-Path $root "artifacts/TinySweet-v$version-win-x64"
    [pscustomobject]@{ buildVersion=$version; directory=$folder; executable=(Join-Path $folder 'TinySweet.exe') }
}
