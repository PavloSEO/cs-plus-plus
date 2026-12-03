using Microsoft.Win32;
using SpiderHead.Launcher.Core;

namespace SpiderHead.Launcher;

// Shortcuts, the entry in Windows' installed apps, and the registry values the addon's in-game update reads.
internal static class Shell
{
	public static void CreateShortcut(string path, string target, string arguments, string workDir, string iconFile, string description)
	{
		Type? type = Type.GetTypeFromProgID("WScript.Shell");
		if (type == null)
		{
			throw new InvalidOperationException("Windows Script Host is not available");
		}
		dynamic shell = Activator.CreateInstance(type)!;
		dynamic link = shell.CreateShortcut(path);
		link.TargetPath = target;
		link.Arguments = arguments;
		link.WorkingDirectory = workDir;
		link.IconLocation = iconFile + ",0";
		link.Description = description;
		link.Save();
	}

	// Desktop and Start menu shortcuts to the launcher. Steam's Play is not touched.
	public static void CreateLauncherShortcuts(string addonExe)
	{
		string icon = File.Exists(addonExe) ? addonExe : Paths.InstalledExe;
		foreach (string dir in new[] { Paths.DesktopDir(), Paths.StartMenuDir() })
		{
			try
			{
				CreateShortcut(Path.Combine(dir, Paths.LauncherShortcut), Paths.InstalledExe, "", Paths.Home, icon, Branding.LauncherName + ": Castle Story with " + Branding.ProductName + ", kept up to date");
			}
			catch (Exception ex)
			{
				Log.Write("could not make the shortcut in " + dir + ": " + ex.Message);
			}
		}
	}

	public static void RemoveShortcuts()
	{
		foreach (string dir in new[] { Paths.DesktopDir(), Paths.StartMenuDir() })
		{
			foreach (string name in new[] { Paths.LauncherShortcut, Paths.OldShortcut })
			{
				try
				{
					File.Delete(Path.Combine(dir, name));
				}
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
				{
					Log.Write("could not remove the shortcut " + name + ": " + ex.Message);
				}
			}
		}
	}

	// InstallDir and GameDir are what installer/install.ps1 wrote too (the addon and the old installer read them);
	// LauncherExe is what the in-game update looks for.
	public static void Register(string installDir, string gameDir, string version)
	{
		using (RegistryKey key = Registry.CurrentUser.CreateSubKey(Paths.RegKey))
		{
			key.SetValue("InstallDir", installDir);
			key.SetValue("GameDir", gameDir);
			key.SetValue("LauncherExe", Paths.InstalledExe);
		}
		string addonExe = Path.Combine(installDir, PackageLayout.PortExe);
		using RegistryKey uninstall = Registry.CurrentUser.CreateSubKey(Paths.UninstallKey);
		uninstall.SetValue("DisplayName", Branding.ProductName + " for Castle Story");
		uninstall.SetValue("DisplayVersion", version.TrimStart('v'));
		uninstall.SetValue("Publisher", "PavloSEO");
		uninstall.SetValue("DisplayIcon", addonExe + ",0");
		uninstall.SetValue("InstallLocation", installDir);
		uninstall.SetValue("URLInfoAbout", "https://github.com/" + GitHubReleaseSource.Repo);
		uninstall.SetValue("UninstallString", "\"" + Paths.InstalledExe + "\" --uninstall");
		uninstall.SetValue("NoModify", 1, RegistryValueKind.DWord);
		uninstall.SetValue("NoRepair", 1, RegistryValueKind.DWord);
	}

	public static void Unregister()
	{
		Registry.CurrentUser.DeleteSubKeyTree(Paths.RegKey, false);
		Registry.CurrentUser.DeleteSubKeyTree(Paths.UninstallKey, false);
	}
}
