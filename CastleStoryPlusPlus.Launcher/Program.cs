using System.Diagnostics;
using System.Runtime.InteropServices;
using CastleStoryPlusPlus.Launcher.Core;

namespace CastleStoryPlusPlus.Launcher;

internal static class Program
{
	[DllImport("kernel32.dll")]
	private static extern bool AttachConsole(int processId);

	[STAThread]
	private static int Main(string[] args)
	{
		var options = Options.Parse(args);
		if (options.DryRun == null && options.Screenshot == null)
		{
			// The launcher's folder before the rename to Castle Story++: its settings are carried over first.
			LegacyMigration.MoveHome(Paths.LegacyHome, Paths.Home, text => Debug.WriteLine(text));
		}
		Log.FilePath = options.DryRun != null ? Path.Combine(options.DryRun, "launcher-dry-run.log") : options.Screenshot != null ? Path.Combine(Path.GetTempPath(), "CastleStoryPlusPlusLauncher-screenshot.log") : Paths.LogFile;
		Log.Write(Branding.LauncherName + " " + Paths.OwnVersion + " " + string.Join(" ", args));

		Lang.Russian = Lang.DefaultRussian(LauncherState.Load(Paths.StateFile).Language);

		if (options.Screenshot != null)
		{
			ApplicationConfiguration.Initialize();
			if (options.Sample == "report")
			{
				using var report = new ReportForm(@"C:\nowhere");
				report.Opacity = 0;
				report.ShowInTaskbar = false;
				report.Show();
				Application.DoEvents();
				using var shot = new Bitmap(report.Width, report.Height);
				report.DrawToBitmap(shot, new Rectangle(0, 0, report.Width, report.Height));
				shot.Save(options.Screenshot, System.Drawing.Imaging.ImageFormat.Png);
				return 0;
			}
			using var form = new MainForm(options);
			form.ShowSample(options.Sample);
			using Bitmap picture = form.Render(new Size(1160, 780));
			picture.Save(options.Screenshot, System.Drawing.Imaging.ImageFormat.Png);
			return 0;
		}

		if (options.DryRun != null)
		{
			AttachConsole(-1);
			return DryRun.Run(options.DryRun, options).GetAwaiter().GetResult();
		}

		// The first start copies the launcher to its own folder and runs from there, so it can be updated and
		// the download in Downloads can go.
		if (!options.NoSelfInstall && !string.Equals(Path.GetFullPath(Paths.OwnExe), Path.GetFullPath(Paths.InstalledExe), StringComparison.OrdinalIgnoreCase))
		{
			if (CopyToHome())
			{
				Process.Start(new ProcessStartInfo(Paths.InstalledExe, string.Join(" ", args.Select(Quote))) { UseShellExecute = false });
				return 0;
			}
		}

		// One launcher at a time; a launcher that has just updated itself waits for the old one to leave.
		using var mutex = new Mutex(false, "CastleStoryPlusPlusLauncher-" + Environment.UserName);
		bool owned;
		try
		{
			owned = mutex.WaitOne(options.AfterUpdate ? 10000 : 0);
		}
		catch (AbandonedMutexException)
		{
			owned = true;
		}
		if (!owned)
		{
			MessageBox.Show(Lang.T("{0} is already open.", Branding.LauncherName), Branding.LauncherName, MessageBoxButtons.OK, MessageBoxIcon.Information);
			return 0;
		}

		SelfUpdate.CleanUp(Paths.OwnExe);
		ApplicationConfiguration.Initialize();
		try
		{
			Application.Run(new MainForm(options));
		}
		finally
		{
			mutex.ReleaseMutex();
		}
		return 0;
	}

	private static bool CopyToHome()
	{
		try
		{
			Directory.CreateDirectory(Paths.Home);
			File.Copy(Paths.OwnExe, Paths.InstalledExe, true);
			return true;
		}
		catch (IOException ex)
		{
			// The installed one is running (or locked): this one just runs from where it is.
			Log.Write("could not copy the launcher to " + Paths.Home + ": " + ex.Message);
			return false;
		}
	}

	private static string Quote(string value)
	{
		return value.Contains(' ') ? "\"" + value + "\"" : value;
	}
}

internal sealed class Options
{
	public string? DryRun { get; private set; }

	public bool NoSelfInstall { get; private set; }

	public bool Uninstall { get; private set; }

	public bool AfterUpdate { get; private set; }

	// From the game's "Update and restart": install the newest release at once, after the game has closed.
	public bool Update { get; private set; }

	public bool Pre { get; private set; }

	// --screenshot <file.png> [--sample ready|update|downloading|error|settings|report]: renders the window with made-up data and exits (no network).
	public string? Screenshot { get; private set; }

	public string Sample { get; private set; } = "ready";

	public bool Restart { get; private set; }

	public int WaitPid { get; private set; }

	public static Options Parse(string[] args)
	{
		var options = new Options();
		for (int i = 0; i < args.Length; i++)
		{
			switch (args[i])
			{
				case "--dry-run":
					options.DryRun = i + 1 < args.Length ? args[++i] : Path.Combine(Path.GetTempPath(), "CastleStoryPlusPlusLauncher-dry-run");
					break;
				case "--no-self-install":
					options.NoSelfInstall = true;
					break;
				case "--uninstall":
					options.Uninstall = true;
					break;
				case "--after-update":
					options.AfterUpdate = true;
					break;
				case "--update":
					options.Update = true;
					break;
				case "--screenshot":
					options.Screenshot = i + 1 < args.Length ? args[++i] : "launcher.png";
					break;
				case "--sample":
					options.Sample = i + 1 < args.Length ? args[++i] : "ready";
					break;
				case "--pre":
					options.Pre = true;
					break;
				case "--restart":
					options.Restart = true;
					break;
				case "--wait-pid":
					options.WaitPid = i + 1 < args.Length && int.TryParse(args[++i], out int pid) ? pid : 0;
					break;
				default:
					// --tag and --edition from the game's update are accepted: the newest release of the installed edition is taken.
					if ((args[i] == "--tag" || args[i] == "--edition") && i + 1 < args.Length)
					{
						i++;
					}
					break;
			}
		}
		return options;
	}
}
