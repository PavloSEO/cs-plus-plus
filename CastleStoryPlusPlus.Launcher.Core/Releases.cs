using System.Text.Json;
using System.Text.RegularExpressions;

namespace CastleStoryPlusPlus.Launcher.Core;

public sealed record ReleaseAsset(string Name, string Url, long Size);

public sealed record AddonRelease(string Tag, Version Version, bool Draft, bool Prerelease, string HtmlUrl, IReadOnlyList<ReleaseAsset> Assets, string Body = "");

// What a release offers to install: its package, and the small files that make the install safe.
public sealed record Candidate(AddonRelease Release, ReleaseAsset Package, ReleaseAsset? Sums, ReleaseAsset? Manifest);

public static class ReleaseParser
{
	// The body of GitHub's GET /repos/{repo}/releases. Entries without a version tag are dropped.
	public static List<AddonRelease> Parse(string json)
	{
		var result = new List<AddonRelease>();
		using JsonDocument document = JsonDocument.Parse(json);
		if (document.RootElement.ValueKind != JsonValueKind.Array)
		{
			throw new InvalidDataException("GitHub did not return a list of releases");
		}
		foreach (JsonElement release in document.RootElement.EnumerateArray())
		{
			string? tag = Text(release, "tag_name");
			Version? version = TagVersion.Parse(tag);
			if (tag == null || version == null)
			{
				continue;
			}
			var assets = new List<ReleaseAsset>();
			if (release.TryGetProperty("assets", out JsonElement list) && list.ValueKind == JsonValueKind.Array)
			{
				foreach (JsonElement asset in list.EnumerateArray())
				{
					string? name = Text(asset, "name");
					string? url = Text(asset, "browser_download_url");
					long size = asset.TryGetProperty("size", out JsonElement s) && s.ValueKind == JsonValueKind.Number ? s.GetInt64() : 0;
					if (name != null && url != null)
					{
						assets.Add(new ReleaseAsset(name, url, size));
					}
				}
			}
			result.Add(new AddonRelease(tag, version, Flag(release, "draft"), Flag(release, "prerelease"), Text(release, "html_url") ?? "", assets, Text(release, "body") ?? ""));
		}
		return result;
	}

	private static string? Text(JsonElement element, string name)
	{
		return element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
	}

	private static bool Flag(JsonElement element, string name)
	{
		return element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.True;
	}
}

public static class ReleaseSelector
{
	public const string SumsName = "SHA256SUMS";
	public const string ManifestName = "game-files-windows.sha256";

	private const string Version = @"v(?<v>\d+(?:\.\d+){1,3})(?:[-+][0-9A-Za-z.]+?)?";

	// The product was SpiderHead Addon before it became Castle Story++: releases made then have SpiderHeadAddon-... assets,
	// still read (and not preferred when a release has both).
	private static readonly Regex FullPackage = new Regex("^(?<n>CastleStoryPlusPlus|SpiderHeadAddon)-" + Version + @"-windows\.zip$", RegexOptions.CultureInvariant);

	private static readonly Regex EssentialsPackage = new Regex("^(?<n>CastleStoryPlusPlus|SpiderHeadAddon)-Essentials-" + Version + @"-windows\.zip$", RegexOptions.CultureInvariant);

	private static readonly Regex LauncherExe = new Regex(@"^(?<n>CastleStoryPlusPlusLauncher|SpiderHeadLauncher)(?:-v[0-9A-Za-z.\-]+)?\.exe$", RegexOptions.CultureInvariant);

	// CastleStoryPlusPlus-v0.3.0-windows.zip (or SpiderHeadAddon-v0.2.0-windows.zip). Upstream's CastleStoryPlus-* packages (the
	// fork shares its tags) and the other edition's do not match, and neither does a package whose version is not the release's.
	public static bool IsPackage(string name, Edition edition, Version releaseVersion)
	{
		Match match = (edition == Edition.Essentials ? EssentialsPackage : FullPackage).Match(name);
		if (!match.Success)
		{
			return false;
		}
		Version? inName = TagVersion.Parse(match.Groups["v"].Value);
		return inName != null && inName.CompareTo(releaseVersion) == 0;
	}

	public static bool IsLauncher(string name)
	{
		return LauncherExe.IsMatch(name);
	}

	// An asset named after SpiderHead Addon, the product's name before Castle Story++.
	public static bool IsLegacyName(string name)
	{
		return name.StartsWith("SpiderHead", StringComparison.Ordinal);
	}

	// The newest release (by version, not by date or position) that has this edition's package. Drafts are never taken,
	// pre-releases only on request. Not "latest": the fork's tags collide with upstream's.
	public static Candidate? PickAddon(IEnumerable<AddonRelease> releases, Edition edition, bool includePrerelease)
	{
		Candidate? best = null;
		foreach (AddonRelease release in releases)
		{
			if (release.Draft || (release.Prerelease && !includePrerelease))
			{
				continue;
			}
			ReleaseAsset? package = release.Assets.Where(a => IsPackage(a.Name, edition, release.Version)).OrderBy(a => IsLegacyName(a.Name)).FirstOrDefault();
			if (package == null)
			{
				continue;
			}
			if (best == null || UpdateRules.IsNewer(release.Tag, best.Release.Tag))
			{
				best = new Candidate(release, package, release.Assets.FirstOrDefault(a => a.Name == SumsName), release.Assets.FirstOrDefault(a => a.Name == ManifestName));
			}
		}
		return best;
	}

	// The launcher of the newest eligible release that carries one.
	public static (AddonRelease Release, ReleaseAsset Asset)? PickLauncher(IEnumerable<AddonRelease> releases, bool includePrerelease)
	{
		(AddonRelease, ReleaseAsset)? best = null;
		foreach (AddonRelease release in releases)
		{
			if (release.Draft || (release.Prerelease && !includePrerelease))
			{
				continue;
			}
			ReleaseAsset? asset = release.Assets.Where(a => IsLauncher(a.Name)).OrderBy(a => IsLegacyName(a.Name)).FirstOrDefault();
			if (asset != null && (best == null || release.Version > best.Value.Item1.Version))
			{
				best = (release, asset);
			}
		}
		return best;
	}
}

public static class UpdateRules
{
	public static bool IsNewer(string? latestTag, string? installedTag)
	{
		Version? latest = TagVersion.Parse(latestTag);
		Version? installed = TagVersion.Parse(installedTag);
		if (latest == null)
		{
			return false;
		}
		if (installed == null || latest != installed)
		{
			return installed == null || latest > installed;
		}
		// The same numbers: the release is newer than its own pre-release (v0.3.0 after v0.3.0-rc1), and a later
		// pre-release than an earlier one (-rc2 after -rc1).
		string latestSuffix = TagVersion.Suffix(latestTag);
		string installedSuffix = TagVersion.Suffix(installedTag);
		if (latestSuffix.Length == 0)
		{
			return installedSuffix.Length > 0;
		}
		return installedSuffix.Length > 0 && string.CompareOrdinal(latestSuffix, installedSuffix) > 0;
	}

	// The launcher is replaced when the release is newer than it and its file differs (SHA256SUMS lists the launcher's
	// hash; without the entry the version alone decides).
	public static bool LauncherNeedsUpdate(Version releaseVersion, Version own, string? ownHash, string? releaseHash)
	{
		if (releaseVersion <= own)
		{
			return false;
		}
		return releaseHash == null || ownHash == null || !string.Equals(releaseHash, ownHash, StringComparison.OrdinalIgnoreCase);
	}
}
