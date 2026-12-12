using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Headers;

namespace CastleStoryPlusPlus.Launcher.Core;

// Where releases and their files come from: GitHub, or a fake in the tests.
public interface IReleaseSource
{
	Task<string> GetReleasesJsonAsync(CancellationToken cancel);

	Task<string> GetTextAsync(string url, CancellationToken cancel);

	Task DownloadAsync(string url, string path, IProgress<double>? progress, CancellationToken cancel);
}

public sealed class GitHubReleaseSource : IReleaseSource, IDisposable
{
	public const string Repo = "PavloSEO/CastleStoryPlusPlus";

	private readonly HttpClient _http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };

	public GitHubReleaseSource(string version)
	{
		_http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("CastleStoryPlusPlus-Launcher", version));
		_http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
	}

	public async Task<string> GetReleasesJsonAsync(CancellationToken cancel)
	{
		return await GetTextAsync("https://api.github.com/repos/" + Repo + "/releases?per_page=50", cancel).ConfigureAwait(false);
	}

	public async Task<string> GetTextAsync(string url, CancellationToken cancel)
	{
		RequireHttps(url);
		using HttpResponseMessage response = await _http.GetAsync(url, cancel).ConfigureAwait(false);
		if ((int)response.StatusCode == 403 || (int)response.StatusCode == 429)
		{
			throw new IOException(Lang.T("GitHub refused the request (too many requests from this address); try again in a few minutes"));
		}
		response.EnsureSuccessStatusCode();
		return await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(false);
	}

	public async Task DownloadAsync(string url, string path, IProgress<double>? progress, CancellationToken cancel)
	{
		RequireHttps(url);
		using HttpResponseMessage response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false);
		response.EnsureSuccessStatusCode();
		long total = response.Content.Headers.ContentLength ?? 0;
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		await using Stream input = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
		await using var output = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20, true);
		byte[] buffer = new byte[1 << 16];
		long done = 0;
		int read;
		while ((read = await input.ReadAsync(buffer, cancel).ConfigureAwait(false)) > 0)
		{
			await output.WriteAsync(buffer.AsMemory(0, read), cancel).ConfigureAwait(false);
			done += read;
			if (total > 0)
			{
				progress?.Report((double)done / total);
			}
		}
	}

	private static void RequireHttps(string url)
	{
		if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
		{
			throw new InvalidOperationException(Lang.T("only https downloads are made: {0}", url));
		}
	}

	public void Dispose()
	{
		_http.Dispose();
	}
}

public sealed record CheckResult(string? InstalledTag, Candidate? Latest, bool UpdateAvailable, List<AddonRelease> Releases);

public enum InstallStatus
{
	Installed,
	GameIncompatible,
	Cancelled
}

public enum InstallStep
{
	CheckingGame,
	Downloading,
	Unpacking,
	Comparing,
	WaitingForGame,
	Installing,
	Done
}

// Where an install is: the step, its words for the status line, and how far the step is (0 to 1; 0 when it cannot say).
public sealed record InstallProgress(InstallStep Step, string Text, double Fraction);

public sealed record InstallOutcome(InstallStatus Status, string Message, InstallResult? Result);

// What the launcher does with a release: look, download, check, wait for the game to close, install.
public sealed class UpdateService
{
	private readonly IReleaseSource _source;

	// Whether a program of the addon runs from the folder (the game is being played).
	private readonly Func<string, bool> _isRunning;

	public UpdateService(IReleaseSource source, Func<string, bool> isRunning)
	{
		_source = source;
		_isRunning = isRunning;
	}

	public async Task<CheckResult> CheckAsync(string target, Edition edition, bool includePrerelease, CancellationToken cancel)
	{
		List<AddonRelease> releases = ReleaseParser.Parse(await _source.GetReleasesJsonAsync(cancel).ConfigureAwait(false));
		Candidate? latest = ReleaseSelector.PickAddon(releases, edition, includePrerelease);
		string? installed = PackageLayout.InstalledVersion(target);
		return new CheckResult(installed, latest, latest != null && UpdateRules.IsNewer(latest.Release.Tag, installed), releases);
	}

	// Whether the game on disk is the one the release is made for. The small manifest asset is read when the release has
	// one (no need to download the package to find out); null when it has none.
	public async Task<List<string>?> CheckGameAsync(Candidate candidate, string gameDir, LauncherState state, IProgress<double>? progress, CancellationToken cancel)
	{
		if (candidate.Manifest == null)
		{
			return null;
		}
		string text = await _source.GetTextAsync(candidate.Manifest.Url, cancel).ConfigureAwait(false);
		return VerifyGame(GameManifest.Parse(text), gameDir, state, progress, cancel);
	}

	public static List<string> VerifyGame(GameManifest manifest, string gameDir, LauncherState state, IProgress<double>? progress, CancellationToken cancel)
	{
		string dataDir = Path.Combine(gameDir, SteamLocator.DataName);
		string key = manifest.Stamp(dataDir);
		if (state.VerifiedKey == key)
		{
			Log.Write("game files: unchanged since the last full check");
			return new List<string>();
		}
		List<string> problems = manifest.Verify(dataDir, progress, cancel);
		if (problems.Count == 0)
		{
			state.VerifiedKey = key;
		}
		return problems;
	}

	public async Task<InstallOutcome> InstallAsync(Candidate candidate, string target, string gameDir, LauncherState state, Action<InstallProgress> report, CancellationToken cancel)
	{
		void progress(InstallStep step, string text, double fraction) => report(new InstallProgress(step, text, fraction));

		string workDir = Path.GetFullPath(target) + ".dl";
		try
		{
			progress(InstallStep.CheckingGame, Lang.T("Checking the game files"), 0);
			List<string>? early = await CheckGameAsync(candidate, gameDir, state, new Progress<double>(p => progress(InstallStep.CheckingGame, Lang.T("Checking the game files"), p)), cancel).ConfigureAwait(false);
			if (early is { Count: > 0 })
			{
				return Incompatible(candidate, early);
			}

			Directory.CreateDirectory(Path.GetDirectoryName(workDir)!);
			if (Directory.Exists(workDir))
			{
				Directory.Delete(workDir, true);
			}
			Directory.CreateDirectory(workDir);
			string zip = Path.Combine(workDir, "addon.zip");
			progress(InstallStep.Downloading, Lang.T("Downloading {0}", candidate.Release.Tag), 0);
			await _source.DownloadAsync(candidate.Package.Url, zip, new Progress<double>(p => progress(InstallStep.Downloading, Lang.T("Downloading {0}", candidate.Release.Tag), p)), cancel).ConfigureAwait(false);
			await VerifyDownloadAsync(candidate, zip, cancel).ConfigureAwait(false);

			progress(InstallStep.Unpacking, Lang.T("Unpacking"), 0);
			string unpacked = Path.Combine(workDir, "x");
			ZipFile.ExtractToDirectory(zip, unpacked);
			File.Delete(zip);
			string port = PackageLayout.FindPort(unpacked) ?? throw new InvalidDataException(Lang.T("unexpected release layout: no {0} in the package", PackageLayout.PortDir));
			string manifestFile = Path.Combine(port, PackageLayout.ShippedManifest);
			if (!File.Exists(manifestFile))
			{
				throw new InvalidDataException(Lang.T("the package has no {0}", PackageLayout.ShippedManifest));
			}

			// The manifest inside the package is the one that counts (the small asset is only the early look).
			progress(InstallStep.CheckingGame, Lang.T("Checking the game files"), 0);
			List<string> problems = VerifyGame(GameManifest.Parse(File.ReadAllText(manifestFile)), gameDir, state, new Progress<double>(p => progress(InstallStep.CheckingGame, Lang.T("Checking the game files"), p)), cancel);
			if (problems.Count > 0)
			{
				return Incompatible(candidate, problems);
			}

			progress(InstallStep.Comparing, Lang.T("Comparing with the installed version"), 0);
			string fingerprint = PackageLayout.Fingerprint(port, cancel);
			string manifestHash = FileHash.Sha256(manifestFile);

			if (_isRunning(target))
			{
				progress(InstallStep.WaitingForGame, Lang.T("Waiting for the game to close"), 0);
				await WaitUntilClosedAsync(target, TimeSpan.FromMinutes(10), cancel).ConfigureAwait(false);
			}

			progress(InstallStep.Installing, Lang.T("Installing {0}", candidate.Release.Tag), 0);
			InstallResult result = await Task.Run(() => AddonInstaller.Install(new InstallRequest
			{
				StagedPort = port,
				Target = target,
				GameDir = gameDir,
				Version = candidate.Release.Tag,
				Fingerprint = fingerprint,
				ManifestHash = manifestHash,
				Log = Log.Write
			}), cancel).ConfigureAwait(false);
			progress(InstallStep.Done, Lang.T("Done"), 1);
			return new InstallOutcome(InstallStatus.Installed, result.KeptContent ? Lang.T("Installed {0}; the converted game content was kept.", candidate.Release.Tag) : Lang.T("Installed {0}; the first start converts the game again (about a minute).", candidate.Release.Tag), result);
		}
		catch (OperationCanceledException)
		{
			return new InstallOutcome(InstallStatus.Cancelled, Lang.T("Cancelled; nothing was changed."), null);
		}
		finally
		{
			try
			{
				if (Directory.Exists(workDir))
				{
					Directory.Delete(workDir, true);
				}
			}
			catch (IOException ex)
			{
				Log.Write("could not remove " + workDir + ": " + ex.Message);
			}
		}
	}

	// Downloads the launcher of the newest release when it is newer than this one and a different file; null when there is
	// nothing to do. Checked against SHA256SUMS like the package. "starting" is told the release once a download begins.
	public async Task<string?> DownloadLauncherAsync(IEnumerable<AddonRelease> releases, bool includePrerelease, Version own, string ownHash, string destination, CancellationToken cancel, IProgress<double>? progress = null, Action<AddonRelease, ReleaseAsset>? starting = null)
	{
		(AddonRelease Release, ReleaseAsset Asset)? pick = ReleaseSelector.PickLauncher(releases, includePrerelease);
		if (pick == null)
		{
			return null;
		}
		ReleaseAsset? sumsAsset = pick.Value.Release.Assets.FirstOrDefault(a => a.Name == ReleaseSelector.SumsName);
		string? expected = null;
		if (sumsAsset != null)
		{
			expected = Sha256Sums.Parse(await _source.GetTextAsync(sumsAsset.Url, cancel).ConfigureAwait(false)).Find(pick.Value.Asset.Name);
		}
		if (!UpdateRules.LauncherNeedsUpdate(pick.Value.Release.Version, own, ownHash, expected))
		{
			return null;
		}
		starting?.Invoke(pick.Value.Release, pick.Value.Asset);
		await _source.DownloadAsync(pick.Value.Asset.Url, destination, progress, cancel).ConfigureAwait(false);
		if (expected != null && !string.Equals(FileHash.Sha256(destination), expected, StringComparison.Ordinal))
		{
			File.Delete(destination);
			throw new HashMismatchException(Lang.T("the downloaded launcher does not match SHA256SUMS; not updating it"));
		}
		if (sumsAsset == null)
		{
			Log.Write("the release has no SHA256SUMS; the launcher download is not verified");
		}
		return destination;
	}

	private static InstallOutcome Incompatible(Candidate candidate, List<string> problems)
	{
		Log.Write("game files do not match " + candidate.Release.Tag + ": " + string.Join(", ", problems.Take(10)));
		return new InstallOutcome(InstallStatus.GameIncompatible, Lang.T("Steam has changed Castle Story, so {0} does not fit it yet ({1} files differ). Waiting for a compatible addon release; nothing was changed, the addon you have keeps working with the game it was made for.", candidate.Release.Tag, problems.Count), null);
	}

	// Against the release's SHA256SUMS when it has one: a mismatch or a missing line refuses the install.
	private async Task VerifyDownloadAsync(Candidate candidate, string zip, CancellationToken cancel)
	{
		if (candidate.Sums == null)
		{
			Log.Write("the release has no SHA256SUMS; the download is not verified");
			return;
		}
		Sha256Sums sums = Sha256Sums.Parse(await _source.GetTextAsync(candidate.Sums.Url, cancel).ConfigureAwait(false));
		string? expected = sums.Find(candidate.Package.Name);
		if (expected == null)
		{
			File.Delete(zip);
			throw new HashMismatchException(Lang.T("SHA256SUMS of {0} has no line for {1}; not installing", candidate.Release.Tag, candidate.Package.Name));
		}
		string actual = FileHash.Sha256(zip);
		if (!string.Equals(actual, expected, StringComparison.Ordinal))
		{
			File.Delete(zip);
			throw new HashMismatchException(Lang.T("the download of {0} does not match SHA256SUMS ({1} instead of {2}); not installing", candidate.Package.Name, actual, expected));
		}
		Log.Write("SHA256 of " + candidate.Package.Name + " matches SHA256SUMS");
	}

	private async Task WaitUntilClosedAsync(string target, TimeSpan limit, CancellationToken cancel)
	{
		var watch = Stopwatch.StartNew();
		while (_isRunning(target))
		{
			if (watch.Elapsed > limit)
			{
				throw new IOException(Lang.T("the addon is still running; close it and try again"));
			}
			await Task.Delay(1000, cancel).ConfigureAwait(false);
		}
	}
}
