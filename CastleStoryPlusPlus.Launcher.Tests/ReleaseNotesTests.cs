using NUnit.Framework;
using CastleStoryPlusPlus.Launcher.Core;

namespace CastleStoryPlusPlus.Launcher.Tests;

public class ReleaseNotesTests
{
	private static List<AddonRelease> Releases()
	{
		const string json = "[" +
			"{\"tag_name\":\"v0.3.0\",\"draft\":false,\"prerelease\":false,\"body\":\"## Added\\r\\n* **Horde** sync\\r\\n* see [docs](http://x)\",\"assets\":[{\"name\":\"CastleStoryPlusPlus-v0.3.0-windows.zip\",\"browser_download_url\":\"https://e/a\"}]}," +
			"{\"tag_name\":\"v0.2.0\",\"draft\":false,\"prerelease\":false,\"body\":\"old\",\"assets\":[{\"name\":\"CastleStoryPlusPlus-v0.2.0-windows.zip\",\"browser_download_url\":\"https://e/b\"}]}," +
			"{\"tag_name\":\"v0.4.0\",\"draft\":false,\"prerelease\":true,\"body\":\"pre\",\"assets\":[{\"name\":\"CastleStoryPlusPlus-v0.4.0-windows.zip\",\"browser_download_url\":\"https://e/c\"}]}," +
			"{\"tag_name\":\"v0.11.0\",\"draft\":false,\"prerelease\":false,\"body\":\"upstream\",\"assets\":[{\"name\":\"CastleStoryPlus-v0.11.0-windows.zip\",\"browser_download_url\":\"https://e/d\"}]}]";
		return ReleaseParser.Parse(json);
	}

	[Test]
	public void OnlyNewerAddonReleasesAreListedNewestFirst()
	{
		Assert.That(ReleaseNotes.Newer(Releases(), "v0.2.0", Edition.Full, false).Select(r => r.Tag), Is.EqualTo(new[] { "v0.3.0" }));
		Assert.That(ReleaseNotes.Newer(Releases(), "v0.2.0", Edition.Full, true).Select(r => r.Tag), Is.EqualTo(new[] { "v0.4.0", "v0.3.0" }));
	}

	[Test]
	public void MarkdownBecomesReadableText()
	{
		string text = ReleaseNotes.Render(ReleaseNotes.Newer(Releases(), "v0.2.0", Edition.Full, false));
		Assert.That(text, Does.StartWith("v0.3.0"));
		Assert.That(text, Does.Contain("Added"));
		Assert.That(text, Does.Not.Contain("##"));
		Assert.That(text, Does.Contain("\u2022 Horde sync"));
		Assert.That(text, Does.Contain("see docs"));
		Assert.That(text, Does.Not.Contain("http://x"));
	}

	[Test]
	public void ReleaseWithoutBodySaysSo()
	{
		var release = new AddonRelease("v1.0.0", new Version(1, 0), false, false, "", new List<ReleaseAsset>());
		Assert.That(ReleaseNotes.Render(new[] { release }), Does.Contain("(no release notes)"));
	}

	[Test]
	public void FindTakesTheReleaseOfAnInstalledTag()
	{
		Assert.That(ReleaseNotes.Find(Releases(), "v0.2.0")!.Body, Is.EqualTo("old"));
		Assert.That(ReleaseNotes.Find(Releases(), "v9.9.9"), Is.Null);
	}
}

public class PreReleaseTagTests
{
	private static string Rc(string tag, string body) => "{\"tag_name\":\"" + tag + "\",\"draft\":false,\"prerelease\":true,\"body\":\"" + body + "\",\"assets\":[{\"name\":\"CastleStoryPlusPlus-" + tag + "-windows.zip\",\"browser_download_url\":\"https://e/" + tag + "\"}]}";

	// The order GitHub gives: newest first.
	private static List<AddonRelease> Releases() => ReleaseParser.Parse("[" + Rc("v0.3.0-rc6", "six") + "," + Rc("v0.3.0-rc5", "five") + "," + Rc("v0.3.0-rc4", "four") + "," + Rc("v0.2.0", "two") + "]");

	[TestCase("v0.3.0-rc6", "v0.3.0-rc5", 1)]
	[TestCase("v0.3.0-rc10", "v0.3.0-rc9", 1)]
	[TestCase("v0.3.0", "v0.3.0-rc6", 1)]
	[TestCase("v0.3.0-rc1", "v0.2.0", 1)]
	[TestCase("v0.3.0-rc5", "V0.3.0-RC5", 0)]
	[TestCase("v0.3.0", "0.3.0", 0)]
	public void TagsCompareWithTheirSuffix(string a, string b, int sign)
	{
		Assert.That(Math.Sign(TagVersion.Compare(a, b)), Is.EqualTo(sign));
		Assert.That(Math.Sign(TagVersion.Compare(b, a)), Is.EqualTo(-sign));
	}

	[Test]
	public void FindTakesTheExactPreRelease()
	{
		// Before: every rc parsed to 0.3.0 and the first one in the list (rc6) answered for all of them.
		Assert.That(ReleaseNotes.Find(Releases(), "v0.3.0-rc5")!.Body, Is.EqualTo("five"));
		Assert.That(ReleaseNotes.Find(Releases(), "v0.3.0-rc4")!.Body, Is.EqualTo("four"));
	}

	[Test]
	public void NewerCountsLaterPreReleasesOfTheSameNumbers()
	{
		Assert.That(ReleaseNotes.Newer(Releases(), "v0.3.0-rc4", Edition.Full, true).Select(r => r.Tag), Is.EqualTo(new[] { "v0.3.0-rc6", "v0.3.0-rc5" }));
		Assert.That(ReleaseNotes.Newer(Releases(), "v0.3.0-rc6", Edition.Full, true), Is.Empty);
	}

	[Test]
	public void NewerStopsAtTheChosenRelease()
	{
		Assert.That(ReleaseNotes.Newer(Releases(), "v0.2.0", Edition.Full, true, "v0.3.0-rc5").Select(r => r.Tag), Is.EqualTo(new[] { "v0.3.0-rc5", "v0.3.0-rc4" }));
	}

	[Test]
	public void InstallableListsEveryPackageNewestFirst()
	{
		List<AddonRelease> shuffled = Releases().OrderBy(r => r.Body).ToList();
		Assert.That(ReleaseSelector.Installable(shuffled, Edition.Full, true).Select(c => c.Release.Tag), Is.EqualTo(new[] { "v0.3.0-rc6", "v0.3.0-rc5", "v0.3.0-rc4", "v0.2.0" }));
		Assert.That(ReleaseSelector.Installable(shuffled, Edition.Full, false), Is.Empty);
		Assert.That(ReleaseSelector.PickAddon(shuffled, Edition.Full, true)!.Release.Tag, Is.EqualTo("v0.3.0-rc6"));
	}

	[Test]
	public void UpdateRulesSeeTheNextPreRelease()
	{
		Assert.That(UpdateRules.IsNewer("v0.3.0-rc10", "v0.3.0-rc9"), Is.True);
		Assert.That(UpdateRules.IsNewer("v0.3.0-rc5", "v0.3.0-rc6"), Is.False);
		Assert.That(UpdateRules.IsNewer("v0.3.0", null), Is.True);
		Assert.That(UpdateRules.IsNewer("latest", null), Is.False);
	}
}

public class LauncherPickTests
{
	[Test]
	public void TheLauncherOfTheLatestPreReleaseIsTakenWhateverTheOrder()
	{
		string Rel(string tag) => "{\"tag_name\":\"" + tag + "\",\"prerelease\":true,\"assets\":[{\"name\":\"CastleStoryPlusPlusLauncher.exe\",\"browser_download_url\":\"https://e/" + tag + "\"}]}";
		List<AddonRelease> releases = ReleaseParser.Parse("[" + Rel("v0.3.0-rc1") + "," + Rel("v0.3.0-rc7") + "," + Rel("v0.3.0-rc6") + "]");
		Assert.That(ReleaseSelector.PickLauncher(releases, true)!.Value.Release.Tag, Is.EqualTo("v0.3.0-rc7"));
	}
}
