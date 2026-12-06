using System.Diagnostics;
using CastleStoryPlusPlus.Launcher.Core;

namespace CastleStoryPlusPlus.Launcher;

// "Report a problem": what happened, a voice note if wanted, the logs; sent to the report inbox and, if asked, a GitHub
// issue opened in the browser with the words filled in.
internal sealed class ReportForm : Form
{
	private readonly TextBox _text = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BackColor = Theme.Background, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle, Font = new Font(Theme.FontName, 10f) };
	private readonly ThemedButton _record = new ThemedButton { Text = Lang.T("Record a voice note"), Kind = ButtonKind.Quiet, Size = new Size(190, 32) };
	private readonly Label _voice = new Label { AutoSize = true, ForeColor = Theme.Muted, Margin = new Padding(8, 9, 0, 0) };
	private readonly CheckBox _logs = new CheckBox { Text = Lang.T("Attach the logs (launcher.log, LogOutput.log; they show folder names on this PC)"), Checked = true, AutoSize = true, FlatStyle = FlatStyle.Flat, ForeColor = Theme.Text };
	private readonly CheckBox _issue = new CheckBox { Text = Lang.T("Also open a GitHub issue in the browser"), AutoSize = true, FlatStyle = FlatStyle.Flat, ForeColor = Theme.Text };
	private readonly Label _status = new Label { Dock = DockStyle.Fill, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleLeft };
	private readonly ThemedButton _send = new ThemedButton { Text = Lang.T("Send"), Kind = ButtonKind.Primary, Size = new Size(120, 36) };
	private readonly ThemedButton _close = new ThemedButton { Text = Lang.T("Close"), Kind = ButtonKind.Quiet, Size = new Size(100, 36) };
	private readonly System.Windows.Forms.Timer _tick = new System.Windows.Forms.Timer { Interval = 500 };
	private readonly VoiceRecorder _recorder = new VoiceRecorder();
	private readonly Stopwatch _recorded = new Stopwatch();
	private readonly string _installDir;
	private readonly string _voiceFile = Path.Combine(Path.GetTempPath(), "CastleStoryPlusPlus-voice.wav");
	private bool _hasVoice;

	public ReportForm(string installDir)
	{
		_installDir = installDir;
		Text = Lang.T("Report a problem");
		Font = new Font(Theme.FontName, 9.5f);
		BackColor = Theme.Panel;
		ForeColor = Theme.Text;
		AutoScaleMode = AutoScaleMode.Dpi;
		AutoScaleDimensions = new SizeF(96f, 96f);
		StartPosition = FormStartPosition.CenterParent;
		ClientSize = new Size(640, 480);
		MinimizeBox = false;
		ShowInTaskbar = false;
		Padding = new Padding(18);

		var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Theme.Panel };
		layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
		layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
		layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
		layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
		layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
		layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
		layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
		layout.Controls.Add(new Label { Text = Lang.T("What happened? What did you do just before?"), Dock = DockStyle.Fill, ForeColor = Theme.Gold, Font = new Font(Theme.FontName, 11f, FontStyle.Bold) });
		layout.Controls.Add(_text);
		var voiceRow = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = Theme.Panel, Padding = new Padding(0, 6, 0, 0) };
		voiceRow.Controls.Add(_record);
		voiceRow.Controls.Add(_voice);
		layout.Controls.Add(voiceRow);
		layout.Controls.Add(_logs);
		layout.Controls.Add(_issue);
		layout.Controls.Add(_status);
		var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = Theme.Panel };
		buttons.Controls.Add(_close);
		buttons.Controls.Add(_send);
		layout.Controls.Add(buttons);
		Controls.Add(layout);

		_record.Click += (_, _) => ToggleRecording();
		_tick.Tick += (_, _) => ShowRecording();
		_send.Click += async (_, _) => await SendAsync();
		_close.Click += (_, _) => Close();
		FormClosing += (_, _) => _recorder.Dispose();
	}

	private void ToggleRecording()
	{
		try
		{
			if (_recorder.Recording)
			{
				StopRecording();
				return;
			}
			_recorder.Start();
			_recorded.Restart();
			_tick.Start();
			_record.Text = Lang.T("Stop recording");
			ShowRecording();
		}
		catch (InvalidOperationException ex)
		{
			_voice.Text = ex.Message;
			Log.Write("voice note: " + ex.Message);
		}
	}

	private void StopRecording()
	{
		_tick.Stop();
		_recorded.Stop();
		_recorder.Stop(_voiceFile);
		_hasVoice = File.Exists(_voiceFile);
		_record.Text = Lang.T("Record again");
		_voice.Text = _hasVoice ? Lang.T("Voice note: {0} s", (int)_recorded.Elapsed.TotalSeconds) : Lang.T("No voice note was saved.");
	}

	private void ShowRecording()
	{
		if (_recorded.Elapsed >= VoiceRecorder.Longest)
		{
			StopRecording();
			return;
		}
		_voice.Text = Lang.T("Recording... {0} s (at most {1} min)", (int)_recorded.Elapsed.TotalSeconds, (int)VoiceRecorder.Longest.TotalMinutes);
	}

	private async Task SendAsync()
	{
		string text = _text.Text.Trim();
		if (text.Length == 0 && !_hasVoice)
		{
			_status.Text = Lang.T("Write a few words or record a voice note first.");
			return;
		}
		if (_recorder.Recording)
		{
			StopRecording();
		}
		_send.Enabled = false;
		_status.Text = Lang.T("Sending...");
		string version = PackageLayout.InstalledVersion(_installDir) ?? "not installed";
		var info = new Dictionary<string, string>
		{
			["addon"] = version,
			["edition"] = PackageLayout.InstalledEdition(_installDir).ToString(),
			["launcher"] = Paths.OwnInformationalVersion,
			["windows"] = Environment.OSVersion.VersionString,
			["time"] = DateTimeOffset.Now.ToString("o")
		};
		var files = new List<ProblemReport.Attachment>();
		if (_logs.Checked)
		{
			files.Add(new ProblemReport.Attachment("launcher.log", Paths.LogFile));
			files.Add(new ProblemReport.Attachment("LogOutput.log", Paths.AddonLog(_installDir)));
		}
		if (_hasVoice)
		{
			files.Add(new ProblemReport.Attachment("voice.wav", _voiceFile));
		}
		string? id = null;
		byte[] zip = await Task.Run(() => ProblemReport.Pack(text, info, files));
		try
		{
			using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
			http.DefaultRequestHeaders.UserAgent.ParseAdd("CastleStoryPlusPlusLauncher/" + Paths.OwnVersion);
			id = await ProblemReport.SendAsync(http, zip, CancellationToken.None);
			_status.Text = Lang.T("Sent, thank you. Report {0}.", id);
			Log.Write("problem report sent: " + id);
		}
		catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is InvalidDataException)
		{
			// Not lost: the zip stays on this PC to send another way.
			string saved = Path.Combine(Paths.Home, "reports", "report-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip");
			Directory.CreateDirectory(Path.GetDirectoryName(saved)!);
			File.WriteAllBytes(saved, zip);
			_status.Text = Lang.T("Could not send ({0}). Saved as {1}.", ex.Message.TrimEnd('.'), saved);
			Log.Write("problem report not sent: " + ex.Message + "; saved " + saved);
		}
		finally
		{
			_send.Enabled = true;
		}
		if (_issue.Checked)
		{
			Process.Start(new ProcessStartInfo(ProblemReport.IssueUrl(text.Length > 0 ? text : "(voice note only)", version, id)) { UseShellExecute = true });
		}
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_tick.Dispose();
			_recorder.Dispose();
		}
		base.Dispose(disposing);
	}
}
