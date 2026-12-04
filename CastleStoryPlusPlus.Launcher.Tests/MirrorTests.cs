using NUnit.Framework;
using CastleStoryPlusPlus.Launcher.Core;

namespace CastleStoryPlusPlus.Launcher.Tests;

public class MirrorTests
{
	private const string GitHub = "https://github.com/" + GitHubReleaseSource.Repo + "/releases/download/";

	private static string Make(Sandbox box, string name, string text)
	{
		string path = box.Path_(name);
		Sandbox.Write(path, text);
		return path;
	}

	[Test]
	public void AReleaseFileHasACopyOnTheMirror()
	{
		Assert.That(MirrorRules.MirrorUrl(GitHub + "v0.3.0-rc2/CastleStoryPlusPlus-v0.3.0-windows.zip"),
			Is.EqualTo(MirrorRules.Base + "v0.3.0-rc2/CastleStoryPlusPlus-v0.3.0-windows.zip"));
	}

	[TestCase("https://example.com/v0.3.0/a.zip")]
	[TestCase("https://github.com/someone/else/releases/download/v0.3.0/a.zip")]
	[TestCase("https://github.com/" + GitHubReleaseSource.Repo + "/releases/download/v0.3.0/sub/a.zip")]
	[TestCase("https://github.com/" + GitHubReleaseSource.Repo + "/releases/download/v0.3.0/..zip")]
	[TestCase("https://github.com/" + GitHubReleaseSource.Repo + "/releases/download/v0.3.0/a.zip?x=1")]
	[TestCase("http://github.com/" + GitHubReleaseSource.Repo + "/releases/download/v0.3.0/a.zip")]
	public void OtherAddressesHaveNone(string url)
	{
		Assert.That(MirrorRules.MirrorUrl(url), Is.Null);
	}

	[Test]
	public void TheMirrorIsTriedFirst()
	{
		using var box = new Sandbox();
		string url = GitHub + "v0.3.0/a.zip";
		var fake = new FakeSource();
		fake.Files[MirrorRules.MirrorUrl(url)!] = Make(box, "mirror.zip", "from the mirror");
		fake.Files[url] = Make(box, "github.zip", "from github");
		string path = Path.Combine(box.Root, "out.zip");

		new MirroredReleaseSource(fake).DownloadAsync(url, path, null, CancellationToken.None).GetAwaiter().GetResult();

		Assert.That(File.ReadAllText(path), Is.EqualTo("from the mirror"));
		Assert.That(fake.Downloads, Is.EqualTo(new[] { MirrorRules.MirrorUrl(url) }));
	}

	[Test]
	public void GitHubIsUsedWhenTheMirrorFails()
	{
		using var box = new Sandbox();
		string url = GitHub + "v0.3.0/a.zip";
		var fake = new FakeSource();
		fake.Files[url] = Make(box, "github.zip", "from github");
		string path = Path.Combine(box.Root, "out.zip");

		new MirroredReleaseSource(fake).DownloadAsync(url, path, null, CancellationToken.None).GetAwaiter().GetResult();

		Assert.That(File.ReadAllText(path), Is.EqualTo("from github"));
		Assert.That(fake.Downloads, Is.EqualTo(new[] { MirrorRules.MirrorUrl(url), url }));
	}

	[Test]
	public void ACancelDoesNotFallBack()
	{
		var fake = new CancellingSource();
		Assert.ThrowsAsync<OperationCanceledException>(() =>
			new MirroredReleaseSource(fake).DownloadAsync(GitHub + "v0.3.0/a.zip", Path.GetTempFileName(), null, CancellationToken.None));
		Assert.That(fake.Calls, Is.EqualTo(1));
	}

	private sealed class CancellingSource : IReleaseSource
	{
		public int Calls;

		public Task<string> GetReleasesJsonAsync(CancellationToken cancel) => Task.FromResult("[]");

		public Task<string> GetTextAsync(string url, CancellationToken cancel) => Task.FromResult("");

		public Task DownloadAsync(string url, string path, IProgress<double>? progress, CancellationToken cancel)
		{
			Calls++;
			throw new OperationCanceledException();
		}
	}
}
