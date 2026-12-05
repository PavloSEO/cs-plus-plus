using NUnit.Framework;
using CastleStoryPlusPlus.Launcher.Core;

namespace CastleStoryPlusPlus.Launcher.Tests;

public class ProgressTests
{
	private const long Mb = 1048576;

	[Test]
	public void NoSpeedFromOneSample()
	{
		var meter = new DownloadMeter();
		meter.Add(0, Mb);
		Assert.That(meter.BytesPerSecond, Is.EqualTo(0));
		Assert.That(meter.SecondsLeft(10 * Mb), Is.Null);
	}

	[Test]
	public void TheSpeedIsTheAverageOfTheLastSeconds()
	{
		var meter = new DownloadMeter();
		// Slow at first, then 2 MB/s: the slow start leaves the window.
		meter.Add(0, 0);
		meter.Add(10, Mb);
		for (int i = 1; i <= 6; i++)
		{
			meter.Add(10 + i, Mb + i * 2 * Mb);
		}
		Assert.That(meter.BytesPerSecond, Is.EqualTo(2.0 * Mb).Within(1));
		Assert.That(meter.SecondsLeft(33 * Mb), Is.EqualTo(10).Within(0.01));
	}

	[Test]
	public void ALateReportIsDroppedAndARestartStartsOver()
	{
		var meter = new DownloadMeter();
		meter.Add(0, 0);
		meter.Add(1, 10 * Mb);
		meter.Add(1.1, 9 * Mb);
		Assert.That(meter.Bytes, Is.EqualTo(10 * Mb), "a report that arrived late");

		meter.Add(2, Mb);
		Assert.That(meter.Bytes, Is.EqualTo(Mb), "the download began again from GitHub");
		Assert.That(meter.BytesPerSecond, Is.EqualTo(0));
	}

	[TestCase(0L, "0 KB")]
	[TestCase(512L * 1024, "512 KB")]
	[TestCase(Mb, "1.0 MB")]
	[TestCase(53687091L, "51.2 MB")]
	public void Sizes(long bytes, string expected)
	{
		Assert.That(ByteText.Size(bytes), Is.EqualTo(expected));
	}

	[TestCase(0.2, "1 s")]
	[TestCase(59.0, "59 s")]
	[TestCase(125.0, "2 min 5 s")]
	public void Durations(double seconds, string expected)
	{
		Assert.That(ByteText.Duration(seconds), Is.EqualTo(expected));
	}

	[Test]
	public void TheDownloadLine()
	{
		var meter = new DownloadMeter();
		meter.Add(0, 0);
		Assert.That(ByteText.Progress(meter, 50 * Mb), Is.EqualTo("0 KB of 50.0 MB"));
		meter.Add(2, 10 * Mb);
		Assert.That(ByteText.Progress(meter, 50 * Mb), Is.EqualTo("10.0 MB of 50.0 MB, 5.0 MB/s, 8 s left"));
		Assert.That(ByteText.Progress(meter, 0), Is.EqualTo("10.0 MB, 5.0 MB/s"));
	}
}
