[CmdletBinding()]
param(
    [ValidateSet('win-x64')]
    [string]$Runtime = 'win-x64',
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '../artifacts'),
    [switch]$NoZip
)

$ErrorActionPreference = 'Stop'
$projectPath = Join-Path $PSScriptRoot '../OpcTagExplorer.csproj'
$outputRoot = [System.IO.Path]::GetFullPath($OutputDirectory)
$packageName = 'OpcTagExplorer-portable-{0}-{1}' -f $Runtime, (Get-Date -Format 'yyyyMMdd-HHmmss-fff')
$publishPath = Join-Path $outputRoot $packageName

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'Installa il .NET SDK 8 o successivo per generare la versione portable.'
}
if (Test-Path -LiteralPath $publishPath) { throw "La cartella esiste già: $publishPath" }

& dotnet publish $projectPath --configuration Release --runtime $Runtime --self-contained true `
    --output $publishPath -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:PublishTrimmed=false -p:DebugType=None -p:DebugSymbols=false `
    "-p:BaseOutputPath=$(Join-Path $outputRoot 'build/')"
if ($LASTEXITCODE -ne 0) { throw "Pubblicazione fallita (codice $LASTEXITCODE)." }
if (-not (Test-Path -LiteralPath (Join-Path $publishPath 'OpcTagExplorer.exe'))) {
    throw 'Pubblicazione incompleta: eseguibile non trovato.'
}

& (Join-Path $PSScriptRoot '../installer/update-notices.ps1')
Copy-Item -LiteralPath (Join-Path $PSScriptRoot '../README.md') -Destination $publishPath
foreach ($name in @('LICENSE', 'THIRD-PARTY-NOTICES.md')) {
    $noticePath = Join-Path $PSScriptRoot "../$name"
    if (Test-Path -LiteralPath $noticePath) { Copy-Item -LiteralPath $noticePath -Destination $publishPath }
}
$licensesPath = Join-Path $PSScriptRoot '../docs/licenses'
if (Test-Path -LiteralPath $licensesPath) {
    New-Item -ItemType Directory -Path (Join-Path $publishPath 'docs') -Force | Out-Null
    Copy-Item -LiteralPath $licensesPath -Destination (Join-Path $publishPath 'docs') -Recurse
}
$screenshotsPath = Join-Path $PSScriptRoot '../docs/screenshots'
if (Test-Path -LiteralPath $screenshotsPath) {
    New-Item -ItemType Directory -Path (Join-Path $publishPath 'docs') -Force | Out-Null
    Copy-Item -LiteralPath $screenshotsPath -Destination (Join-Path $publishPath 'docs') -Recurse
}
@'
OPC UA Tag Explorer — autore: antonio S

Estrarre tutta la cartella in una posizione scrivibile e avviare OpcTagExplorer.exe.
Windows x64; non richiede installazione di .NET né privilegi amministrativi.
Il client crea i certificati in %LOCALAPPDATA%\OpcTagExplorer\pki.
Per spostarlo su un altro PC, copiare tutta la cartella.
'@ | Set-Content -LiteralPath (Join-Path $publishPath 'LEGGIMI.txt') -Encoding utf8

if (-not $NoZip) {
    $archivePath = Join-Path $outputRoot ($packageName + '.zip')
    Compress-Archive -LiteralPath $publishPath -DestinationPath $archivePath -CompressionLevel Optimal
    Write-Host "Archivio portable: $archivePath"
}
Write-Host "Cartella portable: $publishPath"
