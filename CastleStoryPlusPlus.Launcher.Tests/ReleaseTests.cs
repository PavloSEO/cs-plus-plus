using NUnit.Framework;
using CastleStoryPlusPlus.Launcher.Core;

namespace CastleStoryPlusPlus.Launcher.Tests;

public class ReleaseTests
{
	private static string Release(string tag, bool draft, bool prerelease, params string[] assets)
	{
		string list = string.Join(",", assets.Select(a => "{\"name\":\"" + a + "\",\"browser_download_url\":\"https://example.com/" + tag + "/" + a + "\",\"size\":10}"));
		return "{\"tag_name\":\"" + tag + "\",\"draft\":" + (draft ? "true" : "false") + ",\"prerelease\":" + (prerelease ? "true" : "false") + ",\"html_url\":\"https://example.com/" + tag + "\",\"assets\":[" + list + "]}";
	}

	private static List<AddonRelease> Releases(params string[] releases)
	{
		return ReleaseParser.Parse("[" + string.Join(",", releases) + "]");
	}

	[TestCase("v0.3.0", "0.3.0")]
	[TestCase("0.10.1", "0.10.1")]
	[TestCase("v1.0.0-rc1", "1.0.0")]
	[TestCase("v2", "2.0")]
	public void TagVersionParses(string tag, string expected)
	{
		Assert.That(TagVersion.Parse(tag)!.ToString(), Is.EqualTo(new Version(expected).ToString()));
	}

	[TestCase("latest")]
	[TestCase("")]
	[TestCase(null)]
	public void TagVersionRejectsWhatIsNoVersion(string? tag)
	{
		Assert.That(TagVersion.Parse(tag), Is.Null);
	}

	[Test]
	public void PicksTheNewestByVersionNotByPosition()
	{
		List<AddonRelease> releases = Releases(
			Release("v0.9.0", false, false, "CastleStoryPlusPlus-v0.9.0-windows.zip"),
			Release("v0.10.0", false, false, "CastleStoryPlusPlus-v0.10.0-windows.zip"),
			Release("v0.2.0", false, false, "CastleStoryPlusPlus-v0.2.0-windows.zip"));
		Assert.That(ReleaseSelector.PickAddon(releases, Edition.Full, false)!.Release.Tag, Is.EqualTo("v0.10.0"));
	}

	[Test]
	public void UpstreamTagsWithoutOurPackageAreIgnored()
	{
		// The fork shares tags with Castle Story Plus: v0.11.0 there is not an addon release.
		List<AddonRelease> releases = Releases(
			Release("v0.11.0", false, false, "CastleStoryPlus-v0.11.0-windows.zip", "CastleStoryPlus-v0.11.0-linux.zip"),
			Release("v0.2.0", false, false, "CastleStoryPlusPlus-v0.2.0-windows.zip"));
		Candidate? pick = ReleaseSelector.PickAddon(releases, Edition.Full, false);
		Assert.That(pick!.Release.Tag, Is.EqualTo("v0.2.0"));
		Assert.That(pick.Package.Name, Is.EqualTo("CastleStoryPlusPlus-v0.2.0-windows.zip"));
	}

	[Test]
	public void DraftsAndPreReleasesAreSkippedUnlessAsked()
	{
		List<AddonRelease> releases = Releases(
			Release("v0.4.0", true, false, "CastleStoryPlusPlus-v0.4.0-windows.zip"),
			Release("v0.3.0-rc1", false, true, "CastleStoryPlusPlus-v0.3.0-windows.zip"),
			Release("v0.2.0", false, false, "CastleStoryPlusPlus-v0.2.0-windows.zip"));
		Assert.That(ReleaseSelector.PickAddon(releases, Edition.Full, false)!.Release.Tag, Is.EqualTo("v0.2.0"));
		Assert.That(ReleaseSelector.PickAddon(releases, Edition.Full, true)!.Release.Tag, Is.EqualTo("v0.3.0-rc1"));
	}

	[Test]
	public void ThePreReleaseWithTheSameVersionLosesToTheRelease()
	{
		List<AddonRelease> releases = Releases(
			Release("v0.3.0-rc1", false, true, "CastleStoryPlusPlus-v0.3.0-windows.zip"),
			Release("v0.3.0", false, false, "CastleStoryPlusPlus-v0.3.0-windows.zip"));
		Assert.That(ReleaseSelector.PickAddon(releases, Edition.Full, true)!.Release.Prerelease, Is.False);
	}

	[Test]
	public void TheReleaseIsNotLostToItsPreReleaseWhateverTheOrder()
	{
		List<AddonRelease> releases = Releases(
			Release("v0.3.0", false, false, "CastleStoryPlusPlus-v0.3.0-windows.zip"),
			Release("v0.3.0-rc1", false, true, "CastleStoryPlusPlus-v0.3.0-windows.zip"));
		Assert.That(ReleaseSelector.PickAddon(releases, Edition.Full, true)!.Release.Tag, Is.EqualTo("v0.3.0"));
	}

	[Test]
	public void EditionsTakeTheirOwnPackage()
	{
		List<AddonRelease> releases = Releases(Release("v0.3.0", false, false, "CastleStoryPlusPlus-Essentials-v0.3.0-windows.zip", "CastleStoryPlusPlus-v0.3.0-windows.zip"));
		Assert.That(ReleaseSelector.PickAddon(releases, Edition.Full, false)!.Package.Name, Is.EqualTo("CastleStoryPlusPlus-v0.3.0-windows.zip"));
		Assert.That(ReleaseSelector.PickAddon(releases, Edition.Essentials, false)!.Package.Name, Is.EqualTo("CastleStoryPlusPlus-Essentials-v0.3.0-windows.zip"));
	}

	[Test]
	public void APackageOfAnotherVersionThanItsTagIsNotOffered()
	{
		List<AddonRelease> releases = Releases(Release("v0.3.0", false, false, "CastleStoryPlusPlus-v0.1.0-windows.zip", "CastleStoryPlusPlus-v0.3.0-linux.zip"));
		Assert.That(ReleaseSelector.PickAddon(releases, Edition.Full, false), Is.Null);
	}

	[Test]
	public void TheSumsAndTheManifestComeWithTheCandidate()
	{
		List<AddonRelease> releases = Releases(Release("v0.3.0", false, false, "CastleStoryPlusPlus-v0.3.0-windows.zip", "SHA256SUMS", "game-files-windows.sha256", "CastleStoryPlusPlusLauncher.exe"));
		Candidate pick = ReleaseSelector.PickAddon(releases, Edition.Full, false)!;
		Assert.That(pick.Sums!.Name, Is.EqualTo("SHA256SUMS"));
		Assert.That(pick.Manifest!.Name, Is.EqualTo("game-files-windows.sha256"));
		Assert.That(ReleaseSelector.PickLauncher(releases, false)!.Value.Asset.Name, Is.EqualTo("CastleStoryPlusPlusLauncher.exe"));
	}

	[Test]
	public void ReleasesWithoutAVersionTagAreDropped()
	{
		Assert.That(Releases(Release("nightly", false, false, "CastleStoryPlusPlus-vnightly-windows.zip")), Is.Empty);
	}

	[Test]
	public void ParserRefusesWhatIsNotAList()
	{
		Assert.Throws<InvalidDataException>(() => ReleaseParser.Parse("{\"message\":\"Not Found\"}"));
	}

	[TestCase("v0.3.0", "v0.2.0", true)]
	[TestCase("v0.10.0", "v0.9.0", true)]
	[TestCase("v0.2.0", "v0.2.0", false)]
	[TestCase("v0.2.0", "v0.3.0", false)]
	[TestCase("v0.2.0", null, true)]
	[TestCase("latest", "v0.2.0", false)]
	[TestCase("v0.3.0", "v0.3.0-rc1", true)]
	[TestCase("v0.3.0-rc2", "v0.3.0-rc1", true)]
	[TestCase("v0.3.0-rc1", "v0.3.0-rc1", false)]
	[TestCase("v0.3.0-rc1", "v0.3.0-rc2", false)]
	[TestCase("v0.3.0-rc1", "v0.3.0", false)]
	[TestCase("v0.3.1-rc1", "v0.3.0", true)]
	public void IsNewer(string latest, string? installed, bool expected)
	{
		Assert.That(UpdateRules.IsNewer(latest, installed), Is.EqualTo(expected));
	}

	[Test]
	public void TheLauncherIsReplacedOnlyByANewerDifferentFile()
	{
		var v1 = new Version(0, 3, 0);
		var v2 = new Version(0, 3, 1);
		Assert.That(UpdateRules.LauncherNeedsUpdate(v2, v1, "aa", "bb"), Is.True);
		Assert.That(UpdateRules.LauncherNeedsUpdate(v2, v1, "aa", "AA"), Is.False, "the same file in a newer release");
		Assert.That(UpdateRules.LauncherNeedsUpdate(v1, v1, "aa", "bb"), Is.True, "the next pre-release: same numbers, another file");
		Assert.That(UpdateRules.LauncherNeedsUpdate(v1, v1, "aa", "AA"), Is.False, "the same file");
		Assert.That(UpdateRules.LauncherNeedsUpdate(v1, v1, "aa", null), Is.False, "same numbers, no hash: kept");
		Assert.That(UpdateRules.LauncherNeedsUpdate(v1, v2, "aa", "bb"), Is.False, "older");
		Assert.That(UpdateRules.LauncherNeedsUpdate(v2, v1, "aa", null), Is.True, "no hash listed: the version decides");
	}
}
