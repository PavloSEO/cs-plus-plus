using CastleStoryPlus.Updates;
using NUnit.Framework;

namespace CastleStoryPlus.UnitTests.Updates;

[TestFixture]
public class PackageNamesTests
{
	private const string Full = "CastleStoryPlusPlus-v";
	private const string LegacyFull = "SpiderHeadAddon-v";
	private const string Essentials = "CastleStoryPlusPlus-Essentials-v";
	private const string LegacyEssentials = "SpiderHeadAddon-Essentials-v";

	[Test]
	public void TheNewPackageNameIsTaken()
	{
		Assert.That(PackageNames.IsPackage("CastleStoryPlusPlus-v0.3.0-windows.zip", true, Full, LegacyFull), Is.True);
		Assert.That(PackageNames.IsPackage("CastleStoryPlusPlus-Essentials-v0.3.0-windows.zip", true, Essentials, LegacyEssentials), Is.True);
	}

	[Test]
	public void ThePackageNameBeforeTheRenameIsStillTaken()
	{
		Assert.That(PackageNames.IsPackage("SpiderHeadAddon-v0.2.0-windows.zip", true, Full, LegacyFull), Is.True);
		Assert.That(PackageNames.IsPackage("SpiderHeadAddon-Essentials-v0.2.0-windows.zip", true, Essentials, LegacyEssentials), Is.True);
	}

	[Test]
	public void TheOtherEditionIsNotTaken()
	{
		Assert.That(PackageNames.IsPackage("CastleStoryPlusPlus-Essentials-v0.3.0-windows.zip", true, Full, LegacyFull), Is.False);
		Assert.That(PackageNames.IsPackage("SpiderHeadAddon-Essentials-v0.2.0-windows.zip", true, Full, LegacyFull), Is.False);
		Assert.That(PackageNames.IsPackage("CastleStoryPlusPlus-v0.3.0-windows.zip", true, Essentials, LegacyEssentials), Is.False);
	}

	[Test]
	public void TheSystemAndTheProductMustFit()
	{
		Assert.That(PackageNames.IsPackage("CastleStoryPlusPlus-v0.3.0-linux.zip", true, Full, LegacyFull), Is.False);
		Assert.That(PackageNames.IsPackage("CastleStoryPlusPlus-v0.3.0-linux.zip", false, Full, LegacyFull), Is.True);
		Assert.That(PackageNames.IsPackage("CastleStoryPlus-v0.11.0-windows.zip", true, Full, LegacyFull), Is.False);
		Assert.That(PackageNames.IsPackage("CastleStoryPlusPlusLauncher.exe", true, Full, LegacyFull), Is.False);
		Assert.That(PackageNames.IsPackage("SHA256SUMS", true, Full, LegacyFull), Is.False);
		Assert.That(PackageNames.IsPackage(null, true, Full, LegacyFull), Is.False);
	}
}
