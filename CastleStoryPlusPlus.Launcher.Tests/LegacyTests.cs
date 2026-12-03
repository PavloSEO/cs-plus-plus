using NUnit.Framework;
using CastleStoryPlusPlus.Launcher.Core;

namespace CastleStoryPlusPlus.Launcher.Tests;

// SpiderHead Addon was renamed Castle Story++: old release assets are still read, and an old install is moved to the new names.
public class LegacyTests
{
	private static List<AddonRelease> Releases(string tag, params string[] assets)
	{
		string list = string.Join(",", assets.Select(a => "{\"name\":\"" + a + "\",\"browser_download_url\":\"https://example.com/" + tag + "/" + a + "\",\"size\":10}"));
		return ReleaseParser.Parse("[{\"tag_name\":\"" + tag + "\",\"draft\":false,\"prerelease\":false,\"html_url\":\"\",\"assets\":[" + list + "]}]");
	}

	[Test]
	public void ReleasesMadeBeforeTheRenameAreStillOffered()
	{
		List<AddonRelease> releases = Releases("v0.2.0", "SpiderHeadAddon-v0.2.0-windows.zip", "SpiderHeadAddon-Essentials-v0.2.0-windows.zip");
		Assert.That(ReleaseSelector.PickAddon(releases, Edition.Full, false)!.Package.Name, Is.EqualTo("SpiderHeadAddon-v0.2.0-windows.zip"));
		Assert.That(ReleaseSelector.PickAddon(releases, Edition.Essentials, false)!.Package.Name, Is.EqualTo("SpiderHeadAddon-Essentials-v0.2.0-windows.zip"));
	}

	[Test]
	public void TheNewNameIsPreferredWhenAReleaseHasBoth()
	{
		List<AddonRelease> releases = Releases("v0.3.0", "SpiderHeadAddon-v0.3.0-windows.zip", "CastleStoryPlusPlus-v0.3.0-windows.zip", "SpiderHeadLauncher.exe", "CastleStoryPlusPlusLauncher.exe");
		Assert.That(ReleaseSelector.PickAddon(releases, Edition.Full, false)!.Package.Name, Is.EqualTo("CastleStoryPlusPlus-v0.3.0-windows.zip"));
		Assert.That(ReleaseSelector.PickLauncher(releases, false)!.Value.Asset.Name, Is.EqualTo("CastleStoryPlusPlusLauncher.exe"));
	}

	[Test]
	public void TheOldLauncherNameIsStillALauncher()
	{
		Assert.That(ReleaseSelector.IsLauncher("SpiderHeadLauncher.exe"), Is.True);
		Assert.That(ReleaseSelector.IsLauncher("SpiderHeadLauncher-v0.2.1.exe"), Is.True);
		Assert.That(ReleaseSelector.IsLauncher("CastleStoryPlusPlusLauncher.exe"), Is.True);
		Assert.That(ReleaseSelector.IsLauncher("CastleStoryPlusLauncher.exe"), Is.False);
	}

	[Test]
	public void AnOldPackageNameOfAnotherVersionIsNotOffered()
	{
		Assert.That(ReleaseSelector.IsPackage("SpiderHeadAddon-v0.2.0-windows.zip", Edition.Full, new Version(0, 2, 0)), Is.True);
		Assert.That(ReleaseSelector.IsPackage("SpiderHeadAddon-v0.2.0-windows.zip", Edition.Full, new Version(0, 3, 0)), Is.False);
		Assert.That(ReleaseSelector.IsPackage("SpiderHeadAddon-v0.2.0-windows.zip", Edition.Essentials, new Version(0, 2, 0)), Is.False);
	}

	[Test]
	public void AZipMadeBeforeTheRenameIsUnpackedFromItsOldFolder()
	{
		using var box = new Sandbox();
		string root = box.Path_("zip\\SpiderHeadAddon-v0.2.0-windows");
		Sandbox.Write(Path.Combine(root, LegacyNames.PortDir, "CastleStoryPlus.exe"), "player");
		Assert.That(PackageLayout.FindPort(box.Path_("zip")), Is.EqualTo(Path.Combine(root, LegacyNames.PortDir)));
	}

	[Test]
	public void TheOldInstallFolderIsRenamedWithEverythingInIt()
	{
		using var box = new Sandbox();
		string game = box.Path_("game");
		string old = Path.Combine(game, LegacyNames.PortDir);
		Sandbox.Write(Path.Combine(old, "BepInEx", "config", "com.tricky12321.castlestoryplus.cfg"), "my settings");
		Sandbox.Write(Path.Combine(old, "BepInEx", "plugins", "DevTools", "DevTools.dll"), "devtools");
		Sandbox.Write(Path.Combine(old, "Content", "a.bundle"), "converted");
		var log = new List<string>();

		string? result = LegacyMigration.MoveInstall(old, game, log.Add);

		string target = Path.Combine(game, PackageLayout.PortDir);
		Assert.That(result, Is.EqualTo(target));
		Assert.That(Directory.Exists(old), Is.False);
		Assert.That(File.ReadAllText(Path.Combine(target, "BepInEx", "config", "com.tricky12321.castlestoryplus.cfg")), Is.EqualTo("my settings"));
		Assert.That(File.Exists(Path.Combine(target, "BepInEx", "plugins", "DevTools", "DevTools.dll")));
		Assert.That(File.ReadAllText(Path.Combine(target, "Content", "a.bundle")), Is.EqualTo("converted"));
		Assert.That(log, Has.Count.EqualTo(1));
	}

	[Test]
	public void TheOldFolderBesideTheGameIsFoundWhenNothingWasWrittenDown()
	{
		using var box = new Sandbox();
		string game = box.Path_("game");
		Sandbox.Write(Path.Combine(game, LegacyNames.PortDir, "CastleStoryPlus.exe"), "player");

		string? result = LegacyMigration.MoveInstall(null, game, _ => { });

		Assert.That(result, Is.EqualTo(Path.Combine(game, PackageLayout.PortDir)));
		Assert.That(File.Exists(Path.Combine(game, PackageLayout.PortDir, "CastleStoryPlus.exe")));
	}

	[Test]
	public void TheOldFolderOnAnotherDriveStaysOnItsDrive()
	{
		using var box = new Sandbox();
		string old = box.Path_("games2\\" + LegacyNames.PortDir + "\\");
		Sandbox.Write(Path.Combine(old, "CastleStoryPlus.exe"), "player");

		string? result = LegacyMigration.MoveInstall(old, box.Path_("game"), _ => { });

		Assert.That(result, Is.EqualTo(box.Path_("games2\\" + PackageLayout.PortDir)));
		Assert.That(File.Exists(Path.Combine(result!, "CastleStoryPlus.exe")));
	}

	[Test]
	public void WithBothFoldersTheNewOneIsUsedAndTheOldOneIsLeftAlone()
	{
		using var box = new Sandbox();
		string game = box.Path_("game");
		string old = Path.Combine(game, LegacyNames.PortDir);
		string target = Path.Combine(game, PackageLayout.PortDir);
		Sandbox.Write(Path.Combine(old, "old.txt"), "old");
		Sandbox.Write(Path.Combine(target, "new.txt"), "new");

		string? result = LegacyMigration.MoveInstall(old, game, _ => { });

		Assert.That(result, Is.EqualTo(target));
		Assert.That(File.Exists(Path.Combine(old, "old.txt")));
		Assert.That(File.Exists(Path.Combine(target, "new.txt")));
		Assert.That(File.Exists(Path.Combine(target, "old.txt")), Is.False);
	}

	[Test]
	public void AFolderTheUserNamedHimselfIsNotTouched()
	{
		using var box = new Sandbox();
		string custom = box.Path_("my-mods\\addon");
		Sandbox.Write(Path.Combine(custom, "CastleStoryPlus.exe"), "player");
		Sandbox.Write(Path.Combine(box.Path_("game"), LegacyNames.PortDir, "x.txt"), "x");

		Assert.That(LegacyMigration.MoveInstall(custom, box.Path_("game"), _ => { }), Is.EqualTo(custom));
		Assert.That(Directory.Exists(Path.Combine(box.Path_("game"), LegacyNames.PortDir)), "the folder beside the game is not used when another one was written down");
	}

	[Test]
	public void NothingToMoveChangesNothing()
	{
		using var box = new Sandbox();
		Directory.CreateDirectory(box.Path_("game"));
		Assert.That(LegacyMigration.MoveInstall(null, box.Path_("game"), _ => { }), Is.Null);
		Assert.That(LegacyMigration.MoveInstall(null, null, _ => { }), Is.Null);
		string fresh = Path.Combine(box.Path_("game"), PackageLayout.PortDir);
		Assert.That(LegacyMigration.MoveInstall(fresh, box.Path_("game"), _ => { }), Is.EqualTo(fresh));
	}

	[Test]
	public void ALockedOldFolderStaysInUse()
	{
		using var box = new Sandbox();
		string game = box.Path_("game");
		string old = Path.Combine(game, LegacyNames.PortDir);
		string held = Path.Combine(old, "CastleStoryPlus.exe");
		Sandbox.Write(held, "player");
		var log = new List<string>();

		// A running program holds its files, and Windows then refuses to rename the folder.
		using (var open = new FileStream(held, FileMode.Open, FileAccess.Read, FileShare.Read))
		{
			string? result = LegacyMigration.MoveInstall(old, game, log.Add);
			if (OperatingSystem.IsWindows())
			{
				Assert.That(result, Is.EqualTo(old));
				Assert.That(Directory.Exists(Path.Combine(game, PackageLayout.PortDir)), Is.False);
				Assert.That(log.Single(), Does.Contain("stays in use"));
			}
		}
	}

	[Test]
	public void TheLauncherSettingsMoveToTheNewFolderAndTheOldOneGoes()
	{
		using var box = new Sandbox();
		string oldHome = box.Path_("local\\SpiderHead\\Launcher");
		string newHome = box.Path_("local\\CastleStoryPlusPlus\\Launcher");
		Sandbox.Write(Path.Combine(oldHome, "state.json"), "{\"PreRelease\":true}");
		Sandbox.Write(Path.Combine(oldHome, "launcher.log"), "old log");

		Assert.That(LegacyMigration.MoveHome(oldHome, newHome, _ => { }), Is.True);

		Assert.That(File.ReadAllText(Path.Combine(newHome, "state.json")), Is.EqualTo("{\"PreRelease\":true}"));
		Assert.That(Directory.Exists(oldHome), Is.False);
		Assert.That(Directory.Exists(box.Path_("local\\SpiderHead")), Is.False, "the empty parent goes too");
	}

	[Test]
	public void ASettingsFileThatIsAlreadyThereIsNotOverwritten()
	{
		using var box = new Sandbox();
		string oldHome = box.Path_("local\\SpiderHead\\Launcher");
		string newHome = box.Path_("local\\CastleStoryPlusPlus\\Launcher");
		Sandbox.Write(Path.Combine(oldHome, "state.json"), "old");
		Sandbox.Write(Path.Combine(newHome, "state.json"), "new");

		Assert.That(LegacyMigration.MoveHome(oldHome, newHome, _ => { }), Is.False);
		Assert.That(File.ReadAllText(Path.Combine(newHome, "state.json")), Is.EqualTo("new"));
	}

	[Test]
	public void NoOldHomeChangesNothing()
	{
		using var box = new Sandbox();
		Assert.That(LegacyMigration.MoveHome(box.Path_("none"), box.Path_("new"), _ => { }), Is.False);
		Assert.That(Directory.Exists(box.Path_("new")), Is.False);
	}

	[Test]
	public void TheFirstInstallKeepsTheSettingsOfTheOldFolderBesideTheGame()
	{
		using var box = new Sandbox();
		string game = box.MakeGame("game", "data", out string manifest);
		Sandbox.Write(Path.Combine(game, LegacyNames.PortDir, "BepInEx", "config", "CastleStoryPlus.cfg"), "settings from before the rename");
		string port = box.MakePort("pkg", "v0.3.0", manifest);

		AddonInstaller.Install(new InstallRequest
		{
			StagedPort = port,
			Target = Path.Combine(game, PackageLayout.PortDir),
			GameDir = game,
			Version = "v0.3.0",
			Fingerprint = PackageLayout.Fingerprint(port),
			ManifestHash = FileHash.Sha256(System.Text.Encoding.UTF8.GetBytes(manifest))
		});

		Assert.That(File.ReadAllText(Path.Combine(game, PackageLayout.PortDir, "BepInEx", "config", "CastleStoryPlus.cfg")), Is.EqualTo("settings from before the rename"));
	}
}
