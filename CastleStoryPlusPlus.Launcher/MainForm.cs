using System.Diagnostics;
using CastleStoryPlusPlus.Launcher.Core;

namespace CastleStoryPlusPlus.Launcher;

internal sealed class MainForm : Form
{
	private readonly Options _options;
	private readonly LauncherState _state;
	private readonly GitHubReleaseSource _source = new GitHubReleaseSource(Paths.OwnVersion.ToString());
	private readonly MirroredReleaseSource _mirror;
	private readonly UpdateService _service;

	private readonly HeaderBar _header = new HeaderBar { Dock = DockStyle.Top, Height = 84 };
	private readonly Label _installed = Value();
	private readonly ComboBox _release = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Theme.Background, ForeColor = Theme.Text, Dock = DockStyle.Fill, Margin = new Padding(0, 3, 0, 3), IntegralHeight = false, MaxDropDownItems = 12, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 20 };
	private readonly PathLabel _game = new PathLabel();
	private readonly PathLabel _folder = new PathLabel();
	private readonly PathLabel _config = new PathLabel();
	private readonly PathLabel _addonLog = new PathLabel();
	private readonly PathLabel _launcherLog = new PathLabel();
	private readonly ThemedButton _changeGame = Tiny("Change");
	private readonly ToolTip _tips = new ToolTip();
	private readonly ThemedButton _report = Small("Report a problem");
	private readonly ThemedButton _notesTab = Small("What's new");
	private readonly ThemedButton _settingsTab = Small("Settings");
	private readonly SettingsPanel _settings = new SettingsPanel { Dock = DockStyle.Fill, Visible = false };
	private Panel? _notesPage;
	private readonly StatusPanel _status = new StatusPanel { Dock = DockStyle.Fill, Font = new Font(Theme.FontName, 10f) };
	private readonly GoldProgress _progress = new GoldProgress { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 10) };
	private readonly ThemedButton _play = new ThemedButton { Text = "PLAY", Kind = ButtonKind.Primary, Font = new Font(Theme.FontName, 18f, FontStyle.Bold), Dock = DockStyle.Fill };
	private readonly ThemedButton _update = new ThemedButton { Text = "Install", Kind = ButtonKind.Outline, Font = new Font(Theme.FontName, 11f, FontStyle.Bold), Dock = DockStyle.Top, Height = 46 };
	private readonly ThemedButton _check = Small("Check for updates");
	private readonly ThemedButton _uninstall = Small("Uninstall", ButtonKind.Danger);
	private readonly ThemedButton _sourceButton = Small("");
	private readonly ContextMenuStrip _sourceMenu = new ContextMenuStrip { ShowImageMargin = false, BackColor = Theme.Panel, ForeColor = Theme.Text, Renderer = new ToolStripProfessionalRenderer(new DarkMenuColors()), Font = new Font(Theme.FontName, 9.5f) };
	private readonly Label _notesHeader = new Label { AutoSize = false, Dock = DockStyle.Top, Height = 32, TextAlign = ContentAlignment.MiddleLeft, Font = new Font(Theme.FontName, 13f, FontStyle.Bold), ForeColor = Theme.Gold };
	private readonly TextBox _notes = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = Theme.Panel, ForeColor = Theme.Text, BorderStyle = BorderStyle.None, Dock = DockStyle.Fill, Font = new Font(Theme.FontName, 10f), TabStop = false };
	private string? _updatedPanel;
	private string _updatedNotes = "";
	private readonly CheckBox _pre = new CheckBox { Text = "Include pre-releases", AutoSize = true, FlatStyle = FlatStyle.Flat, ForeColor = Theme.Muted, Cursor = Cursors.Hand, Margin = new Padding(2, 6, 0, 0) };

	private string? _gameDir;
	private string _installDir = "";
	private CheckResult? _check_;
	private bool _installedFits = true;
	private bool? _latestFits;
	private bool _busy;

	// The release the player picked in the list (null: the newest), and that the list is being filled, not clicked.
	private string? _chosenTag;
	private bool _filling;

	// The release whose fit with the game _latestFits tells.
	private string? _fitsTag;
	private CancellationTokenSource? _cancel;

	// The Update button (or --update) is at work: a launcher that replaces itself on the way goes on with the update.
	private bool _updating;

	// The last install broke off with an error: the button offers to try again.
	private bool _installFailed;

	// The download in progress: its size as the release tells it, and its speed.
	private DownloadMeter _meter = new DownloadMeter();
	private long _downloadSize;
	private bool _downloading;
	private readonly Stopwatch _clock = Stopwatch.StartNew();

	public MainForm(Options options)
	{
		_options = options;
		_state = LauncherState.Load(Paths.StateFile);
		_mirror = new MirroredReleaseSource(_source, UpdateSources.Parse(_state.Source));
		_service = new UpdateService(_mirror, ProcessWatch.IsRunningFrom);
		// A pre-release launcher (0.3.0-rc1) takes pre-releases by default, so it never installs an older stable release.
		_pre.Checked = ReleaseChannel.IncludePrerelease(Paths.OwnInformationalVersion, _state.PreRelease, options.Pre);

		Text = Branding.LauncherName + " " + Paths.OwnVersion.ToString(3);
		Font = new Font(Theme.FontName, 9.5f);
		BackColor = Theme.Background;
		ForeColor = Theme.Text;
		AutoScaleMode = AutoScaleMode.Dpi;
		AutoScaleDimensions = new SizeF(96f, 96f);
		StartPosition = FormStartPosition.CenterScreen;
		ClientSize = new Size(1160, 780);
		MinimumSize = SizeFromClientSize(new Size(1000, 760));
		using (Stream? icon = typeof(MainForm).Assembly.GetManifestResourceStream("app.ico"))
		{
			if (icon != null)
			{
				Icon = new Icon(icon);
			}
		}
		_header.VersionText = "v" + Paths.OwnInformationalVersion.Split('+')[0];
		_header.Tagline = "Keeps Castle Story++ installed and up to date. Steam's Play still starts the original game.";
		// Nothing to offer until the first check has answered.
		_update.Visible = false;
		_release.DrawItem += DrawRelease;
		BuildLayout();
		BuildSourceMenu();
		Theme.DarkScrollBars(_notes);

		if (options.Screenshot != null)
		{
			// The pictures show the window at rest.
			Animator.Enabled = false;
			return;
		}
		Opacity = 0;
		_play.Click += (_, _) => Play();
		_update.Click += async (_, _) => await UpdateClickedAsync();
		_sourceButton.Click += (_, _) => _sourceMenu.Show(_sourceButton, new Point(0, _sourceButton.Height));
		_check.Click += async (_, _) => await RefreshAsync(true);
		_changeGame.Click += async (_, _) => await ChooseGameFolderAsync();
		_report.Click += (_, _) =>
		{
			using var form = new ReportForm(_installDir);
			form.ShowDialog(this);
		};
		_notesTab.Click += (_, _) => ShowTab(false);
		_settingsTab.Click += (_, _) => ShowTab(true);
		_release.SelectedIndexChanged += (_, _) => ReleaseChosen();
		_uninstall.Click += async (_, _) => await UninstallAsync();
		_pre.CheckedChanged += async (_, _) =>
		{
			_state.PreRelease = _pre.Checked;
			_state.Save(Paths.StateFile);
			await RefreshAsync(true);
		};
		Shown += async (_, _) =>
		{
			FadeIn();
			await StartAsync();
		};
		FormClosing += (_, _) => _cancel?.Cancel();
	}

	private static Label Value()
	{
		return new Label { AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, ForeColor = Theme.Text };
	}

	// The release list in the window's colours (a plain ComboBox stays white).
	private void DrawRelease(object? sender, DrawItemEventArgs e)
	{
		bool selected = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
		using var back = new SolidBrush(selected ? Theme.PanelRaised : Theme.Background);
		e.Graphics.FillRectangle(back, e.Bounds);
		if (e.Index >= 0)
		{
			TextRenderer.DrawText(e.Graphics, _release.Items[e.Index].ToString(), e.Font ?? Font, e.Bounds, _release.Enabled ? Theme.Text : Theme.Disabled, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
		}
	}

	private static ThemedButton Tiny(string text)
	{
		return new ThemedButton { Text = text, Kind = ButtonKind.Quiet, Font = new Font(Theme.FontName, 8.5f), Size = new Size(58, 24), Margin = new Padding(4, 2, 0, 2) };
	}

	private static ThemedButton Small(string text, ButtonKind kind = ButtonKind.Quiet)
	{
		return new ThemedButton { Text = text, Kind = kind, Dock = DockStyle.Fill, Font = new Font(Theme.FontName, 9.5f) };
	}

	// The window comes up out of nothing in a fifth of a second.
	private void FadeIn()
	{
		Animator.Run(seconds =>
		{
			if (IsDisposed)
			{
				return false;
			}
			Opacity = Math.Min(1, Opacity + seconds / 0.2);
			return Opacity < 1;
		});
	}

	// Where downloads come from: a menu under its button, the choice kept in the settings.
	private void BuildSourceMenu()
	{
		foreach (UpdateSource source in Enum.GetValues<UpdateSource>())
		{
			var item = new ToolStripMenuItem { ForeColor = Theme.Text, ToolTipText = UpdateSources.Hint(source), Tag = source };
			item.Click += async (_, _) => await ChooseSourceAsync(source);
			_sourceMenu.Items.Add(item);
		}
		ShowSource();
	}

	private void ShowSource()
	{
		_sourceButton.Text = "Download from: " + UpdateSources.ShortLabel(_mirror.Mode) + "  \u25BE";
		foreach (ToolStripMenuItem item in _sourceMenu.Items)
		{
			var source = (UpdateSource)item.Tag!;
			item.Text = (source == _mirror.Mode ? "\u25CF  " : "      ") + UpdateSources.Label(source);
		}
	}

	private async Task ChooseSourceAsync(UpdateSource source)
	{
		if (_busy || source == _mirror.Mode)
		{
			return;
		}
		_mirror.Mode = source;
		_state.Source = source.ToString();
		_state.Save(Paths.StateFile);
		ShowSource();
		Log.Write("download source: " + source);
		await RefreshAsync(true);
	}

	// Left: what is installed, the status, PLAY and the smaller actions. Right: What's new.
	private void BuildLayout()
	{
		SuspendLayout();
		var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(22, 20, 22, 20), BackColor = Theme.Background };
		body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 580));
		body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
		body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

		var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Theme.Background, Margin = new Padding(0) };
		left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
		left.RowStyles.Add(new RowStyle(SizeType.Absolute, 236));
		left.RowStyles.Add(new RowStyle(SizeType.Absolute, 104));
		left.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
		left.RowStyles.Add(new RowStyle(SizeType.Absolute, 74));
		left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		left.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
		left.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
		left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

		TableLayoutPanel info = NewTable(7);
		AddRow(info, 0, "Installed", _installed);
		AddRow(info, 1, "Release", _release);
		AddRow(info, 2, "Castle Story", _game, OpenButton(_game), _changeGame);
		AddRow(info, 3, "Addon folder", _folder, OpenButton(_folder));
		AddRow(info, 4, "Settings", _config, OpenButton(_config));
		AddRow(info, 5, "Addon log", _addonLog, OpenButton(_addonLog));
		AddRow(info, 6, "Launcher log", _launcherLog, OpenButton(_launcherLog));
		left.Controls.Add(Card(info), 0, 0);

		left.Controls.Add(Card(_status), 0, 1);
		left.Controls.Add(_progress, 0, 2);

		_play.Margin = new Padding(0, 0, 0, 10);
		left.Controls.Add(_play, 0, 3);
		_update.Margin = new Padding(0, 0, 0, 10);
		left.Controls.Add(_update, 0, 4);

		var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Theme.Background, Margin = new Padding(0) };
		grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
		grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
		grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
		grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
		_check.Margin = new Padding(0, 0, 5, 0);
		_report.Margin = new Padding(5, 0, 5, 0);
		_uninstall.Margin = new Padding(5, 0, 0, 0);
		grid.Controls.Add(_check, 0, 0);
		grid.Controls.Add(_report, 1, 0);
		grid.Controls.Add(_uninstall, 2, 0);
		left.Controls.Add(grid, 0, 5);
		_sourceButton.Margin = new Padding(0, 10, 0, 0);
		left.Controls.Add(_sourceButton, 0, 6);
		left.Controls.Add(_pre, 0, 7);

		var notesBox = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Panel, Padding = new Padding(4, 8, 0, 0) };
		notesBox.Controls.Add(_notes);
		var divider = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Theme.Border };
		_notesPage = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Panel };
		_notesPage.Controls.Add(notesBox);
		_notesPage.Controls.Add(divider);
		_notesPage.Controls.Add(_notesHeader);
		var tabs = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, BackColor = Theme.Panel, Padding = new Padding(0, 0, 0, 6) };
		foreach (ThemedButton tab in new[] { _notesTab, _settingsTab })
		{
			tab.Dock = DockStyle.None;
			tab.Size = new Size(130, 32);
			tab.Margin = new Padding(0, 0, 8, 0);
			tabs.Controls.Add(tab);
		}
		var right = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Panel, Padding = new Padding(22, 12, 18, 16), Margin = new Padding(22, 0, 0, 0) };
		right.Controls.Add(_notesPage);
		right.Controls.Add(_settings);
		right.Controls.Add(tabs);
		ShowTab(false);

		body.Controls.Add(left, 0, 0);
		body.Controls.Add(right, 1, 0);
		Controls.Add(body);
		Controls.Add(_header);
		ResumeLayout(true);
	}

	private static Panel Card(Control content)
	{
		content.Dock = DockStyle.Fill;
		var card = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Panel, Padding = new Padding(16, 10, 16, 10), Margin = new Padding(0, 0, 0, 10) };
		card.Controls.Add(content);
		return card;
	}

	// The right side shows the release notes or the mod's settings; the tab shown is gold-edged.
	private void ShowTab(bool settings)
	{
		_settings.Visible = settings;
		if (_notesPage != null)
		{
			_notesPage.Visible = !settings;
		}
		_notesTab.Kind = settings ? ButtonKind.Quiet : ButtonKind.Outline;
		_settingsTab.Kind = settings ? ButtonKind.Outline : ButtonKind.Quiet;
		_notesTab.Invalidate();
		_settingsTab.Invalidate();
		if (settings)
		{
			_settings.Load(_installDir);
		}
	}

	// Caption, value, and the row's small buttons (Open, Change) on the right.
	private static TableLayoutPanel NewTable(int rows)
	{
		var table = new TableLayoutPanel { ColumnCount = 3, RowCount = rows, BackColor = Theme.Panel };
		table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
		table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
		table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		for (int i = 0; i < rows; i++)
		{
			table.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / rows));
		}
		return table;
	}

	private static void AddRow(TableLayoutPanel table, int row, string caption, Control value, params Control[] buttons)
	{
		table.Controls.Add(new Label { Text = caption, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Muted }, 0, row);
		table.Controls.Add(value, 1, row);
		if (buttons.Length == 0)
		{
			table.SetColumnSpan(value, 2);
			return;
		}
		var strip = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Panel, Margin = new Padding(0), Anchor = AnchorStyles.Right };
		strip.Controls.AddRange(buttons);
		table.Controls.Add(strip, 2, row);
	}

	private ThemedButton OpenButton(PathLabel path)
	{
		ThemedButton button = Tiny("Open");
		button.Click += (_, _) => OpenInExplorer(path.Path);
		return button;
	}

	// The paths on screen; the whole of each in its tooltip.
	private void ShowPaths()
	{
		void Set(PathLabel label, string? path, string missing)
		{
			label.Path = path ?? "";
			label.Text = path ?? missing;
			_tips.SetToolTip(label, path ?? missing);
		}
		Set(_game, _gameDir, "not found (choose it with Change)");
		Set(_folder, _installDir, "");
		Set(_config, Paths.ConfigDir(_installDir), "");
		Set(_addonLog, Paths.AddonLog(_installDir), "");
		Set(_launcherLog, Paths.LogFile, "");
	}

	// Explorer at the file (selected) or the folder; a path not made yet opens the nearest folder that is there.
	private static void OpenInExplorer(string path)
	{
		if (string.IsNullOrEmpty(path))
		{
			return;
		}
		if (File.Exists(path))
		{
			Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"") { UseShellExecute = true });
			return;
		}
		string? dir = path;
		while (dir != null && !Directory.Exists(dir))
		{
			dir = Path.GetDirectoryName(dir);
		}
		if (dir != null)
		{
			Process.Start(new ProcessStartInfo("explorer.exe", "\"" + dir + "\"") { UseShellExecute = true });
		}
	}

	// --screenshot: the window with made-up data, no network and no files read, for the pictures of the release.
	// --sample ready | update | downloading | error.
	internal void ShowSample(string sample)
	{
		const string folder = @"D:\SteamLibrary\steamapps\common\Castle Story\CastleStoryPlusPlus";
		bool update = sample != "ready" && sample != "settings";
		_installDir = folder;
		_installed.Text = update ? "v0.2.0" : "v0.3.0-rc1";
		_gameDir = @"D:\SteamLibrary\steamapps\common\Castle Story";
		ShowPaths();
		_pre.Checked = true;
		const string body = "## Added\r\n* **Horde** sync for multiplayer games\r\n* **Furnace fuel choice:** coal only, crystal only or auto\r\n* A new launcher with release notes\r\n\r\n## Fixed\r\n* Crash when leaving a long multiplayer game\r\n* Overhead icons while a second game loads\r\n* The launcher offers the final release to a pre-release install";
		var release = new AddonRelease("v0.3.0-rc1", new Version(0, 3, 0), false, true, "", new List<ReleaseAsset>(), body);
		_release.Items.Add(new ReleaseItem(new Candidate(release, new ReleaseAsset("", "", 0), null, null), "v0.3.0-rc1 (pre-release), newest" + (update ? "" : ", installed")));
		_release.SelectedIndex = 0;
		_notesHeader.Text = update ? "What's new since v0.2.0" : "Release notes of v0.3.0-rc1";
		_update.Text = "Update to v0.3.0-rc1";
		switch (sample)
		{
			case "update":
				ShowStatus("An update is ready: v0.3.0-rc1 (you have v0.2.0). It fits the game Steam has now.", StatusKind.Offer);
				break;
			case "downloading":
				ShowStatus("Downloading v0.3.0-rc1", StatusKind.Busy, "23.4 MB of 51.2 MB, 3.2 MB/s, 9 s left, from the mirror");
				_progress.Value = 457;
				_update.Text = "Cancel";
				break;
			case "error":
				ShowStatus("The update did not go through: the mirror failed (connection reset). The installed version was kept.", StatusKind.Problem);
				_update.Text = "Try again";
				break;
			default:
				ShowStatus("Up to date, v0.3.0-rc1.", StatusKind.Ok);
				break;
		}
		_notes.Text = ReleaseNotes.Render(new[] { release });
		_update.Visible = update;
		_play.Enabled = sample != "downloading";
		if (sample == "settings")
		{
			ShowTab(true);
		}
		_uninstall.Enabled = true;
	}

	// The window as it looks, drawn off-screen at the given client size.
	internal Bitmap Render(Size client)
	{
		ClientSize = client;
		Opacity = 0;
		ShowInTaskbar = false;
		Show();
		Application.DoEvents();
		var bitmap = new Bitmap(Width, Height);
		DrawToBitmap(bitmap, new Rectangle(0, 0, Width, Height));
		Hide();
		return bitmap;
	}

	private async Task StartAsync()
	{
		_gameDir = SteamLocator.IsGameDir(_state.GameDir) ? _state.GameDir : (Paths.RegisteredGameDir() ?? Paths.SteamGameDir());
		string? written = _state.InstallDir ?? Paths.WrittenValue("InstallDir");
		string? moved = LegacyMigration.MoveInstall(written, _gameDir, Log.Write);
		_installDir = moved ?? Paths.DefaultInstallDir(_gameDir);
		if (_options.DryRun == null && !_options.Uninstall)
		{
			MigrateFromSpiderHeadAddon();
		}
		if (_options.Uninstall)
		{
			await UninstallAsync();
			Close();
			return;
		}
		_updating = _options.Update;
		try
		{
			await RefreshAsync(false);
		}
		finally
		{
			_updating = false;
		}
		if (_options.Update && _check_?.UpdateAvailable == true && _gameDir != null)
		{
			await InstallOrCancelAsync();
			if (_options.Restart && PackageLayout.InstalledVersion(_installDir) != null)
			{
				Play();
				Close();
			}
		}
	}

	// SpiderHead Addon was renamed Castle Story++: settings, registry entries and shortcuts move to the new names.
	private void MigrateFromSpiderHeadAddon()
	{
		if (_state.InstallDir != null && LegacyMigration.IsLegacyFolder(_state.InstallDir))
		{
			_state.InstallDir = _installDir;
			_state.Save(Paths.StateFile);
		}
		try
		{
			Shell.MigrateFromSpiderHeadAddon(_installDir, _gameDir);
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException || ex is System.Security.SecurityException)
		{
			Log.Write("could not move the SpiderHead Addon entries: " + ex.Message);
		}
	}

	private void ShowStatus(string text, StatusKind kind = StatusKind.Info, string detail = "")
	{
		_status.Show(kind, text, detail);
		Log.Write("status: " + text);
	}

	// The small line under a status at rest: that this launcher has just replaced itself, and that the mirror's copies
	// stood in for GitHub's.
	private string Footnote()
	{
		var notes = new List<string>();
		if (_options.AfterUpdate)
		{
			notes.Add("The launcher was updated to v" + Paths.OwnInformationalVersion.Split('+')[0] + ".");
		}
		if (_mirror.Notice != null)
		{
			notes.Add(_mirror.Notice);
		}
		return string.Join(" ", notes);
	}

	private void SetBusy(bool busy)
	{
		_busy = busy;
		_check.Enabled = !busy;
		_changeGame.Enabled = !busy;
		_release.Enabled = !busy;
		_uninstall.Enabled = !busy;
		_pre.Enabled = !busy;
		_sourceButton.Enabled = !busy;
		_play.Enabled = !busy && File.Exists(Path.Combine(_installDir, PackageLayout.PortExe));
		if (!busy)
		{
			_progress.Style = ProgressBarStyle.Blocks;
			_progress.Value = 0;
		}
	}

	private void Report(InstallProgress progress)
	{
		if (InvokeRequired)
		{
			BeginInvoke(() => Report(progress));
			return;
		}
		// A report that arrives after the work has ended (they come from other threads) is not shown.
		if (!_busy)
		{
			return;
		}
		_progress.Style = progress.Fraction > 0 || progress.Step == InstallStep.Downloading ? ProgressBarStyle.Blocks : ProgressBarStyle.Marquee;
		_progress.Value = (int)Math.Clamp(progress.Fraction * 1000, 0, 1000);
		string detail = "";
		if (progress.Step == InstallStep.Downloading)
		{
			if (!_downloading)
			{
				_meter = new DownloadMeter();
			}
			_meter.Add(_clock.Elapsed.TotalSeconds, (long)(progress.Fraction * _downloadSize));
			detail = (_downloadSize > 0 ? ByteText.Progress(_meter, _downloadSize) : (int)(progress.Fraction * 100) + "%") + (_mirror.DownloadingFrom.Length > 0 ? ", from " + _mirror.DownloadingFrom : "");
		}
		else if (progress.Fraction > 0 && progress.Fraction < 1)
		{
			detail = (int)(progress.Fraction * 100) + "%";
		}
		_downloading = progress.Step == InstallStep.Downloading;
		_status.Show(StatusKind.Busy, progress.Text, detail);
	}

	// The status lines and what the buttons offer, from the install on disk and the newest release.
	private async Task RefreshAsync(bool announce)
	{
		if (_busy)
		{
			return;
		}
		SetBusy(true);
		_progress.Style = ProgressBarStyle.Marquee;
		try
		{
			string? installedTag = PackageLayout.InstalledVersion(_installDir);
			_installed.Text = installedTag ?? "not installed";
			ShowPaths();
			ShowStatus("Checking for updates...", StatusKind.Busy);

			_check_ = null;
			try
			{
				_check_ = await _service.CheckAsync(_installDir, PackageLayout.InstalledEdition(_installDir), _pre.Checked, CancellationToken.None);
			}
			catch (Exception ex) when (ex is HttpRequestException || ex is IOException || ex is TaskCanceledException || ex is InvalidDataException || ex is System.Text.Json.JsonException)
			{
				Log.Write("check failed: " + ex.Message);
				ShowStatus("Could not check for updates (" + ex.Message.TrimEnd('.') + "). The installed addon still works.", StatusKind.Problem);
			}

			FillReleases();
			if (_check_ != null)
			{
				await UpdateLauncherAsync();
			}

			await CheckGameAsync();
			// A check that failed keeps its own words on screen.
			if (_check_ != null)
			{
				ShowOffer(announce);
			}
			ShowNotes();
		}
		finally
		{
			SetBusy(false);
			ShowButtons();
		}
	}

	// The installed addon against the game on disk, and the newest release against it (from the release's small manifest
	// file when it has one; otherwise that is found out when installing).
	private async Task CheckGameAsync()
	{
		_installedFits = true;
		_latestFits = null;
		Candidate? chosen = Chosen();
		_fitsTag = chosen?.Release.Tag;
		if (_gameDir == null)
		{
			return;
		}
		string game = _gameDir;
		string manifestFile = Path.Combine(_installDir, PackageLayout.ShippedManifest);
		try
		{
			if (File.Exists(manifestFile))
			{
				List<string> problems = await Task.Run(() => UpdateService.VerifyGame(GameManifest.Parse(File.ReadAllText(manifestFile)), game, _state, null, CancellationToken.None));
				_installedFits = problems.Count == 0;
			}
			if (chosen != null && (TagVersion.Compare(chosen.Release.Tag, PackageLayout.InstalledVersion(_installDir)) != 0 || !File.Exists(manifestFile)))
			{
				List<string>? problems = await _service.CheckGameAsync(chosen, game, _state, null, CancellationToken.None);
				if (problems != null)
				{
					_latestFits = problems.Count == 0;
				}
			}
			_state.Save(Paths.StateFile);
		}
		catch (Exception ex) when (ex is IOException || ex is HttpRequestException || ex is UnauthorizedAccessException)
		{
			Log.Write("game check failed: " + ex.Message);
		}
		bool fits = File.Exists(manifestFile) ? _installedFits : _latestFits != false;
		_game.Text = game + (fits ? "  (compatible)" : "  (changed by Steam)");
		_tips.SetToolTip(_game, _game.Text);
	}

	private void ShowOffer(bool announce)
	{
		string? installedTag = PackageLayout.InstalledVersion(_installDir);
		bool installed = installedTag != null;
		string waiting = "Waiting for a compatible addon release; nothing is broken";
		void Say(string text, StatusKind kind) => ShowStatus(text, kind, Footnote());
		if (_gameDir == null)
		{
			Say("Castle Story was not found in your Steam libraries. Choose its folder with Change (in Steam: Castle Story > Manage > Browse local files).", StatusKind.Problem);
		}
		else if (_check_?.Latest != null && (!installed || _check_.UpdateAvailable))
		{
			string tag = _check_.Latest.Release.Tag;
			if (_latestFits == false)
			{
				Say("Steam's Castle Story is not the version " + tag + " is made for. " + waiting + (installed ? ", the addon you have keeps its settings and files." : ", nothing was installed."), StatusKind.Problem);
			}
			else if (!installed)
			{
				Say("The addon is not installed. Install " + tag + " into " + _installDir + ".", StatusKind.Offer);
			}
			else
			{
				Say("An update is ready: " + tag + " (you have " + installedTag + ")." + (_installedFits ? "" : " It fits the game Steam has now."), StatusKind.Offer);
			}
		}
		else if (installed && !_installedFits)
		{
			Say("Steam has updated Castle Story, so the installed addon " + installedTag + " does not match it. " + waiting + ". Check again later.", StatusKind.Problem);
		}
		else if (!installed)
		{
			Say("There is no addon release to install yet.", StatusKind.Info);
		}
		else
		{
			Say(announce ? "You have the newest release, " + installedTag + "." : "Up to date, " + installedTag + ".", StatusKind.Ok);
		}
	}

	// "What's new" for the release picked in the list: from the installed one up to it, every release's notes in between;
	// the installed one's own notes (once after an install: "Updated to ..."); an older one's notes.
	private void ShowNotes()
	{
		string? installedTag = PackageLayout.InstalledVersion(_installDir);
		if (_check_ == null)
		{
			_notesHeader.Text = "What's new";
			_notes.Text = "The release notes need a connection to GitHub.";
			return;
		}
		if (installedTag != null && _state.SeenVersion != installedTag)
		{
			AddonRelease? release = ReleaseNotes.Find(_check_.Releases, installedTag);
			string verb = _state.SeenVersion == null ? "Installed " : TagVersion.Compare(installedTag, _state.SeenVersion) < 0 ? "Rolled back to " : "Updated to ";
			_updatedPanel = verb + installedTag;
			_updatedNotes = release == null ? "(no release notes)" : ReleaseNotes.Render(new[] { release });
			_state.SeenVersion = installedTag;
			_state.Save(Paths.StateFile);
		}
		Candidate? chosen = Chosen();
		int order = chosen == null ? 0 : TagVersion.Compare(chosen.Release.Tag, installedTag);
		// Right after an install the panel says so, until the player picks another release.
		if (_updatedPanel != null && _updatedPanel.EndsWith(installedTag ?? "-", StringComparison.Ordinal) && order == 0)
		{
			_notesHeader.Text = _updatedPanel;
			_notes.Text = _updatedNotes;
			return;
		}
		if (chosen == null)
		{
			AddonRelease? current = ReleaseNotes.Find(_check_.Releases, installedTag);
			_notesHeader.Text = installedTag == null ? "What's new" : "Release notes of " + installedTag;
			_notes.Text = current == null ? "No release has a package yet." : ReleaseNotes.Render(new[] { current });
			return;
		}
		string tag = chosen.Release.Tag;
		if (installedTag != null && order > 0)
		{
			List<AddonRelease> newer = ReleaseNotes.Newer(_check_.Releases, installedTag, PackageLayout.InstalledEdition(_installDir), true, tag);
			_notesHeader.Text = "What's new since " + installedTag + (newer.Count > 1 ? " (" + newer.Count + " releases)" : "");
			_notes.Text = ReleaseNotes.Render(newer.Count > 0 ? newer : new List<AddonRelease> { chosen.Release });
			return;
		}
		_notesHeader.Text = "Release notes of " + tag + (installedTag != null && order < 0 ? " (older than yours)" : "");
		_notes.Text = ReleaseNotes.Render(new[] { chosen.Release });
	}

	// The list of releases to install: every one with this edition's package, newest first; the pick survives a refresh.
	private void FillReleases()
	{
		_filling = true;
		try
		{
			_release.Items.Clear();
			if (_check_ == null)
			{
				_release.Items.Add("could not check");
				_release.SelectedIndex = 0;
				return;
			}
			string? installedTag = PackageLayout.InstalledVersion(_installDir);
			List<Candidate> list = ReleaseSelector.Installable(_check_.Releases, PackageLayout.InstalledEdition(_installDir), _pre.Checked);
			if (list.Count == 0)
			{
				_release.Items.Add("no release has a package yet");
				_release.SelectedIndex = 0;
				return;
			}
			int selected = 0;
			for (int i = 0; i < list.Count; i++)
			{
				string tag = list[i].Release.Tag;
				var marks = new List<string>();
				if (i == 0)
				{
					marks.Add("newest");
				}
				if (TagVersion.Compare(tag, installedTag) == 0)
				{
					marks.Add("installed");
				}
				_release.Items.Add(new ReleaseItem(list[i], tag + (list[i].Release.Prerelease ? " (pre-release)" : "") + (marks.Count > 0 ? ", " + string.Join(", ", marks) : "")));
				if (_chosenTag != null && TagVersion.Compare(tag, _chosenTag) == 0)
				{
					selected = i;
				}
			}
			if (selected == 0)
			{
				_chosenTag = null;
			}
			_release.SelectedIndex = selected;
		}
		finally
		{
			_filling = false;
		}
	}

	// The release picked in the list, else the newest.
	private Candidate? Chosen()
	{
		return (_release.SelectedItem as ReleaseItem)?.Candidate ?? _check_?.Latest;
	}

	private void ReleaseChosen()
	{
		if (_filling || _busy || _release.SelectedItem is not ReleaseItem item)
		{
			return;
		}
		// The newest is what the launcher offers anyway: picking it goes back to following new releases.
		_chosenTag = _release.SelectedIndex == 0 ? null : item.Candidate.Release.Tag;
		if (_fitsTag != item.Candidate.Release.Tag)
		{
			_latestFits = null;
			_fitsTag = item.Candidate.Release.Tag;
		}
		Log.Write("release picked: " + item.Candidate.Release.Tag);
		ShowNotes();
		ShowButtons();
	}

	private void ShowButtons()
	{
		string? installedTag = PackageLayout.InstalledVersion(_installDir);
		bool installed = installedTag != null;
		Candidate? chosen = Chosen();
		int order = chosen == null ? 0 : TagVersion.Compare(chosen.Release.Tag, installedTag);
		// With no answer to the check the button tries again; after an install that broke off, too.
		_update.Visible = _check_ == null || (chosen != null && _gameDir != null && (!installed || order != 0));
		string tag = chosen?.Release.Tag ?? "";
		_update.Text = _check_ == null || _installFailed ? "Try again" : !installed ? "Install " + tag : order > 0 ? "Update to " + tag : "Roll back to " + tag;
		_update.Enabled = _check_ == null || _latestFits != false;
		_play.Enabled = !_busy && installed;
		_uninstall.Enabled = installed || File.Exists(Paths.InstalledExe);
	}

	// The launcher itself: a newer one in the releases replaces this file by renaming, and starts; in the middle of an
	// update, the new one goes on with it.
	private async Task UpdateLauncherAsync()
	{
		if (_check_ == null || !string.Equals(Path.GetFullPath(Paths.OwnExe), Path.GetFullPath(Paths.InstalledExe), StringComparison.OrdinalIgnoreCase))
		{
			return;
		}
		try
		{
			string fresh = Paths.InstalledExe + ".new";
			string words = "Updating the launcher";
			_downloading = false;
			var progress = new Progress<double>(p => Report(new InstallProgress(InstallStep.Downloading, words, p)));
			string? path = await _service.DownloadLauncherAsync(_check_.Releases, _pre.Checked, Paths.OwnVersion, FileHash.Sha256(Paths.OwnExe), fresh, CancellationToken.None, progress, (release, asset) =>
			{
				words = "Updating the launcher to " + release.Tag;
				_downloadSize = asset.Size;
			});
			if (path == null)
			{
				return;
			}
			ShowStatus("The launcher was updated; restarting.", StatusKind.Busy);
			SelfUpdate.Replace(Paths.InstalledExe, path);
			Process.Start(new ProcessStartInfo(Paths.InstalledExe, SelfUpdate.RestartArguments(_updating, _options.Pre, _options.Restart)) { UseShellExecute = false });
			Environment.Exit(0);
		}
		catch (Exception ex) when (ex is HttpRequestException || ex is IOException || ex is HashMismatchException || ex is UnauthorizedAccessException)
		{
			Log.Write("launcher update failed: " + ex.Message);
		}
		finally
		{
			_progress.Style = ProgressBarStyle.Marquee;
		}
	}

	// The gold button: try the check again when it failed, stop an install that runs, else update. One click looks for a
	// newer launcher and a newer release: the launcher replaces itself first and the new one installs the release.
	private async Task UpdateClickedAsync()
	{
		if (_cancel != null)
		{
			_cancel.Cancel();
			return;
		}
		if (_busy)
		{
			return;
		}
		if (_check_ == null)
		{
			await RefreshAsync(true);
			return;
		}
		_updating = true;
		try
		{
			await RefreshAsync(false);
		}
		finally
		{
			_updating = false;
		}
		string? installedTag = PackageLayout.InstalledVersion(_installDir);
		Candidate? chosen = Chosen();
		int order = chosen == null ? 0 : TagVersion.Compare(chosen.Release.Tag, installedTag);
		if (chosen == null || _gameDir == null || _latestFits == false || (installedTag != null && order == 0))
		{
			return;
		}
		if (installedTag != null && order < 0)
		{
			string text = "Roll back from " + installedTag + " to " + chosen.Release.Tag + "?\n\nThe addon's settings and the converted game content are kept. To go forward again, pick a newer release in the list.";
			if (MessageBox.Show(this, text, Branding.LauncherName, MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.OK)
			{
				return;
			}
		}
		await InstallOrCancelAsync(chosen);
	}

	private async Task InstallOrCancelAsync(Candidate? chosen = null)
	{
		if (_cancel != null)
		{
			_cancel.Cancel();
			return;
		}
		Candidate? candidate = chosen ?? _check_?.Latest;
		if (candidate == null || _gameDir == null)
		{
			return;
		}
		SetBusy(true);
		_cancel = new CancellationTokenSource();
		_update.Text = "Cancel";
		_update.Visible = true;
		_update.Enabled = true;
		_installFailed = false;
		_downloading = false;
		_downloadSize = candidate.Package.Size;
		_progress.Style = ProgressBarStyle.Marquee;
		InstallOutcome? outcome = null;
		string? failure = null;
		try
		{
			if (_options.WaitPid > 0)
			{
				ShowStatus("Waiting for the game to close...", StatusKind.Busy);
				await Task.Run(() => WaitForProcess(_options.WaitPid));
			}
			outcome = await _service.InstallAsync(candidate, _installDir, _gameDir, _state, Report, _cancel.Token);
		}
		catch (Exception ex) when (ex is IOException || ex is HttpRequestException || ex is HashMismatchException || ex is InvalidDataException || ex is UnauthorizedAccessException)
		{
			Log.Write("install failed: " + ex);
			_installFailed = true;
			failure = "The update did not go through: " + ex.Message.TrimEnd('.') + ". The installed version was kept.";
		}
		finally
		{
			_cancel.Dispose();
			_cancel = null;
		}
		if (outcome?.Status == InstallStatus.Installed)
		{
			AfterInstall(candidate);
		}
		SetBusy(false);
		// The lines and buttons are read again from what is on disk now; what the install said stays on top.
		await RefreshAsync(false);
		if (outcome != null)
		{
			ShowStatus(outcome.Message, outcome.Status == InstallStatus.Installed ? StatusKind.Ok : outcome.Status == InstallStatus.GameIncompatible ? StatusKind.Problem : StatusKind.Info, Footnote());
		}
		else if (failure != null)
		{
			ShowStatus(failure, StatusKind.Problem);
		}
	}

	private void AfterInstall(Candidate candidate)
	{
		_state.GameDir = _gameDir;
		_state.InstallDir = _installDir;
		_state.Save(Paths.StateFile);
		try
		{
			Shell.Register(_installDir, _gameDir!, candidate.Release.Tag);
			Shell.CreateLauncherShortcuts();
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException || ex is System.Security.SecurityException)
		{
			Log.Write("shortcuts or registry failed: " + ex.Message);
		}
	}

	private static void WaitForProcess(int pid)
	{
		try
		{
			using Process process = Process.GetProcessById(pid);
			process.WaitForExit(120000);
		}
		catch (ArgumentException)
		{
			// Already gone.
		}
	}

	private void Play()
	{
		string exe = Path.Combine(_installDir, PackageLayout.PortExe);
		if (!File.Exists(exe))
		{
			return;
		}
		if (ProcessWatch.IsRunningFrom(_installDir))
		{
			ShowStatus("The addon is already running.", StatusKind.Info);
			return;
		}
		Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = _installDir, UseShellExecute = true });
		ShowStatus("Starting Castle Story with " + Branding.ProductName + "...", StatusKind.Ok);
	}

	private async Task ChooseGameFolderAsync()
	{
		using var dialog = new FolderBrowserDialog
		{
			Description = "Choose the Castle Story folder (the one with Castle Story.exe and Castle Story_Data). In Steam: Castle Story > Manage > Browse local files.",
			UseDescriptionForTitle = true,
			SelectedPath = _gameDir ?? ""
		};
		if (dialog.ShowDialog(this) != DialogResult.OK)
		{
			return;
		}
		if (!SteamLocator.IsGameDir(dialog.SelectedPath))
		{
			MessageBox.Show(this, "That is not a Castle Story folder: it has no Castle Story.exe and Castle Story_Data.", Branding.LauncherName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
			return;
		}
		_gameDir = dialog.SelectedPath;
		_state.GameDir = _gameDir;
		_state.VerifiedKey = null;
		if (PackageLayout.InstalledVersion(_installDir) == null)
		{
			_installDir = Path.Combine(_gameDir, PackageLayout.PortDir);
		}
		_state.Save(Paths.StateFile);
		await RefreshAsync(false);
	}

	private async Task UninstallAsync()
	{
		string text = "Remove " + Branding.ProductName + "?\n\nThis deletes the addon folder (" + _installDir + "), its shortcuts and this launcher. Castle Story itself, your saves and Steam's Play are not touched. The addon's settings go with the folder.";
		if (MessageBox.Show(this, text, Branding.LauncherName, MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.OK)
		{
			return;
		}
		SetBusy(true);
		try
		{
			if (ProcessWatch.IsRunningFrom(_installDir))
			{
				ShowStatus("Waiting for the addon to close...", StatusKind.Busy);
				await Task.Run(() =>
				{
					for (int i = 0; i < 60 && ProcessWatch.IsRunningFrom(_installDir); i++)
					{
						Thread.Sleep(1000);
					}
				});
			}
			await Task.Run(() => AddonInstaller.RemoveFolder(_installDir));
			Shell.RemoveShortcuts();
			Shell.Unregister();
		}
		catch (IOException ex)
		{
			Log.Write("uninstall failed: " + ex.Message);
			ShowStatus("Could not remove everything: " + ex.Message, StatusKind.Problem);
			SetBusy(false);
			return;
		}
		// This launcher's own folder goes once it has exited.
		string command = "/c ping -n 3 127.0.0.1 >nul & rmdir /s /q \"" + Paths.Home + "\"";
		Process.Start(new ProcessStartInfo("cmd.exe", command) { CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden });
		MessageBox.Show(this, Branding.ProductName + " was removed. The game, your saves and Steam's Play were not touched.", Branding.LauncherName, MessageBoxButtons.OK, MessageBoxIcon.Information);
		Environment.Exit(0);
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_source.Dispose();
			_sourceMenu.Dispose();
			_tips.Dispose();
		}
		base.Dispose(disposing);
	}
}

// An entry of the release list.
internal sealed record ReleaseItem(Candidate Candidate, string Label)
{
	public override string ToString() => Label;
}

// A path that keeps its start and its end when it does not fit (D:\SteamLibrary\...\BepInEx\config).
internal sealed class PathLabel : Label
{
	public string Path { get; set; } = "";

	public PathLabel()
	{
		AutoSize = false;
		Dock = DockStyle.Fill;
		ForeColor = Theme.Text;
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		e.Graphics.Clear(BackColor);
		TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.PathEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
	}
}
