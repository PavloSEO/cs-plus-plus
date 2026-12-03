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
