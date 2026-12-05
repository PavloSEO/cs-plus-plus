using CastleStoryPlusPlus.Launcher.Core;

namespace CastleStoryPlusPlus.Launcher;

// --dry-run <folder>: looks at everything an update would look at, and changes nothing: no download of the package, no
// install, no shortcut, no registry. The game folder and the game's files are only read.
internal static class DryRun
{
	public static async Task<int> Run(string folder, Options options)
	{
		Directory.CreateDirectory(folder);
		void Say(string text)
		{
			Console.WriteLine(text);
			Log.Write(text);
		}

		string? game = Paths.RegisteredGameDir() ?? Paths.SteamGameDir();
		Say("game folder: " + (game ?? "not found"));
		string target = Path.Combine(folder, PackageLayout.PortDir);
		Say("addon folder (would be): " + target + (Directory.Exists(target) ? " (exists)" : ""));
		bool pre = ReleaseChannel.IncludePrerelease(Paths.OwnInformationalVersion, false, options.Pre);
		using var source = new GitHubReleaseSource(Paths.OwnVersion.ToString());
		UpdateSource mode = UpdateSources.Parse(LauncherState.Load(Paths.StateFile).Source);
		Say("download source: " + UpdateSources.Label(mode));
		var mirror = new MirroredReleaseSource(source, mode);
		var service = new UpdateService(mirror, _ => false);
		CheckResult check = await service.CheckAsync(target, PackageLayout.InstalledEdition(target), pre, CancellationToken.None);
		Say("releases" + (mirror.ListFromMirror ? " on the mirror (GitHub did not answer): " : " on GitHub: ") + check.Releases.Count);
		if (check.Latest == null)
		{
			Say("no release has a CastleStoryPlusPlus-v*-windows.zip package");
			return 2;
		}
		Say("newest addon release: " + check.Latest.Release.Tag + " (" + check.Latest.Package.Name + ", " + check.Latest.Package.Size / 1048576 + " MB)");
		Say("SHA256SUMS: " + (check.Latest.Sums != null ? "yes" : "no") + ", game-files-windows.sha256: " + (check.Latest.Manifest != null ? "yes" : "no"));
		Say("installed: " + (check.InstalledTag ?? "none") + ", update available: " + check.UpdateAvailable);
		if (game != null && check.Latest.Manifest != null)
		{
			List<string>? problems = await service.CheckGameAsync(check.Latest, game, new LauncherState(), null, CancellationToken.None);
			Say("game against " + check.Latest.Release.Tag + ": " + (problems is { Count: > 0 } ? "does not fit (" + problems.Count + " files differ, first: " + problems[0] + ")" : "fits"));
		}
		(AddonRelease Release, ReleaseAsset Asset)? pick = ReleaseSelector.PickLauncher(check.Releases, pre);
		Say("mirror of the package: " + (MirrorRules.MirrorUrl(check.Latest.Package.Url) ?? "none"));
		Say("launcher asset: " + (pick == null ? "none in any release" : pick.Value.Asset.Name + " in " + pick.Value.Release.Tag));
		Say("dry run: nothing was installed or changed");
		return 0;
	}
}
