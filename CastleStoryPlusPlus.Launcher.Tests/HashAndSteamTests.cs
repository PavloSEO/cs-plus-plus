using NUnit.Framework;
using CastleStoryPlusPlus.Launcher.Core;

namespace CastleStoryPlusPlus.Launcher.Tests;

public class HashAndSteamTests
{
	private static readonly string A = new string('a', 64);
	private static readonly string B = new string('B', 64);

	[Test]
	public void SumsAreReadInBothSha256sumFormats()
	{
		string text = A + "  CastleStoryPlusPlus-v0.3.0-windows.zip\n" + B + " *CastleStoryPlusPlusLauncher.exe\r\n# comment\n\nnot a line\n" + A + "  dist/other.txt\n";
		Sha256Sums sums = Sha256Sums.Parse(text);
		Assert.That(sums.Find("CastleStoryPlusPlus-v0.3.0-windows.zip"), Is.EqualTo(A));
		Assert.That(sums.Find("CastleStoryPlusPlusLauncher.exe"), Is.EqualTo(B.ToLowerInvariant()));
		Assert.That(sums.Find("other.txt"), Is.EqualTo(A), "a path before the name is dropped");
		Assert.That(sums.Find("missing.zip"), Is.Null);
		Assert.That(sums.Count, Is.EqualTo(3));
	}

	[Test]
	public void ShortHashesAreNotSums()
	{
		Assert.That(Sha256Sums.Parse("abc123  file.zip\n").Count, Is.EqualTo(0));
	}

	private const string NewVdf = "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"C:\\\\Program Files (x86)\\\\Steam\"\n\t\t\"label\"\t\t\"\"\n\t\t\"apps\"\n\t\t{\n\t\t\t\"228980\"\t\t\"123\"\n\t\t}\n\t}\n\t\"1\"\n\t{\n\t\t\"path\"\t\t\"D:\\\\SteamLibrary\"\n\t}\n}\n";

	private const string OldVdf = "\"LibraryFolders\"\n{\n\t\"TimeNextStatsReport\"\t\t\"1234\"\n\t\"ContentStatsID\"\t\t\"-5\"\n\t\"1\"\t\t\"E:\\\\Games\\\\Steam\"\n}\n";

	[Test]
	public void LibrariesAreReadFromTheNewVdf()
	{
		Assert.That(SteamLocator.ParseLibraryFolders(NewVdf), Is.EqualTo(new[] { @"C:\Program Files (x86)\Steam", @"D:\SteamLibrary" }));
	}

	[Test]
	public void LibrariesAreReadFromTheOldVdf()
	{
		Assert.That(SteamLocator.ParseLibraryFolders(OldVdf), Is.EqualTo(new[] { @"E:\Games\Steam" }));
	}

	[Test]
	public void CandidatesStartWithSteamThenItsLibrariesThenTheUsualFolders()
	{
		List<string> candidates = SteamLocator.CandidateGameDirs("c:/program files (x86)/steam", NewVdf);
		Assert.That(candidates[0], Is.EqualTo(@"c:\program files (x86)\steam\steamapps\common\Castle Story"));
		Assert.That(candidates, Does.Contain(@"D:\SteamLibrary\steamapps\common\Castle Story"));
		Assert.That(candidates, Does.Contain(@"C:\Program Files\Steam\steamapps\common\Castle Story"));
		Assert.That(candidates.Count, Is.EqualTo(candidates.Distinct(StringComparer.OrdinalIgnoreCase).Count()), "no folder twice");
	}

	[Test]
	public void TheGameIsFoundOnAnotherLibraryDrive()
	{
		string? found = SteamLocator.FindGame("C:/Program Files (x86)/Steam", path => path.EndsWith("libraryfolders.vdf") ? NewVdf : null, dir => dir == @"D:\SteamLibrary\steamapps\common\Castle Story");
		Assert.That(found, Is.EqualTo(@"D:\SteamLibrary\steamapps\common\Castle Story"));
	}

	[Test]
	public void NoSteamStillTriesTheUsualFolders()
	{
		string? found = SteamLocator.FindGame(null, _ => null, dir => dir == @"C:\Program Files (x86)\Steam\steamapps\common\Castle Story");
		Assert.That(found, Is.Not.Null);
		Assert.That(SteamLocator.FindGame(null, _ => null, _ => false), Is.Null);
	}
}
