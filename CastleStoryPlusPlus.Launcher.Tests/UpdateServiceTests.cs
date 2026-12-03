using NUnit.Framework;
using CastleStoryPlusPlus.Launcher.Core;

namespace CastleStoryPlusPlus.Launcher.Tests;

public class UpdateServiceTests
{
	private const string ZipUrl = "https://example.com/v0.3.0/CastleStoryPlusPlus-v0.3.0-windows.zip";
	private const string SumsUrl = "https://example.com/v0.3.0/SHA256SUMS";
	private const string ManifestUrl = "https://example.com/v0.3.0/game-files-windows.sha256";

	private static string Releases(bool withSums, bool withManifest)
	{
		var assets = new List<string> { "{\"name\":\"CastleStoryPlusPlus-v0.3.0-windows.zip\",\"browser_download_url\":\"" + ZipUrl + "\",\"size\":1}" };
		if (withSums)
		{
			assets.Add("{\"name\":\"SHA256SUMS\",\"browser_download_url\":\"" + SumsUrl + "\",\"size\":1}");
		}
		if (withManifest)
		{
			assets.Add("{\"name\":\"game-files-windows.sha256\",\"browser_download_url\":\"" + ManifestUrl + "\",\"size\":1}");
		}
		return "[{\"tag_name\":\"v0.3.0\",\"draft\":false,\"prerelease\":false,\"assets\":[" + string.Join(",", assets) + "]}]";
	}

	private static async Task<(InstallOutcome Outcome, FakeSource Source, string Target)> Run(Sandbox box, string sums, string gameContent = "data", bool withManifestAsset = false)
	{
		string game = box.MakeGame("game", gameContent, out string gameManifest);
		string packageManifest = FileHash.Sha256(System.Text.Encoding.UTF8.GetBytes("data")) + "  level0\n";
		string zip = box.MakeZip("release", "v0.3.0", packageManifest);
		var source = new FakeSource { ReleasesJson = Releases(sums != "", withManifestAsset) };
		source.Files[ZipUrl] = zip;
		source.Texts[SumsUrl] = sums.Replace("{zip}", FileHash.Sha256(zip));
		source.Texts[ManifestUrl] = packageManifest;
		string target = box.Path_("addon");
		var service = new UpdateService(source, _ => false);
		CheckResult check = await service.CheckAsync(target, Edition.Full, false, CancellationToken.None);
		Assert.That(check.UpdateAvailable, Is.True);
		InstallOutcome outcome = await service.InstallAsync(check.Latest!, target, game, new LauncherState(), (_, _) => { }, CancellationToken.None);
		return (outcome, source, target);
	}

	[Test]
	public async Task InstallsTheNewestReleaseWhenSha256sumsMatch()
	{
		using var box = new Sandbox();
		(InstallOutcome outcome, _, string target) = await Run(box, "{zip}  CastleStoryPlusPlus-v0.3.0-windows.zip\n");
		Assert.That(outcome.Status, Is.EqualTo(InstallStatus.Installed), outcome.Message);
		Assert.That(PackageLayout.InstalledVersion(target), Is.EqualTo("v0.3.0"));
		Assert.That(Directory.Exists(target + ".dl"), Is.False, "the working folder is removed");
	}

	[Test]
	public async Task RefusesADownloadThatDoesNotMatchSha256sums()
	{
		using var box = new Sandbox();
		string wrong = new string('0', 64) + "  CastleStoryPlusPlus-v0.3.0-windows.zip\n";
		var ex = Assert.ThrowsAsync<HashMismatchException>(async () => await Run(box, wrong));
		Assert.That(ex!.Message, Does.Contain("does not match"));
		Assert.That(Directory.Exists(box.Path_("addon")), Is.False, "nothing was installed");
	}

	[Test]
	public void RefusesWhenSha256sumsHasNoLineForThePackage()
	{
		using var box = new Sandbox();
		Assert.ThrowsAsync<HashMismatchException>(async () => await Run(box, new string('1', 64) + "  something-else.zip\n"));
	}

	[Test]
	public async Task InstallsWithoutSha256sumsWhenTheReleaseHasNone()
	{
		using var box = new Sandbox();
		(InstallOutcome outcome, _, _) = await Run(box, "");
		Assert.That(outcome.Status, Is.EqualTo(InstallStatus.Installed), outcome.Message);
	}

	[Test]
	public async Task AGameChangedBySteamLeavesEverythingAlone()
	{
		using var box = new Sandbox();
		(InstallOutcome outcome, FakeSource source, string target) = await Run(box, "{zip}  CastleStoryPlusPlus-v0.3.0-windows.zip\n", gameContent: "steam updated this");
		Assert.That(outcome.Status, Is.EqualTo(InstallStatus.GameIncompatible));
		Assert.That(outcome.Message, Does.Contain("Waiting for a compatible addon release"));
		Assert.That(Directory.Exists(target), Is.False);
		Assert.That(source.Downloads, Has.Count.EqualTo(1), "the package inside is checked too");
	}

	[Test]
	public async Task AReleaseWithAManifestAssetIsRefusedBeforeDownloading()
	{
		using var box = new Sandbox();
		(InstallOutcome outcome, FakeSource source, _) = await Run(box, "", gameContent: "steam updated this", withManifestAsset: true);
		Assert.That(outcome.Status, Is.EqualTo(InstallStatus.GameIncompatible));
		Assert.That(source.Downloads, Is.Empty, "the small manifest was enough to know");
	}

	[Test]
	public async Task WaitsForTheGameToClose()
	{
		using var box = new Sandbox();
		string game = box.MakeGame("game", "data", out _);
		string manifest = FileHash.Sha256(System.Text.Encoding.UTF8.GetBytes("data")) + "  level0\n";
		var source = new FakeSource { ReleasesJson = Releases(false, false) };
		source.Files[ZipUrl] = box.MakeZip("release", "v0.3.0", manifest);
		int polls = 0;
		var service = new UpdateService(source, _ => ++polls < 3);
		CheckResult check = await service.CheckAsync(box.Path_("addon"), Edition.Full, false, CancellationToken.None);
		InstallOutcome outcome = await service.InstallAsync(check.Latest!, box.Path_("addon"), game, new LauncherState(), (_, _) => { }, CancellationToken.None);
		Assert.That(outcome.Status, Is.EqualTo(InstallStatus.Installed), outcome.Message);
		Assert.That(polls, Is.GreaterThanOrEqualTo(3));
	}
}
