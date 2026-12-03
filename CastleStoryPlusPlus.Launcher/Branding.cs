namespace CastleStoryPlusPlus.Launcher;

// The only place the product's name is written. (The registry keys, the install folder and the release asset names are
// file-system names, not display names: CastleStoryPlusPlus, no "+"; they are in Paths and ReleaseSelector. The names
// from before the rename, SpiderHead Addon, are in LegacyNames.)
internal static class Branding
{
	public const string ProductName = "Castle Story++";
	public const string LauncherName = "Castle Story++ Launcher";

	// The shortcut (desktop, Start menu); installer/install.ps1 makes one of the same name, to the addon itself.
	public const string ShortcutName = "Castle Story++";
}
