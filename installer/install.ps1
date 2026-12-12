# Castle Story++ installer / updater for Windows.
#
# Castle Story++ is a fork of Castle Story Plus (github.com/Tricky12321/CastleStoryPlus): Castle Story on the
# Unity 6 port, made from your own Castle Story install the first time it starts. Nothing of the game is in the
# package, so you need Castle Story from Steam.
#
# The addon is a separate program: it goes into a folder of its own (beside the game by default, or any folder on
# any drive) and gets its own shortcut, "Castle Story++", and an entry in Windows' installed apps
# (uninstall from there). The game's own files and Steam's Play button are not touched: Play in Steam still starts
# the original game.
#
#   install.bat                   install or update to the latest release (asks for the game's and the addon's folder)
#   install.bat -Tag v0.1.0       install a specific release
#   install.bat -Local DIR        install from an unpacked package (contains CastleStoryPlusPlus-Unity6\)
#   install.bat -Uninstall        remove the addon and its shortcuts (the game and your saves stay)
#
# Options: -GameDir DIR, -InstallDir DIR (no questions asked), -Force (reinstall even if up to date), -WaitPid PID (wait for the
# addon to exit first), -Restart (start the addon afterwards), -Edition Full|Essentials, -NoShortcut.
param(
    [string]$GameDir = "",
    [string]$InstallDir = "",
    [string]$Tag = "",
    [string]$Local = "",
    [switch]$Uninstall,
    [switch]$Force,
    [int]$WaitPid = 0,
    [switch]$Restart,
    [string]$Edition = "",
    [switch]$NoShortcut
)
$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$Repo = "PavloSEO/CastleStoryPlusPlus"
# The repository's name before the rename. Castle Story++ before 0.3 (SpiderHead Addon) downloads this script from the new tag and
# uses it only when it holds this name in quotes (its check for "an installer of this repository"); keep the literal.
$LegacyRepo = "PavloSEO/spiderhead-addon"
$PortDir = "CastleStoryPlusPlus-Unity6"
# What the product was called before it became Castle Story++ (SpiderHead Addon): its folder, shortcut and registry
# keys are moved to the new names by Move-FromSpiderHeadAddon.
$LegacyPortDir = "SpiderHeadAddon-Unity6"
$LegacyPackage = @{ Full = "SpiderHeadAddon-v"; Essentials = "SpiderHeadAddon-Essentials-v" }
$UpstreamPortDir = "CastleStoryPlus-Unity6"
$PortExe = "CastleStoryPlus.exe"
$PluginDir = "BepInEx\plugins\CastleStoryPlus"
$ShortcutName = "Castle Story++.lnk"
$LegacyShortcutNames = @(("Castle Story " + [char]0x2014 + " SpiderHead Addon.lnk"), "Castle Story - SpiderHead Addon.lnk")
$RegKey = "HKCU:\Software\CastleStoryPlusPlus"
$LegacyRegKey = "HKCU:\Software\SpiderHeadAddon"
$LegacyUninstallKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\SpiderHeadAddon"
$UninstallKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\CastleStoryPlusPlus"

function Log($message) { Write-Host "[Castle Story++] $message" }
function Fail($message) { Write-Host "[Castle Story++] ERROR: $message" -ForegroundColor Red; exit 1 }

# A folder to install in is always one named $PortDir: a folder named like the old one is renamed, any other gets it inside.
function Get-PortFolder($dir) {
    $leaf = Split-Path -Leaf $dir
    if ($leaf -eq $PortDir) { return $dir }
    if ($leaf -eq $LegacyPortDir) { return Join-Path (Split-Path -Parent $dir) $PortDir }
    return Join-Path $dir $PortDir
}

function Find-GameDir {
    $steam = (Get-ItemProperty -Path "HKCU:\Software\Valve\Steam" -Name SteamPath -ErrorAction SilentlyContinue).SteamPath
    $libraries = @()
    if ($steam) {
        $libraries += $steam
        $vdf = Join-Path $steam "steamapps\libraryfolders.vdf"
        if (Test-Path $vdf) {
            foreach ($line in Get-Content $vdf) {
                if ($line -match '^\s*"path"\s*"(.*)"') { $libraries += $Matches[1] -replace '\\\\', '\' }
            }
        }
    }
    $libraries += "C:\Program Files (x86)\Steam", "C:\Program Files\Steam"
    foreach ($library in $libraries) {
        $dir = Join-Path $library "steamapps\common\Castle Story"
        if (Test-Path (Join-Path $dir "Castle Story.exe")) { return $dir }
    }
    return $null
}

function Test-GameDir($dir) { return $dir -and (Test-Path (Join-Path $dir "Castle Story.exe")) -and (Test-Path (Join-Path $dir "Castle Story_Data")) }

function Download($url, $file) {
    # curl.exe (Windows 10 1803+) shows progress; any failure of it (even a broken curl on PATH) falls back to .NET.
    $curl = Get-Command curl.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($curl) {
        try {
            & $curl.Source -L --fail --progress-bar -o $file $url
            if ($LASTEXITCODE -eq 0) { return }
        }
        catch { }
        Log "curl could not download; trying again without it"
    }
    $client = New-Object Net.WebClient
    try { $client.Headers.Add("User-Agent", "CastleStoryPlusPlus-Installer"); $client.DownloadFile($url, $file) } finally { $client.Dispose() }
}

function Retry($what, [scriptblock]$step) {
    for ($i = 1; $i -le 10; $i++) {
        try { & $step; return }
        catch {
            if ($i -eq 10) { Fail "$what failed: $($_.Exception.Message). Close the addon and any program using its folder, then run the installer again." }
            Start-Sleep -Seconds 2
        }
    }
}

# Asked only when a person runs the installer (not from the in-game update): the game's folder is the one from
# Steam, found on its own when it can be.
$Interactive = [Environment]::UserInteractive -and $WaitPid -eq 0 -and -not $GameDir
$ScriptDir = if ($PSCommandPath) { Split-Path -Parent $PSCommandPath } else { "" }
if (-not $Local -and $ScriptDir -and (Test-Path (Join-Path $ScriptDir $PortDir))) { $Local = $ScriptDir }

if ($WaitPid -gt 0) {
    Log "waiting for the addon to close..."
    Wait-Process -Id $WaitPid -ErrorAction SilentlyContinue
}

if (-not $GameDir) { $GameDir = Find-GameDir }
if ($Interactive) {
    if ($GameDir) { Log "Castle Story found in: $GameDir" } else { Log "Castle Story was not found in your Steam libraries." }
    $answer = Read-Host "[Castle Story++] Press Enter to use it, or paste the Castle Story folder from Steam"
    if ($answer.Trim()) { $GameDir = $answer.Trim().Trim('"') }
}
if (-not (Test-GameDir $GameDir)) { Fail "not a Castle Story folder: '$GameDir' (Steam: Castle Story > Manage > Browse local files)" }
$GameDir = (Resolve-Path $GameDir).Path
Log "game folder: $GameDir"

# Where the addon goes: where it already is, else beside the game; a person may pick any folder on any drive.
$known = (Get-ItemProperty -Path $RegKey -Name InstallDir -ErrorAction SilentlyContinue).InstallDir
if (-not $known -or -not (Test-Path $known)) { $known = (Get-ItemProperty -Path $LegacyRegKey -Name InstallDir -ErrorAction SilentlyContinue).InstallDir }
if (-not $InstallDir) { $InstallDir = if ($known -and (Test-Path $known)) { $known } else { Join-Path $GameDir $PortDir } }
if ($Interactive -and -not $Uninstall) {
    Log "Castle Story++ will be installed in: $InstallDir"
    $answer = Read-Host "[Castle Story++] Press Enter to install there, B to browse, or paste another folder (any drive)"
    if ($answer.Trim() -eq "B" -or $answer.Trim() -eq "b") {
        Add-Type -AssemblyName System.Windows.Forms
        $dialog = New-Object System.Windows.Forms.FolderBrowserDialog
        $dialog.Description = "Folder to install Castle Story++ in (a CastleStoryPlusPlus-Unity6 folder is made in it)"
        if ($dialog.ShowDialog() -eq [System.Windows.Forms.DialogResult]::OK) { $InstallDir = Join-Path $dialog.SelectedPath $PortDir }
    }
    elseif ($answer.Trim()) {
        $InstallDir = $answer.Trim().Trim('"')
    }
}
$InstallDir = Get-PortFolder $InstallDir
$Target = [IO.Path]::GetFullPath($InstallDir)
# The folder of the same name before the rename, beside it: moved to $Target (Move-FromSpiderHeadAddon).
$LegacyTarget = Join-Path (Split-Path -Parent $Target) $LegacyPortDir
Log "addon folder: $Target"

# The desktop Windows reports can be a OneDrive folder that does not exist (OneDrive off): the profile's own then.
$Desktop = [Environment]::GetFolderPath("Desktop")
if (-not $Desktop -or -not (Test-Path $Desktop)) { $Desktop = Join-Path $env:USERPROFILE "Desktop" }
$Shortcuts = @(
    (Join-Path $Desktop $ShortcutName),
    (Join-Path ([Environment]::GetFolderPath("Programs")) $ShortcutName)
)
$LegacyShortcuts = @(foreach ($name in $LegacyShortcutNames) { Join-Path $Desktop $name; Join-Path ([Environment]::GetFolderPath("Programs")) $name })

function Wait-AddonClosed {
    $deadline = (Get-Date).AddSeconds(60)
    while ($true) {
        $running = @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -and ($_.Path.StartsWith($Target, [StringComparison]::OrdinalIgnoreCase) -or $_.Path.StartsWith($LegacyTarget, [StringComparison]::OrdinalIgnoreCase)) })
        if ($running.Count -eq 0) { return }
        if ((Get-Date) -gt $deadline) { Fail "the addon is still running; close it and run the installer again" }
        Start-Sleep -Seconds 1
    }
}

# Castle Story Plus's own installer points the game's doorstop at its launcher, so Steam's Play starts the port.
# This one never does; it only says so when it finds that.
function Warn-SteamRedirect {
    $ini = Join-Path $GameDir "doorstop_config.ini"
    if ((Test-Path $ini) -and (Select-String -Path $ini -Pattern 'PortLauncher' -Quiet)) {
        Write-Host "[Castle Story++] Note: Steam's Play is redirected to a Castle Story Plus port by its own installer (doorstop_config.ini in the game's folder). Castle Story++ does not need that; run Castle Story Plus's 'install.bat -Uninstall' if Play should start the original game." -ForegroundColor Yellow
    }
}

# SpiderHead Addon became Castle Story++: the old folder is renamed (settings, plugins and converted content stay in it),
# the old shortcuts and registry entries go; the new ones are written below.
function Move-FromSpiderHeadAddon {
    if ((Test-Path $LegacyTarget) -and -not (Test-Path $Target)) {
        Retry "renaming $LegacyTarget" { Move-Item -ErrorAction Stop $LegacyTarget $Target }
        Log "moved the SpiderHead Addon folder $LegacyTarget to $Target (settings, plugins and converted content kept)"
    }
    elseif (Test-Path $LegacyTarget) {
        Log "both $LegacyTarget and $Target exist; the old folder is left alone"
    }
}

function Remove-SpiderHeadAddonEntries {
    foreach ($link in $LegacyShortcuts) { Remove-Item -Force -ErrorAction SilentlyContinue $link }
    Remove-Item -Recurse -Force -ErrorAction SilentlyContinue $LegacyRegKey, $LegacyUninstallKey
}

Wait-AddonClosed
Move-FromSpiderHeadAddon

if ($Uninstall) {
    # The uninstaller runs from the addon's folder: from a copy, so the folder can go.
    if ($PSCommandPath -and $PSCommandPath.StartsWith($Target, [StringComparison]::OrdinalIgnoreCase)) {
        $copy = Join-Path ([IO.Path]::GetTempPath()) "CastleStoryPlusPlus-uninstall.ps1"
        Copy-Item -Force $PSCommandPath $copy
        & powershell -NoProfile -ExecutionPolicy Bypass -File $copy -Uninstall -GameDir $GameDir -InstallDir $Target
        exit $LASTEXITCODE
    }
    Retry "removing the addon" { if (Test-Path $Target) { Remove-Item -Recurse -Force -ErrorAction Stop $Target } }
    foreach ($link in $Shortcuts) { Remove-Item -Force -ErrorAction SilentlyContinue $link }
    Remove-Item -Recurse -Force -ErrorAction SilentlyContinue $RegKey, $UninstallKey
    Remove-SpiderHeadAddonEntries
    Log "Castle Story++ removed. The game, its saves and Steam's Play were not touched."
    exit 0
}

$Tmp = Join-Path ([IO.Path]::GetTempPath()) ("CastleStoryPlusPlus-" + [Guid]::NewGuid())
New-Item -ItemType Directory -Path $Tmp | Out-Null
try {
    $versionFile = Join-Path $Target "$PluginDir\version.txt"
    $installed = if (Test-Path $versionFile) { (Get-Content $versionFile -Raw).Trim() } else { "" }
    $editionFile = Join-Path $Target "$PluginDir\edition.txt"
    $installedEdition = if (Test-Path $editionFile) { (Get-Content $editionFile -Raw).Trim() } else { "Full" }
    if (-not $Edition) { $Edition = $installedEdition }
    switch ($Edition.ToLower()) {
        "full" { $Edition = "Full"; $package = "CastleStoryPlusPlus-v" }
        "essentials" { $Edition = "Essentials"; $package = "CastleStoryPlusPlus-Essentials-v" }
        default { Fail "unknown edition: $Edition (Full or Essentials)" }
    }

    $source = $null
    if ($Local) {
        $source = Join-Path $Local $PortDir
        if (-not (Test-Path (Join-Path $source $PortExe))) { Fail "no $PortDir\$PortExe in $Local" }
        $localVersion = Join-Path $source "$PluginDir\version.txt"
        $version = if (Test-Path $localVersion) { (Get-Content $localVersion -Raw).Trim() } else { "local" }
    }
    else {
        if ($Tag) {
            $api = "https://api.github.com/repos/$Repo/releases/tags/$Tag"
            $release = Invoke-RestMethod -Uri $api -Headers @{ Accept = "application/vnd.github+json" }
        }
        else {
            # Not "latest": GitHub's latest skips pre-releases and can be a release made before the rename. The newest
            # release that has this edition's package (GitHub lists the newest first).
            $api = "https://api.github.com/repos/$Repo/releases?per_page=30"
            $all = Invoke-RestMethod -Uri $api -Headers @{ Accept = "application/vnd.github+json" }
            $release = $all | Where-Object { -not $_.draft -and ($_.assets | Where-Object { $_.name -like "$package*-windows.zip" }) } | Select-Object -First 1
            if (-not $release) { $release = $all | Where-Object { -not $_.draft } | Select-Object -First 1 }
        }
        $version = $release.tag_name
        $asset = $release.assets | Where-Object { $_.name -like "$package*-windows.zip" } | Select-Object -First 1
        # A release made before the rename has SpiderHeadAddon-... packages.
        if (-not $asset) { $asset = $release.assets | Where-Object { $_.name -like "$($LegacyPackage[$Edition])*-windows.zip" } | Select-Object -First 1 }
        if (-not $version -or -not $asset) { Fail "release $api has no Castle Story++ $Edition package for Windows" }
        if (-not $Force -and $installed -eq $version -and (Test-Path (Join-Path $Target $PortExe))) {
            Log "Castle Story++ $version ($Edition) is already installed."
        }
        else {
            Log "downloading Castle Story++ $version ($Edition)..."
            $zip = Join-Path $Tmp "addon.zip"
            Download $asset.browser_download_url $zip
            Expand-Archive -Path $zip -DestinationPath (Join-Path $Tmp "addon") -Force
            $found = Get-ChildItem -Path (Join-Path $Tmp "addon") -Directory -Recurse -Depth 1 | Where-Object { $_.Name -eq $PortDir -or $_.Name -eq $LegacyPortDir } | Select-Object -First 1
            if (-not $found) { Fail "unexpected release layout" }
            $source = $found.FullName
        }
    }

    if ($source) {
        # Settings are kept: the addon's own, else those of a Castle Story Plus port beside it (first install).
        $keptConfig = Join-Path $Tmp "config"
        $oldConfig = Join-Path $Target "BepInEx\config"
        if (-not (Test-Path $oldConfig)) { $oldConfig = Join-Path (Join-Path $GameDir $UpstreamPortDir) "BepInEx\config" }
        New-Item -ItemType Directory -Force (Split-Path -Parent $Target) | Out-Null
        if (Test-Path $oldConfig) { Copy-Item -Recurse -Force $oldConfig $keptConfig; Log "keeping the settings from $oldConfig" }

        # Put together beside the installed one, then swapped by renaming; a held file fails before anything is lost.
        $staged = "$Target.new"
        $old = "$Target.old"
        Retry "removing what an earlier update left" {
            foreach ($leftover in @($staged, $old)) { if (Test-Path $leftover) { Remove-Item -Recurse -Force -ErrorAction Stop $leftover } }
        }
        Copy-Item -Recurse -Force -ErrorAction Stop $source $staged
        if (Test-Path $keptConfig) { Copy-Item -Recurse -Force -ErrorAction Stop $keptConfig (Join-Path $staged "BepInEx") }
        # Plugin folders the package does not have (DevTools, other mods) are kept.
        $plugins = Join-Path $Target "BepInEx\plugins"
        if (Test-Path $plugins) {
            foreach ($plugin in Get-ChildItem -Directory $plugins) {
                $stagedPlugin = Join-Path $staged "BepInEx\plugins\$($plugin.Name)"
                if (-not (Test-Path $stagedPlugin)) { Copy-Item -Recurse -Force -ErrorAction Stop $plugin.FullName $stagedPlugin; Log "keeping the plugin $($plugin.Name)" }
            }
        }
        Retry "moving the installed version aside" { if (Test-Path $Target) { Move-Item -ErrorAction Stop $Target $old } }
        try { Move-Item -ErrorAction Stop $staged $Target }
        catch {
            if (Test-Path $old) { Move-Item -ErrorAction SilentlyContinue $old $Target }
            Fail "could not put the new version in place: $($_.Exception.Message). The installed version was kept."
        }
        Set-Content -Path $versionFile -Value $version
        Remove-Item -Recurse -Force -ErrorAction SilentlyContinue $old
        $was = if ($installed) { " (was $installed)" } else { "" }
        Log "installed Castle Story++ $version$was in $Target"
    }
}
finally {
    Remove-Item -Recurse -Force -ErrorAction SilentlyContinue $Tmp
}

$Exe = Join-Path $Target $PortExe
if (-not (Test-Path $Exe)) { Fail "the addon is missing; run the installer again with -Force" }
if (-not $NoShortcut) {
    $shell = New-Object -ComObject WScript.Shell
    foreach ($path in $Shortcuts) {
        try {
            $link = $shell.CreateShortcut($path)
            $link.TargetPath = $Exe
            $link.WorkingDirectory = $Target
            $link.IconLocation = "$Exe,0"
            $link.Description = "Castle Story with Castle Story++ (Unity 6). Steam's Play starts the original game."
            $link.Save()
            Log "shortcut: $path"
        }
        catch {
            # A OneDrive desktop cannot be reached from some sessions (remote shells): the profile's own desktop then.
            $fallback = Join-Path (Join-Path $env:USERPROFILE "Desktop") $ShortcutName
            if ($path -ne $fallback -and $path -eq $Shortcuts[0]) {
                try { $link = $shell.CreateShortcut($fallback); $link.TargetPath = $Exe; $link.WorkingDirectory = $Target; $link.IconLocation = "$Exe,0"; $link.Save(); Log "shortcut: $fallback"; continue } catch { }
            }
            Write-Host "[Castle Story++] could not make the shortcut $path ($($_.Exception.Message)); start $Exe" -ForegroundColor Yellow
        }
    }
}
Remove-SpiderHeadAddonEntries
# The game's folder for the addon's updater (UpdateCheck), and the entry in Windows' installed apps.
Set-Content -Path (Join-Path $Target "game-folder.txt") -Value $GameDir
New-Item -Force -Path $RegKey | Out-Null
Set-ItemProperty -Path $RegKey -Name InstallDir -Value $Target
Set-ItemProperty -Path $RegKey -Name GameDir -Value $GameDir
$uninstaller = Join-Path $Target "$PluginDir\installer\install.ps1"
if (Test-Path $uninstaller) {
    $installedVersion = if (Test-Path $versionFile) { (Get-Content $versionFile -Raw).Trim().TrimStart("v") } else { "" }
    New-Item -Force -Path $UninstallKey | Out-Null
    $entry = @{
        DisplayName = "Castle Story++"; DisplayVersion = $installedVersion; Publisher = "PavloSEO"
        DisplayIcon = "$Exe,0"; InstallLocation = $Target; URLInfoAbout = "https://github.com/$Repo"
        UninstallString = "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$uninstaller`" -Uninstall -GameDir `"$GameDir`" -InstallDir `"$Target`""
    }
    foreach ($name in $entry.Keys) { Set-ItemProperty -Path $UninstallKey -Name $name -Value $entry[$name] }
    Set-ItemProperty -Path $UninstallKey -Name NoModify -Value 1 -Type DWord
    Set-ItemProperty -Path $UninstallKey -Name NoRepair -Value 1 -Type DWord
}
Warn-SteamRedirect

if ($Restart) {
    Log "starting Castle Story++..."
    Start-Process -FilePath $Exe -WorkingDirectory $Target
}
Log "done. The first start converts your Castle Story for Unity 6 (about a minute)."
