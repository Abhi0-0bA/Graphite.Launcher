# Build an unsigned Store upload and verify the actual embedded manifest.
# The development installer shares a default filename, so only copy a package
# with the reserved identity into the dedicated upload directory.
[CmdletBinding()]
param([switch]$NoRestore)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'GraphiteLauncher'
$dotnet = Join-Path $root '.dotnet\dotnet.exe'
if (-not (Test-Path -LiteralPath $dotnet)) { $dotnet = 'dotnet' }
$options = @('build', (Join-Path $project 'GraphiteLauncher.csproj'), '-c', 'Release',
    '-p:Platform=x64', '-p:GraphiteStoreBuild=true', '-p:GenerateAppxPackageOnBuild=true',
    '-p:AppxPackageSigningEnabled=false', '-p:AppxBundle=Never', '-p:UapAppxPackageBuildMode=SideloadOnly')
if ($NoRestore) { $options += '--no-restore' }
& $dotnet @options
if ($LASTEXITCODE -ne 0) { throw 'Store build failed.' }

$manifest = [xml](Get-Content -LiteralPath (Join-Path $project 'Package.Store.appxmanifest') -Raw)
$version = $manifest.Package.Identity.Version
$file = Join-Path $project "AppPackages\Store\GraphiteLauncher_${version}_x64_Test\GraphiteLauncher_${version}_x64.msix"
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::OpenRead($file)
try {
    $reader = [IO.StreamReader]::new($archive.GetEntry('AppxManifest.xml').Open())
    try { $package = ([xml]$reader.ReadToEnd()).Package } finally { $reader.Dispose() }
    if ($package.Identity.Name -cne 'AbhirajSingh.GraphiteLauncherforDock' -or
        $package.Identity.Publisher -cne 'CN=D78BB662-D01D-4123-AFF4-5B63BCE24B49' -or
        $package.Properties.PublisherDisplayName -cne 'Abhiraj Singh' -or
        $package.Properties.DisplayName -cne "Graphite Launcher 'for Dock'" -or
        $package.Identity.Version -cne $version -or $package.Identity.ProcessorArchitecture -ne 'x64' -or
        $archive.GetEntry('AppxSignature.p7x')) {
        throw 'Unexpected package identity, display name, publisher, version, architecture or signature. No file was staged.'
    }
} finally { $archive.Dispose() }
$destination = Join-Path $project 'AppPackages\PartnerCenter'
[void][IO.Directory]::CreateDirectory($destination)
$upload = Join-Path $destination "GraphiteLauncher-Store-$version-x64.msix"
Copy-Item -LiteralPath $file -Destination $upload -Force
if ((Get-FileHash -LiteralPath $upload).Hash -ne (Get-FileHash -LiteralPath $file).Hash) {
    throw 'Upload copy does not match the verified build.'
}
Write-Output "Verified Store file for $($package.Properties.PublisherDisplayName) at $upload"
