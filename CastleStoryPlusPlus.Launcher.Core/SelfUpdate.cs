using System.Diagnostics;

namespace CastleStoryPlusPlus.Launcher.Core;

// Replacing the launcher while it runs: Windows lets a running exe be renamed, not overwritten. The new file takes the
// name, the old one waits as .old until the new launcher (started by the caller) removes it.
public static class SelfUpdate
{
	public static void Replace(string currentExe, string newExe)
	{
		string old = currentExe + ".old";
		AddonInstaller.Retry("removing the earlier launcher", () =>
		{
			if (File.Exists(old))
			{
				File.Delete(old);
			}
		});
		File.Move(currentExe, old);
		try
		{
			File.Move(newExe, currentExe);
		}
		catch
		{
			File.Move(old, currentExe);
			throw;
		}
	}

	// What the new launcher is started with. A launcher that replaced itself in the middle of an update (the Update
	// button, or the game's "Update and restart") goes on with it: --update, and the choices the old one was started with.
	public static string RestartArguments(bool continueUpdate, bool pre, bool restart)
	{
		return "--after-update" + (continueUpdate ? " --update" : "") + (pre ? " --pre" : "") + (continueUpdate && restart ? " --restart" : "");
	}

	public static void CleanUp(string currentExe)
	{
		try
		{
			string old = currentExe + ".old";
			if (File.Exists(old))
			{
				File.Delete(old);
			}
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			// Still held by the exiting launcher: the next start removes it.
		}
	}
}

public static class ProcessWatch
{
	// Whether a program runs from inside the folder (the addon's CastleStoryPlus.exe, or the game's helper).
	public static bool IsRunningFrom(string folder)
	{
		string prefix = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
		foreach (Process process in Process.GetProcesses())
		{
			try
			{
				string? path = process.MainModule?.FileName;
				if (path != null && path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
			catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException || ex is NotSupportedException)
			{
				// A system process that cannot be looked into is not the addon.
			}
			finally
			{
				process.Dispose();
			}
		}
		return false;
	}
}
