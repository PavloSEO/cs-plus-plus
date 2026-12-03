namespace CastleStoryPlus.Updates;

// Which release asset is this edition's package, as pure logic. Packages made before the product was renamed to Castle
// Story++ are called SpiderHeadAddon-v0.2.0-windows.zip: still taken, so a release made either way is found.
// Unit tests: CastleStoryPlus.UnitTests/Updates.
internal static class PackageNames
{
	internal static bool IsPackage(string name, bool windows, string prefix, string legacyPrefix)
	{
		if (string.IsNullOrEmpty(name) || !name.EndsWith(windows ? "-windows.zip" : "-linux.zip"))
		{
			return false;
		}
		return name.StartsWith(prefix) || name.StartsWith(legacyPrefix);
	}
}
