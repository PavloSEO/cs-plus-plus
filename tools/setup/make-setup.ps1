# Setup.exe for SpiderHead Addon with Windows' own IExpress: the package zip and a setup.cmd that unpacks it and
# runs the installer (IExpress flattens folders, so the zip carries the folder layout).
param([Parameter(Mandatory = $true)][string]$Zip, [Parameter(Mandatory = $true)][string]$Out)
$ErrorActionPreference = 'Stop'
$work = Join-Path ([IO.Path]::GetTempPath()) ("sha-setup-" + [Guid]::NewGuid())
New-Item -ItemType Directory $work | Out-Null
Copy-Item $Zip $work
Copy-Item (Join-Path $PSScriptRoot 'setup.cmd') $work
$zipName = Split-Path -Leaf $Zip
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
FriendlyName=SpiderHead Addon Setup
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
