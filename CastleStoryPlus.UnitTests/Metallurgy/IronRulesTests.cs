using System;
using CastleStoryPlus.Metallurgy;
using NUnit.Framework;

namespace CastleStoryPlus.UnitTests.Metallurgy;

[TestFixture]
public class IronRulesTests
{
	private static double[] Uniform(int n)
	{
		double[] values = new double[n];
		for (int i = 0; i < n; i++)
		{
			values[i] = (i + 0.5) / n;
		}
		return values;
	}

	private static int Hits(double[] values, float threshold)
	{
		int hits = 0;
		foreach (double value in values)
		{
			if (value > threshold)
			{
				hits++;
			}
		}
		return hits;
	}

	[Test]
	public void FortyPercentMoreMatches()
	{
		double[] values = Uniform(1000);
		float threshold = IronRules.ThresholdFor(values, 0.9f, 1.4f);
		Assert.That(Hits(values, 0.9f), Is.EqualTo(100));
		Assert.That(Hits(values, threshold), Is.EqualTo(140));
		Assert.That(threshold, Is.LessThan(0.9f));
	}

	[Test]
	public void FewerWhenBelowOne()
	{
		double[] values = Uniform(1000);
		Assert.That(Hits(values, IronRules.ThresholdFor(values, 0.8f, 0.5f)), Is.EqualTo(100));
	}

	[Test]
	public void SameSampleSameThreshold()
	{
		Random random = new Random(3);
		double[] values = new double[5000];
		for (int i = 0; i < values.Length; i++)
		{
			values[i] = random.NextDouble() * 2 - 1;
		}
		double[] copy = (double[])values.Clone();
		Assert.That(IronRules.ThresholdFor(values, 0.5f, 1.4f), Is.EqualTo(IronRules.ThresholdFor(copy, 0.5f, 1.4f)));
		Assert.That(values, Is.EqualTo(copy), "the sample is left as it was");
	}

	[Test]
	public void UnchangedWhenNothingToScale()
	{
		double[] values = Uniform(100);
		Assert.That(IronRules.ThresholdFor(values, 0.7f, 1f), Is.EqualTo(0.7f));
		Assert.That(IronRules.ThresholdFor(values, 2f, 1.4f), Is.EqualTo(2f));
		Assert.That(IronRules.ThresholdFor(null, 0.7f, 1.4f), Is.EqualTo(0.7f));
		Assert.That(IronRules.ThresholdFor(new double[] { 0.9 }, 0.7f, 1.4f), Is.EqualTo(0.7f));
	}

	[Test]
	public void NeverPastTheWholeSample()
	{
		double[] values = Uniform(100);
		Assert.That(Hits(values, IronRules.ThresholdFor(values, 0.1f, 3f)), Is.EqualTo(99));
	}

	[TestCase(20, 1.5f, 30)]
	[TestCase(7, 1.5f, 11)]
	[TestCase(1, 0.5f, 1)]
	[TestCase(0, 1.5f, 0)]
	[TestCase(9, 1f, 9)]
	public void Scaled(int count, float factor, int expected)
	{
		Assert.That(IronRules.Scaled(count, factor), Is.EqualTo(expected));
	}
}
