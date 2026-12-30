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
    foreach ($key in 'LICENSE','CHANGELOG.md','ASSET-CREDITS.md') {
        $files[$key] = (Resolve-Path -LiteralPath $key).Path
    }
    foreach ($lang in 'zh-cn','en') {
        $key = "assets/vssamod/lang/$lang.json"
        $null = Get-Content -Raw -LiteralPath $key | ConvertFrom-Json
        $files[$key] = Join-Path $PSScriptRoot $key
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

