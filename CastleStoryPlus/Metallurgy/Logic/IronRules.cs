using System;

namespace CastleStoryPlus.Metallurgy;

// How much iron the ground holds (RichIron).
internal static class IronRules
{
	// The threshold that makes a noise match factor times as many of the sampled values as threshold does: halfway
	// between the two sampled values around the new cut, so every machine with the same samples gets the same one.
	// Unchanged when the factor is 1, nothing matches, or there are no samples.
	internal static float ThresholdFor(double[] values, float threshold, float factor)
	{
		if (values == null || values.Length < 2 || factor <= 0f || Math.Abs(factor - 1f) < 1e-4f)
		{
			return threshold;
		}
		double[] sorted = (double[])values.Clone();
		Array.Sort(sorted);
		Array.Reverse(sorted);
		int hits = 0;
		foreach (double value in sorted)
		{
			if (value > threshold)
			{
				hits++;
			}
		}
		if (hits == 0)
		{
			return threshold;
		}
		int target = Math.Max(1, Math.Min(sorted.Length - 1, (int)Math.Round(hits * (double)factor)));
		return (float)((sorted[target - 1] + sorted[target]) / 2.0);
	}

	// A count of things laid out, scaled (rounded, never below one when there was one).
	internal static int Scaled(int count, float factor)
	{
		if (count <= 0 || factor <= 0f)
		{
			return 0;
		}
		return Math.Max(1, (int)Math.Round(count * (double)factor, MidpointRounding.AwayFromZero));
	}
}
