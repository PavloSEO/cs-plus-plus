namespace CastleStoryPlusPlus.Launcher.Core;

// The product was called SpiderHead Addon before it became Castle Story++. These are its file-system names; a launcher or
// installer that finds them moves what they name to the new ones, and still reads the old release assets.
public static class LegacyNames
{
	public const string PortDir = "SpiderHeadAddon-Unity6";
	public const string RegKey = @"Software\SpiderHeadAddon";
	public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\SpiderHeadAddon";

	// %LOCALAPPDATA%\SpiderHead\Launcher: the launcher's own folder (its copy of itself and state.json).
	public const string HomeFolder = "SpiderHead";
	public const string LauncherShortcut = "SpiderHead Launcher.lnk";

	// What installer/install.ps1 made: "Castle Story - SpiderHead Addon" with an em dash (or a plain hyphen).
	public static readonly string[] InstallerShortcuts =
	{
		"Castle Story " + (char)0x2014 + " SpiderHead Addon.lnk",
		"Castle Story - SpiderHead Addon.lnk"
	};
}

public static class LegacyMigration
{
	// The install folder to use. A folder named SpiderHeadAddon-Unity6 (what the registry or state.json wrote down, or
	// else the one beside the game) is renamed to CastleStoryPlusPlus-Unity6 with everything in it (settings, plugins,
	// converted content). Both present: the new one is used and the old one is not touched. A rename that fails (the game
	// is running) keeps the old folder in use; the next start tries again. Any other folder is returned as it is.
	public static string? MoveInstall(string? written, string? gameDir, Action<string> log)
	{
		string? old = null;
		if (!string.IsNullOrEmpty(written))
		{
			old = IsLegacyFolder(written) ? written : null;
		}
		else if (!string.IsNullOrEmpty(gameDir))
		{
			old = Path.Combine(gameDir, LegacyNames.PortDir);
			if (!Directory.Exists(old))
			{
				return written;
			}
		}
		if (old == null)
		{
			return written;
		}
		string target = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(old).TrimEnd(Path.DirectorySeparatorChar))!, PackageLayout.PortDir);
		if (Directory.Exists(target))
		{
			if (Directory.Exists(old))
			{
				log("both " + old + " and " + target + " exist; using the new one and leaving the old one alone");
			}
			return target;
		}
		if (!Directory.Exists(old))
		{
			return written;
		}
		try
		{
			Directory.Move(old, target);
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			log("could not rename " + old + " to " + target + " (" + ex.Message + "); the old folder stays in use");
			return old;
		}
		log("moved " + old + " to " + target + " (settings, plugins and converted content kept)");
		return target;
	}

	public static bool IsLegacyFolder(string path)
	{
		string leaf = Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
		return string.Equals(leaf, LegacyNames.PortDir, StringComparison.OrdinalIgnoreCase);
	}

	// The launcher's own folder: its settings (state.json) go to the new folder, then the old folder is removed (what a
	// running old launcher holds stays, and is removed by the next start). True when the settings were carried over.
	public static bool MoveHome(string oldHome, string newHome, Action<string> log)
	{
		if (!Directory.Exists(oldHome) || string.Equals(Path.GetFullPath(oldHome), Path.GetFullPath(newHome), StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		bool carried = false;
		string oldState = Path.Combine(oldHome, "state.json");
		string newState = Path.Combine(newHome, "state.json");
		if (File.Exists(oldState) && !File.Exists(newState))
		{
			Directory.CreateDirectory(newHome);
			File.Copy(oldState, newState);
			carried = true;
			log("carried the launcher settings from " + oldHome);
		}
		try
		{
			Directory.Delete(oldHome, true);
			string? parent = Path.GetDirectoryName(Path.GetFullPath(oldHome));
			if (parent != null && Directory.Exists(parent) && !Directory.EnumerateFileSystemEntries(parent).Any())
			{
				Directory.Delete(parent);
			}
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			log("could not remove " + oldHome + " (" + ex.Message + "); the next start does");
		}
		return carried;
	}
}
