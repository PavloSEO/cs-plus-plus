using System.Globalization;

namespace CastleStoryPlusPlus.Launcher.Core;

// The speed of a download, from how many bytes were there at which moment: the average over the last few seconds, so
// the number shown does not jump with every block.
public sealed class DownloadMeter
{
	private const double WindowSeconds = 4;

	private readonly Queue<(double Seconds, long Bytes)> _samples = new Queue<(double, long)>();
	private long _last;

	public long Bytes => _last;

	public void Add(double seconds, long bytes)
	{
		if (bytes < _last)
		{
			// Reports can arrive out of order, so a slightly smaller number is dropped. A much smaller one is a download
			// that began again (the mirror failed, GitHub takes over): the measuring starts over.
			if (bytes > _last / 2)
			{
				return;
			}
			_samples.Clear();
		}
		_last = bytes;
		_samples.Enqueue((seconds, bytes));
		while (_samples.Count > 2 && seconds - _samples.Peek().Seconds > WindowSeconds)
		{
			_samples.Dequeue();
		}
	}

	// 0 until there is enough to tell (two samples at least a quarter of a second apart).
	public double BytesPerSecond
	{
		get
		{
			if (_samples.Count < 2)
			{
				return 0;
			}
			(double Seconds, long Bytes) first = _samples.Peek();
			(double Seconds, long Bytes) last = _samples.Last();
			double span = last.Seconds - first.Seconds;
			return span < 0.25 ? 0 : (last.Bytes - first.Bytes) / span;
		}
	}

	public double? SecondsLeft(long total)
	{
		double speed = BytesPerSecond;
		return speed <= 0 || total <= _last ? null : (total - _last) / speed;
	}
}

// Sizes, speeds and times as the status line shows them.
public static class ByteText
{
	public static string Size(long bytes)
	{
		if (bytes < 1024 * 1024)
		{
			return Math.Max(0, bytes / 1024).ToString(CultureInfo.InvariantCulture) + " KB";
		}
		return (bytes / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
	}

	public static string Duration(double seconds)
	{
		int whole = (int)Math.Ceiling(seconds);
		return whole < 60 ? whole + " s" : whole / 60 + " min " + whole % 60 + " s";
	}

	// "23.4 MB of 51.0 MB, 3.2 MB/s, 9 s left"; the speed and the time only once they are known, the total only when the
	// release tells the size.
	public static string Progress(DownloadMeter meter, long total)
	{
		string text = Size(meter.Bytes) + (total > 0 ? " of " + Size(total) : "");
		double speed = meter.BytesPerSecond;
		if (speed > 0)
		{
			text += ", " + Size((long)speed) + "/s";
			double? left = meter.SecondsLeft(total);
			if (left != null)
			{
				text += ", " + Duration(left.Value) + " left";
			}
		}
		return text;
	}
}
