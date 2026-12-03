using System.Security.Cryptography;
using System.Text;

namespace CastleStoryPlusPlus.Launcher.Core;

// game-files.sha256 (sha256sum format, paths relative to "Castle Story_Data", '/' separators): the hashes of a clean Steam
// install the addon was made for. The same check as CastleStoryPlus.Port's GameFiles.Verify, so what the launcher
// accepts is what the addon's first start accepts.
public sealed class GameManifest
{
	public const string OriginalsFolder = "Managed.orig/";

	public sealed record Entry(string Hash, string Path);

	public List<Entry> Entries { get; } = new List<Entry>();

	public static GameManifest Parse(string text)
	{
		var manifest = new GameManifest();
		foreach (string raw in text.Split('\n'))
		{
			string line = raw.TrimEnd('\r');
			if (line.Length > 66)
			{
				manifest.Entries.Add(new Entry(line.Substring(0, 64).ToLowerInvariant(), line.Substring(66)));
			}
		}
		return manifest;
	}

	private static string Full(string dataDir, string relative)
	{
		return Path.Combine(dataDir, relative.Replace('/', Path.DirectorySeparatorChar));
	}

	// "missing <file>" / "changed <file>" for each file that does not match; empty when the install is the one the
	// manifest is for. A file of Managed/ that a mod changed is fine when its original is kept in Managed.orig/.
	public List<string> Verify(string dataDir, IProgress<double>? progress, CancellationToken cancel)
	{
		var problems = new List<string>();
		for (int i = 0; i < Entries.Count; i++)
		{
			cancel.ThrowIfCancellationRequested();
			progress?.Report((double)i / Math.Max(1, Entries.Count));
			Entry entry = Entries[i];
			string path = Full(dataDir, entry.Path);
			bool exists = File.Exists(path);
			if (exists && string.Equals(FileHash.Sha256(path), entry.Hash, StringComparison.Ordinal))
			{
				continue;
			}
			if (entry.Path.StartsWith("Managed/", StringComparison.Ordinal))
			{
				string original = Full(dataDir, OriginalsFolder + entry.Path.Substring("Managed/".Length));
				if (File.Exists(original) && string.Equals(FileHash.Sha256(original), entry.Hash, StringComparison.Ordinal))
				{
					continue;
				}
			}
			problems.Add((exists ? "changed " : "missing ") + entry.Path);
		}
		progress?.Report(1);
		return problems;
	}

	// A cheap fingerprint of the listed files as they lie on disk (names, sizes, modified times). Equal to the one saved
	// after a full check, the game has not been touched since, and the hashes need not be computed again.
	public string Stamp(string dataDir)
	{
		var text = new StringBuilder();
		foreach (Entry entry in Entries)
		{
			var file = new FileInfo(Full(dataDir, entry.Path));
			text.Append(entry.Hash).Append('|').Append(entry.Path).Append('|');
			text.Append(file.Exists ? file.Length + ":" + file.LastWriteTimeUtc.Ticks : "-").Append('\n');
		}
		return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString()))).ToLowerInvariant();
	}
}

public sealed class IncompatibleGameException : Exception
{
	public IncompatibleGameException(List<string> problems)
		: base(problems.Count + " game files are not the version this release is made for: " + string.Join(", ", problems.Take(5)))
	{
		Problems = problems;
	}

	public List<string> Problems { get; }
}
