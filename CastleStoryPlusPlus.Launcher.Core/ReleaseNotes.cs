using System.Text;
using System.Text.RegularExpressions;

namespace CastleStoryPlusPlus.Launcher.Core;

// "What's new": the bodies of the releases the player does not have yet (or of the one just installed), as plain text.
public static class ReleaseNotes
{
	// Releases with this edition's package that are newer than the installed one (by the whole tag: v0.3.0-rc6 is newer
	// than v0.3.0-rc5), up to and including upTo when it is given, newest first.
	public static List<AddonRelease> Newer(IEnumerable<AddonRelease> releases, string? installedTag, Edition edition, bool includePrerelease, string? upTo = null)
	{
		return releases
			.Where(r => !r.Draft && (includePrerelease || !r.Prerelease) && (installedTag == null || TagVersion.Compare(r.Tag, installedTag) > 0) && (upTo == null || TagVersion.Compare(r.Tag, upTo) <= 0) && r.Assets.Any(a => ReleaseSelector.IsPackage(a.Name, edition, r.Version)))
			.OrderByDescending(r => r, Comparer<AddonRelease>.Create((x, y) => TagVersion.Compare(x.Tag, y.Tag)))
			.ToList();
	}

	// The release of this tag: the same tag, else (an install recorded before tags carried a suffix) the same numbers.
	public static AddonRelease? Find(IEnumerable<AddonRelease> releases, string? tag)
	{
		if (TagVersion.Parse(tag) == null)
		{
			return null;
		}
		List<AddonRelease> list = releases.Where(r => !r.Draft).ToList();
		return list.FirstOrDefault(r => string.Equals(r.Tag, tag!.Trim(), StringComparison.OrdinalIgnoreCase))
			?? list.Where(r => TagVersion.Compare(r.Tag, tag) == 0).FirstOrDefault();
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
			text.Append(release.Prerelease ? Lang.T("{0} (pre-release)", release.Tag) : release.Tag).Append("\r\n");
			text.Append(body.Length == 0 ? Lang.T("(no release notes)") : body);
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
