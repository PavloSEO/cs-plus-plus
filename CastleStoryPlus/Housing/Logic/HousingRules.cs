using System;

namespace CastleStoryPlus.Housing;

// Pure rules of the houses (docs/specs/temple-and-houses.md, 4.2): the share of a faction's bricktrons that has a home
// makes all of them work a little faster, up to maxBonus when everyone is housed.
internal static class HousingRules
{
	// Housed share of the population, 0 to 1: capacity of the finished houses over the bricktrons.
	public static float Share(int population, int capacity)
	{
		if (population <= 0)
		{
			return 0f;
		}
		return Math.Min(population, Math.Max(0, capacity)) / (float)population;
	}

	// Work speed factor for a housed share: 1 with no houses, 1 + maxBonus with everyone housed.
	public static float Factor(float share, float maxBonus)
	{
		if (float.IsNaN(share) || float.IsNaN(maxBonus) || maxBonus <= 0f)
		{
			return 1f;
		}
		return 1f + maxBonus * Math.Max(0f, Math.Min(1f, share));
	}
}
