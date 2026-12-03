namespace CastleStoryPlusPlus.Launcher.Core;

// Release tags look like v0.3.0 (or v0.3.0-rc1).
public static class TagVersion
{
	public static Version? Parse(string? tag)
	{
		if (string.IsNullOrWhiteSpace(tag))
		{
			return null;
		}
		string text = tag.Trim().TrimStart('v', 'V');
		int cut = text.IndexOfAny(new[] { '-', '+' });
		if (cut >= 0)
		{
			text = text.Substring(0, cut);
		}
		if (!text.Contains('.'))
		{
			text += ".0";
		}
		return Version.TryParse(text, out Version? version) ? version : null;
	}
}

public enum Edition
{
	Full,
	Essentials
}
