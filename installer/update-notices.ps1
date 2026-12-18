param([string]$AssetsPath)

$ErrorActionPreference = 'Stop'
# UTF-8 senza BOM anche in Windows PowerShell 5.1, dove -Encoding utf8 aggiunge il BOM.
$utf8NoBom = New-Object System.Text.UTF8Encoding $false
$projectRoot = Split-Path $PSScriptRoot -Parent
if (-not $AssetsPath) { $AssetsPath = Join-Path $projectRoot 'obj\project.assets.json' }
$assets = Get-Content -LiteralPath $AssetsPath -Raw | ConvertFrom-Json
$packageRoots = @($assets.packageFolders.PSObject.Properties.Name)
$licenseRoot = Join-Path $projectRoot 'docs\licenses'
New-Item -ItemType Directory -Path $licenseRoot -Force | Out-Null
$licenseStaging = Join-Path $projectRoot 'artifacts\license-staging'
New-Item -ItemType Directory -Path $licenseStaging -Force | Out-Null
$packages = [ordered]@{}
foreach ($library in $assets.libraries.PSObject.Properties) {
    if ($library.Value.type -eq 'package' -and $library.Name -notlike 'Microsoft.NET.ILLink.Tasks/*') {
        $packages[$library.Name] = $library.Value.path
    }
}
foreach ($framework in $assets.project.frameworks.PSObject.Properties) {
    foreach ($download in $framework.Value.downloadDependencies) {
        if ($download.name -like 'Microsoft.NETCore.App.Runtime.*' -or $download.name -like 'Microsoft.WindowsDesktop.App.Runtime.*') {
            $runtimeVersion = ($download.version.Trim('[', ']') -split ',')[0].Trim()
            $packages["$($download.name)/$runtimeVersion"] = "$($download.name.ToLowerInvariant())/$runtimeVersion"
        }
    }
}

$lines = @(
    '# Avvisi e licenze di terze parti',
    '',
    'Il codice originale del progetto mantiene i diritti riservati. Le dipendenze elencate qui sotto sono soggette alle rispettive licenze, conservate integralmente nei file collegati. Il runtime .NET e Windows Desktop viene incluso nei pacchetti per Windows x64.',
    '',
    'Questo elenco deriva dalle dipendenze ripristinate per il progetto; per aggiornarlo eseguire `installer/update-notices.ps1` dopo `dotnet restore`.',
    '',
    'La licenza BSD di Polly 8.4.2 è conservata dal [commit originale](https://github.com/App-vNext/Polly/blob/077cf388fc5a85a7f6cd0fdcb2b68d17a898019e/LICENSE), poiché i pacchetti dichiarano la licenza tramite espressione SPDX. Per i pacchetti Microsoft che dichiarano MIT senza includerne il testo, è allegato il testo MIT del runtime con il copyright del manifesto NuGet.',
    '',
    '| Componente | Licenza / avvisi inclusi |',
    '| --- | --- |'
)
foreach ($entry in $packages.GetEnumerator() | Sort-Object Key) {
    $packagePath = $null
    foreach ($packageRoot in $packageRoots) {
        $candidatePath = Join-Path $packageRoot $entry.Value
        if (Test-Path -LiteralPath $candidatePath -PathType Container) { $packagePath = $candidatePath; break }
    }
    if (-not $packagePath) { throw "Pacchetto non trovato: $($entry.Key)" }
    $licenseFiles = @(Get-ChildItem -LiteralPath $packagePath -File | Where-Object Name -Match 'license|third.party.notice')
    $nestedLicenses = Join-Path $packagePath 'licenses'
    if (Test-Path -LiteralPath $nestedLicenses) { $licenseFiles += Get-ChildItem -LiteralPath $nestedLicenses -File -Recurse }
    $vendoredLicense = Join-Path $licenseRoot ($entry.Key.Replace('/', '-') + '/LICENSE')
    if (Test-Path -LiteralPath $vendoredLicense) { $licenseFiles += Get-Item -LiteralPath $vendoredLicense }
    if ($entry.Key -like 'Polly*/8.4.2' -and -not ($licenseFiles | Where-Object Name -Match '^license')) {
        $licenseFiles += Get-Item -LiteralPath (Join-Path $licenseRoot 'Polly.Core-8.4.2/LICENSE')
    }
    # Alcuni pacchetti dichiarano MIT nel manifesto senza allegarne il testo.
    if (-not ($licenseFiles | Where-Object Name -Match '^license')) {
        $manifestFile = Get-ChildItem -LiteralPath $packagePath -Filter '*.nuspec' -File | Select-Object -First 1
        [xml]$manifest = Get-Content -LiteralPath $manifestFile.FullName
        if ($manifest.package.metadata.license.InnerText -ne 'MIT') { throw "Testo di licenza mancante: $($entry.Key)" }
        $runtimeEntry = $packages.GetEnumerator() | Where-Object Key -Like 'Microsoft.NETCore.App.Runtime*' | Select-Object -First 1
        $mitTemplate = $null
        foreach ($packageRoot in $packageRoots) {
            $mitPath = Join-Path (Join-Path $packageRoot $runtimeEntry.Value) 'LICENSE.TXT'
            if (Test-Path -LiteralPath $mitPath) { $mitTemplate = Get-Content -LiteralPath $mitPath -Raw -Encoding UTF8; break }
        }
        if (-not $mitTemplate) { throw 'Testo della licenza MIT del runtime non trovato.' }
        $generatedPath = Join-Path $licenseStaging ($entry.Key.Replace('/', '-') + '-LICENSE.txt')
        [IO.File]::WriteAllText($generatedPath, [string]$manifest.package.metadata.copyright + "`r`n`r`n" + $mitTemplate + "`r`n", $utf8NoBom)
        $licenseFiles += Get-Item -LiteralPath $generatedPath
    }
    if ($licenseFiles.Count -eq 0) { throw "Avviso di licenza mancante: $($entry.Key)" }
    $folderName = $entry.Key.Replace('/', '-')
    $destination = Join-Path $licenseRoot $folderName
    New-Item -ItemType Directory -Path $destination -Force | Out-Null
    $links = foreach ($file in $licenseFiles) {
        if ($file.FullName -ne (Join-Path $destination $file.Name)) {
            Copy-Item -LiteralPath $file.FullName -Destination $destination -Force
        }
        $relativePath = "docs/licenses/$folderName/$($file.Name)".Replace(' ', '%20')
        "[$($file.Name)]($relativePath)"
    }
    $lines += "| $($entry.Key) | $($links -join ', ') |"
}
[IO.File]::WriteAllText((Join-Path $projectRoot 'THIRD-PARTY-NOTICES.md'), ($lines -join "`r`n") + "`r`n", $utf8NoBom)
$currentFolders = @($packages.Keys | ForEach-Object { $_.Replace('/', '-') })
$licenseRootFull = [IO.Path]::GetFullPath($licenseRoot).TrimEnd('\') + '\'
foreach ($folder in Get-ChildItem -LiteralPath $licenseRoot -Directory) {
    if ($folder.Name -notin $currentFolders) {
        if (-not $folder.FullName.StartsWith($licenseRootFull, [StringComparison]::OrdinalIgnoreCase)) { throw 'Percorso di licenza non valido.' }
        Remove-Item -LiteralPath $folder.FullName -Recurse -Force
    }
}
