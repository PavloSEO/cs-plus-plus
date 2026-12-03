# Setup.exe for Castle Story++ with Windows' own IExpress: the package zip and a setup.cmd that unpacks it and
# runs the installer (IExpress flattens folders, so the zip carries the folder layout).
param([Parameter(Mandatory = $true)][string]$Zip, [Parameter(Mandatory = $true)][string]$Out)
$ErrorActionPreference = 'Stop'
$work = Join-Path ([IO.Path]::GetTempPath()) ("sha-setup-" + [Guid]::NewGuid())
New-Item -ItemType Directory $work | Out-Null
Copy-Item $Zip $work
$zipName = Split-Path -Leaf $Zip
# The package's name carries the plugin's version: it must be the one in Plugin.cs.
$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$version = 'v' + (Select-String -Path (Join-Path $repo 'CastleStoryPlus\Plugin.cs') -Pattern 'public const string Version = "([^"]+)"').Matches[0].Groups[1].Value
if ($zipName -ne "CastleStoryPlusPlus-$version-windows.zip") { throw "$zipName is not the package of Plugin.Version $version" }
$cmd = (Get-Content -Raw (Join-Path $PSScriptRoot 'setup.cmd')).Replace('@ZIP@', $zipName).Replace('@NAME@', [IO.Path]::GetFileNameWithoutExtension($zipName))
[IO.File]::WriteAllText((Join-Path $work 'setup.cmd'), $cmd, [Text.Encoding]::ASCII)
$sed = @"
[Version]
Class=IEXPRESS
SEDVersion=3
[Options]
PackagePurpose=InstallApp
ShowInstallProgramWindow=0
HideExtractAnimation=0
UseLongFileName=1
InsideCompressed=0
CAB_FixedSize=0
CAB_ResvCodeSigning=0
RebootMode=N
InstallPrompt=
DisplayLicense=
FinishMessage=
TargetName=$Out
FriendlyName=Castle Story++ Setup
AppLaunched=cmd /c setup.cmd
PostInstallCmd=<None>
AdminQuietInstCmd=
UserQuietInstCmd=
SourceFiles=SourceFiles
[Strings]
FILE0="$zipName"
FILE1="setup.cmd"
[SourceFiles]
SourceFiles0=$work\
[SourceFiles0]
%FILE0%=
%FILE1%=
"@
$sedFile = Join-Path $work 'setup.sed'
Set-Content -Path $sedFile -Value $sed -Encoding ASCII
Start-Process -Wait -FilePath "$env:SystemRoot\System32\iexpress.exe" -ArgumentList '/N', '/Q', $sedFile
if (-not (Test-Path $Out)) { throw "IExpress made no $Out" }
Remove-Item -Recurse -Force $work
Get-Item $Out | % { "$($_.FullName) $([math]::Round($_.Length/1MB,1)) MB" }
