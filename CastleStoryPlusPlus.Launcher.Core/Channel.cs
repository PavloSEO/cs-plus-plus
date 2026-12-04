namespace CastleStoryPlusPlus.Launcher.Core;

// Which releases the launcher looks at. A launcher that is itself a pre-release (0.3.0-rc1) was given out for testing, so
// it takes pre-releases by default; otherwise a fresh install from it would pick the older stable release.
public static class ReleaseChannel
{
	// "0.3.0-rc1" and "0.3.0-rc1+abc123" are pre-releases; "0.3.0" and "0.3.0+abc123" are not.
	public static bool IsPreReleaseVersion(string? version)
	{
		if (string.IsNullOrWhiteSpace(version))
		{
			return false;
		}
		string text = version.Trim();
		int build = text.IndexOf('+');
		if (build >= 0)
		{
			text = text.Substring(0, build);
		}
		return text.Contains('-');
	}

	public static bool IncludePrerelease(string? ownVersion, bool savedChoice, bool commandLineFlag)
	{
		return savedChoice || commandLineFlag || IsPreReleaseVersion(ownVersion);
	}
}
