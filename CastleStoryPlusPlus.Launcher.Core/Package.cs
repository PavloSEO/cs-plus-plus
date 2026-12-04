using System.Security.Cryptography;
using System.Text;

namespace CastleStoryPlusPlus.Launcher.Core;

// The layout of a release zip: <anything>/CastleStoryPlusPlus-Unity6/ (the port: player, Installer, BepInEx, the mod).
// Zips made before the rename to Castle Story++ have SpiderHeadAddon-Unity6 in it (LegacyNames.PortDir): still read.
public static class PackageLayout
{
	public const string PortDir = "CastleStoryPlusPlus-Unity6";
	public const string PortExe = "CastleStoryPlus.exe";
	// The same as @"BepInEx\plugins\CastleStoryPlus" on Windows; Path.Combine so the tests also run elsewhere.
	public static readonly string PluginDir = Path.Combine("BepInEx", "plugins", "CastleStoryPlus");
	public static readonly string ShippedManifest = Path.Combine("Installer", "game-files.sha256");
	public const string RecordName = "launcher-install.json";

	// Top-level entries of an installed port that are not part of the package (made by running it or by an install).
	private static readonly string[] Volatile = { "BepInEx", "Content", "install.log", "restarted.pid", "game-folder.txt", RecordName };

	public static string? FindPort(string extracted)
	{
		foreach (string name in new[] { PortDir, LegacyNames.PortDir })
		{
			string direct = Path.Combine(extracted, name);
			if (File.Exists(Path.Combine(direct, PortExe)))
			{
				return direct;
			}
		}
		foreach (string dir in Directory.GetDirectories(extracted))
		{
			foreach (string name in new[] { PortDir, LegacyNames.PortDir })
			{
				string inner = Path.Combine(dir, name);
				if (File.Exists(Path.Combine(inner, PortExe)))
				{
					return inner;
				}
			}
		}
		return null;
	}

	// What the package is made of apart from the mod and BepInEx: the player, its first-start installer (the converter and
	// the game manifest). Equal fingerprints mean the converted files an earlier install made are still right.
	public static string Fingerprint(string portDir, CancellationToken cancel = default)
	{
		string root = Path.GetFullPath(portDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
		var files = Directory.GetFiles(root, "*", SearchOption.AllDirectories)
			.Select(f => f.Substring(root.Length).Replace(Path.DirectorySeparatorChar, '/'))
			.Where(f => !Volatile.Any(v => f.Equals(v, StringComparison.OrdinalIgnoreCase) || f.StartsWith(v + "/", StringComparison.OrdinalIgnoreCase)))
			.OrderBy(f => f, StringComparer.Ordinal)
			.ToList();
		var text = new StringBuilder();
		foreach (string file in files)
		{
			cancel.ThrowIfCancellationRequested();
			text.Append(file).Append('|').Append(FileHash.Sha256(Path.Combine(root, file.Replace('/', Path.DirectorySeparatorChar)))).Append('\n');
		}
		return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString()))).ToLowerInvariant();
	}

	public static string? InstalledVersion(string target)
	{
		string file = Path.Combine(target, PluginDir, "version.txt");
		return File.Exists(file) ? File.ReadAllText(file).Trim() : null;
	}

	public static Edition InstalledEdition(string target)
	{
		string file = Path.Combine(target, PluginDir, "edition.txt");
		return File.Exists(file) && File.ReadAllText(file).Trim().Equals("Essentials", StringComparison.OrdinalIgnoreCase) ? Edition.Essentials : Edition.Full;
	}
}
