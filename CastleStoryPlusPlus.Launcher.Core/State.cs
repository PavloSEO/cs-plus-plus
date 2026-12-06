using System.Text.Json;

namespace CastleStoryPlusPlus.Launcher.Core;

// The launcher's own settings (%LOCALAPPDATA%\CastleStoryPlusPlus\Launcher\state.json).
public sealed class LauncherState
{
	public bool PreRelease { get; set; }

	public string? GameDir { get; set; }

	public string? InstallDir { get; set; }

	// manifest hash + stamp of the game files after the last full check that passed (GameManifest.Stamp).
	public string? VerifiedKey { get; set; }

	// The installed release whose "Updated to ..." notes were shown already (shown once).
	public string? SeenVersion { get; set; }

	// Where downloads come from: the name of an UpdateSource (UpdateSources.Parse); none is Auto.
	public string? Source { get; set; }

	// The language of the window: "ru" or "en"; none follows the language of Windows (Lang.DefaultRussian).
	public string? Language { get; set; }

	public static LauncherState Load(string path)
	{
		try
		{
			if (File.Exists(path))
			{
				return JsonSerializer.Deserialize<LauncherState>(File.ReadAllText(path)) ?? new LauncherState();
			}
		}
		catch (JsonException)
		{
			// A damaged file: start from the defaults.
		}
		return new LauncherState();
	}

	public void Save(string path)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllText(path, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
	}
}

public static class Log
{
	private static readonly object Gate = new object();

	public static string? FilePath { get; set; }

	public static void Write(string message)
	{
		string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + message;
		System.Diagnostics.Debug.WriteLine(line);
		if (FilePath == null)
		{
			return;
		}
		lock (Gate)
		{
			try
			{
				Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
				var info = new FileInfo(FilePath);
				if (info.Exists && info.Length > 1_000_000)
				{
					File.Move(FilePath, FilePath + ".1", true);
				}
				File.AppendAllText(FilePath, line + Environment.NewLine);
			}
			catch (IOException)
			{
				// The log is a help, never a reason to fail.
			}
		}
	}
}
