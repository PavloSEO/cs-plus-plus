using System.IO.Compression;
using NUnit.Framework;
using CastleStoryPlusPlus.Launcher.Core;

namespace CastleStoryPlusPlus.Launcher.Tests;

public class SettingsAndReportTests
{
	private const string Sample = "## Settings file\r\n\r\n[Economy]\r\n\r\n## Energy per firefly\r\n# Default value: 2\r\nEnergyMultiplier = 2\r\n\r\n[Horde]\r\n\r\nPopulationCap = 15\r\nStrengthMultiplier = 1\r\n";

	[Test]
	public void ReadsAndChangesAnEntryKeepingTheRest()
	{
		var cfg = new CfgFile(Sample);
		Assert.That(cfg.Get("Economy", "EnergyMultiplier"), Is.EqualTo("2"));
		Assert.That(cfg.Get("horde", "strengthmultiplier"), Is.EqualTo("1"));
		cfg.Set("Economy", "EnergyMultiplier", "3.5");
		Assert.That(cfg.ToString(), Is.EqualTo(Sample.Replace("EnergyMultiplier = 2", "EnergyMultiplier = 3.5")));
	}

	[Test]
	public void AddsAMissingEntryToItsSectionOrANewSection()
	{
		var cfg = new CfgFile(Sample);
		cfg.Set("Economy", "Other", "1");
		cfg.Set("Rain", "DaysBetween", "0");
		Assert.That(cfg.ToString(), Does.Contain("EnergyMultiplier = 2\r\nOther = 1\r\n\r\n[Horde]"));
		Assert.That(cfg.ToString(), Does.EndWith("[Rain]\r\n\r\nDaysBetween = 0\r\n"));
		Assert.That(new CfgFile(cfg.ToString()).Get("Rain", "DaysBetween"), Is.EqualTo("0"));
		Assert.That(cfg.Get("Horde", "Other"), Is.Null);
	}

	[Test]
	public void NumbersAreWrittenWithAPoint()
	{
		Assert.That(CfgFile.Number(1.25), Is.EqualTo("1.25"));
		Assert.That(CfgFile.ParseNumber("0.5"), Is.EqualTo(0.5));
		Assert.That(CfgFile.ParseNumber("x"), Is.Null);
	}

	[Test]
	public void ReportZipHasTheWordsInfoAndTheEndOfLongLogs()
	{
		string dir = Path.Combine(Path.GetTempPath(), "csr-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(dir);
		try
		{
			string log = Path.Combine(dir, "a.log");
			File.WriteAllText(log, new string('x', ProblemReport.LogTailBytes) + "END");
			byte[] zip = ProblemReport.Pack("It broke", new Dictionary<string, string> { ["version"] = "v1" }, new[] { new ProblemReport.Attachment("launcher.log", log), new ProblemReport.Attachment("gone.log", Path.Combine(dir, "none")) });
			using var archive = new ZipArchive(new MemoryStream(zip));
			Assert.That(archive.Entries.Select(e => e.Name), Is.EqualTo(new[] { "report.txt", "info.json", "launcher.log" }));
			using var reader = new StreamReader(archive.GetEntry("launcher.log")!.Open());
			string text = reader.ReadToEnd();
			Assert.That(text.Length, Is.EqualTo(ProblemReport.LogTailBytes));
			Assert.That(text, Does.EndWith("END"));
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}

	[Test]
	public void IssueUrlCarriesTitleBodyAndTheZipName()
	{
		string url = ProblemReport.IssueUrl("Crash on load\nmore words", "v0.3.0-rc6", "report-1.zip");
		Assert.That(url, Does.StartWith(ProblemReport.IssuesUrl + "?title=Crash%20on%20load&body="));
		Assert.That(Uri.UnescapeDataString(url), Does.Contain("drop report-1.zip here"));
	}
}
