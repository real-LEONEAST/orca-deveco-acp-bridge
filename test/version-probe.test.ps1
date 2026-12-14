$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$wrapper = (& (Join-Path $root 'scripts\build.ps1') | Select-Object -Last 1)

$version = ((& $wrapper --version) | Out-String).Trim()
if ($version -ne '1.18.31') {
    throw "Expected the compatibility probe to return 1.18.31, got '$version'"
}
Write-Host "PASS: --version returns the OpenCode compatibility version ($version)"

# Exercise the real CLI from a temp copy. Orca installs the wrapper outside the
# workspace, and this also keeps the passthrough check independent of the repo's
# own process policy on Windows.
$tempDir = Join-Path ([IO.Path]::GetTempPath()) ("orca-deveco-test-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $tempDir | Out-Null
$passthroughWrapper = Join-Path $tempDir 'orca-deveco.exe'
Copy-Item -LiteralPath $wrapper -Destination $passthroughWrapper

$cli = $env:DEVECO_CLI_PATH
if (-not $cli) {
    $cli = Join-Path $HOME '.local\bin\deveco.exe'
}
if (-not (Test-Path -LiteralPath $cli)) {
    $found = Get-Command deveco -ErrorAction SilentlyContinue
    if ($found) { $cli = $found.Source }
}

if ($cli -and (Test-Path -LiteralPath $cli)) {
    $stdout = Join-Path $tempDir 'models.out'
    $stderr = Join-Path $tempDir 'models.err'
    $process = Start-Process -FilePath $passthroughWrapper -ArgumentList @('models', '--verbose') `
        -NoNewWindow -Wait -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
    $models = (Get-Content -LiteralPath $stdout -Raw -ErrorAction SilentlyContinue)
    $errors = (Get-Content -LiteralPath $stderr -Raw -ErrorAction SilentlyContinue)
    if ($process.ExitCode -ne 0) {
        throw "DevEco passthrough failed with exit code $($process.ExitCode)`n$errors`n$models"
    }
    if ($models -notmatch 'providerID|DeepSeek') {
        throw "DevEco returned no recognizable verbose model list.`n$errors"
    }
    Write-Host "PASS: arguments are forwarded to DevEco ($cli models --verbose)"
}
else {
    Write-Host 'SKIP: DevEco CLI not found. Set DEVECO_CLI_PATH to exercise argument passthrough.'
}

Remove-Item -LiteralPath $tempDir -Recurse -Force -ErrorAction SilentlyContinue
