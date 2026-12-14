[CmdletBinding()]
param(
    [string]$Destination = (Join-Path $HOME '.local\bin\orca-deveco.exe')
)

$ErrorActionPreference = 'Stop'
$built = (& (Join-Path $PSScriptRoot 'build.ps1') | Select-Object -Last 1)
if (-not (Test-Path -LiteralPath $built)) {
    throw "Build did not produce an executable at $built"
}

$parent = Split-Path -Parent $Destination
New-Item -ItemType Directory -Force -Path $parent | Out-Null
Copy-Item -LiteralPath $built -Destination $Destination -Force

Write-Host "Installed: $Destination"
Write-Host 'In Orca: Settings -> Agents -> OpenCode -> Chat -> Command, set this exact path.'
Write-Host 'The OpenCode row name and its "not installed" badge can remain; structured Chat uses the command override.'
Write-Host 'Restart the OpenCode chat after changing the command.'

