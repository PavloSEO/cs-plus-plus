using System.IO.Compression;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace CastleStoryPlusPlus.Launcher.Core;

// "Report a problem": the player's words, a voice note if they recorded one, and the logs, as one zip sent to the
// report inbox on spiderhead.dev (kept there for a few days). No key in the launcher: the inbox takes zips from anyone,
// limited in size and rate.
public static class ProblemReport
{
	public const string InboxUrl = "https://spiderhead.dev/api/cs-reports";
	public const string IssuesUrl = "https://github.com/PavloSEO/cs-plus-plus/issues/new";

	// What the inbox takes; logs are cut to their last part so a report stays under it.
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

	// Sends the zip; the inbox answers with the report's id.
	public static async Task<string> SendAsync(HttpClient http, byte[] zip, CancellationToken cancel)
	{
		if (zip.Length > MaxBytes)
		{
			throw new InvalidDataException("the report is too big (" + zip.Length / 1048576 + " MB)");
		}
		using var content = new ByteArrayContent(zip);
		content.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
		using HttpResponseMessage response = await http.PostAsync(InboxUrl, content, cancel).ConfigureAwait(false);
		string answer = (await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(false)).Trim();
		if (!response.IsSuccessStatusCode)
		{
			throw new HttpRequestException("the report inbox answered " + (int)response.StatusCode + (answer.Length > 0 && answer.Length < 200 ? ": " + answer : ""));
		}
		return answer;
	}

	// A new GitHub issue with the words filled in; the player sends it from the browser (no token here).
	public static string IssueUrl(string text, string version, string? reportId)
	{
		string first = text.Trim().Split('\n')[0].Trim();
		string title = first.Length > 80 ? first[..80] : first;
		string body = text.Trim() + "\n\n---\nVersion: " + version + (reportId != null ? "\nReport with logs: " + reportId : "");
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
