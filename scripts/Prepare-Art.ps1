# Publisher: Abhiraj Singh
# Build-time only. No notification content, scripts or user data go to the network.
[CmdletBinding()]
param([string]$Cache)
if (!$Cache) { $Cache = Join-Path $PSScriptRoot '..\GraphiteLauncher\obj\art' }
$ProgressPreference = 'SilentlyContinue'
$env:PSModulePath = "$PSHOME\Modules;" + $env:PSModulePath
$ErrorActionPreference = 'Stop'
$Cache = [IO.Path]::GetFullPath($Cache)
[void][IO.Directory]::CreateDirectory($Cache)
$assets = Join-Path $Cache 'package'
$archive = Join-Path $Cache 'NotificationArt.zip'
$catalog = Join-Path $PSScriptRoot '..\GraphiteLauncher\Services\ForwardedApps.cs'
$notice = Join-Path $PSScriptRoot '..\NOTICE.md'
function Get-ArtArchive([string]$Name,[string]$Version,[string]$Digest) {
    $path = Join-Path $Cache "$Name-$Version.tgz"
    if (-not (Test-Path -LiteralPath $path)) {
        $url = "https://registry.npmjs.org/$Name/-/$Name-$Version.tgz"
        Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile "$path.download"
        Move-Item -LiteralPath "$path.download" -Destination $path -Force
    }
    $hash = [Security.Cryptography.SHA512]::Create()
    $stream = [IO.File]::OpenRead($path)
    try { $actual = [BitConverter]::ToString($hash.ComputeHash($stream)).Replace('-', '') }
    finally { $stream.Dispose(); $hash.Dispose() }
    if ($actual -ne $Digest) {
        throw "Unverified artwork archive $path. Remove this cached file and retry."
    }
    return $path
}
$google = Get-ArtArchive 'emoji-datasource-google' '16.0.0' '6517B17F3B3B315A0B9E6CD998DB0EE132A19C0269E43FBE566E8FA54A47FE31104257A6A7797CF028D9F83A19D9F68CF51E10C5990E3C90A84FC0E53E17D0DC'
$icons = Get-ArtArchive 'simple-icons' '16.41.0' 'DBD9CE5168C394699C3E7D8838F6D846CBC30CF9D082D237587BF6166FC10F87957BCAED75FFA1D3BBF8AC011CA3407F8F1F47DEFB058CF6CA673ADBCECFF16D'
$legacy = Get-ArtArchive 'simple-icons' '11.15.0' 'B8301DB4819CE7A609886A5DCC8984358E04FB9AAD1C4A2B5B5D4AA178B00E3E2EE18498EF81BEABF6BD89D958F2212AAE38211C6919FEB6ACD23453EC9A434D'
# Extract only the Google PNG set. The other vendors' images are not included.
& tar.exe -xf $google -C $Cache 'package/img/google/64' 'package/LICENSE'
if ($LASTEXITCODE) { throw 'Emoji extraction failed' }
& tar.exe -xf $icons -C $Cache 'package/icons' 'package/LICENSE.md' 'package/DISCLAIMER.md'
if ($LASTEXITCODE) { throw 'Icon extraction failed' }
# Only extract named fallback marks no longer in the current set.
$fallback = Join-Path $Cache 'legacy'
[void][IO.Directory]::CreateDirectory($fallback)
$older = 'amazon','canva','flipkart','hdfcbank','linkedin','microsoftedge','microsoftonedrive','microsoftoutlook','microsoftteams','openai','primevideo','slack','xbox'
$members = @($older | ForEach-Object { "package/icons/$_.svg" })
& tar.exe -xf $legacy -C $fallback @members 'package/LICENSE.md' 'package/DISCLAIMER.md'
if ($LASTEXITCODE) { throw 'Fallback icon extraction failed' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$temp = "$archive.$([Guid]::NewGuid()).tmp"
$zip = [IO.Compression.ZipFile]::Open($temp, 'Create')
function Add-ArtFile([string]$path,[string]$entry) {
    [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$path,$entry,'NoCompression')
}
try {
    foreach ($file in [IO.Directory]::EnumerateFiles("$assets\img\google\64",'*.png')) {
        Add-ArtFile $file ("emoji/" + [IO.Path]::GetFileName($file))
    }
    if ([IO.Directory]::GetFiles("$assets\img\google\64",'*.png').Length -lt 3000) { throw 'Incomplete Google emoji set.' }
    $slugs = [regex]::Matches([IO.File]::ReadAllText($catalog), 'new\("[^"]+", "([a-z0-9]+)",') |
        ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
    foreach ($slug in $slugs) {
        $path = "$assets\icons\$slug.svg"
        if ($slug -in $older) { $path = "$fallback\package\icons\$slug.svg" }
        if (!(Test-Path -LiteralPath $path)) { throw "No bundled mark for $slug" }
        Add-ArtFile $path "icons/$slug.svg"
    }
    Add-ArtFile "$assets\LICENSE" 'licenses/emoji-datasource.txt'
    Add-ArtFile "$assets\LICENSE.md" 'licenses/simple-icons.md'
    Add-ArtFile "$assets\DISCLAIMER.md" 'licenses/trademarks.md'
    Add-ArtFile "$PSScriptRoot\..\licenses\Apache-2.0.txt" 'licenses/Apache-2.0.txt'
    Add-ArtFile "$fallback\package\LICENSE.md" 'licenses/simple-icons-11.md'
    Add-ArtFile "$fallback\package\DISCLAIMER.md" 'licenses/trademarks-11.md'
    Add-ArtFile $notice 'NOTICE.md'
} finally { $zip.Dispose() }
Move-Item -LiteralPath $temp -Destination $archive -Force
