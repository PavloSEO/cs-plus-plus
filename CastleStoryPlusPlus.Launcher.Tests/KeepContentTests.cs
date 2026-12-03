using NUnit.Framework;
using CastleStoryPlusPlus.Launcher.Core;

namespace CastleStoryPlusPlus.Launcher.Tests;

public class KeepContentTests
{
	private static readonly InstallRecord Old = new InstallRecord("v0.2.0", "fp1", "m1");

	[Test]
	public void KeptWhenNothingItIsMadeFromChanged()
	{
		KeepDecision decision = KeepContentRules.Decide(Old, "fp1", "m1", "m1", true);
		Assert.That(decision.Keep, Is.True);
	}

	[Test]
	public void NotKeptWithoutARecordOfTheInstalledPackage()
	{
		Assert.That(KeepContentRules.Decide(null, "fp1", "m1", "m1", true).Keep, Is.False);
	}

	[Test]
	public void NotKeptWhenThePlayerOrTheConverterChanged()
	{
		KeepDecision decision = KeepContentRules.Decide(Old, "fp2", "m1", "m1", true);
		Assert.That(decision.Keep, Is.False);
		Assert.That(decision.Reason, Does.Contain("player"));
	}

	[Test]
	public void NotKeptWhenTheShippedManifestChanged()
	{
		Assert.That(KeepContentRules.Decide(Old, "fp1", "m2", "m1", true).Keep, Is.False);
	}

	[Test]
	public void NotKeptWhenTheContentIsIncompleteOrFromAnotherManifest()
	{
		Assert.That(KeepContentRules.Decide(Old, "fp1", "m1", "m1", false).Keep, Is.False);
		Assert.That(KeepContentRules.Decide(Old, "fp1", "m1", null, true).Keep, Is.False);
	}
}
