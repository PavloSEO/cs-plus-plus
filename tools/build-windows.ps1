# Build the mod and DevTools for the Unity 6 port player on Windows, without the Unity editor.
# The .NET Framework reference assemblies are taken from the installed player's Managed folder.
#   tools/build-windows.ps1 [-GameDir "D:\SteamLibrary\steamapps\common\Castle Story"] [-NoInstall]
# -NoInstall: only build (several worktrees can build at once); otherwise the dlls are copied into the player.
param(
  [string]$GameDir = 'D:\SteamLibrary\steamapps\common\Castle Story',
  [string]$Configuration = 'Release',
  [switch]$NoInstall
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
# A port player that has converted the game already (its Managed folder then holds the game's assemblies).
$player = @('CastleStoryPlusPlus-Unity6', 'SpiderHeadAddon-Unity6', 'CastleStoryPlus-Unity6') | ForEach-Object { Join-Path $GameDir $_ } |
  Where-Object { Test-Path (Join-Path $_ 'CastleStoryPlus_Data\Managed\Assembly-CSharp.dll') } | Select-Object -First 1
if (-not $player) { throw "no converted port player in $GameDir (start the addon once)" }
$managed = Join-Path $player 'CastleStoryPlus_Data\Managed'
if (-not (Test-Path $managed)) { throw "Port player not found (run it once to convert the game): $managed" }

# Reference assemblies laid out like Unity's unity-4.8-api folder.
$refs = Join-Path $repo 'obj\refs\unity-4.8-api'
New-Item -ItemType Directory -Force (Join-Path $refs 'Facades') | Out-Null
Get-ChildItem $managed -Filter *.dll | Where-Object { $_.Name -match '^(mscorlib|System|Mono\.|netstandard)' } | Copy-Item -Destination $refs -Force
Copy-Item (Join-Path $managed 'netstandard.dll') (Join-Path $refs 'Facades') -Force

$dotnet = Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet\dotnet.exe'
if (-not (Test-Path $dotnet)) { $dotnet = 'dotnet' }
$props = @('-p:UnityTarget=player', "-p:SkipInstall=$(if ($NoInstall) { 'true' } else { 'false' })", "-p:PlayerDir=$($player.Replace('\','/'))/", "-p:FrameworkPathOverride=$($refs.Replace('\','/'))/")
# The in-game C# menu is an assembly of its own (CastleStoryPlus.UI.dll): without it a package kept the base release's.
foreach ($proj in 'CastleStoryPlus\CastleStoryPlus.csproj', 'CastleStoryPlus.UI\CastleStoryPlus.UI.csproj', 'CastleStoryPlus.DevTools\CastleStoryPlus.DevTools.csproj') {
  & $dotnet build (Join-Path $repo $proj) -c $Configuration -nologo @props
  if ($LASTEXITCODE -ne 0) { throw "build failed: $proj" }
}
