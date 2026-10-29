param([string]$Root = (Split-Path $PSScriptRoot -Parent))
$ErrorActionPreference = 'Stop'
$publicRoot=[IO.Path]::GetFullPath($Root)
$files=Get-ChildItem -LiteralPath $publicRoot -File -Recurse -Force | Where-Object {
    $relative=[IO.Path]::GetRelativePath($publicRoot,$_.FullName).Replace('\','/')
    $relative -notmatch '(^|/)(\.git|bin|obj|artifacts|__pycache__)/'
}
$problems=[Collections.Generic.List[string]]::new()
foreach ($file in $files) {
    $relative=[IO.Path]::GetRelativePath($publicRoot,$file.FullName).Replace('\','/')
    if ($relative -match '(^Engine/)' -and $relative -ne 'Engine/README.md') { $problems.Add($relative) }
    if ($relative -match '^Emulation/runtime/' -or $file.Extension -match '^\.(epk|pak|img|bin|lr|utf|sym|pem|key|pfx|p12|exe|dll|pdb|zip|html|csv)$') { $problems.Add($relative) }
    if ($relative -cmatch '(^|/)(RELEASE|AES|MTK)(\.|$)' -or $relative -match '^Demo/') { $problems.Add($relative) }
    if ($file.Length -gt 2MB) { $problems.Add("Fichier à examiner (>2 Mo) : $relative") }
    if ($file.Extension -match '^\.(cs|xaml|csproj|py|json|md|ps1|yml|svg)$') {
        $content=[IO.File]::ReadAllText($file.FullName)
        if ($content -match '-----BEGIN (RSA |EC |OPENSSH )?PRIVATE KEY-----' -or $content -match '(gh[pousr]_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{50,})' -or $content -match '(?i)C:\\Users\\[^\s"''<>]+') { $problems.Add("Contenu sensible potentiel : $relative") }
    }
}
if ($problems.Count) { throw ("Contenu à exclure ou examiner :`n"+($problems -join "`n")) }
Write-Output "Contrôle public : $($files.Count) fichiers source/documentation examinés."
