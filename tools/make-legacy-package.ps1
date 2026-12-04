# Copies a Castle Story++ package under the names Castle Story++ before 0.3 (SpiderHead Addon) looks for: the folders
# CastleStoryPlusPlus-... become SpiderHeadAddon-... (the package folder, and CastleStoryPlusPlus-Unity6 inside it).
# The files are the same. Used by tools/release.sh.
#
#   tools/make-legacy-package.ps1 -Zip CastleStoryPlusPlus-v0.3.0-windows.zip -Out SpiderHeadAddon-v0.3.0-windows.zip
param(
  [Parameter(Mandatory = $true)][string]$Zip,
  [Parameter(Mandatory = $true)][string]$Out
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
if (Test-Path $Out) { Remove-Item -Force $Out }
$source = [IO.Compression.ZipFile]::OpenRead($Zip)
try {
  $target = [IO.Compression.ZipFile]::Open($Out, [IO.Compression.ZipArchiveMode]::Create)
  try {
    foreach ($entry in $source.Entries) {
      $parts = $entry.FullName.Replace('\', '/').Split('/')
      if ($parts[0].StartsWith('CastleStoryPlusPlus-')) { $parts[0] = 'SpiderHeadAddon-' + $parts[0].Substring('CastleStoryPlusPlus-'.Length) }
      for ($i = 1; $i -lt $parts.Length; $i++) { if ($parts[$i] -eq 'CastleStoryPlusPlus-Unity6') { $parts[$i] = 'SpiderHeadAddon-Unity6' } }
      $name = $parts -join '/'
      $copy = $target.CreateEntry($name, [IO.Compression.CompressionLevel]::Optimal)
      $copy.LastWriteTime = $entry.LastWriteTime
      if ($entry.Length -eq 0 -and $name.EndsWith('/')) { continue }
      $in = $entry.Open()
      try { $sink = $copy.Open(); try { $in.CopyTo($sink) } finally { $sink.Dispose() } } finally { $in.Dispose() }
    }
  }
  finally { $target.Dispose() }
}
finally { $source.Dispose() }
Write-Host "legacy package: $Out"
