using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace CastleStoryPlusPlus.Launcher.Core;

public static class FileHash
{
	public static string Sha256(string path)
	{
		using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 20);
		return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
	}

	public static string Sha256(byte[] bytes)
	{
		return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
	}
}

// A SHA256SUMS file (sha256sum format): "<64 hex>  <name>" or "<64 hex> *<name>", a path before the name is ignored.
public sealed class Sha256Sums
{
	private static readonly Regex Line = new Regex(@"^(?<hash>[0-9A-Fa-f]{64})[ \t]+\*?(?<name>.+?)\s*$", RegexOptions.CultureInvariant);

	private readonly Dictionary<string, string> _hashes = new Dictionary<string, string>(StringComparer.Ordinal);

	public static Sha256Sums Parse(string text)
	{
		var sums = new Sha256Sums();
		foreach (string raw in text.Split('\n'))
		{
			Match match = Line.Match(raw.TrimEnd('\r'));
			if (!match.Success)
			{
				continue;
			}
			string name = match.Groups["name"].Value.Replace('\\', '/');
			name = name.Substring(name.LastIndexOf('/') + 1);
			sums._hashes[name] = match.Groups["hash"].Value.ToLowerInvariant();
		}
		return sums;
	}

	public int Count => _hashes.Count;

	public string? Find(string name)
	{
		return _hashes.TryGetValue(name, out string? hash) ? hash : null;
	}
}

public sealed class HashMismatchException : Exception
{
	public HashMismatchException(string message) : base(message)
	{
	}
}
