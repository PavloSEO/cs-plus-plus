using System.Runtime.InteropServices;
using System.Text;

namespace CastleStoryPlusPlus.Launcher;

// A voice note from the default microphone through Windows' own MCI (winmm): no extra library. 16 kHz mono, 32 KB a
// second, so the three minutes allowed stay under 6 MB.
internal sealed class VoiceRecorder : IDisposable
{
	private const string Alias = "csppvoice";
	public static readonly TimeSpan Longest = TimeSpan.FromMinutes(3);

	public bool Recording { get; private set; }

	[DllImport("winmm.dll", CharSet = CharSet.Unicode)]
	private static extern int mciSendString(string command, StringBuilder? answer, int answerLength, IntPtr callback);

	[DllImport("winmm.dll", CharSet = CharSet.Unicode)]
	private static extern bool mciGetErrorString(int error, StringBuilder text, int length);

	public void Start()
	{
		Send("close " + Alias, false);
		Send("open new type waveaudio alias " + Alias);
		Send("set " + Alias + " bitspersample 16 channels 1 samplespersec 16000 bytespersec 32000 alignment 2");
		Send("record " + Alias);
		Recording = true;
	}

	// Stops and writes the wave file.
	public void Stop(string path)
	{
		if (!Recording)
		{
			return;
		}
		Recording = false;
		try
		{
			Send("stop " + Alias);
			Send("save " + Alias + " \"" + path + "\"");
		}
		finally
		{
			Send("close " + Alias, false);
		}
	}

	public void Dispose()
	{
		if (Recording)
		{
			Recording = false;
			Send("close " + Alias, false);
		}
	}

	private static void Send(string command, bool check = true)
	{
		int error = mciSendString(command, null, 0, IntPtr.Zero);
		if (error != 0 && check)
		{
			var text = new StringBuilder(256);
			mciGetErrorString(error, text, text.Capacity);
			throw new InvalidOperationException("microphone: " + (text.Length > 0 ? text.ToString() : "error " + error));
		}
	}
}
