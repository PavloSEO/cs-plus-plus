using System.Text.RegularExpressions;

namespace CastleStoryPlusPlus.Launcher.Core;

// A copy of the release files on the project's own server. Some providers slow GitHub's file host down to a few KB/s,
// while the server (behind Cloudflare) stays fast. Only the big downloads come from it: the release list and SHA256SUMS
// still come from GitHub, so a file from the mirror is installed only when it matches GitHub's sums. (The one exception
// is the source "mirror only" with GitHub out of reach, see MirroredReleaseSource.)
public static class MirrorRules
{
	public const string Base = "https://spiderhead.dev/downloads/cs-plus-plus/";

	// GitHub's release list as tools/mirror-release.sh copied it (drafts left out).
	public const string ReleasesUrl = Base + "releases.json";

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

// Where the launcher downloads from; the player's choice, kept in the launcher's settings.
public enum UpdateSource
{
	// The mirror first, GitHub when the mirror fails.
	Auto,

	// The mirror only: nothing is downloaded from GitHub's file host.
	Mirror,

	// GitHub only: the mirror is never asked.
	GitHub
}

public static class UpdateSources
{
	// The saved name; anything else (no setting yet, a name from a newer launcher) is Auto.
	public static UpdateSource Parse(string? saved)
	{
		return Enum.TryParse(saved, true, out UpdateSource source) && Enum.IsDefined(source) ? source : UpdateSource.Auto;
	}

	public static string Label(UpdateSource source)
	{
		return source switch
		{
			UpdateSource.Mirror => Lang.T("Mirror only (spiderhead.dev)"),
			UpdateSource.GitHub => Lang.T("GitHub only"),
			_ => Lang.T("Auto (mirror first, then GitHub)")
		};
	}

	public static string ShortLabel(UpdateSource source)
	{
		return source switch
		{
			UpdateSource.Mirror => Lang.T("Mirror"),
			UpdateSource.GitHub => "GitHub",
			_ => Lang.T("Auto")
		};
	}

	public static string Hint(UpdateSource source)
	{
		return source switch
		{
			UpdateSource.Mirror => Lang.T("Downloads come from the project's server only. Files are checked against GitHub's SHA256SUMS; if GitHub cannot be reached, against the server's copy of it."),
			UpdateSource.GitHub => Lang.T("Downloads come from GitHub only. Can be slow with some providers."),
			_ => Lang.T("Downloads come from the project's server, and from GitHub when the server fails. Files are always checked against GitHub's SHA256SUMS.")
		};
	}
}

// Downloads release files by the chosen source. Whatever the source, the release list, SHA256SUMS and the game manifest
// are asked from GitHub, so a downloaded file is installed only when it matches GitHub's sums. Only with "mirror only",
// and only when GitHub does not answer, the mirror's copies of those small files are used instead (the player chose to
// rely on the server; ListFromMirror and SumsFromMirror say so, and the window shows it).
public sealed class MirroredReleaseSource : IReleaseSource
{
	// How long GitHub gets to answer a small request before the mirror's copy is taken ("mirror only").
	private static readonly TimeSpan GitHubPatience = TimeSpan.FromSeconds(15);

	private readonly IReleaseSource _origin;

	// GitHub did not answer the release list: the other small files of this check go straight to the mirror.
	private bool _gitHubDown;

	public MirroredReleaseSource(IReleaseSource origin, UpdateSource mode = UpdateSource.Auto)
	{
		_origin = origin;
		Mode = mode;
	}

	public UpdateSource Mode { get; set; }

	public bool ListFromMirror { get; private set; }

	public bool SumsFromMirror { get; private set; }

	// "the mirror" or "GitHub": where the download in progress (or the last one) comes from.
	public string DownloadingFrom { get; private set; } = "";

	// What the player is told when the mirror's copies stood in for GitHub's; null when GitHub answered.
	public string? Notice
	{
		get
		{
			if (!ListFromMirror && !SumsFromMirror)
			{
				return null;
			}
			return SumsFromMirror ? Lang.T("GitHub could not be reached: files are checked against the mirror's copy of SHA256SUMS.") : Lang.T("GitHub could not be reached: the release list is the mirror's copy.");
		}
	}

	public async Task<string> GetReleasesJsonAsync(CancellationToken cancel)
	{
		ListFromMirror = false;
		SumsFromMirror = false;
		_gitHubDown = false;
		if (Mode != UpdateSource.Mirror)
		{
			return await _origin.GetReleasesJsonAsync(cancel).ConfigureAwait(false);
		}
		try
		{
			return await Patiently(token => _origin.GetReleasesJsonAsync(token), cancel).ConfigureAwait(false);
		}
		catch (Exception ex) when (!cancel.IsCancellationRequested)
		{
			Log.Write("GitHub did not give the release list (" + ex.Message + "); reading the mirror's copy");
			string json;
			try
			{
				json = await _origin.GetTextAsync(MirrorRules.ReleasesUrl, cancel).ConfigureAwait(false);
			}
			catch (Exception inner) when (!cancel.IsCancellationRequested)
			{
				throw new IOException(Lang.T("neither GitHub ({0}) nor the mirror ({1}) gave the release list", ex.Message, inner.Message));
			}
			// The copy may only name this repository's release files, so it cannot send a download elsewhere.
			if (ReleaseParser.Parse(json).Any(r => r.Assets.Any(a => MirrorRules.MirrorUrl(a.Url) == null)))
			{
				throw new InvalidDataException(Lang.T("the mirror's release list names a file outside the project's releases"));
			}
			_gitHubDown = true;
			ListFromMirror = true;
			return json;
		}
	}

	public async Task<string> GetTextAsync(string url, CancellationToken cancel)
	{
		string? mirror = MirrorRules.MirrorUrl(url);
		if (Mode != UpdateSource.Mirror || mirror == null)
		{
			return await _origin.GetTextAsync(url, cancel).ConfigureAwait(false);
		}
		if (!_gitHubDown)
		{
			try
			{
				return await Patiently(token => _origin.GetTextAsync(url, token), cancel).ConfigureAwait(false);
			}
			catch (Exception ex) when (!cancel.IsCancellationRequested)
			{
				Log.Write("GitHub did not give " + url + " (" + ex.Message + "); reading the mirror's copy");
			}
		}
		string text = await _origin.GetTextAsync(mirror, cancel).ConfigureAwait(false);
		SumsFromMirror = true;
		return text;
	}

	public async Task DownloadAsync(string url, string path, IProgress<double>? progress, CancellationToken cancel)
	{
		string? mirror = Mode == UpdateSource.GitHub ? null : MirrorRules.MirrorUrl(url);
		if (Mode == UpdateSource.Mirror)
		{
			if (mirror == null)
			{
				throw new IOException(Lang.T("the mirror has no copy of {0}; choose another download source", url));
			}
			DownloadingFrom = "the mirror";
			try
			{
				await _origin.DownloadAsync(mirror, path, progress, cancel).ConfigureAwait(false);
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				throw new IOException(Lang.T("the mirror failed ({0}). Choose Auto or GitHub as the download source to get the file from GitHub.", ex.Message));
			}
			Log.Write("downloaded from the mirror: " + mirror);
			return;
		}
		if (mirror != null)
		{
			DownloadingFrom = "the mirror";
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
		DownloadingFrom = "GitHub";
		await _origin.DownloadAsync(url, path, progress, cancel).ConfigureAwait(false);
	}

	// A request to GitHub that is given up after GitHubPatience (a blocked connection can hang for minutes).
	private static async Task<string> Patiently(Func<CancellationToken, Task<string>> request, CancellationToken cancel)
	{
		using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
		limit.CancelAfter(GitHubPatience);
		try
		{
			return await request(limit.Token).ConfigureAwait(false);
		}
		catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
		{
			throw new IOException(Lang.T("no answer in {0} s", (int)GitHubPatience.TotalSeconds));
		}
	}
}
