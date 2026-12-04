using CastleStoryPlus.Housing;
using NUnit.Framework;

namespace CastleStoryPlus.UnitTests.Housing;

[TestFixture]
public class HousingRulesTests
{
	[TestCase(14, 0, 0f)]
	[TestCase(14, 7, 0.5f)]
	[TestCase(15, 15, 1f)]
	[TestCase(14, 30, 1f)]
	[TestCase(0, 9, 0f)]
	[TestCase(-3, 9, 0f)]
	[TestCase(10, -6, 0f)]
	public void ShareIsTheHousedPartOfThePopulation(int population, int capacity, float share)
	{
		Assert.That(HousingRules.Share(population, capacity), Is.EqualTo(share).Within(0.0001f));
	}

	[TestCase(0f, 0.1f, 1f)]
	[TestCase(0.5f, 0.1f, 1.05f)]
	[TestCase(1f, 0.1f, 1.1f)]
	[TestCase(2f, 0.1f, 1.1f)]
	[TestCase(-1f, 0.1f, 1f)]
	[TestCase(1f, 0f, 1f)]
	[TestCase(1f, -0.5f, 1f)]
	public void FactorGrowsWithTheShareUpToTheMax(float share, float maxBonus, float factor)
	{
		Assert.That(HousingRules.Factor(share, maxBonus), Is.EqualTo(factor).Within(0.0001f));
	}

	[Test]
	public void BrokenInputsChangeNothing()
	{
		Assert.That(HousingRules.Factor(float.NaN, 0.1f), Is.EqualTo(1f));
		Assert.That(HousingRules.Factor(0.5f, float.NaN), Is.EqualTo(1f));
	}

	[Test]
	public void ElevenOfFourteenHousedIsAboutEightPercent()
	{
		// The tooltip example of the spec (4.3): "Housed 11 of 14 (79%): work speed +7.9%".
		Assert.That(HousingRules.Factor(HousingRules.Share(14, 11), 0.1f), Is.EqualTo(1.0786f).Within(0.0001f));
	}
}
