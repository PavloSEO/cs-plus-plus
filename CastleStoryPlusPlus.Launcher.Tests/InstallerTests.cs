using NUnit.Framework;
using CastleStoryPlusPlus.Launcher.Core;

namespace CastleStoryPlusPlus.Launcher.Tests;

public class InstallerTests
{
	private static InstallRequest Request(string port, string target, string game, string version, string manifest, string fingerprint)
	{
		return new InstallRequest
		{
			StagedPort = port,
			Target = target,
			GameDir = game,
			Version = version,
			Fingerprint = fingerprint,
			ManifestHash = FileHash.Sha256(System.Text.Encoding.UTF8.GetBytes(manifest))
		};
	}

	[Test]
	public void FirstInstallPutsThePackageInPlace()
	{
		using var box = new Sandbox();
		string game = box.MakeGame("game", "data", out string manifest);
		string port = box.MakePort("pkg1", "v0.3.0", manifest);
		string target = box.Path_("addon");

		InstallResult result = AddonInstaller.Install(Request(port, target, game, "v0.3.0", manifest, PackageLayout.Fingerprint(port)));

		Assert.That(File.Exists(Path.Combine(target, "CastleStoryPlus.exe")));
		Assert.That(PackageLayout.InstalledVersion(target), Is.EqualTo("v0.3.0"));
		Assert.That(File.ReadAllText(Path.Combine(target, "game-folder.txt")), Is.EqualTo(game));
		Assert.That(AddonInstaller.ReadRecord(target)!.Version, Is.EqualTo("v0.3.0"));
		Assert.That(result.KeptContent, Is.False);
		Assert.That(Directory.Exists(target + ".old"), Is.False);
		Assert.That(Directory.Exists(target + ".new"), Is.False);
	}

	[Test]
	public void UpdateKeepsSettingsAndPluginsThePackageDoesNotHave()
	{
		using var box = new Sandbox();
		string game = box.MakeGame("game", "data", out string manifest);
		string target = box.Path_("addon");
		string first = box.MakePort("pkg1", "v0.2.0", manifest);
		AddonInstaller.Install(Request(first, target, game, "v0.2.0", manifest, PackageLayout.Fingerprint(first)));
		Sandbox.Write(Path.Combine(target, "BepInEx", "config", "CastleStoryPlus.cfg"), "my settings");
		Sandbox.Write(Path.Combine(target, "BepInEx", "plugins", "DevTools", "DevTools.dll"), "devtools");

		string second = box.MakePort("pkg2", "v0.3.0", manifest, mod: "mod-2");
		AddonInstaller.Install(Request(second, target, game, "v0.3.0", manifest, PackageLayout.Fingerprint(second)));

		Assert.That(File.ReadAllText(Path.Combine(target, "BepInEx", "config", "CastleStoryPlus.cfg")), Is.EqualTo("my settings"));
		Assert.That(File.ReadAllText(Path.Combine(target, "BepInEx", "plugins", "DevTools", "DevTools.dll")), Is.EqualTo("devtools"));
		Assert.That(File.ReadAllText(Path.Combine(target, "BepInEx", "plugins", "CastleStoryPlus", "CastleStoryPlus.dll")), Is.EqualTo("mod-2"), "the mod is the new one");
		Assert.That(PackageLayout.InstalledVersion(target), Is.EqualTo("v0.3.0"));
	}

	[Test]
	public void ContentIsKeptWhenThePlayerTheConverterAndTheManifestAreTheSame()
	{
		using var box = new Sandbox();
		string game = box.MakeGame("game", "data", out string manifest);
		string target = box.Path_("addon");
		string first = box.MakePort("pkg1", "v0.2.0", manifest);
		AddonInstaller.Install(Request(first, target, game, "v0.2.0", manifest, PackageLayout.Fingerprint(first)));
		Sandbox.SimulateFirstStart(target, manifest);

		string second = box.MakePort("pkg2", "v0.3.0", manifest, mod: "mod-2");
		InstallResult result = AddonInstaller.Install(Request(second, target, game, "v0.3.0", manifest, PackageLayout.Fingerprint(second)));

		Assert.That(result.KeptContent, Is.True, result.KeepReason);
		Assert.That(File.ReadAllText(Path.Combine(target, "Content", "a.bundle")), Is.EqualTo("bundle-bytes"));
		Assert.That(File.Exists(Path.Combine(target, "CastleStoryPlus_Data", "Managed", "Assembly-CSharp.dll")), "the converted game code stays");
		Assert.That(File.ReadAllText(Path.Combine(target, "BepInEx", "plugins", "CastleStoryPlus", "CastleStoryPlus.dll")), Is.EqualTo("mod-2"));
	}

	[Test]
	public void ContentIsMadeAgainWhenThePlayerChanged()
	{
		using var box = new Sandbox();
		string game = box.MakeGame("game", "data", out string manifest);
		string target = box.Path_("addon");
		string first = box.MakePort("pkg1", "v0.2.0", manifest);
		AddonInstaller.Install(Request(first, target, game, "v0.2.0", manifest, PackageLayout.Fingerprint(first)));
		Sandbox.SimulateFirstStart(target, manifest);

		string second = box.MakePort("pkg2", "v0.3.0", manifest, player: "player-2");
		InstallResult result = AddonInstaller.Install(Request(second, target, game, "v0.3.0", manifest, PackageLayout.Fingerprint(second)));

		Assert.That(result.KeptContent, Is.False);
		Assert.That(Directory.Exists(Path.Combine(target, "Content")), Is.False);
		Assert.That(File.Exists(Path.Combine(target, "CastleStoryPlus_Data", "Managed", "Assembly-CSharp.dll")), Is.False);
	}

	[Test]
	public void FingerprintIgnoresTheModAndBepInExButNotThePlayer()
	{
		using var box = new Sandbox();
		string a = box.MakePort("a", "v0.2.0", "m", mod: "mod-1");
		string b = box.MakePort("b", "v0.3.0", "m", mod: "mod-2");
		string c = box.MakePort("c", "v0.3.0", "m", player: "player-2");
		string d = box.MakePort("d", "v0.3.0", "other manifest");
		Assert.That(PackageLayout.Fingerprint(a), Is.EqualTo(PackageLayout.Fingerprint(b)));
		Assert.That(PackageLayout.Fingerprint(a), Is.Not.EqualTo(PackageLayout.Fingerprint(c)));
		Assert.That(PackageLayout.Fingerprint(a), Is.Not.EqualTo(PackageLayout.Fingerprint(d)));
	}

	// Only Windows refuses to move a folder with an open file in it.
	[Test]
	[Platform("Win")]
	public void AFolderHeldOpenFailsTheSwapAndTheInstalledVersionStays()
	{
		using var box = new Sandbox();
		string game = box.MakeGame("game", "data", out string manifest);
		string target = box.Path_("addon");
		string first = box.MakePort("pkg1", "v0.2.0", manifest);
		AddonInstaller.Install(Request(first, target, game, "v0.2.0", manifest, PackageLayout.Fingerprint(first)));

		string second = box.MakePort("pkg2", "v0.3.0", manifest, mod: "mod-2");
		using (new FileStream(Path.Combine(target, "CastleStoryPlus.exe"), FileMode.Open, FileAccess.Read, FileShare.None))
		{
			Assert.Throws<IOException>(() => AddonInstaller.Install(Request(second, target, game, "v0.3.0", manifest, PackageLayout.Fingerprint(second))));
		}

		Assert.That(PackageLayout.InstalledVersion(target), Is.EqualTo("v0.2.0"));
		Assert.That(File.ReadAllText(Path.Combine(target, "BepInEx", "plugins", "CastleStoryPlus", "CastleStoryPlus.dll")), Is.EqualTo("mod-1"));
	}

	[Test]
	public void AnInterruptedSwapLeavesOnlyOldAndItComesBackBeforeAnythingIsCleaned()
	{
		using var box = new Sandbox();
		string game = box.MakeGame("game", "data", out string manifest);
		string target = box.Path_("addon");
		string first = box.MakePort("pkg1", "v0.2.0", manifest);
		AddonInstaller.Install(Request(first, target, game, "v0.2.0", manifest, PackageLayout.Fingerprint(first)));
		Sandbox.Write(Path.Combine(target, "BepInEx", "config", "CastleStoryPlus.cfg"), "my settings");
		Sandbox.Write(Path.Combine(target, "BepInEx", "plugins", "DevTools", "DevTools.dll"), "devtools");
		Directory.Move(target, target + ".old");

		string second = box.MakePort("pkg2", "v0.3.0", manifest, mod: "mod-2");
		AddonInstaller.Install(Request(second, target, game, "v0.3.0", manifest, PackageLayout.Fingerprint(second)));

		Assert.That(File.ReadAllText(Path.Combine(target, "BepInEx", "config", "CastleStoryPlus.cfg")), Is.EqualTo("my settings"));
		Assert.That(File.ReadAllText(Path.Combine(target, "BepInEx", "plugins", "DevTools", "DevTools.dll")), Is.EqualTo("devtools"));
		Assert.That(PackageLayout.InstalledVersion(target), Is.EqualTo("v0.3.0"));
		Assert.That(Directory.Exists(target + ".old"), Is.False);
	}

	[Test]
	public void APackageWithoutThePlayerIsRefused()
	{
		using var box = new Sandbox();
		string empty = Path.Combine(box.Root, "empty");
		Directory.CreateDirectory(empty);
		Assert.Throws<InvalidDataException>(() => AddonInstaller.Install(Request(empty, box.Path_("addon"), box.Root, "v1", "m", "f")));
	}

	[Test]
	public void TheSettingsOfACastleStoryPlusPortBesideTheGameCarryOverOnAFirstInstall()
	{
		using var box = new Sandbox();
		string game = box.MakeGame("game", "data", out string manifest);
		Sandbox.Write(Path.Combine(game, "CastleStoryPlus-Unity6", "BepInEx", "config", "CastleStoryPlus.cfg"), "upstream settings");
		string port = box.MakePort("pkg1", "v0.3.0", manifest);
		AddonInstaller.Install(Request(port, box.Path_("addon"), game, "v0.3.0", manifest, PackageLayout.Fingerprint(port)));
		Assert.That(File.ReadAllText(Path.Combine(box.Path_("addon"), "BepInEx", "config", "CastleStoryPlus.cfg")), Is.EqualTo("upstream settings"));
	}

	[Test]
	public void TheLauncherReplacesItselfByRenaming()
	{
		using var box = new Sandbox();
		string exe = box.Path_("launcher.exe");
		string fresh = box.Path_("launcher.new");
		File.WriteAllText(exe, "old");
		File.WriteAllText(fresh, "new");
		SelfUpdate.Replace(exe, fresh);
		Assert.That(File.ReadAllText(exe), Is.EqualTo("new"));
		Assert.That(File.ReadAllText(exe + ".old"), Is.EqualTo("old"));
		SelfUpdate.CleanUp(exe);
		Assert.That(File.Exists(exe + ".old"), Is.False);
	}
}
