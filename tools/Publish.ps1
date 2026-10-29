param([string]$Version='2.3.0',[string]$OutputDirectory)
$ErrorActionPreference='Stop'
$repoRoot=Split-Path $PSScriptRoot -Parent
if (-not $OutputDirectory) { $OutputDirectory=Join-Path $repoRoot 'artifacts' }
$outputRoot=[IO.Path]::GetFullPath($OutputDirectory)
$project=Join-Path $repoRoot 'LGFirmwareExplorer.csproj'
[xml]$projectXml=Get-Content -LiteralPath $project -Raw
if ($Version -ne $projectXml.Project.PropertyGroup.Version) { throw 'La version demandée doit correspondre au projet.' }
& (Join-Path $PSScriptRoot 'Check-PublicContent.ps1') -Root $repoRoot
New-Item -ItemType Directory -Path $outputRoot -Force | Out-Null
$name="LG-Firmware-Explorer-$Version-win-x64"
$package=Join-Path $outputRoot ($name+'-'+[guid]::NewGuid().ToString('N').Substring(0,8))
$zip=Join-Path $outputRoot ($name+'.zip')
if ((Test-Path -LiteralPath $zip) -or (Test-Path -LiteralPath ($zip+'.sha256'))) { throw 'Une archive de cette version existe déjà ; choisissez un nouveau dossier de sortie.' }
dotnet publish $project -c Release -r win-x64 --self-contained true -o $package -p:DebugType=None -p:DebugSymbols=false
if ($LASTEXITCODE -ne 0) { throw 'La publication .NET a échoué.' }
foreach ($document in @('LICENSE','README.md','README.en.md','THIRD_PARTY_NOTICES.md','CHANGELOG.md','UPSTREAM.md','SECURITY.md','GRAPHICS_FORMAT.md','EMULATION.md')) { Copy-Item -LiteralPath (Join-Path $repoRoot $document) -Destination $package }
Copy-Item -LiteralPath (Join-Path $repoRoot 'docs') -Destination (Join-Path $package 'docs') -Recurse
New-Item -ItemType Directory -Path (Join-Path $package 'Engine') | Out-Null
Copy-Item -LiteralPath (Join-Path $repoRoot 'Engine/README.md') -Destination (Join-Path $package 'Engine/README.md')
& (Join-Path $PSScriptRoot 'New-Demo.ps1') -Destination (Join-Path $package 'Demo')
# Preserve notices from the exact runtime packages recorded in the published deps file.
$licenses=Join-Path $package 'licenses/dotnet'
New-Item -ItemType Directory -Path $licenses -Force | Out-Null
$deps=Get-Content -LiteralPath (Join-Path $package 'LG Firmware Explorer.deps.json') -Raw | ConvertFrom-Json -AsHashtable
$assets=Get-Content -LiteralPath (Join-Path $repoRoot 'obj/project.assets.json') -Raw | ConvertFrom-Json -AsHashtable
$runtimeEntries=@($deps.libraries.Keys | Where-Object { $_ -match '^runtimepack\.Microsoft\.(NETCore|WindowsDesktop)\.App\.Runtime\.win-x64/' })
if ($runtimeEntries.Count -ne 2) { throw 'Les deux packs de runtime .NET ne sont pas identifiés dans la publication.' }
foreach ($runtimeEntry in $runtimeEntries) {
    $packageIdVersion=$runtimeEntry.Substring('runtimepack.'.Length)
    $runtimePath=$null
    foreach ($folder in $assets.packageFolders.Keys) {
        $candidate=Join-Path $folder $packageIdVersion.ToLowerInvariant()
        if (Test-Path -LiteralPath $candidate) { $runtimePath=$candidate; break }
    }
    if (-not $runtimePath) { throw "Pack de runtime introuvable : $packageIdVersion" }
    $noticeFolder=Join-Path $licenses ($packageIdVersion.Replace('/','-'))
    New-Item -ItemType Directory -Path $noticeFolder -Force | Out-Null
    $notices=@(Get-ChildItem -LiteralPath $runtimePath -File | Where-Object { $_.Name -match '^(LICENSE(\.TXT)?|THIRD-PARTY-NOTICES\.TXT)$' })
    if (-not ($notices | Where-Object { $_.Name -match '^LICENSE' })) { throw "Licence du runtime absente : $packageIdVersion" }
    if ($packageIdVersion -match '^Microsoft.NETCore' -and -not ($notices | Where-Object { $_.Name -match '^THIRD-PARTY' })) { throw 'Notices tierces du runtime absentes.' }
    foreach ($notice in $notices) { Copy-Item -LiteralPath $notice.FullName -Destination $noticeFolder }
}
$forbidden=Get-ChildItem -LiteralPath $package -File -Recurse | Where-Object {
    $_.Name -match '^(epk2extract\.exe|cyg.*\.dll|python.*\.exe|unicorn.*\.dll)$' -or $_.Extension -match '^\.(epk|pak|pem|key|pfx|p12)$'
}
if ($forbidden) { throw 'Un composant externe ou un fichier interdit se trouve dans le paquet.' }
$inventory=[ordered]@{}
foreach ($file in (Get-ChildItem -LiteralPath $package -Recurse -File | Sort-Object FullName)) {
    $relative=[IO.Path]::GetRelativePath($package,$file.FullName).Replace('\','/')
    $inventory[$relative]=(Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
}
$inventory | ConvertTo-Json -Depth 3 | Set-Content -LiteralPath (Join-Path $package 'SHA256.json') -Encoding utf8
Compress-Archive -LiteralPath (Get-ChildItem -LiteralPath $package -Force | Select-Object -ExpandProperty FullName) -DestinationPath $zip
$zipHash=(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText($zip+'.sha256',"$zipHash  $name.zip`n",[Text.UTF8Encoding]::new($false))
Write-Output "Paquet : $zip"
Write-Output "SHA-256 : $zipHash"
