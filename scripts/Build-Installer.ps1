# Publisher: Abhiraj Singh
# WiX 5. Package only the development identity. Never sign, install or trust a certificate here.
[CmdletBinding()]
param(
    [ValidateSet('x64','ARM64')][string]$Architecture = 'x64',
    [string]$PackagePath,
    [string]$WixPath = 'wix.exe',
    [switch]$LayoutOnly
)
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'Test-Publisher.ps1')
$arch = $Architecture.ToLowerInvariant()
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'GraphiteLauncher'
$manifest = [xml](Get-Content -LiteralPath (Join-Path $project 'Package.appxmanifest') -Raw)
$version = [version]$manifest.Package.Identity.Version
if ($version.Revision -ne 0) { throw 'MSI versions require a zero MSIX revision.' }
if (!$PackagePath) {
    $PackagePath = Join-Path $project ("AppPackages\GraphiteLauncher_{0}_{1}_Test\GraphiteLauncher_{0}_{1}.msix" -f $version,$arch)
}
$package = (Resolve-Path -LiteralPath $PackagePath).Path
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::OpenRead($package)
try {
    $reader = [IO.StreamReader]::new($archive.GetEntry('AppxManifest.xml').Open())
    try { $app = ([xml]$reader.ReadToEnd()).Package } finally { $reader.Dispose() }
    if ($app.Identity.Name -cne 'GraphiteLauncher' -or $app.Identity.Publisher -cne 'CN=Graphite Launcher Development' -or
        $app.Properties.PublisherDisplayName -cne 'Abhiraj Singh' -or
        $app.Identity.Version -cne $version.ToString() -or $app.Identity.ProcessorArchitecture -ne $arch) {
        throw 'Wrong development identity, publisher, version or architecture.'
    }
    foreach ($asset in @('Assets/CommandPalette.ahk','Assets/NotificationArt.zip','GraphiteLauncher.exe','NOTICE.md')) {
        if (-not $archive.GetEntry($asset)) { throw "Package missing $asset" }
    }
    if (!$LayoutOnly -and !$archive.GetEntry('AppxSignature.p7x')) {
        throw 'Installation requires a signed development MSIX. Use -LayoutOnly for a non-installing preview.'
    }
} finally { $archive.Dispose() }

$preview = if ($LayoutOnly) { 'yes' } else { 'no' }
$suffix = if ($LayoutOnly) { '-LayoutOnly' } else { '' }
$dir = Join-Path $project 'AppPackages\Setup'
[void][IO.Directory]::CreateDirectory($dir)
$target = Join-Path $dir "Graphite-Setup-$version-$arch$suffix.msi"
$icon = Join-Path $project 'Assets\Graphite\Graphite.ico'
$hash = (Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash
& $WixPath build (Join-Path $root 'installer\Graphite.wxs') -arch $arch -d "PackagePath=$package" -d "Icon=$icon" -d "Preview=$preview" -d "Version=$($version.ToString(3))" -d "Hash=$hash" -d "Arch=$arch" -o $target
if ($LASTEXITCODE -ne 0) { throw 'WiX build failed.' }
Write-Output "Created $target"
