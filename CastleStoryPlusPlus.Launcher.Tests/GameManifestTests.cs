using NUnit.Framework;
using CastleStoryPlusPlus.Launcher.Core;

namespace CastleStoryPlusPlus.Launcher.Tests;

public class GameManifestTests
{
	private static string Hash(string text)
	{
		return FileHash.Sha256(System.Text.Encoding.UTF8.GetBytes(text));
	}

	[Test]
	public void AMatchingInstallHasNoProblems()
	{
		using var box = new Sandbox();
		string data = box.Path_("data");
		Sandbox.Write(Path.Combine(data, "a.bin"), "a");
		Sandbox.Write(Path.Combine(data, "Managed", "b.dll"), "b");
		GameManifest manifest = GameManifest.Parse(Hash("a") + "  a.bin\n" + Hash("b") + "  Managed/b.dll\n");
		Assert.That(manifest.Verify(data, null, CancellationToken.None), Is.Empty);
	}

	[Test]
	public void ChangedAndMissingFilesAreNamed()
	{
		using var box = new Sandbox();
		string data = box.Path_("data");
		Sandbox.Write(Path.Combine(data, "a.bin"), "changed");
		GameManifest manifest = GameManifest.Parse(Hash("a") + "  a.bin\r\n" + Hash("b") + "  gone.bin\r\n");
		Assert.That(manifest.Verify(data, null, CancellationToken.None), Is.EqualTo(new[] { "changed a.bin", "missing gone.bin" }));
	}

	[Test]
	public void AManagedFileChangedByAModPassesWhenItsOriginalIsKept()
	{
		using var box = new Sandbox();
		string data = box.Path_("data");
		Sandbox.Write(Path.Combine(data, "Managed", "b.dll"), "patched by a mod");
		Sandbox.Write(Path.Combine(data, "Managed.orig", "b.dll"), "b");
		GameManifest manifest = GameManifest.Parse(Hash("b") + "  Managed/b.dll\n");
		Assert.That(manifest.Verify(data, null, CancellationToken.None), Is.Empty);
	}

	[Test]
	public void TheStampChangesWhenAFileDoes()
	{
		using var box = new Sandbox();
		string data = box.Path_("data");
		Sandbox.Write(Path.Combine(data, "a.bin"), "a");
		GameManifest manifest = GameManifest.Parse(Hash("a") + "  a.bin\n");
		string before = manifest.Stamp(data);
		Assert.That(manifest.Stamp(data), Is.EqualTo(before));
		Sandbox.Write(Path.Combine(data, "a.bin"), "a longer file");
		Assert.That(manifest.Stamp(data), Is.Not.EqualTo(before));
	}

	[Test]
	public void ContentCheckReadsTheInstalledList()
	{
		using var box = new Sandbox();
		string content = box.Path_("Content");
		Sandbox.Write(Path.Combine(content, "x.bundle"), "12345");
		Sandbox.Write(Path.Combine(content, "installed.sha256"), "manifest abc\n" + Hash("12345") + " 5 x.bundle\n");
		Assert.That(ContentFiles.ManifestHash(content), Is.EqualTo("abc"));
		Assert.That(ContentFiles.IsComplete(content), Is.True);
		File.Delete(Path.Combine(content, "x.bundle"));
		Assert.That(ContentFiles.IsComplete(content), Is.False);
	}
}
