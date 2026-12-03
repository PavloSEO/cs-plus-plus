using CastleStoryPlus.Experience;
using NUnit.Framework;

namespace CastleStoryPlus.UnitTests.Experience;

[TestFixture]
public class ProgressionRulesTests
{
	[TestCase(0, 1)]
	[TestCase(19, 1)]
	[TestCase(20, 2)]
	[TestCase(50, 3)]
	[TestCase(540, 10)]
	[TestCase(100000, 10)]
	public void GeneralLevelFollowsTheCurve(int xp, int level)
	{
		Assert.That(ProgressionRules.LevelFor(xp), Is.EqualTo(level));
	}

	[TestCase(1, 0f)]
	[TestCase(10, 0.09f)]
	[TestCase(99, 0.09f)]
	public void GeneralBonusIsSmallAndCapped(int level, float expected)
	{
		Assert.That(ProgressionRules.GeneralBonus(level, 0.01f), Is.EqualTo(expected).Within(0.0001f));
	}

	[TestCase(0, 0)]
	[TestCase(1, 100)]
	[TestCase(2, 350)]
	[TestCase(3, 975)]
	public void EachTierTakesLongerThanTheLast(int tier, int points)
	{
		Assert.That(ProgressionRules.PointsForTier(tier, 100, 2.5f), Is.EqualTo(points));
	}

	[TestCase(0, 0)]
	[TestCase(99, 0)]
	[TestCase(100, 1)]
	[TestCase(349, 1)]
	[TestCase(350, 2)]
	[TestCase(975, 3)]
	[TestCase(99999, 3)]
	public void TierFromPoints(int points, int tier)
	{
		Assert.That(ProgressionRules.TierFor(points, 100, 2.5f), Is.EqualTo(tier));
	}

	[Test]
	public void ProgressIsFullAtTheTopTier()
	{
		Assert.That(ProgressionRules.TierProgress(5000, 100, 2.5f), Is.EqualTo(1f));
		Assert.That(ProgressionRules.TierProgress(50, 100, 2.5f), Is.EqualTo(0.5f).Within(0.001f));
	}

	[TestCase(0, 0f)]
	[TestCase(1, 0.10f)]
	[TestCase(2, 0.15f)]
	[TestCase(3, 0.20f)]
	public void TierBonuses(int tier, float bonus)
	{
		Assert.That(ProgressionRules.TierBonus(tier, 0.10f, 0.15f, 0.20f), Is.EqualTo(bonus));
	}

	[Test]
	public void TalentIsDeterministicAndSpreadOverTheWorkProfessions()
	{
		int[] seen = new int[ProgressionRules.WorkProfessions];
		for (uint seed = 1; seed <= 4000; seed++)
		{
			int talent = ProgressionRules.RollTalent(seed);
			Assert.That(talent, Is.EqualTo(ProgressionRules.RollTalent(seed)));
			Assert.That(talent, Is.InRange(0, ProgressionRules.WorkProfessions - 1));
			seen[talent]++;
		}
		foreach (int count in seen)
		{
			Assert.That(count, Is.GreaterThan(300));
		}
	}

	[TestCase("GoDig", -1, ProgressionRules.Mining)]
	[TestCase("CutNewTree", -1, ProgressionRules.Woodcutting)]
	[TestCase("GoStoreInto", -1, ProgressionRules.Hauling)]
	[TestCase("WorkOnRecipe", ProgressionRules.Loom, ProgressionRules.Loom)]
	[TestCase("WorkOnRecipe", -1, -1)]
	[TestCase("WorkOnRecipe", ProgressionRules.Mining, -1)]
	[TestCase("RunToExactly", -1, -1)]
	public void InstructionsMapToProfessions(string description, int worked, int expected)
	{
		Assert.That(ProgressionRules.ProfessionOfInstruction(description, worked), Is.EqualTo(expected));
	}

	[Test]
	public void SaveTextRoundTrips()
	{
		int[] points = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 };
		string text = ProgressionRules.ToText(3, points);
		int[] back = new int[ProgressionRules.SlotCount];
		Assert.That(ProgressionRules.FromText(text, back), Is.EqualTo(3));
		Assert.That(back, Is.EqualTo(points));
	}

	[TestCase(null)]
	[TestCase("")]
	[TestCase("x,1,2")]
	[TestCase("99,1,2")]
	public void BadSaveTextGivesNothing(string text)
	{
		int[] back = { 5, 5, 5, 5, 5, 5, 5, 5, 5, 5 };
		Assert.That(ProgressionRules.FromText(text, back), Is.EqualTo(0));
		Assert.That(back, Is.All.EqualTo(0));
	}
}
