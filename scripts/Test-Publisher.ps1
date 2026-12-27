# Publisher: Abhiraj Singh
# A consistency check. Trust and repository permissions are managed separately.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$owner = 'Abhiraj Singh'
function Read-GraphiteSource([string]$relative) {
    [IO.File]::ReadAllText((Join-Path $root $relative))
}
foreach ($role in 'publisher','developer') {
    $marker = Get-Item -LiteralPath (Join-Path $root ".github\ownership\$owner.$role")
    if ($marker.PSIsContainer -or $marker.Length -ne 0) { throw "Expected an empty $role marker." }
}
if ((Read-GraphiteSource '.github\CODEOWNERS') -cnotmatch '(?m)^\* +@Abhi0-0bA\s*$') {
    throw 'Project code owner is missing.'
}
$project = [xml](Read-GraphiteSource 'GraphiteLauncher\GraphiteLauncher.csproj')
$properties = $project.Project.PropertyGroup[0]
if ($properties.Authors -cne $owner -or $properties.Company -cne $owner -or
    $properties.Copyright -cnotlike "*$owner") { throw 'Assembly publisher metadata mismatch.' }
foreach ($name in 'Package.appxmanifest','Package.Store.appxmanifest') {
    $app = ([xml](Read-GraphiteSource "GraphiteLauncher\$name")).Package
    if ($app.Properties.PublisherDisplayName -cne $owner -or $app.Identity.Version -cne "$($properties.Version).0") {
        throw "Publisher display name or version mismatch in $name"
    }
}
if (!(Read-GraphiteSource 'GraphiteLauncher\Editor\LauncherWindow.xaml').Contains('Text="Publisher: Abhiraj Singh"') -or
    ([xml](Read-GraphiteSource 'installer\Graphite.wxs')).Wix.Package.Manufacturer -cne $owner) {
    throw 'Editor footer or MSI manufacturer mismatch.'
}
Write-Output "Verified Graphite Launcher publisher $owner"
