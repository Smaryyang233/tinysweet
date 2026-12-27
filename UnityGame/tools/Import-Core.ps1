param(
    [string]$CoreProject = "",
    [string]$UnityProject = "",
    [string]$WorkCacheRoot = ""
)

$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
if ([string]::IsNullOrWhiteSpace($UnityProject)) {
    $UnityProject = (Resolve-Path (Join-Path $scriptDir "..")).Path
} else {
    $UnityProject = (Resolve-Path $UnityProject).Path
}

if ([string]::IsNullOrWhiteSpace($CoreProject)) {
    $candidate = Join-Path $UnityProject "..\Core\Core.csproj"
    if (Test-Path $candidate) {
        $CoreProject = (Resolve-Path $candidate).Path
    } else {
        throw "Core.csproj not found next to UnityGame. Pass -CoreProject explicitly."
    }
} else {
    $CoreProject = (Resolve-Path $CoreProject).Path
}

$coreDir = Split-Path -Parent $CoreProject
if ([string]::IsNullOrWhiteSpace($WorkCacheRoot)) {
    $repoRoot = Split-Path -Parent $coreDir
    $WorkCacheRoot = Join-Path $repoRoot ".work\unity"
}

# Keep all build, NuGet, and temp caches on D: drive.
$dirs = @(
    "$WorkCacheRoot\temp",
    "$WorkCacheRoot\dotnet",
    "$WorkCacheRoot\dotnet\bundle",
    "$WorkCacheRoot\packages",
    "$WorkCacheRoot\nuget\http",
    "$WorkCacheRoot\nuget\plugins",
    "$WorkCacheRoot\nuget\scratch"
)
foreach ($d in $dirs) { New-Item -ItemType Directory -Force -Path $d | Out-Null }

$env:TEMP = "$WorkCacheRoot\temp"
$env:TMP = "$WorkCacheRoot\temp"
$env:TMPDIR = "$WorkCacheRoot\temp"
$env:DOTNET_CLI_HOME = "$WorkCacheRoot\dotnet"
$env:DOTNET_BUNDLE_EXTRACT_BASE_DIR = "$WorkCacheRoot\dotnet\bundle"
$env:NUGET_PACKAGES = "$WorkCacheRoot\packages"
$env:NUGET_HTTP_CACHE_PATH = "$WorkCacheRoot\nuget\http"
$env:NUGET_PLUGINS_CACHE_PATH = "$WorkCacheRoot\nuget\plugins"
$env:NUGET_SCRATCH = "$WorkCacheRoot\nuget\scratch"

Write-Host "Building Core (Release, netstandard2.1) from $CoreProject ..."
dotnet build $CoreProject -c Release -f netstandard2.1 --nologo
if ($LASTEXITCODE -ne 0) {
    throw "dotnet build failed with exit code $LASTEXITCODE"
}

$coreDll = Join-Path $coreDir "bin\Release\netstandard2.1\Core.dll"
if (-not (Test-Path $coreDll)) {
    throw "Expected Core.dll not found at $coreDll"
}

$pluginsDir = Join-Path $UnityProject "Assets\Plugins"
New-Item -ItemType Directory -Force -Path $pluginsDir | Out-Null

# Remove stale managed DLLs before copying the exact required runtime set.
Get-ChildItem -Path $pluginsDir -Filter "*.dll" -ErrorAction SilentlyContinue | Remove-Item -Force
Get-ChildItem -Path $pluginsDir -Filter "*.pdb" -ErrorAction SilentlyContinue | Remove-Item -Force

# Exact runtime dependencies required by Core.dll (netstandard2.1) in Unity 6.0 LTS.
# Unity 6.0 LTS already ships System.Buffers, System.Memory, System.Numerics.Vectors,
# and System.Threading.Tasks.Extensions in its NetStandard 2.1 shims; Core.dll needs
# System.Text.Json and its non-shim transitive assemblies alongside it.
$nugetRoot = $env:NUGET_PACKAGES
$requiredDlls = @(
    $coreDll,
    (Join-Path $nugetRoot "system.text.json\8.0.6\lib\netstandard2.0\System.Text.Json.dll"),
    (Join-Path $nugetRoot "system.text.encodings.web\8.0.0\lib\netstandard2.0\System.Text.Encodings.Web.dll"),
    (Join-Path $nugetRoot "microsoft.bcl.asyncinterfaces\8.0.0\lib\netstandard2.1\Microsoft.Bcl.AsyncInterfaces.dll"),
    (Join-Path $nugetRoot "system.runtime.compilerservices.unsafe\6.0.0\lib\netstandard2.0\System.Runtime.CompilerServices.Unsafe.dll")
)

foreach ($srcDll in $requiredDlls) {
    if (-not (Test-Path $srcDll)) {
        throw "Required dependency DLL not found: $srcDll"
    }
    Copy-Item -Path $srcDll -Destination $pluginsDir -Force
}

$srcHash = (Get-FileHash -Path $coreDll -Algorithm SHA256).Hash
$dstHash = (Get-FileHash -Path (Join-Path $pluginsDir "Core.dll") -Algorithm SHA256).Hash
if ($srcHash -ne $dstHash) {
    throw "SHA-256 mismatch after copying Core.dll ($srcHash != $dstHash)"
}

Write-Host "Imported DLLs into ${pluginsDir}:"
Get-ChildItem -Path $pluginsDir -Filter "*.dll" | Sort-Object Name | ForEach-Object {
    $h = (Get-FileHash -Path $_.FullName -Algorithm SHA256).Hash
    Write-Host ("  {0,-38} {1,9} bytes  SHA256={2}" -f $_.Name, $_.Length, $h)
}
Write-Host "CORE_SHA256_MATCH=True ($dstHash)"
