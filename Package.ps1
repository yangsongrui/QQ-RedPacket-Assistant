# Build a minimal distribution from a checkout. Never package the working tree.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
& (Join-Path $PSScriptRoot 'Source\Build.ps1')
& (Join-Path $PSScriptRoot 'RunSimulation.ps1') -Pure
$app = Join-Path $PSScriptRoot 'Source\QQNative.exe'
$version = [Reflection.AssemblyName]::GetAssemblyName($app).Version
$manifest = [xml](Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Source\App.manifest') -Raw -Encoding UTF8)
if ($manifest.assembly.assemblyIdentity.version -ne $version.ToString()) { throw 'Manifest and assembly versions differ.' }
$out = Join-Path $PSScriptRoot 'dist'
[void][IO.Directory]::CreateDirectory($out)
$name = "QQ-RedPacket-Assistant-v$($version.ToString(3))-windows.zip"
$zip = Join-Path $out $name
$temporary = Join-Path $out ([guid]::NewGuid().ToString('N') + '.tmp')
$archive = $null
try {
    $archive = [IO.Compression.ZipFile]::Open($temporary, [IO.Compression.ZipArchiveMode]::Create, [Text.Encoding]::UTF8)
    foreach ($file in @($app,(Join-Path $PSScriptRoot 'LICENSE'))) {
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$file,[IO.Path]::GetFileName($file))
    }
    $guide = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'docs\USAGE.md') -Raw -Encoding UTF8
    $entry = $archive.CreateEntry('README.txt')
    $writer = New-Object IO.StreamWriter($entry.Open(), [Text.UTF8Encoding]::new($true))
    try { $writer.Write(($guide -replace "\r?\n", "`r`n")) } finally { $writer.Dispose() }
    $archive.Dispose()
    $archive = $null
    [IO.File]::Copy($temporary,$zip,$true)
    $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText($zip+'.sha256',"$hash  $name`n",[Text.Encoding]::ASCII)
    Write-Output "Created $zip"
    Write-Output "SHA-256 $hash"
} finally {
    if ($archive) { $archive.Dispose() }
    if (Test-Path -LiteralPath $temporary -PathType Leaf) { Remove-Item -LiteralPath $temporary -Force }
}
