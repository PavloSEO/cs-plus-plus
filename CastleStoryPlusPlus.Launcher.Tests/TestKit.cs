using System.IO.Compression;
using CastleStoryPlusPlus.Launcher.Core;

namespace CastleStoryPlusPlus.Launcher.Tests;

// Fake games and packages in a temp folder.
internal sealed class Sandbox : IDisposable
{
	public string Root { get; } = Path.Combine(Path.GetTempPath(), "sh-launcher-test-" + Guid.NewGuid().ToString("N"));

	public Sandbox()
	{
		Directory.CreateDirectory(Root);
		AddonInstaller.RetryAttempts = 1;
		AddonInstaller.RetryDelayMs = 0;
	}

	// Tests write paths the Windows way; on another system "\\" becomes its separator.
	public string Path_(string name)
	{
		return Path.Combine(Root, name.Replace('\\', Path.DirectorySeparatorChar));
	}

	public static void Write(string path, string text)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllText(path, text);
	}

	// A Castle Story folder whose Castle Story_Data holds one file; returns the manifest that fits it.
	public string MakeGame(string name, string content, out string manifest)
	{
		string game = Path_(name);
		Write(Path.Combine(game, "Castle Story.exe"), "exe");
		Write(Path.Combine(game, "Castle Story_Data", "level0"), content);
		manifest = FileHash.Sha256(System.Text.Encoding.UTF8.GetBytes(content)) + "  level0\n";
		return game;
	}

	// The unpacked port of a release: player, first-start installer with its manifest, BepInEx with the mod.
	public string MakePort(string name, string version, string manifest, string player = "player-1", string mod = "mod-1")
	{
		string port = Path.Combine(Path_(name), PackageLayout.PortDir);
		Write(Path.Combine(port, "CastleStoryPlus.exe"), player);
		Write(Path.Combine(port, "CastleStoryPlus_Data", "globalgamemanagers"), player);
		Write(Path.Combine(port, "Installer", "game-files.sha256"), manifest);
		Write(Path.Combine(port, "Installer", "CastleStoryPlus.Port.dll"), "converter-1");
		Write(Path.Combine(port, "BepInEx", "plugins", "CastleStoryPlus", "CastleStoryPlus.dll"), mod);
		Write(Path.Combine(port, "BepInEx", "plugins", "CastleStoryPlus", "version.txt"), version);
		Write(Path.Combine(port, "BepInEx", "config", "CastleStoryPlus.cfg"), "default settings");
		return port;
	}

	// What the addon's first start adds: converted data and Content with its installed.sha256.
	public static void SimulateFirstStart(string target, string manifest)
	{
		string content = Path.Combine(target, "Content");
		Write(Path.Combine(content, "a.bundle"), "bundle-bytes");
		Write(Path.Combine(content, "installed.sha256"), "manifest " + FileHash.Sha256(System.Text.Encoding.UTF8.GetBytes(manifest)) + "\n" + FileHash.Sha256(Path.Combine(content, "a.bundle")) + " 12 a.bundle\n");
		Write(Path.Combine(target, "CastleStoryPlus_Data", "Managed", "Assembly-CSharp.dll"), "patched game code");
	}

	// A release zip of the port, laid out as tools/package-windows.ps1 makes it.
	public string MakeZip(string name, string version, string manifest, string player = "player-1", string mod = "mod-1")
	{
		string port = MakePort(name + "-src\\CastleStoryPlusPlus-" + version + "-windows", version, manifest, player, mod);
		string zip = Path_(name + ".zip");
		ZipFile.CreateFromDirectory(Path.GetDirectoryName(Path.GetDirectoryName(port))!, zip, CompressionLevel.Fastest, false);
		return zip;
	}

	public void Dispose()
	{
		try
		{
			Directory.Delete(Root, true);
		}
		catch (IOException)
		{
			// Left in the temp folder.
		}
	}
}

internal sealed class FakeSource : IReleaseSource
{
	public string ReleasesJson = "[]";

	public Dictionary<string, string> Files = new Dictionary<string, string>();

	public Dictionary<string, string> Texts = new Dictionary<string, string>();

	public List<string> Downloads = new List<string>();

	public List<string> TextsAsked = new List<string>();

	// GitHub is out of reach: its release list and every github.com address fail.
	public bool GitHubDown;

	public Task<string> GetReleasesJsonAsync(CancellationToken cancel)
	{
		if (GitHubDown)
		{
			throw new HttpRequestException("no route to GitHub");
		}
		return Task.FromResult(ReleasesJson);
	}

	public Task<string> GetTextAsync(string url, CancellationToken cancel)
	{
		TextsAsked.Add(url);
		Refuse(url);
		return Task.FromResult(Texts[url]);
	}

	private void Refuse(string url)
	{
		if (GitHubDown && url.StartsWith("https://github.com/", StringComparison.Ordinal))
		{
			throw new HttpRequestException("no route to GitHub");
		}
	}

	public Task DownloadAsync(string url, string path, IProgress<double>? progress, CancellationToken cancel)
	{
		Downloads.Add(url);
		Refuse(url);
		File.Copy(Files[url], path, true);
		return Task.CompletedTask;
	}
}
