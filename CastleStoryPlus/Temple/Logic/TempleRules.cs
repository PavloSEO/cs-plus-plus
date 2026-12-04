using System;

namespace CastleStoryPlus.Temple;

// Pure rules of the temple (docs/specs/temple-and-houses.md, 3.3): bricktrons pray at a temple and add crystal energy
// to their faction's home crystal, with diminishing returns, and only while the population is under its cap.
internal static class TempleRules
{
	// Energy per unit of time from k bricktrons praying in one faction: the first gives perPrayer, each further one
	// falloff times the one before, so k prayers give perPrayer * (1 - falloff^k) / (1 - falloff).
	public static float Energy(int k, float perPrayer, float falloff)
	{
		if (k <= 0 || perPrayer <= 0f || float.IsNaN(perPrayer) || float.IsNaN(falloff))
		{
			return 0f;
		}
		falloff = Math.Max(0f, Math.Min(1f, falloff));
		if (falloff >= 1f)
		{
			return perPrayer * k;
		}
		return perPrayer * (1f - (float)Math.Pow(falloff, k)) / (1f - falloff);
	}

	// The prayers that count: those standing on their spots, at most the faction's temple slots.
	public static int CountedPrayers(int standing, int temples, int maxPrayers)
	{
		return Math.Max(0, Math.Min(standing, Math.Max(0, temples) * Math.Max(0, maxPrayers)));
	}

	// Energy goes into the crystal in whole units: adds to the carried fraction and answers the whole part taken out.
	public static int Whole(ref float carry, float add)
	{
		if (add > 0f && !float.IsNaN(add) && !float.IsInfinity(add))
		{
			carry += add;
		}
		int whole = (int)Math.Floor(carry);
		if (whole <= 0)
		{
			return 0;
		}
		carry -= whole;
		return whole;
	}

	// Prayers work while the faction has a home crystal that makes bricktrons and its bricktrons (with the ones it can
	// spawn) are under the cap: the same test as the crystal's own brewing.
	public static bool Active(int count, int cap, bool usesFireflies, bool hasNest)
	{
		return hasNest && usesFireflies && count < cap;
	}

	public static int SlotsFree(int assigned, int max)
	{
		return Math.Max(0, max - Math.Max(0, assigned));
	}
}
