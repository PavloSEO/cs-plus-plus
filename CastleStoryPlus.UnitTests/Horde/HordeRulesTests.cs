using CastleStoryPlus.Horde;
using NUnit.Framework;

namespace CastleStoryPlus.UnitTests.Horde;

[TestFixture]
public class HordeRulesTests
{
	[Test]
	public void TheLimitStepsByFiveBetweenTheGamesAndTheMost()
	{
		Assert.That(HordeRules.StepCap(15, 1), Is.EqualTo(20));
		Assert.That(HordeRules.StepCap(30, 1), Is.EqualTo(30));
		Assert.That(HordeRules.StepCap(15, -1), Is.EqualTo(15));
		Assert.That(HordeRules.StepCap(25, -1), Is.EqualTo(20));
	}

	[Test]
	public void StrengthStepsThroughTheOfferedValues()
	{
		Assert.That(HordeRules.StepStrength(1f, 1), Is.EqualTo(1.5f));
		Assert.That(HordeRules.StepStrength(1f, -1), Is.EqualTo(0.75f));
		Assert.That(HordeRules.StepStrength(3f, 1), Is.EqualTo(3f));
		Assert.That(HordeRules.StepStrength(0.5f, -1), Is.EqualTo(0.5f));
		// A value from the config between two steps goes to the next one in that direction.
		Assert.That(HordeRules.StepStrength(1.2f, 1), Is.EqualTo(1.5f));
		Assert.That(HordeRules.StepStrength(1.2f, -1), Is.EqualTo(1f));
	}

	[Test]
	public void TheBaseLimitNeverGoesBelowTheGameModes()
	{
		Assert.That(HordeRules.BaseCap(15, 25), Is.EqualTo(25));
		Assert.That(HordeRules.BaseCap(30, 20), Is.EqualTo(30));
		Assert.That(HordeRules.BaseCap(12, 15), Is.EqualTo(15));
		Assert.That(HordeRules.BaseCap(15, 15), Is.EqualTo(15));
	}

	[Test]
	public void APayloadComesBackAsItWasSent()
	{
		int[] payload = HordeRules.Pack(25, true, false, 1.5f);
		Assert.That(HordeRules.Unpack(payload, out int cap, out bool crystals, out bool storage, out float strength), Is.True);
		Assert.That(cap, Is.EqualTo(25));
		Assert.That(crystals, Is.True);
		Assert.That(storage, Is.False);
		Assert.That(strength, Is.EqualTo(1.5f).Within(0.001f));
	}

	[Test]
	public void APayloadOfAnotherLayoutIsIgnored()
	{
		Assert.That(HordeRules.Unpack(new[] { 1, 25, 1, 1, 150 }, out _, out _, out _, out _), Is.False);
		Assert.That(HordeRules.Unpack(new[] { HordeRules.Marker, 25 }, out _, out _, out _, out _), Is.False);
		Assert.That(HordeRules.Unpack(null, out _, out _, out _, out _), Is.False);
	}

	[Test]
	public void ValuesOutOfRangeAreClamped()
	{
		int[] payload = { HordeRules.Marker, 99, 1, 1, 900 };
		Assert.That(HordeRules.Unpack(payload, out int cap, out _, out _, out float strength), Is.True);
		Assert.That(cap, Is.EqualTo(30));
		Assert.That(strength, Is.EqualTo(3f));
	}
}
