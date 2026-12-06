using NUnit.Framework;
using CastleStoryPlusPlus.Launcher.Core;

namespace CastleStoryPlusPlus.Launcher.Tests;

// The download source the player chooses: Auto, the mirror only, GitHub only.
public class UpdateSourceTests
{
	private const string GitHub = "https://github.com/" + GitHubReleaseSource.Repo + "/releases/download/v0.3.0/";
	private const string ZipName = "CastleStoryPlusPlus-v0.3.0-windows.zip";
	private const string ZipUrl = GitHub + ZipName;
	private const string SumsUrl = GitHub + "SHA256SUMS";

	private static string Releases(string zipUrl = ZipUrl)
	{
		return "[{\"tag_name\":\"v0.3.0\",\"draft\":false,\"prerelease\":false,\"assets\":["
			+ "{\"name\":\"" + ZipName + "\",\"browser_download_url\":\"" + zipUrl + "\",\"size\":1},"
			+ "{\"name\":\"SHA256SUMS\",\"browser_download_url\":\"" + SumsUrl + "\",\"size\":1}]}]";
	}

	private static string Make(Sandbox box, string name, string text)
	{
		string path = box.Path_(name);
		Sandbox.Write(path, text);
		return path;
	}

	[TestCase(null, UpdateSource.Auto)]
	[TestCase("", UpdateSource.Auto)]
	[TestCase("Auto", UpdateSource.Auto)]
	[TestCase("Mirror", UpdateSource.Mirror)]
	[TestCase("mirror", UpdateSource.Mirror)]
	[TestCase("GitHub", UpdateSource.GitHub)]
	[TestCase("Torrent", UpdateSource.Auto)]
	[TestCase("7", UpdateSource.Auto)]
	public void TheSavedNameIsRead(string? saved, UpdateSource expected)
	{
		Assert.That(UpdateSources.Parse(saved), Is.EqualTo(expected));
	}

	[Test]
	public void TheChoiceIsKeptInTheSettings()
	{
		using var box = new Sandbox();
		string file = box.Path_("state.json");
		new LauncherState { Source = UpdateSource.Mirror.ToString() }.Save(file);
		Assert.That(UpdateSources.Parse(LauncherState.Load(file).Source), Is.EqualTo(UpdateSource.Mirror));
		Assert.That(UpdateSources.Parse(new LauncherState().Source), Is.EqualTo(UpdateSource.Auto));
	}

	[Test]
	public void GitHubOnlyNeverAsksTheMirror()
	{
		using var box = new Sandbox();
		var fake = new FakeSource();
		fake.Files[MirrorRules.MirrorUrl(ZipUrl)!] = Make(box, "mirror.zip", "from the mirror");
		fake.Files[ZipUrl] = Make(box, "github.zip", "from github");
		string path = box.Path_("out.zip");
		var source = new MirroredReleaseSource(fake, UpdateSource.GitHub);

		source.DownloadAsync(ZipUrl, path, null, CancellationToken.None).GetAwaiter().GetResult();

		Assert.That(File.ReadAllText(path), Is.EqualTo("from github"));
		Assert.That(fake.Downloads, Is.EqualTo(new[] { ZipUrl }));
		Assert.That(source.DownloadingFrom, Is.EqualTo("GitHub"));
	}

	[Test]
	public void MirrorOnlyDoesNotFallBackToGitHub()
	{
		using var box = new Sandbox();
		var fake = new FakeSource();
		fake.Files[ZipUrl] = Make(box, "github.zip", "from github");
		var source = new MirroredReleaseSource(fake, UpdateSource.Mirror);

		var ex = Assert.ThrowsAsync<IOException>(() => source.DownloadAsync(ZipUrl, box.Path_("out.zip"), null, CancellationToken.None));

		Assert.That(ex!.Message, Does.Contain("the mirror failed"));
		Assert.That(fake.Downloads, Is.EqualTo(new[] { MirrorRules.MirrorUrl(ZipUrl) }));
	}

	[Test]
	public void MirrorOnlyRefusesAFileTheMirrorCannotHave()
	{
		var source = new MirroredReleaseSource(new FakeSource(), UpdateSource.Mirror);
		Assert.ThrowsAsync<IOException>(() => source.DownloadAsync("https://example.com/a.zip", Path.GetTempFileName(), null, CancellationToken.None));
	}

	[Test]
	public async Task MirrorOnlyStillChecksAgainstGitHubsSums()
	{
		var fake = new FakeSource { ReleasesJson = Releases() };
		fake.Texts[SumsUrl] = "github's sums";
		fake.Texts[MirrorRules.MirrorUrl(SumsUrl)!] = "the mirror's sums";
		var source = new MirroredReleaseSource(fake, UpdateSource.Mirror);

		await source.GetReleasesJsonAsync(CancellationToken.None);
		string sums = await source.GetTextAsync(SumsUrl, CancellationToken.None);

		Assert.That(sums, Is.EqualTo("github's sums"));
		Assert.That(source.SumsFromMirror, Is.False);
		Assert.That(source.Notice, Is.Null);
	}

	[Test]
	public async Task MirrorOnlyUsesTheMirrorsCopiesWhenGitHubIsOutOfReach()
	{
		var fake = new FakeSource { GitHubDown = true };
		fake.Texts[MirrorRules.ReleasesUrl] = Releases();
		fake.Texts[MirrorRules.MirrorUrl(SumsUrl)!] = "the mirror's sums";
		var source = new MirroredReleaseSource(fake, UpdateSource.Mirror);

		string list = await source.GetReleasesJsonAsync(CancellationToken.None);
		string sums = await source.GetTextAsync(SumsUrl, CancellationToken.None);

		Assert.That(ReleaseParser.Parse(list), Has.Count.EqualTo(1));
		Assert.That(sums, Is.EqualTo("the mirror's sums"));
		Assert.That(source.ListFromMirror && source.SumsFromMirror, Is.True);
		Assert.That(source.Notice, Does.Contain("mirror's copy of SHA256SUMS"));
		Assert.That(fake.TextsAsked, Has.None.EqualTo(SumsUrl), "GitHub is not asked again in the same check");
	}

	[Test]
	public async Task ALaterCheckThatReachesGitHubClearsTheNotice()
	{
		var fake = new FakeSource { GitHubDown = true };
		fake.Texts[MirrorRules.ReleasesUrl] = Releases();
		var source = new MirroredReleaseSource(fake, UpdateSource.Mirror);
		await source.GetReleasesJsonAsync(CancellationToken.None);
		Assert.That(source.Notice, Is.Not.Null);

		fake.GitHubDown = false;
		fake.ReleasesJson = Releases();
		await source.GetReleasesJsonAsync(CancellationToken.None);

		Assert.That(source.Notice, Is.Null);
	}

	[Test]
	public void TheMirrorsListMayOnlyNameTheProjectsReleaseFiles()
	{
		var fake = new FakeSource { GitHubDown = true };
		fake.Texts[MirrorRules.ReleasesUrl] = Releases("https://example.com/evil.zip");
		var source = new MirroredReleaseSource(fake, UpdateSource.Mirror);
		Assert.ThrowsAsync<InvalidDataException>(() => source.GetReleasesJsonAsync(CancellationToken.None));
	}

	[TestCase(UpdateSource.Auto)]
	[TestCase(UpdateSource.GitHub)]
	public void OtherSourcesNeverTakeTheMirrorsSums(UpdateSource mode)
	{
		var fake = new FakeSource { GitHubDown = true };
		fake.Texts[MirrorRules.ReleasesUrl] = Releases();
		fake.Texts[MirrorRules.MirrorUrl(SumsUrl)!] = "the mirror's sums";
		var source = new MirroredReleaseSource(fake, mode);

		Assert.ThrowsAsync<HttpRequestException>(() => source.GetReleasesJsonAsync(CancellationToken.None));
		Assert.ThrowsAsync<HttpRequestException>(() => source.GetTextAsync(SumsUrl, CancellationToken.None));
		Assert.That(fake.TextsAsked, Is.EqualTo(new[] { SumsUrl }));
	}

	// The whole way with GitHub out of reach: list, package and sums from the mirror, and the sums still decide.
	[TestCase(true)]
	[TestCase(false)]
	public async Task MirrorOnlyInstallsWithoutGitHub(bool rightHash)
	{
		using var box = new Sandbox();
		string game = box.MakeGame("game", "data", out string manifest);
		string zip = box.MakeZip("release", "v0.3.0", manifest);
		var fake = new FakeSource { GitHubDown = true };
		fake.Texts[MirrorRules.ReleasesUrl] = Releases();
		fake.Files[MirrorRules.MirrorUrl(ZipUrl)!] = zip;
		fake.Texts[MirrorRules.MirrorUrl(SumsUrl)!] = (rightHash ? FileHash.Sha256(zip) : new string('0', 64)) + "  " + ZipName + "\n";
		var source = new MirroredReleaseSource(fake, UpdateSource.Mirror);
		var service = new UpdateService(source, _ => false);
		string target = box.Path_("addon");
		// Reports come from other threads too.
		var steps = new System.Collections.Concurrent.ConcurrentQueue<InstallStep>();

		CheckResult check = await service.CheckAsync(target, Edition.Full, false, CancellationToken.None);
		Task<InstallOutcome> install = service.InstallAsync(check.Latest!, target, game, new LauncherState(), p => steps.Enqueue(p.Step), CancellationToken.None);

		if (rightHash)
		{
			Assert.That((await install).Status, Is.EqualTo(InstallStatus.Installed));
			Assert.That(PackageLayout.InstalledVersion(target), Is.EqualTo("v0.3.0"));
			Assert.That(steps, Does.Contain(InstallStep.Downloading).And.Contain(InstallStep.Installing).And.Contain(InstallStep.Done));
			Assert.That(source.SumsFromMirror, Is.True);
		}
		else
		{
			Assert.ThrowsAsync<HashMismatchException>(async () => await install);
			Assert.That(Directory.Exists(target), Is.False, "nothing was installed");
		}
	}

	[TestCase(false, false, false, "--after-update")]
	[TestCase(true, false, false, "--after-update --update")]
	[TestCase(true, true, true, "--after-update --update --pre --restart")]
	[TestCase(false, true, true, "--after-update --pre")]
	public void AReplacedLauncherGoesOnWithTheUpdate(bool continueUpdate, bool pre, bool restart, string expected)
	{
		Assert.That(SelfUpdate.RestartArguments(continueUpdate, pre, restart), Is.EqualTo(expected));
	}

	[Test]
	public async Task TheLauncherDownloadTellsWhichReleaseItTakes()
	{
		using var box = new Sandbox();
		const string exeUrl = GitHub + "CastleStoryPlusPlusLauncher.exe";
		string exe = Make(box, "new.exe", "a newer launcher");
		var fake = new FakeSource();
		fake.Files[exeUrl] = exe;
		fake.Texts[SumsUrl] = FileHash.Sha256(exe) + "  CastleStoryPlusPlusLauncher.exe\n";
		var releases = ReleaseParser.Parse("[{\"tag_name\":\"v0.3.0\",\"assets\":["
			+ "{\"name\":\"CastleStoryPlusPlusLauncher.exe\",\"browser_download_url\":\"" + exeUrl + "\",\"size\":16},"
			+ "{\"name\":\"SHA256SUMS\",\"browser_download_url\":\"" + SumsUrl + "\",\"size\":1}]}]");
		var service = new UpdateService(new MirroredReleaseSource(fake, UpdateSource.GitHub), _ => false);
		string? told = null;

		string? fresh = await service.DownloadLauncherAsync(releases, false, new Version(0, 2, 0), "own-hash", box.Path_("fresh.exe"), CancellationToken.None, null, (release, asset) => told = release.Tag + " " + asset.Size);
		string? none = await service.DownloadLauncherAsync(releases, false, new Version(0, 3, 0), FileHash.Sha256(exe), box.Path_("none.exe"), CancellationToken.None);
		string? nextPre = await service.DownloadLauncherAsync(releases, false, new Version(0, 3, 0), "own-hash", box.Path_("pre.exe"), CancellationToken.None);

		Assert.That(fresh, Is.Not.Null);
		Assert.That(told, Is.EqualTo("v0.3.0 16"));
		Assert.That(none, Is.Null, "the same file is not downloaded again");
		Assert.That(nextPre, Is.Not.Null, "the same numbers with another file (the next pre-release) is");
	}
}
