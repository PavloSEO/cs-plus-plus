using System.Text.RegularExpressions;

namespace CastleStoryPlusPlus.Launcher.Core;

// A copy of the release files on the project's own server. Some providers slow GitHub's file host down to a few KB/s,
// while the server (behind Cloudflare) stays fast. Only the big downloads come from it: the release list and SHA256SUMS
// still come from GitHub, so a file from the mirror is installed only when it matches GitHub's sums.
public static class MirrorRules
{
	public const string Base = "https://spiderhead.dev/downloads/cs-plus-plus/";

	private static readonly Regex GitHubAsset = new Regex(
		"^https://github\\.com/" + Regex.Escape(GitHubReleaseSource.Repo) + "/releases/download/(?<tag>[A-Za-z0-9][A-Za-z0-9._-]*)/(?<name>[A-Za-z0-9][A-Za-z0-9._-]*)$",
		RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

	// https://github.com/<repo>/releases/download/<tag>/<name> -> <Base><tag>/<name>; null for any other address.
	public static string? MirrorUrl(string url)
	{
		Match match = GitHubAsset.Match(url);
		if (!match.Success || match.Groups["tag"].Value.Contains("..") || match.Groups["name"].Value.Contains(".."))
		{
			return null;
		}
		return Base + match.Groups["tag"].Value + "/" + match.Groups["name"].Value;
	}
}

// Downloads a release file from the mirror first and from GitHub when the mirror fails (no copy there yet, server down).
public sealed class MirroredReleaseSource : IReleaseSource
{
	private readonly IReleaseSource _origin;

	public MirroredReleaseSource(IReleaseSource origin)
	{
		_origin = origin;
	}

	public Task<string> GetReleasesJsonAsync(CancellationToken cancel)
	{
		return _origin.GetReleasesJsonAsync(cancel);
	}

	public Task<string> GetTextAsync(string url, CancellationToken cancel)
	{
		return _origin.GetTextAsync(url, cancel);
	}

	public async Task DownloadAsync(string url, string path, IProgress<double>? progress, CancellationToken cancel)
	{
		string? mirror = MirrorRules.MirrorUrl(url);
		if (mirror != null)
		{
			try
			{
				await _origin.DownloadAsync(mirror, path, progress, cancel).ConfigureAwait(false);
				Log.Write("downloaded from the mirror: " + mirror);
				return;
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				Log.Write("mirror failed (" + ex.Message + "); downloading from GitHub");
				if (File.Exists(path))
				{
					File.Delete(path);
				}
			}
		}
		await _origin.DownloadAsync(url, path, progress, cancel).ConfigureAwait(false);
	}
}
