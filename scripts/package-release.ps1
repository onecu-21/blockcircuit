param(
    [string]$PublishedDirectory = 'dist/windows',
    [string]$OutputDirectory = 'dist/release'
)
$ErrorActionPreference = 'Stop'
$repo = [IO.Path]::GetFullPath((Split-Path $PSScriptRoot -Parent))
$published = [IO.Path]::GetFullPath($PublishedDirectory, $repo)
$output = [IO.Path]::GetFullPath($OutputDirectory, $repo)
$comparison = if ($IsWindows) { [StringComparison]::OrdinalIgnoreCase } else { [StringComparison]::Ordinal }
$prefix = $repo + [IO.Path]::DirectorySeparatorChar
foreach ($path in @($published, $output)) {
    if (!$path.StartsWith($prefix, $comparison)) { throw "Package path must be inside the repository: $path" }
}
if ($output.Equals($published, $comparison) -or $output.StartsWith($published + [IO.Path]::DirectorySeparatorChar, $comparison)) {
    throw 'Release output must be outside the published application directory'
}
foreach ($required in @('BlockCircuit.exe', 'BlockCircuit.dll', 'BlockCircuit.runtimeconfig.json', 'glfw3.dll', 'shaderc_shared.dll', 'Assets/recipes.json', 'Assets/fonts/IBMPlexSans-Medium.ttf', 'Assets/fonts/IBMPlexSans-SemiBold.ttf', 'Assets/fonts/OFL.txt', 'vcruntime140.dll')) {
    if (!(Test-Path -LiteralPath (Join-Path $published $required) -PathType Leaf)) { throw "Missing published file: $required" }
}
foreach ($name in @('README.md', 'ENGINE-NOTES.md', 'GRAPHICS-TERRAIN.md', 'LICENSE')) {
    Copy-Item -LiteralPath (Join-Path $repo $name) -Destination $published -Force
}
foreach ($name in @('licenses', 'docs')) {
    Copy-Item -LiteralPath (Join-Path $repo $name) -Destination $published -Recurse -Force
}
$commit = (& git -C $repo rev-parse HEAD | Out-String).Trim()
if ($LASTEXITCODE -ne 0) { throw 'Cannot determine source commit' }
@('BlockCircuit', "Commit: $commit", 'Runtime: win-x64, self-contained .NET 10') |
    Set-Content -LiteralPath (Join-Path $published 'BUILD-INFO.txt') -Encoding utf8
New-Item -ItemType Directory -Force -Path $output | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem
$windowsZip = Join-Path $output 'BlockCircuit-windows-x64.zip'
$temporary = $windowsZip + '.' + [Guid]::NewGuid().ToString('N') + '.tmp'
try {
    [IO.Compression.ZipFile]::CreateFromDirectory($published, $temporary)
    $archive = [IO.Compression.ZipFile]::OpenRead($temporary)
    try {
        foreach ($required in @('BlockCircuit.exe', 'Assets/recipes.json', 'Assets/fonts/IBMPlexSans-Medium.ttf', 'Assets/fonts/IBMPlexSans-SemiBold.ttf', 'Assets/fonts/OFL.txt', 'glfw3.dll', 'shaderc_shared.dll', 'vcruntime140.dll', 'BUILD-INFO.txt', 'licenses/third-party.md', 'licenses/Apache-2.0.txt')) {
            if ($null -eq $archive.GetEntry($required)) { throw "ZIP is missing $required" }
        }
    } finally { $archive.Dispose() }
    [IO.File]::Move($temporary, $windowsZip, $true)
} finally { if ([IO.File]::Exists($temporary)) { [IO.File]::Delete($temporary) } }
$sourceZip = Join-Path $output 'BlockCircuit-source.zip'
& git -C $repo archive --format=zip "--output=$sourceZip" HEAD
if ($LASTEXITCODE -ne 0) { throw 'Source archive failed' }
$hashes = foreach ($zip in @($windowsZip, $sourceZip)) {
    $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $([IO.Path]::GetFileName($zip))"
}
$hashes | Set-Content -LiteralPath (Join-Path $output 'SHA256SUMS.txt') -Encoding ascii
Get-Item -LiteralPath $windowsZip, $sourceZip | Select-Object Name, Length
