using System.Text.Json;

namespace CastleStoryPlusPlus.Launcher.Core;

public sealed class InstallRequest
{
	// The unpacked port (CastleStoryPlusPlus-Unity6) to put in place. Moved, not copied, when it is on the target's drive.
	public required string StagedPort { get; init; }

	public required string Target { get; init; }

	public required string GameDir { get; init; }

	public required string Version { get; init; }

	public required string Fingerprint { get; init; }

	public required string ManifestHash { get; init; }

	public Action<string> Log { get; init; } = _ => { };
}

public sealed record InstallResult(bool KeptContent, string KeepReason, string? PreviousVersion);

// Puts a new version in place beside the installed one and swaps the folders by renaming, as installer/install.ps1 does:
// a file held open fails the swap before anything is lost, and a failed swap puts the installed version back.
public static class AddonInstaller
{
	// Windows holds a folder while a program is in it (an antivirus scan, an explorer window): tried again for a while.
	public static int RetryAttempts = 10;
	public static int RetryDelayMs = 2000;

	public static InstallResult Install(InstallRequest request)
	{
		string target = Path.GetFullPath(request.Target);
		string staged = target + ".new";
		string old = target + ".old";
		string? parent = Path.GetDirectoryName(target);
		if (parent == null)
		{
			throw new IOException("not a folder to install in: " + target);
		}
		Directory.CreateDirectory(parent);
		if (!File.Exists(Path.Combine(request.StagedPort, PackageLayout.PortExe)))
		{
			throw new InvalidDataException("the package has no " + PackageLayout.PortExe);
		}

		// A swap that was cut off between its two renames leaves only the .old folder: that is the installed version, so it
		// goes back before anything is read or cleaned up.
		if (!Directory.Exists(target) && Directory.Exists(old))
		{
			Directory.Move(old, target);
		}

		string? previous = PackageLayout.InstalledVersion(target);
		InstallRecord? record = ReadRecord(target);
		Retry("removing what an earlier update left", () =>
		{
			foreach (string leftover in new[] { staged, old })
			{
				if (Directory.Exists(leftover))
				{
					Directory.Delete(leftover, true);
				}
			}
		});
		Place(request.StagedPort, staged);

		CarryConfig(request, target, staged);
		CarryPlugins(request, target, staged);

		KeepDecision keep = Directory.Exists(target)
			? KeepContentRules.Decide(record, request.Fingerprint, request.ManifestHash, ContentFiles.ManifestHash(Path.Combine(target, "Content")), ContentFiles.IsComplete(Path.Combine(target, "Content")))
			: new KeepDecision(false, "first install");
		request.Log("content: " + (keep.Keep ? "kept (" : "made again at the next start (") + keep.Reason + ")");

		Retry("moving the installed version aside", () =>
		{
			if (Directory.Exists(target))
			{
				Directory.Move(target, old);
			}
		});
		try
		{
			Directory.Move(staged, target);
		}
		catch (Exception ex)
		{
			if (Directory.Exists(old) && !Directory.Exists(target))
			{
				Directory.Move(old, target);
			}
			throw new IOException("could not put the new version in place: " + ex.Message + ". The installed version was kept.", ex);
		}

		if (keep.Keep)
		{
			try
			{
				MoveConverted(old, target);
			}
			catch (Exception ex)
			{
				// Back to the installed version: the new one is thrown away.
				request.Log("could not keep the converted content (" + ex.Message + "); putting the installed version back");
				Directory.Move(target, staged);
				Directory.Move(old, target);
				throw new IOException("could not keep the converted content: " + ex.Message + ". The installed version was kept.", ex);
			}
		}

		string plugin = Path.Combine(target, PackageLayout.PluginDir);
		Directory.CreateDirectory(plugin);
		File.WriteAllText(Path.Combine(plugin, "version.txt"), request.Version);
		File.WriteAllText(Path.Combine(target, "game-folder.txt"), request.GameDir);
		WriteRecord(target, new InstallRecord(request.Version, request.Fingerprint, request.ManifestHash));
		foreach (string leftover in new[] { old, staged })
		{
			try
			{
				if (Directory.Exists(leftover))
				{
					Directory.Delete(leftover, true);
				}
			}
			catch (Exception ex)
			{
				request.Log("could not remove " + leftover + " (" + ex.Message + "); the next update does");
			}
		}
		return new InstallResult(keep.Keep, keep.Reason, previous);
	}

	// The converted files go over from the old folder by renaming (they are gigabytes): Content, and the data folder with
	// the game's patched assemblies, settings and streaming assets the first start put in it. With an equal fingerprint the
	// package's own data folder is the same as the old one's before that.
	private static void MoveConverted(string old, string target)
	{
		var moved = new List<(string From, string To)>();
		try
		{
			foreach (string name in new[] { "Content", "CastleStoryPlus_Data" })
			{
				string from = Path.Combine(old, name);
				string to = Path.Combine(target, name);
				if (!Directory.Exists(from))
				{
					continue;
				}
				string aside = to + ".replaced";
				bool hadNew = Directory.Exists(to);
				if (hadNew)
				{
					Directory.Move(to, aside);
				}
				Directory.Move(from, to);
				moved.Add((from, to));
				if (hadNew)
				{
					Directory.Delete(aside, true);
				}
			}
		}
		catch
		{
			foreach ((string from, string to) in Enumerable.Reverse(moved))
			{
				try
				{
					Directory.Move(to, from);
				}
				catch (IOException)
				{
					// Left where it is: the caller reports the failure.
				}
			}
			throw;
		}
	}

	// The settings: the installed addon's, else those of a SpiderHead Addon (the name before Castle Story++) or Castle Story
	// Plus port beside the game (first install).
	private static void CarryConfig(InstallRequest request, string target, string staged)
	{
		string oldConfig = Path.Combine(target, "BepInEx", "config");
		foreach (string beside in new[] { LegacyNames.PortDir, "CastleStoryPlus-Unity6" })
		{
			if (!Directory.Exists(oldConfig))
			{
				oldConfig = Path.Combine(request.GameDir, beside, "BepInEx", "config");
			}
		}
		if (Directory.Exists(oldConfig))
		{
			CopyDirectory(oldConfig, Path.Combine(staged, "BepInEx", "config"));
			request.Log("keeping the settings from " + oldConfig);
		}
	}

	// Plugin folders (and files) the package does not have (DevTools, other mods) are kept.
	private static void CarryPlugins(InstallRequest request, string target, string staged)
	{
		string plugins = Path.Combine(target, "BepInEx", "plugins");
		if (!Directory.Exists(plugins))
		{
			return;
		}
		foreach (string entry in Directory.GetFileSystemEntries(plugins))
		{
			string name = Path.GetFileName(entry);
			string copy = Path.Combine(staged, "BepInEx", "plugins", name);
			if (Directory.Exists(copy) || File.Exists(copy))
			{
				continue;
			}
			if (Directory.Exists(entry))
			{
				CopyDirectory(entry, copy);
			}
			else
			{
				Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
				File.Copy(entry, copy);
			}
			request.Log("keeping the plugin " + name);
		}
	}

	// Removes the addon: its folder, and the shortcuts and registry entries the caller names. The game, its saves and
	// Steam's Play are not touched.
	public static void RemoveFolder(string target)
	{
		Retry("removing the addon", () =>
		{
			if (Directory.Exists(target))
			{
				Directory.Delete(target, true);
			}
		});
	}

	public static InstallRecord? ReadRecord(string target)
	{
		string file = Path.Combine(target, PackageLayout.RecordName);
		if (!File.Exists(file))
		{
			return null;
		}
		try
		{
			return JsonSerializer.Deserialize<InstallRecord>(File.ReadAllText(file));
		}
		catch (JsonException)
		{
			return null;
		}
	}

	private static void WriteRecord(string target, InstallRecord record)
	{
		File.WriteAllText(Path.Combine(target, PackageLayout.RecordName), JsonSerializer.Serialize(record));
	}

	// Renames the unpacked port when it is on the same drive (it is, when the zip was unpacked beside the target).
	private static void Place(string source, string staged)
	{
		if (string.Equals(Path.GetPathRoot(Path.GetFullPath(source)), Path.GetPathRoot(staged), StringComparison.OrdinalIgnoreCase))
		{
			Retry("preparing the new version", () => Directory.Move(source, staged));
		}
		else
		{
			CopyDirectory(source, staged);
		}
	}

	public static void CopyDirectory(string from, string to)
	{
		Directory.CreateDirectory(to);
		foreach (string file in Directory.GetFiles(from))
		{
			File.Copy(file, Path.Combine(to, Path.GetFileName(file)), true);
		}
		foreach (string dir in Directory.GetDirectories(from))
		{
			CopyDirectory(dir, Path.Combine(to, Path.GetFileName(dir)));
		}
	}

	public static void Retry(string what, Action step)
	{
		for (int attempt = 1; ; attempt++)
		{
			try
			{
				step();
				return;
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				if (attempt >= RetryAttempts)
				{
					throw new IOException(what + " failed: " + ex.Message + ". Close the addon and any program using its folder, then try again.", ex);
				}
				Thread.Sleep(RetryDelayMs);
			}
		}
	}
}
