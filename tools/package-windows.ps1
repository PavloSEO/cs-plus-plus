# Windows package of Castle Story++, made without the Unity editor.
#
# The Unity 6 player (exe, UnityPlayer, CastleStoryPlus_Data) is taken unchanged from a Castle Story Plus release
# (it holds nothing of the game: the game is converted from the player's own copy on first start). The mod's
# plugin is replaced by this repo's build (tools/build-windows.ps1 first), with this repo's installer.
#
#   tools/package-windows.ps1 -Base DIR [-Out DIR]
#     -Base   an unpacked Castle Story Plus Windows release (the folder holding CastleStoryPlus-Unity6\)
param(
  [Parameter(Mandatory = $true)][string]$Base,
  [string]$Out = "",
  [string]$Configuration = 'Release'
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
if (-not $Out) { $Out = Join-Path $repo 'dist' }
$version = 'v' + ((Select-String -Path (Join-Path $repo 'CastleStoryPlus\Plugin.cs') -Pattern 'public const string Version = "([^"]+)"').Matches[0].Groups[1].Value)
$name = "CastleStoryPlusPlus-$version-windows"
$pkg = Join-Path $Out $name
$port = Join-Path $pkg 'CastleStoryPlusPlus-Unity6'
$basePort = Join-Path $Base 'CastleStoryPlus-Unity6'
if (-not (Test-Path (Join-Path $basePort 'CastleStoryPlus.exe'))) { throw "no CastleStoryPlus-Unity6 player in $Base" }
$build = Join-Path $repo "CastleStoryPlus\bin\player\$Configuration\net48"
if (-not (Test-Path (Join-Path $build 'CastleStoryPlus.dll'))) { throw "build first: tools/build-windows.ps1" }

if (Test-Path $pkg) { Remove-Item -Recurse -Force $pkg }
New-Item -ItemType Directory -Force $pkg | Out-Null
Copy-Item -Recurse $basePort $port

# Nothing made from the game may be in the package.
foreach ($made in 'Content', 'install.log', 'restarted.pid', 'BepInEx\LogOutput.log') {
  if (Test-Path (Join-Path $port $made)) { throw "the base player holds $made (made from the game): use an unpacked release, not an installed port" }
}

# A process of its own: Mono.Cecil stays loaded (and its dll locked) until the process ends.
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'brand-player.ps1') -Player $port
if ($LASTEXITCODE -ne 0) { throw 'branding the player failed' }

$plugin = Join-Path $port 'BepInEx\plugins\CastleStoryPlus'
Copy-Item -Force (Join-Path $build 'CastleStoryPlus.dll') $plugin
# The in-game menu built from this repository, not the base release's (its windows: stockpile filter, My people).
$ui = Join-Path $repo "CastleStoryPlus.UI\bin\player\$Configuration\net48\CastleStoryPlus.UI.dll"
if (-not (Test-Path $ui)) { throw "build first: tools/build-windows.ps1 (CastleStoryPlus.UI.dll is missing)" }
Copy-Item -Force $ui $plugin
foreach ($dir in 'Lua', 'Assets') {
  if (Test-Path (Join-Path $build $dir)) { Copy-Item -Recurse -Force (Join-Path $build "$dir\*") (Join-Path $plugin $dir) }
}
Set-Content -Path (Join-Path $plugin 'version.txt') -Value $version
Set-Content -Path (Join-Path $plugin 'edition.txt') -Value 'Full'
New-Item -ItemType Directory -Force (Join-Path $plugin 'installer') | Out-Null
foreach ($file in 'install.ps1', 'install.bat') {
  Copy-Item -Force (Join-Path $repo "installer\$file") (Join-Path $plugin 'installer')
}
Copy-Item -Force (Join-Path $repo 'installer\install.ps1') $pkg
Copy-Item -Force (Join-Path $repo 'installer\install.bat') (Join-Path $pkg 'Install CastleStoryPlusPlus.bat')
Copy-Item -Force (Join-Path $repo 'installer\README-Addon.md') (Join-Path $pkg 'README.md')
Copy-Item -Force (Join-Path $repo 'LICENSE'), (Join-Path $repo 'NOTICE') $pkg
Copy-Item -Recurse -Force (Join-Path $repo 'installer\licenses') $pkg

$zip = Join-Path $Out "$name.zip"
if (Test-Path $zip) { Remove-Item -Force $zip }
Compress-Archive -Path $pkg -DestinationPath $zip
Write-Host "package: $zip"
