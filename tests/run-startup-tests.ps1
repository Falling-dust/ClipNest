[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$ApplicationPath,
    [Parameter(Mandatory = $true)][string]$PreviousApplicationPath,
    [switch]$CompileOnly
)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (-not (Test-Path -LiteralPath (Join-Path $framework 'csc.exe'))) {
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
}
$applicationPath = (Resolve-Path -LiteralPath $ApplicationPath).Path
$previousApplicationPath = (Resolve-Path -LiteralPath $PreviousApplicationPath).Path
$testDirectory = Join-Path $projectRoot 'artifacts\startup-tests'
New-Item -ItemType Directory -Force -Path $testDirectory | Out-Null
$testPath = Join-Path $testDirectory 'StartupTests.exe'
$compilerArguments = @(
    '/nologo', '/target:exe', '/platform:anycpu', '/optimize+', '/warn:4', '/codepage:65001', "/out:$testPath",
    '/r:System.dll', '/r:System.Core.dll',
    ('/r:' + (Join-Path $framework 'WPF\WindowsBase.dll')),
    ('/r:' + (Join-Path $framework 'WPF\UIAutomationClient.dll')),
    ('/r:' + (Join-Path $framework 'WPF\UIAutomationTypes.dll')),
    (Join-Path $PSScriptRoot 'StartupTests.cs')
)
& (Join-Path $framework 'csc.exe') @compilerArguments
if ($LASTEXITCODE -ne 0) { throw "Startup test compilation failed ($LASTEXITCODE)." }
Write-Host "Built $testPath"
if (-not $CompileOnly) {
    & $testPath $applicationPath $previousApplicationPath
    if ($LASTEXITCODE -ne 0) { throw "Startup tests failed ($LASTEXITCODE)." }
}
