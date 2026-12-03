namespace CastleStoryPlusPlus.Launcher.Core;

// What the addon's first start made from the game (Content\ and the converted files in CastleStoryPlus_Data) is kept when
// an update did not change what it is made from.
public sealed record InstallRecord(string Version, string Fingerprint, string ManifestHash);

public sealed record KeepDecision(bool Keep, string Reason);

public static class KeepContentRules
{
	// old: what the installed addon was put there from (null: installed by the old script, or not at all).
	// newFingerprint / newManifestHash: the package about to be installed. contentManifestHash: the game manifest the
	// Content was converted for (first line of installed.sha256).
	public static KeepDecision Decide(InstallRecord? old, string newFingerprint, string newManifestHash, string? contentManifestHash, bool contentComplete)
	{
		if (old == null)
		{
			return new KeepDecision(false, "no record of the installed package (the content is made again once)");
		}
		if (!contentComplete)
		{
			return new KeepDecision(false, "the converted content is missing or incomplete");
		}
		if (!string.Equals(contentManifestHash, newManifestHash, StringComparison.OrdinalIgnoreCase))
		{
			return new KeepDecision(false, "the content was made for another game manifest");
		}
		if (!string.Equals(old.Fingerprint, newFingerprint, StringComparison.OrdinalIgnoreCase))
		{
			return new KeepDecision(false, "the player or the converter changed in this release");
		}
		return new KeepDecision(true, "the player, the converter and the game manifest are unchanged");
	}
}

public static class ContentFiles
{
	public const string InstalledName = "installed.sha256";

	// "manifest <hash>" then "<sha256> <size> <file>" per content file (CastleStoryPlus.Port's Installer.WriteInstalled).
	public static string? ManifestHash(string contentDir)
	{
		string list = Path.Combine(contentDir, InstalledName);
		if (!File.Exists(list))
		{
			return null;
		}
		foreach (string line in File.ReadLines(list))
		{
			if (line.StartsWith("manifest ", StringComparison.Ordinal))
			{
				return line.Substring("manifest ".Length).Trim();
			}
		}
		return null;
	}

	// Every listed file is there at its size: the same check as the addon's start (Installer.IsInstalled).
	public static bool IsComplete(string contentDir)
	{
		string list = Path.Combine(contentDir, InstalledName);
		if (!File.Exists(list))
		{
			return false;
		}
		foreach (string line in File.ReadLines(list))
		{
			string[] parts = line.Split(new[] { ' ' }, 3);
			if (parts.Length < 3 || parts[0] == "manifest")
			{
				continue;
			}
			var file = new FileInfo(Path.Combine(contentDir, parts[2]));
			if (!file.Exists || file.Length.ToString() != parts[1])
			{
				return false;
			}
		}
		return true;
	}
}
