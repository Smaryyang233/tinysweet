param([ValidateSet('on','off')] [string]$Mode = 'off', [string]$Python = 'python')
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)
$work = Join-Path (Get-Location) '.work'
$env:TINYSWEET_RESULTS = Join-Path (Get-Location) 'artifacts/results'
$results = $env:TINYSWEET_RESULTS
New-Item -Type Directory -Force -Path $results | Out-Null
$progress = Join-Path $work 'progress.json'
$stopFile = Join-Path $work 'stop'
$exe = Join-Path (Get-Location) 'artifacts/TinySweet-v0.3.1-win-x64/TinySweet.exe'
$gpu = @()
function Read-Vram {
    [int](nvidia-smi --query-gpu=memory.used --format=csv,noheader,nounits -i 0 | Select-Object -First 1)
}
$baseline = Read-Vram
try {
    if ($Mode -eq 'on') {
        foreach ($file in @($stopFile, $progress)) {
            if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file }
        }
        $env:PYTHONPATH = Join-Path $work 'ml'
        $model = Start-Process -WindowStyle Hidden -PassThru -FilePath $Python -ArgumentList '-B tools/model_load.py' -RedirectStandardError "$work/model.err"
        $limit = (Get-Date).AddSeconds(100)
        while (!(Test-Path $progress)) {
            if ($model.HasExited -or (Get-Date) -gt $limit) { throw 'Model unavailable, check .work/model.err' }
            Start-Sleep -Milliseconds 300
        }
        $before = Get-Content $progress -Raw | ConvertFrom-Json
    }
    $start = Get-Date
    $app = Start-Process -WindowStyle Hidden -PassThru -FilePath $exe -ArgumentList "--verbose --audio-driver Dummy -- week-test=$Mode" -RedirectStandardError "$work/$Mode.err" -RedirectStandardOutput "$work/$Mode.out"
    while (!$app.HasExited) {
        $gpu += Read-Vram
        if (((Get-Date)-$start).TotalSeconds -gt 90) {
            $app.Kill()
            throw 'Benchmark timed out'
        }
        Start-Sleep -Milliseconds 400
    }
    $report = "$results/$Mode-result.json"
    if ($app.ExitCode -ne 0 -or !(Test-Path $report) -or (Get-Item $report).LastWriteTime -lt $start) { throw "Game failed, see .work/$Mode.err" }
    $tokens = 0
    if ($Mode -eq 'on') {
        $after = Get-Content $progress -Raw | ConvertFrom-Json
        $tokens = $after.tokens-$before.tokens
        if ($model.HasExited -or $tokens -le 0) { throw 'No overlapping inference' }
    }
    [ordered]@{ baselineMiB=$baseline; peakMiB=($gpu | Measure-Object -Maximum).Maximum; generatedTokens=$tokens; samplesMiB=$gpu } |
        ConvertTo-Json -Compress | Set-Content "$results/$Mode-gpu.json" -Encoding ascii
    Get-Content $report, "$results/$Mode-gpu.json"
}
finally {
    if ($Mode -eq 'on' -and $model) {
        New-Item -ItemType File -Path $stopFile -Force | Out-Null
        $null = $model.WaitForExit(20000)
    }
}
