using System.Text.RegularExpressions;

namespace CastleStoryPlusPlus.Launcher.Core;

// Finds the Steam copy of Castle Story the way installer/install.ps1 does: Steam's own folder, the libraries in
// steamapps/libraryfolders.vdf, then the two usual Steam folders.
public static class SteamLocator
{
	public const string ExeName = "Castle Story.exe";
	public const string DataName = "Castle Story_Data";

	private static readonly Regex NewPath = new Regex(@"^\s*""path""\s*""(?<p>.*)""", RegexOptions.Multiline | RegexOptions.CultureInvariant);

	// Before 2021 the libraries were numbered: "1" "D:\\Games\\Steam".
	private static readonly Regex OldPath = new Regex(@"^\s*""\d+""\s*""(?<p>[^""]*[\\/][^""]*)""", RegexOptions.Multiline | RegexOptions.CultureInvariant);

	public static List<string> ParseLibraryFolders(string vdf)
	{
		var libraries = new List<string>();
		foreach (Match match in NewPath.Matches(vdf))
		{
			libraries.Add(match.Groups["p"].Value.Replace(@"\\", @"\"));
		}
		if (libraries.Count == 0)
		{
			foreach (Match match in OldPath.Matches(vdf))
			{
				libraries.Add(match.Groups["p"].Value.Replace(@"\\", @"\"));
			}
		}
		return libraries;
	}

	// Every place the game may be, in the order they are tried.
	public static List<string> CandidateGameDirs(string? steamPath, string? libraryFoldersVdf)
	{
		var libraries = new List<string>();
		if (!string.IsNullOrWhiteSpace(steamPath))
		{
			libraries.Add(steamPath.Replace('/', '\\'));
			if (libraryFoldersVdf != null)
			{
				libraries.AddRange(ParseLibraryFolders(libraryFoldersVdf));
			}
		}
		libraries.Add(@"C:\Program Files (x86)\Steam");
		libraries.Add(@"C:\Program Files\Steam");
		return libraries.Select(l => l.TrimEnd('\\') + @"\steamapps\common\Castle Story").Distinct(StringComparer.OrdinalIgnoreCase).ToList();
	}

	public static string? FindGame(string? steamPath, Func<string, string?> readText, Func<string, bool> isGameDir)
	{
		string? vdf = string.IsNullOrWhiteSpace(steamPath) ? null : readText(steamPath.Replace('/', '\\').TrimEnd('\\') + @"\steamapps\libraryfolders.vdf");
		return CandidateGameDirs(steamPath, vdf).FirstOrDefault(isGameDir);
	}

	public static bool IsGameDir(string? dir)
	{
		return !string.IsNullOrWhiteSpace(dir) && File.Exists(Path.Combine(dir, ExeName)) && Directory.Exists(Path.Combine(dir, DataName));
	}
}
