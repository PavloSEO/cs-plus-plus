using System.Security.Cryptography;
using System.Text;

namespace SpiderHead.Launcher.Core;

// The layout of a release zip: <anything>/SpiderHeadAddon-Unity6/ (the port: player, Installer, BepInEx, the mod).
public static class PackageLayout
{
	public const string PortDir = "SpiderHeadAddon-Unity6";
	public const string PortExe = "CastleStoryPlus.exe";
	public const string PluginDir = @"BepInEx\plugins\CastleStoryPlus";
	public const string ShippedManifest = @"Installer\game-files.sha256";
	public const string RecordName = "launcher-install.json";

	// Top-level entries of an installed port that are not part of the package (made by running it or by an install).
	private static readonly string[] Volatile = { "BepInEx", "Content", "install.log", "restarted.pid", "game-folder.txt", RecordName };

	public static string? FindPort(string extracted)
	{
		string direct = Path.Combine(extracted, PortDir);
		if (File.Exists(Path.Combine(direct, PortExe)))
		{
			return direct;
		}
		foreach (string dir in Directory.GetDirectories(extracted))
		{
			string inner = Path.Combine(dir, PortDir);
			if (File.Exists(Path.Combine(inner, PortExe)))
			{
				return inner;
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
