using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace CastleStoryPlusPlus.Launcher.Core;

// "Report a problem": the player's words, a voice note if they recorded one, and the logs, as one zip saved on this PC,
// and a new GitHub issue opened in the browser with the words filled in; the player drops the zip onto the issue (GitHub
// takes zips up to 25 MB). Nothing goes to any other server.
public static class ProblemReport
{
	public const string IssuesUrl = "https://github.com/PavloSEO/CastleStoryPlusPlus/issues/new";

	// What a GitHub attachment takes; logs are cut to their last part so a report stays under it.
	public const long MaxBytes = 20 * 1024 * 1024;
	public const int LogTailBytes = 3 * 1024 * 1024;

	public sealed record Attachment(string Name, string Path);

	public static byte[] Pack(string text, IDictionary<string, string> info, IEnumerable<Attachment> files)
	{
		using var stream = new MemoryStream();
		using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
		{
			Write(zip, "report.txt", Encoding.UTF8.GetBytes(text));
			Write(zip, "info.json", JsonSerializer.SerializeToUtf8Bytes(info, new JsonSerializerOptions { WriteIndented = true }));
			foreach (Attachment file in files)
			{
				byte[]? data = ReadShared(file.Path, file.Name.EndsWith(".log", StringComparison.OrdinalIgnoreCase) ? LogTailBytes : (int)MaxBytes);
				if (data != null)
				{
					Write(zip, file.Name, data);
				}
			}
		}
		return stream.ToArray();
	}

	// The file even while the game or the launcher writes it; of a long one, its end.
	public static byte[]? ReadShared(string path, int most)
	{
		try
		{
			using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
			long start = Math.Max(0, file.Length - most);
			file.Seek(start, SeekOrigin.Begin);
			var data = new byte[file.Length - start];
			file.ReadExactly(data);
			return data;
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			return null;
		}
	}


	// A new GitHub issue with the words filled in; the player sends it from the browser (no token here).
	public static string IssueUrl(string text, string version, string? zipName)
	{
		string first = text.Trim().Split('\n')[0].Trim();
		string title = first.Length > 80 ? first[..80] : first;
		string body = text.Trim() + "\n\n---\nVersion: " + version + (zipName != null ? "\n\nLogs: drop " + zipName + " here (it is open in Explorer)." : "");
		// A long text would make a URL the browser cuts off.
		if (body.Length > 4000)
		{
			body = body[..4000] + "...";
		}
		return IssuesUrl + "?title=" + Uri.EscapeDataString(title) + "&body=" + Uri.EscapeDataString(body);
	}

	private static void Write(ZipArchive zip, string name, byte[] data)
	{
		using Stream entry = zip.CreateEntry(name, CompressionLevel.Optimal).Open();
		entry.Write(data);
	}
}
