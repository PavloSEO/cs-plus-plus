using CastleStoryPlus.Experience;
using NUnit.Framework;

namespace CastleStoryPlus.UnitTests.Experience;

[TestFixture]
public class HaulRulesTests
{
	// A stone block: one in the hands by the template. Defaults Master 2, Grandmaster 3.
	[TestCase(0, 1)]
	[TestCase(1, 1)]
	[TestCase(2, 2)]
	[TestCase(3, 3)]
	public void HandItemsGrowWithTheHaulingTier(int tier, int capacity)
	{
		Assert.That(HaulRules.Capacity(1, false, 0f, tier, 2, 3), Is.EqualTo(capacity));
	}

	[Test]
	public void BagResourcesOnlyGetTheGeneralBonus()
	{
		// 10 raw iron at level 10 (+9%): 11, whatever the hauling tier.
		Assert.That(HaulRules.Capacity(10, true, 0.09f, 3, 2, 3), Is.EqualTo(11));
		Assert.That(HaulRules.Capacity(10, true, 0f, 3, 2, 3), Is.EqualTo(10));
	}

	[Test]
	public void TheGeneralBonusAloneNeverAddsASecondBlock()
	{
		// 1 x 1.09 rounds to 1: today's behaviour without the feature.
		Assert.That(HaulRules.Capacity(1, false, 0.09f, 0, 2, 3), Is.EqualTo(1));
	}

	[Test]
	public void ABiggerTemplateCapacityIsNeverLowered()
	{
		Assert.That(HaulRules.Capacity(5, false, 0f, 3, 2, 3), Is.EqualTo(5));
		Assert.That(HaulRules.Capacity(5, false, 0.09f, 3, 2, 3), Is.EqualTo(5));
	}

	[Test]
	public void NothingCarriedStaysNothing()
	{
		Assert.That(HaulRules.Capacity(0, false, 0.09f, 3, 2, 3), Is.EqualTo(0));
		Assert.That(HaulRules.Capacity(-2, false, 0f, 3, 2, 3), Is.EqualTo(0));
	}

	[TestCase(3, 1, 1, 1)]
	[TestCase(3, 2, 9, 4)]
	[TestCase(3, 3, 2, 3)]
	[TestCase(2, 0, 3, 1)]
	[TestCase(-1, 2, 3, 1)]
	[TestCase(7, 2, 3, 3)]
	public void SettingsAreClamped(int tier, int master, int grandmaster, int items)
	{
		Assert.That(HaulRules.HandItems(tier, master, grandmaster), Is.EqualTo(items));
	}

	[Test]
	public void ABrokenBonusIsIgnored()
	{
		Assert.That(HaulRules.Capacity(10, true, float.NaN, 0, 2, 3), Is.EqualTo(10));
	}
}
