using Microsoft.Win32;
using SpiderHead.Launcher.Core;

namespace SpiderHead.Launcher;

internal static class Paths
{
	public const string RegKey = @"Software\SpiderHeadAddon";
	public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\SpiderHeadAddon";
	public const string ExeName = "SpiderHeadLauncher.exe";
	public static readonly string LauncherShortcut = Branding.LauncherName + ".lnk";

	// The shortcut the old installer (installer/install.ps1) made, straight to the addon.
	public static readonly string OldShortcut = "Castle Story " + (char)0x2014 + " " + Branding.ProductName + ".lnk";

	public static string Home { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SpiderHead", "Launcher");

	public static string InstalledExe => Path.Combine(Home, ExeName);

	public static string StateFile => Path.Combine(Home, "state.json");

	public static string LogFile => Path.Combine(Home, "launcher.log");

	public static string OwnExe => Environment.ProcessPath ?? InstalledExe;

	public static Version OwnVersion => typeof(Paths).Assembly.GetName().Version ?? new Version(0, 0);

	// Where the addon is: what the launcher or the old installer wrote down, else beside the game.
	public static string DefaultInstallDir(string? gameDir)
	{
		string? written = Registry.CurrentUser.OpenSubKey(RegKey)?.GetValue("InstallDir") as string;
		if (!string.IsNullOrEmpty(written))
		{
			return written;
		}
		return Path.Combine(gameDir ?? Home, PackageLayout.PortDir);
	}

	public static string? SteamGameDir()
	{
		string? steam = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")?.GetValue("SteamPath") as string;
		return SteamLocator.FindGame(steam, path => File.Exists(path) ? File.ReadAllText(path) : null, SteamLocator.IsGameDir);
	}

	public static string? RegisteredGameDir()
	{
		string? written = Registry.CurrentUser.OpenSubKey(RegKey)?.GetValue("GameDir") as string;
		return SteamLocator.IsGameDir(written) ? written : null;
	}

	public static string DesktopDir()
	{
		string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
		return !string.IsNullOrEmpty(desktop) && Directory.Exists(desktop) ? desktop : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Desktop");
	}

	public static string StartMenuDir()
	{
		return Environment.GetFolderPath(Environment.SpecialFolder.Programs);
	}
}
