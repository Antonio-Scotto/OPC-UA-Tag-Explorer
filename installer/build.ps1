[CmdletBinding()]
param(
    [string]$IsccPath,
    [switch]$PortableOnly
)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path $PSScriptRoot -Parent
$publishDirectory = Join-Path $projectRoot 'artifacts\publish'
$artifactDirectory = Join-Path $projectRoot 'artifacts'
$buildDirectory = Join-Path $artifactDirectory 'installer-build'
[xml]$project = Get-Content -LiteralPath (Join-Path $projectRoot 'OpcTagExplorer.csproj')
$version = [string]$project.Project.PropertyGroup.Version
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'La versione deve avere il formato major.minor.patch.' }

if (-not $PortableOnly) {
    if (-not $IsccPath) {
        $isccCommand = Get-Command ISCC.exe -ErrorAction SilentlyContinue
        $candidates = @(
            $(if ($isccCommand) { $isccCommand.Source }),
            (Join-Path $projectRoot '.tools\inno\ISCC.exe'),
            "$env:ProgramFiles\Inno Setup 7\ISCC.exe",
            "${env:ProgramFiles(x86)}\Inno Setup 7\ISCC.exe",
            "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
        )
        $IsccPath = $candidates | Where-Object { $_ -and (Test-Path -LiteralPath $_ -PathType Leaf) } | Select-Object -First 1
    }
    if (-not $IsccPath -or -not (Test-Path -LiteralPath $IsccPath -PathType Leaf)) {
        throw 'Compilatore Inno Setup non trovato. Specificare -IsccPath oppure usare -PortableOnly.'
    }
}

Push-Location $projectRoot
try {
    # Solo l'output generato da questo script viene ricreato.
    $expectedDirectory = [IO.Path]::GetFullPath((Join-Path $projectRoot 'artifacts\publish'))
    if ([IO.Path]::GetFullPath($publishDirectory) -ne $expectedDirectory) { throw 'Directory di output non valida.' }
    if (Test-Path -LiteralPath $publishDirectory) { Remove-Item -LiteralPath $publishDirectory -Recurse -Force }
    New-Item -ItemType Directory -Path $publishDirectory -Force | Out-Null

    & dotnet restore .\OpcTagExplorer.csproj --locked-mode -r win-x64 --artifacts-path $buildDirectory
    if ($LASTEXITCODE -ne 0) { throw 'Ripristino delle dipendenze non riuscito.' }
    & (Join-Path $PSScriptRoot 'update-notices.ps1') -AssetsPath (Join-Path $buildDirectory 'obj\OpcTagExplorer\project.assets.json')
    & dotnet publish .\OpcTagExplorer.csproj -c Release -r win-x64 --self-contained true --no-restore --artifacts-path $buildDirectory -o $publishDirectory
    if ($LASTEXITCODE -ne 0) { throw 'Pubblicazione non riuscita.' }

    Copy-Item -LiteralPath README.md, LICENSE, THIRD-PARTY-NOTICES.md -Destination $publishDirectory
    New-Item -ItemType Directory -Path (Join-Path $publishDirectory 'docs') -Force | Out-Null
    Copy-Item -LiteralPath docs\licenses, docs\screenshots -Destination (Join-Path $publishDirectory 'docs') -Recurse
    $unexpected = Get-ChildItem -LiteralPath $publishDirectory -Recurse -File |
        Where-Object { $_.Extension -in '.pfx', '.p12', '.pem', '.key', '.pdb', '.der', '.cer' }
    if ($unexpected) { throw 'Il pacchetto contiene certificati, chiavi o simboli di debug.' }

    $portableZip = Join-Path $artifactDirectory "OPC-UA-Tag-Explorer-$version-win-x64-portable.zip"
    Compress-Archive -Path (Join-Path $publishDirectory '*') -DestinationPath $portableZip -Force
    Write-Output "Portabile: $portableZip"
    if (-not $PortableOnly) {
        & $IsccPath "/DAppVersion=$version" "/DPublishDir=$publishDirectory" "/DInstallerOutput=$PSScriptRoot" (Join-Path $PSScriptRoot 'OpcTagExplorer.iss')
        if ($LASTEXITCODE -ne 0) { throw 'Creazione installer non riuscita.' }
        $setup = Join-Path $PSScriptRoot "OPC-UA-Tag-Explorer-$version-win-x64-Setup.exe"
        $hash = (Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash.ToLowerInvariant()
        "$hash  $([IO.Path]::GetFileName($setup))" | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'SHA256SUMS.txt') -Encoding ascii
        Write-Output "Installer: $setup"
    }
}
finally { Pop-Location }
