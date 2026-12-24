#Requires -Version 7.0
[CmdletBinding()]
param([string]$VsGamePath=$env:VS_GAME)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Push-Location -LiteralPath $PSScriptRoot
try {
    $gameArgs = @()
    if ($VsGamePath) {
        $game = (Resolve-Path -LiteralPath $VsGamePath).Path
        $gameArgs += "-p:VsGamePath=$game"
    }
    $info = Get-Content -Raw -LiteralPath modinfo.json | ConvertFrom-Json
    dotnet build src/SeraphAchievements.csproj -c Release --nologo @gameArgs
    if ($LASTEXITCODE) { throw 'Build failed' }
    $dll = Join-Path $PSScriptRoot "src\bin\Release\net10.0\$($info.modid).dll"
    if ([Reflection.AssemblyName]::GetAssemblyName($dll).Version.ToString(3) -ne $info.version) {
        throw 'Package version mismatch'
    }
    $files = [ordered]@{ 'modinfo.json' = "$PSScriptRoot\modinfo.json"; "$($info.modid).dll" = $dll }
    foreach ($key in 'LICENSE','CHANGELOG.md','ASSET-CREDITS.md','icons/achievement-sources.json') {
        $files[$key] = (Resolve-Path -LiteralPath $key).Path
    }
    foreach ($notice in Get-ChildItem -LiteralPath THIRD-PARTY-NOTICES -File -Filter '*.txt' | Sort-Object Name) {
        $files["THIRD-PARTY-NOTICES/$($notice.Name)"] = $notice.FullName
    }
    if (!$files.Contains('THIRD-PARTY-NOTICES/SOURCES.txt')) { throw 'Missing asset source index' }
    foreach ($lang in 'zh-cn','en') {
        $key = "assets/vssamod/lang/$lang.json"
        $null = Get-Content -Raw -LiteralPath $key | ConvertFrom-Json
        $files[$key] = Join-Path $PSScriptRoot $key
    }
    $iconDir = Join-Path $PSScriptRoot 'assets/vssamod/textures/gui/achievements'
    $icons = Get-ChildItem -LiteralPath $iconDir -Filter '*.png' -File
    $ids = @(Get-Content -LiteralPath src/achievements.txt | Where-Object { $_.Contains('|') } | ForEach-Object { $_.Split('|')[0] })
    $sources = Get-Content -Raw -LiteralPath icons/achievement-sources.json | ConvertFrom-Json -AsHashtable
    if ($ids.Count -ne 201 -or (Compare-Object $ids $icons.BaseName -CaseSensitive) -or
        (Compare-Object $ids @($sources.Keys) -CaseSensitive)) {
        throw 'The achievement catalog, PNG names and source records must match'
    }
    $hashes = @{}
    foreach ($icon in $icons) {
        $bytes = [IO.File]::ReadAllBytes($icon.FullName)
        if ($bytes.Length -lt 24 -or [Convert]::ToHexString($bytes,0,24) -ne '89504E470D0A1A0A0000000D494844520000003000000030') {
            throw "Achievement illustration must be a 48x48 PNG: $($icon.Name)"
        }
        $hash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes))
        if ($hashes.ContainsKey($hash)) { throw "Duplicate achievement illustration $($icon.Name) and $($hashes[$hash])" }
        $hashes[$hash] = $icon.Name
        $key = "assets/vssamod/textures/gui/achievements/$($icon.Name)"
        $files[$key] = $icon.FullName
    }
    New-Item -ItemType Directory -Force -Path artifacts | Out-Null
    $zipPath = Join-Path $PSScriptRoot "artifacts/$($info.modid)-$($info.version).zip"
    $stream = [IO.File]::Create($zipPath)
    try {
        $zip = [IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($item in $files.GetEnumerator()) {
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$item.Value,$item.Key)
            }
        } finally { $zip.Dispose() }
    } finally { $stream.Dispose() }
    Write-Output "Built $zipPath"
} finally { Pop-Location }

