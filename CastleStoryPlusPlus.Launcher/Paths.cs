using Microsoft.Win32;
using CastleStoryPlusPlus.Launcher.Core;

namespace CastleStoryPlusPlus.Launcher;

internal static class Paths
{
	public const string RegKey = @"Software\CastleStoryPlusPlus";
	public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\CastleStoryPlusPlus";
	public const string ExeName = "CastleStoryPlusPlusLauncher.exe";
	public static readonly string LauncherShortcut = Branding.ShortcutName + ".lnk";

	// Before the rename to Castle Story++ (SpiderHead Addon): the launcher's own folder, kept until migrated.
	public static string LegacyHome { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), LegacyNames.HomeFolder, "Launcher");

	public static string Home { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CastleStoryPlusPlus", "Launcher");

	public static string InstalledExe => Path.Combine(Home, ExeName);

	public static string StateFile => Path.Combine(Home, "state.json");

	public static string LogFile => Path.Combine(Home, "launcher.log");

	// The addon's settings (BepInEx's config folder) and its log, inside the addon folder.
	public static string ConfigDir(string installDir) => Path.Combine(installDir, "BepInEx", "config");

	public static string AddonLog(string installDir) => Path.Combine(installDir, "BepInEx", "LogOutput.log");

	public static string OwnExe => Environment.ProcessPath ?? InstalledExe;

	// 0.3.0-rc1+abc123 for a pre-release build; OwnVersion has the numbers only.
	public static string OwnInformationalVersion => System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(typeof(Paths).Assembly)?.InformationalVersion ?? OwnVersion.ToString();

	public static Version OwnVersion => typeof(Paths).Assembly.GetName().Version ?? new Version(0, 0);

	// What the launcher or the installer wrote down in the registry, under this name or (before the migration) the old one.
	public static string? WrittenValue(string name)
	{
		foreach (string key in new[] { RegKey, LegacyNames.RegKey })
		{
			using RegistryKey? opened = Registry.CurrentUser.OpenSubKey(key);
			if (opened?.GetValue(name) is string { Length: > 0 } value)
			{
				return value;
			}
		}
		return null;
	}

	// Where the addon is: what the launcher or the installer wrote down, else beside the game.
	public static string DefaultInstallDir(string? gameDir)
	{
		return WrittenValue("InstallDir") ?? Path.Combine(gameDir ?? Home, PackageLayout.PortDir);
	}

	public static string? SteamGameDir()
	{
		string? steam = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")?.GetValue("SteamPath") as string;
		return SteamLocator.FindGame(steam, path => File.Exists(path) ? File.ReadAllText(path) : null, SteamLocator.IsGameDir);
	}

	public static string? RegisteredGameDir()
	{
		string? written = WrittenValue("GameDir");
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
