using CastleStoryPlus.Temple;
using NUnit.Framework;

namespace CastleStoryPlus.UnitTests.Temple;

[TestFixture]
public class TempleRulesTests
{
	// The table of docs/specs/temple-and-houses.md 3.3: 12 energy a minute for the first prayer, falloff 0.8.
	[TestCase(0, 0f)]
	[TestCase(1, 12f)]
	[TestCase(2, 21.6f)]
	[TestCase(3, 29.28f)]
	[TestCase(4, 35.424f)]
	public void EnergyFollowsTheSpecTable(int k, float perMinute)
	{
		Assert.That(TempleRules.Energy(k, 12f, 0.8f), Is.EqualTo(perMinute).Within(0.001f));
	}

	[Test]
	public void EachFurtherPrayerGivesLess()
	{
		float previousGain = float.MaxValue;
		for (int k = 1; k <= 8; k++)
		{
			float gain = TempleRules.Energy(k, 12f, 0.8f) - TempleRules.Energy(k - 1, 12f, 0.8f);
			Assert.That(gain, Is.GreaterThan(0f).And.LessThan(previousGain));
			previousGain = gain;
		}
	}

	[Test]
	public void FalloffOneIsLinearAndZeroGivesOnlyTheFirst()
	{
		Assert.That(TempleRules.Energy(4, 12f, 1f), Is.EqualTo(48f).Within(0.001f));
		Assert.That(TempleRules.Energy(4, 12f, 0f), Is.EqualTo(12f).Within(0.001f));
	}

	[Test]
	public void BadInputsGiveNothing()
	{
		Assert.That(TempleRules.Energy(-1, 12f, 0.8f), Is.EqualTo(0f));
		Assert.That(TempleRules.Energy(3, 0f, 0.8f), Is.EqualTo(0f));
		Assert.That(TempleRules.Energy(3, float.NaN, 0.8f), Is.EqualTo(0f));
		Assert.That(TempleRules.Energy(3, 12f, float.NaN), Is.EqualTo(0f));
	}

	[TestCase(6, 1, 4, 4)]
	[TestCase(6, 2, 4, 6)]
	[TestCase(3, 1, 4, 3)]
	[TestCase(5, 0, 4, 0)]
	[TestCase(-2, 1, 4, 0)]
	public void PrayersAreClampedToTheSlots(int standing, int temples, int maxPrayers, int counted)
	{
		Assert.That(TempleRules.CountedPrayers(standing, temples, maxPrayers), Is.EqualTo(counted));
	}

	[Test]
	public void FractionsAddUpOverManyTicks()
	{
		// 35.424 a minute in one-second ticks for ten minutes: 354 whole units, the rest carried.
		float carry = 0f;
		int total = 0;
		for (int second = 0; second < 600; second++)
		{
			total += TempleRules.Whole(ref carry, TempleRules.Energy(4, 12f, 0.8f) / 60f);
		}
		Assert.That(total, Is.EqualTo(354));
		Assert.That(carry, Is.GreaterThanOrEqualTo(0f).And.LessThan(1f));
	}

	[Test]
	public void WholeIgnoresNegativeAndBrokenAdds()
	{
		float carry = 0.5f;
		Assert.That(TempleRules.Whole(ref carry, -3f), Is.EqualTo(0));
		Assert.That(TempleRules.Whole(ref carry, float.NaN), Is.EqualTo(0));
		Assert.That(TempleRules.Whole(ref carry, float.PositiveInfinity), Is.EqualTo(0));
		Assert.That(carry, Is.EqualTo(0.5f));
		Assert.That(TempleRules.Whole(ref carry, 0.75f), Is.EqualTo(1));
		Assert.That(carry, Is.EqualTo(0.25f).Within(0.0001f));
	}

	[TestCase(14, 15, true, true, true)]
	[TestCase(15, 15, true, true, false)]
	[TestCase(16, 15, true, true, false)]
	[TestCase(3, 15, false, true, false)]
	[TestCase(3, 15, true, false, false)]
	public void ActiveOnlyUnderTheCapWithACrystal(int count, int cap, bool usesFireflies, bool hasNest, bool active)
	{
		Assert.That(TempleRules.Active(count, cap, usesFireflies, hasNest), Is.EqualTo(active));
	}

	[TestCase(0, 4, 4)]
	[TestCase(3, 4, 1)]
	[TestCase(4, 4, 0)]
	[TestCase(6, 4, 0)]
	[TestCase(-1, 4, 4)]
	public void FreeSlots(int assigned, int max, int free)
	{
		Assert.That(TempleRules.SlotsFree(assigned, max), Is.EqualTo(free));
	}
}
