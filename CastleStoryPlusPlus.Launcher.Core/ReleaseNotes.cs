using System.Text;
using System.Text.RegularExpressions;

namespace CastleStoryPlusPlus.Launcher.Core;

// "What's new": the bodies of the releases the player does not have yet (or of the one just installed), as plain text.
public static class ReleaseNotes
{
	// Releases with this edition's package that are newer than the installed one, newest first.
	public static List<AddonRelease> Newer(IEnumerable<AddonRelease> releases, string? installedTag, Edition edition, bool includePrerelease)
	{
		Version? installed = TagVersion.Parse(installedTag);
		return releases
			.Where(r => !r.Draft && (includePrerelease || !r.Prerelease) && (installed == null || r.Version > installed) && r.Assets.Any(a => ReleaseSelector.IsPackage(a.Name, edition, r.Version)))
			.OrderByDescending(r => r.Version)
			.ToList();
	}

	public static AddonRelease? Find(IEnumerable<AddonRelease> releases, string? tag)
	{
		Version? version = TagVersion.Parse(tag);
		return version == null ? null : releases.Where(r => !r.Draft && r.Version == version).OrderBy(r => r.Prerelease).FirstOrDefault();
	}

	public static string Render(IEnumerable<AddonRelease> releases)
	{
		var text = new StringBuilder();
		foreach (AddonRelease release in releases)
		{
			if (text.Length > 0)
			{
				text.Append("\r\n\r\n");
			}
			string body = ToPlainText(release.Body);
			text.Append(release.Tag).Append(release.Prerelease ? " (pre-release)" : "").Append("\r\n");
			text.Append(body.Length == 0 ? "(no release notes)" : body);
		}
		return text.ToString();
	}

	// Markdown as readable plain text: headings and emphasis lose their marks, links keep their words, lists get bullets.
	public static string ToPlainText(string? markdown)
	{
		if (string.IsNullOrWhiteSpace(markdown))
		{
			return "";
		}
		string text = markdown.Replace("\r\n", "\n").Replace('\r', '\n');
		text = Regex.Replace(text, "<!--.*?-->", "", RegexOptions.Singleline);
		text = Regex.Replace(text, @"!\[[^\]]*\]\([^)]*\)", "");
		text = Regex.Replace(text, @"\[([^\]]+)\]\([^)]*\)", "$1");
		text = Regex.Replace(text, @"^\s{0,3}#{1,6}\s*(.*?)\s*#*\s*$", "$1", RegexOptions.Multiline);
		text = Regex.Replace(text, @"^(\s*)[*+-]\s+", "$1\u2022 ", RegexOptions.Multiline);
		text = Regex.Replace(text, @"(\*\*|__)(.+?)\1", "$2");
		text = text.Replace("`", "");
		text = Regex.Replace(text, @"[ \t]+\n", "\n");
		text = Regex.Replace(text, "\n{3,}", "\n\n").Trim();
		return text.Replace("\n", "\r\n");
	}
}
