# Puts the addon's name on the Unity 6 player's own screens (the first-start installer), which are built into
# CastleStoryPlus.Player.dll with the Unity editor. Without the editor, the strings are replaced in the built
# assembly with Mono.Cecil (shipped with BepInEx). Only text shown to the player is changed.
#   tools/brand-player.ps1 -Player DIR   (the CastleStoryPlusPlus-Unity6 folder of a package)
param([Parameter(Mandatory = $true)][string]$Player)
$ErrorActionPreference = 'Stop'
$dll = Join-Path $Player 'CastleStoryPlus_Data\Managed\CastleStoryPlus.Player.dll'
$managed = Split-Path $dll -Parent
Add-Type -Path (Join-Path $Player 'BepInEx\core\Mono.Cecil.dll')
$resolver = New-Object Mono.Cecil.DefaultAssemblyResolver
$resolver.AddSearchDirectory($managed)
$params = New-Object Mono.Cecil.ReaderParameters
$params.AssemblyResolver = $resolver
$params.ReadWrite = $false
$bytes = [IO.File]::ReadAllBytes($dll)
$module = [Mono.Cecil.ModuleDefinition]::ReadModule((New-Object IO.MemoryStream (, $bytes)), $params)
$changed = 0
foreach ($type in $module.GetTypes()) {
  foreach ($method in $type.Methods) {
    if (-not $method.HasBody) { continue }
    foreach ($ins in $method.Body.Instructions) {
      if ($ins.OpCode.Code -ne 'Ldstr') { continue }
      $text = [string]$ins.Operand
      $new = $text.Replace('Castle Story Plus', 'Castle Story++').Replace('CastleStoryPlus Installer', 'Castle Story++ Installer')
      if ($new -ne $text) { $ins.Operand = $new; $changed++; Write-Host "  $($type.Name).$($method.Name): $new" }
    }
  }
}
if ($changed -eq 0) { throw "no player text found to rename in $dll" }
$module.Write($dll)
$module.Dispose()
Write-Host "player branded: $changed strings"
