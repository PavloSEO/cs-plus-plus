using NUnit.Framework;
using CastleStoryPlusPlus.Launcher.Core;

namespace CastleStoryPlusPlus.Launcher.Tests;

public class ChannelTests
{
	[TestCase("0.3.0-rc1", true)]
	[TestCase("0.3.0-rc1+4f2a9c", true)]
	[TestCase("0.3.0", false)]
	[TestCase("0.3.0+4f2a9c", false)]
	[TestCase("", false)]
	[TestCase(null, false)]
	public void OnlyASuffixBeforeTheBuildMakesAPreRelease(string? version, bool expected)
	{
		Assert.That(ReleaseChannel.IsPreReleaseVersion(version), Is.EqualTo(expected));
	}

	[Test]
	public void APreReleaseLauncherTakesPreReleasesByDefault()
	{
		Assert.That(ReleaseChannel.IncludePrerelease("0.3.0-rc1+abc", false, false), Is.True);
		Assert.That(ReleaseChannel.IncludePrerelease("0.3.0", false, false), Is.False);
	}

	[Test]
	public void TheSavedChoiceAndTheFlagStillTurnItOnForAStableLauncher()
	{
		Assert.That(ReleaseChannel.IncludePrerelease("0.3.0", true, false), Is.True);
		Assert.That(ReleaseChannel.IncludePrerelease("0.3.0", false, true), Is.True);
	}

	[Test]
	public void ADefaultPreReleaseLauncherPicksTheNewerPreReleaseOverTheOldStable()
	{
		var releases = new List<AddonRelease>();
		AddonRelease Make(string tag, bool pre) => new AddonRelease(tag, TagVersion.Parse(tag)!, false, pre, "",
			new List<ReleaseAsset> { new ReleaseAsset("CastleStoryPlusPlus-" + tag + "-windows.zip", "https://e/" + tag, 1) });
		releases.Add(Make("v0.2.0", false));
		releases.Add(Make("v0.3.0-rc1", true));
		bool include = ReleaseChannel.IncludePrerelease("0.3.0-rc1", false, false);
		Assert.That(ReleaseSelector.PickAddon(releases, Edition.Full, include)!.Release.Tag, Is.EqualTo("v0.3.0-rc1"));
		Assert.That(ReleaseSelector.PickAddon(releases, Edition.Full, false)!.Release.Tag, Is.EqualTo("v0.2.0"));
	}
}
