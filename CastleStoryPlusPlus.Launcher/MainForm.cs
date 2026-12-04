using System.Diagnostics;
using CastleStoryPlusPlus.Launcher.Core;

namespace CastleStoryPlusPlus.Launcher;

internal sealed class MainForm : Form
{
	private readonly Options _options;
	private readonly LauncherState _state;
	private readonly GitHubReleaseSource _source = new GitHubReleaseSource(Paths.OwnVersion.ToString());
	private readonly UpdateService _service;

	private readonly HeaderBar _header = new HeaderBar { Dock = DockStyle.Top, Height = 84 };
	private readonly Label _installed = Value();
	private readonly Label _latest = Value();
	private readonly Label _game = Value();
	private readonly Label _folder = Value();
	private readonly Label _status = new Label { AutoSize = false, Dock = DockStyle.Fill, Font = new Font(Theme.FontName, 10f), ForeColor = Theme.Text };
	private readonly GoldProgress _progress = new GoldProgress { Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 4) };
	private readonly ThemedButton _play = new ThemedButton { Text = "PLAY", Kind = ButtonKind.Primary, Font = new Font(Theme.FontName, 18f, FontStyle.Bold), Dock = DockStyle.Fill };
	private readonly ThemedButton _update = new ThemedButton { Text = "Install", Kind = ButtonKind.Outline, Font = new Font(Theme.FontName, 11f, FontStyle.Bold), Dock = DockStyle.Top, Height = 46 };
	private readonly ThemedButton _check = Small("Check for updates");
	private readonly ThemedButton _gameFolder = Small("Game folder...");
	private readonly ThemedButton _uninstall = Small("Uninstall", ButtonKind.Danger);
	private readonly ThemedButton _logs = Small("Open logs");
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
	private CancellationTokenSource? _cancel;

	public MainForm(Options options)
	{
		_options = options;
		_state = LauncherState.Load(Paths.StateFile);
		_service = new UpdateService(_source, ProcessWatch.IsRunningFrom);
		// A pre-release launcher (0.3.0-rc1) takes pre-releases by default, so it never installs an older stable release.
		_pre.Checked = ReleaseChannel.IncludePrerelease(Paths.OwnInformationalVersion, _state.PreRelease, options.Pre);

		Text = Branding.LauncherName + " " + Paths.OwnVersion.ToString(3);
		Font = new Font(Theme.FontName, 9.5f);
		BackColor = Theme.Background;
		ForeColor = Theme.Text;
		AutoScaleMode = AutoScaleMode.Dpi;
		AutoScaleDimensions = new SizeF(96f, 96f);
		StartPosition = FormStartPosition.CenterScreen;
		ClientSize = new Size(1040, 680);
		MinimumSize = SizeFromClientSize(new Size(860, 640));
		using (Stream? icon = typeof(MainForm).Assembly.GetManifestResourceStream("app.ico"))
		{
			if (icon != null)
			{
				Icon = new Icon(icon);
			}
		}
		_header.VersionText = "v" + Paths.OwnInformationalVersion.Split('+')[0];
		_header.Tagline = "Keeps Castle Story++ installed and up to date. Steam's Play still starts the original game.";
		BuildLayout();
		Theme.DarkScrollBars(_notes);

		if (options.Screenshot != null)
		{
			return;
		}
		_play.Click += (_, _) => Play();
		_update.Click += async (_, _) => await InstallOrCancelAsync();
		_check.Click += async (_, _) => await RefreshAsync(true);
		_gameFolder.Click += async (_, _) => await ChooseGameFolderAsync();
		_logs.Click += (_, _) => OpenLogs();
		_uninstall.Click += async (_, _) => await UninstallAsync();
		_pre.CheckedChanged += async (_, _) =>
		{
			_state.PreRelease = _pre.Checked;
			_state.Save(Paths.StateFile);
			await RefreshAsync(true);
		};
		Shown += async (_, _) => await StartAsync();
		FormClosing += (_, _) => _cancel?.Cancel();
	}

	private static Label Value()
	{
		return new Label { AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, ForeColor = Theme.Text };
	}

	private static ThemedButton Small(string text, ButtonKind kind = ButtonKind.Quiet)
	{
		return new ThemedButton { Text = text, Kind = kind, Dock = DockStyle.Fill, Font = new Font(Theme.FontName, 9.5f) };
	}

	// Left: what is installed, the status, PLAY and the smaller actions. Right: What's new.
	private void BuildLayout()
	{
		SuspendLayout();
		var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(22, 20, 22, 20), BackColor = Theme.Background };
		body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 400));
		body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
		body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

		var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Theme.Background, Margin = new Padding(0) };
		left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
		left.RowStyles.Add(new RowStyle(SizeType.Absolute, 140));
		left.RowStyles.Add(new RowStyle(SizeType.Absolute, 96));
		left.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
		left.RowStyles.Add(new RowStyle(SizeType.Absolute, 74));
		left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		left.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
		left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

		TableLayoutPanel info = NewTable();
		AddRow(info, 0, "Addon installed", _installed);
		AddRow(info, 1, "Latest release", _latest);
		AddRow(info, 2, "Castle Story", _game);
		AddRow(info, 3, "Addon folder", _folder);
		left.Controls.Add(Card(info), 0, 0);

		left.Controls.Add(Card(_status), 0, 1);
		left.Controls.Add(_progress, 0, 2);

		_play.Margin = new Padding(0, 0, 0, 10);
		left.Controls.Add(_play, 0, 3);
		_update.Margin = new Padding(0, 0, 0, 10);
		left.Controls.Add(_update, 0, 4);

		var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, BackColor = Theme.Background, Margin = new Padding(0) };
		grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
		grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
		grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
		grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
		_check.Margin = new Padding(0, 0, 5, 5);
		_gameFolder.Margin = new Padding(5, 0, 0, 5);
		_logs.Margin = new Padding(0, 5, 5, 0);
		_uninstall.Margin = new Padding(5, 5, 0, 0);
		grid.Controls.Add(_check, 0, 0);
		grid.Controls.Add(_gameFolder, 1, 0);
		grid.Controls.Add(_logs, 0, 1);
		grid.Controls.Add(_uninstall, 1, 1);
		left.Controls.Add(grid, 0, 5);
		left.Controls.Add(_pre, 0, 6);

		var notesBox = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Panel, Padding = new Padding(4, 8, 0, 0) };
		notesBox.Controls.Add(_notes);
		var divider = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Theme.Border };
		var right = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Panel, Padding = new Padding(22, 16, 18, 16), Margin = new Padding(22, 0, 0, 0) };
		right.Controls.Add(notesBox);
		right.Controls.Add(divider);
		right.Controls.Add(_notesHeader);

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

	private static TableLayoutPanel NewTable()
	{
		var table = new TableLayoutPanel { ColumnCount = 2, RowCount = 4, BackColor = Theme.Panel };
		table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 118));
		table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
		for (int i = 0; i < 4; i++)
		{
			table.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
		}
		return table;
	}

	private static void AddRow(TableLayoutPanel table, int row, string caption, Label value)
	{
		table.Controls.Add(new Label { Text = caption, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Muted }, 0, row);
		table.Controls.Add(value, 1, row);
	}

	// --screenshot: the window with made-up data, no network and no files read, for the pictures of the release.
	internal void ShowSample(bool update)
	{
		const string folder = @"D:\SteamLibrary\steamapps\common\Castle Story\CastleStoryPlusPlus";
		_installDir = folder;
		_installed.Text = update ? "v0.2.0" : "v0.3.0-rc1";
		_latest.Text = "v0.3.0-rc1 (pre-release)";
		_game.Text = @"D:\SteamLibrary\steamapps\common\Castle Story  (compatible)";
		_folder.Text = folder;
		_pre.Checked = true;
		const string body = "## Added\r\n* **Horde** sync for multiplayer games\r\n* **Furnace fuel choice:** coal only, crystal only or auto\r\n* A new launcher with release notes\r\n\r\n## Fixed\r\n* Crash when leaving a long multiplayer game\r\n* Overhead icons while a second game loads\r\n* The launcher offers the final release to a pre-release install";
		var release = new AddonRelease("v0.3.0-rc1", new Version(0, 3, 0), false, true, "", new List<ReleaseAsset>(), body);
		if (update)
		{
			ShowStatus("An update is ready: v0.3.0-rc1 (you have v0.2.0). It fits the game Steam has now.");
			_notesHeader.Text = "What's new since v0.2.0";
			_update.Text = "Update to v0.3.0-rc1";
		}
		else
		{
			ShowStatus("Up to date, v0.3.0-rc1.");
			_notesHeader.Text = "Release notes of v0.3.0-rc1";
		}
		_notes.Text = ReleaseNotes.Render(new[] { release });
		_update.Visible = update;
		_play.Enabled = true;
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
		await RefreshAsync(false);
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

	private void ShowStatus(string text, bool problem = false)
	{
		_status.Text = text;
		_status.ForeColor = problem ? Theme.Problem : Theme.Text;
		Log.Write("status: " + text);
	}

	private void SetBusy(bool busy)
	{
		_busy = busy;
		_check.Enabled = !busy;
		_gameFolder.Enabled = !busy;
		_uninstall.Enabled = !busy;
		_pre.Enabled = !busy;
		_play.Enabled = !busy && File.Exists(Path.Combine(_installDir, PackageLayout.PortExe));
		if (!busy)
		{
			_progress.Style = ProgressBarStyle.Blocks;
			_progress.Value = 0;
		}
	}

	private void Report(string text, double fraction)
	{
		if (InvokeRequired)
		{
			BeginInvoke(() => Report(text, fraction));
			return;
		}
		_progress.Style = ProgressBarStyle.Blocks;
		_progress.Value = (int)Math.Clamp(fraction * 1000, 0, 1000);
		_status.Text = text + (fraction > 0 && fraction < 1 ? " (" + (int)(fraction * 100) + "%)" : "");
		_status.ForeColor = Theme.Text;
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
			_folder.Text = _installDir;
			_game.Text = _gameDir ?? "not found (choose it with Game folder...)";
			_latest.Text = "checking...";
			ShowStatus("Checking for updates...");

			_check_ = null;
			try
			{
				_check_ = await _service.CheckAsync(_installDir, PackageLayout.InstalledEdition(_installDir), _pre.Checked, CancellationToken.None);
			}
			catch (Exception ex) when (ex is HttpRequestException || ex is IOException || ex is TaskCanceledException || ex is InvalidDataException || ex is System.Text.Json.JsonException)
			{
				_latest.Text = "could not check";
				Log.Write("check failed: " + ex.Message);
				ShowStatus("Could not reach GitHub (" + ex.Message + "). The installed addon still works.", true);
			}

			if (_check_ != null)
			{
				_latest.Text = _check_.Latest == null ? "no release has a package yet" : _check_.Latest.Release.Tag + (_check_.Latest.Release.Prerelease ? " (pre-release)" : "");
				await UpdateLauncherAsync();
			}

			await CheckGameAsync();
			ShowOffer(announce);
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
			if (_check_?.Latest != null && (_check_.UpdateAvailable || !File.Exists(manifestFile)))
			{
				List<string>? problems = await _service.CheckGameAsync(_check_.Latest, game, _state, null, CancellationToken.None);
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
	}

	private void ShowOffer(bool announce)
	{
		string? installedTag = PackageLayout.InstalledVersion(_installDir);
		bool installed = installedTag != null;
		string waiting = "Waiting for a compatible addon release; nothing is broken";
		if (_gameDir == null)
		{
			ShowStatus("Castle Story was not found in your Steam libraries. Choose its folder with Game folder... (in Steam: Castle Story > Manage > Browse local files).", true);
		}
		else if (_check_?.Latest != null && (!installed || _check_.UpdateAvailable))
		{
			string tag = _check_.Latest.Release.Tag;
			if (_latestFits == false)
			{
				ShowStatus("Steam's Castle Story is not the version " + tag + " is made for. " + waiting + (installed ? ", the addon you have keeps its settings and files." : ", nothing was installed."), true);
			}
			else if (!installed)
			{
				ShowStatus("The addon is not installed. Install " + tag + " into " + _installDir + ".");
			}
			else
			{
				ShowStatus("An update is ready: " + tag + " (you have " + installedTag + ")." + (_installedFits ? "" : " It fits the game Steam has now."));
			}
		}
		else if (installed && !_installedFits)
		{
			ShowStatus("Steam has updated Castle Story, so the installed addon " + installedTag + " does not match it. " + waiting + ". Check again later.", true);
		}
		else if (!installed)
		{
			ShowStatus("There is no addon release to install yet.");
		}
		else
		{
			ShowStatus(announce ? "You have the newest release, " + installedTag + "." : "Up to date, " + installedTag + ".");
		}
	}

	// "What's new": the notes of the releases not installed yet; once after an update, the notes of the release just
	// installed ("Updated to ..."); else those of the installed one.
	private void ShowNotes()
	{
		string? installedTag = PackageLayout.InstalledVersion(_installDir);
		if (_check_ == null)
		{
			_notesHeader.Text = "What's new";
			_notes.Text = "The release notes need a connection to GitHub.";
			return;
		}
		Edition edition = PackageLayout.InstalledEdition(_installDir);
		if (installedTag != null && _state.SeenVersion != installedTag)
		{
			AddonRelease? release = ReleaseNotes.Find(_check_.Releases, installedTag);
			_updatedPanel = (_state.SeenVersion == null ? "Installed " : "Updated to ") + installedTag;
			_updatedNotes = release == null ? "(no release notes)" : ReleaseNotes.Render(new[] { release });
			_state.SeenVersion = installedTag;
			_state.Save(Paths.StateFile);
		}
		if (_updatedPanel != null && _updatedPanel.EndsWith(installedTag ?? "-", StringComparison.Ordinal))
		{
			_notesHeader.Text = _updatedPanel;
			_notes.Text = _updatedNotes;
			return;
		}
		List<AddonRelease> newer = ReleaseNotes.Newer(_check_.Releases, installedTag, edition, _pre.Checked);
		if (installedTag == null)
		{
			newer = newer.Take(1).ToList();
		}
		if (newer.Count > 0)
		{
			_notesHeader.Text = "What's new" + (installedTag == null ? "" : " since " + installedTag);
			_notes.Text = ReleaseNotes.Render(newer);
			return;
		}
		AddonRelease? current = ReleaseNotes.Find(_check_.Releases, installedTag);
		_notesHeader.Text = installedTag == null ? "What's new" : "Release notes of " + installedTag;
		_notes.Text = current == null ? "" : ReleaseNotes.Render(new[] { current });
	}

	private void ShowButtons()
	{
		bool installed = PackageLayout.InstalledVersion(_installDir) != null;
		_update.Visible = _check_?.Latest != null && _gameDir != null && (!installed || _check_.UpdateAvailable);
		_update.Text = installed ? "Update to " + _check_?.Latest?.Release.Tag : "Install " + _check_?.Latest?.Release.Tag;
		_update.Enabled = _latestFits != false;
		_play.Enabled = !_busy && installed;
		_uninstall.Enabled = installed || File.Exists(Paths.InstalledExe);
	}

	// The launcher itself: a newer one in the releases replaces this file by renaming, and starts.
	private async Task UpdateLauncherAsync()
	{
		if (_check_ == null || !string.Equals(Path.GetFullPath(Paths.OwnExe), Path.GetFullPath(Paths.InstalledExe), StringComparison.OrdinalIgnoreCase))
		{
			return;
		}
		try
		{
			string fresh = Paths.InstalledExe + ".new";
			string? path = await _service.DownloadLauncherAsync(_check_.Releases, _pre.Checked, Paths.OwnVersion, FileHash.Sha256(Paths.OwnExe), fresh, CancellationToken.None);
			if (path == null)
			{
				return;
			}
			ShowStatus("A newer launcher was downloaded; restarting.");
			SelfUpdate.Replace(Paths.InstalledExe, path);
			Process.Start(new ProcessStartInfo(Paths.InstalledExe, "--after-update") { UseShellExecute = false });
			Environment.Exit(0);
		}
		catch (Exception ex) when (ex is HttpRequestException || ex is IOException || ex is HashMismatchException || ex is UnauthorizedAccessException)
		{
			Log.Write("launcher update failed: " + ex.Message);
		}
	}

	private async Task InstallOrCancelAsync()
	{
		if (_cancel != null)
		{
			_cancel.Cancel();
			return;
		}
		if (_check_?.Latest == null || _gameDir == null)
		{
			return;
		}
		Candidate candidate = _check_.Latest;
		SetBusy(true);
		_cancel = new CancellationTokenSource();
		_update.Text = "Cancel";
		_update.Enabled = true;
		InstallOutcome? outcome = null;
		try
		{
			if (_options.WaitPid > 0)
			{
				ShowStatus("Waiting for the game to close...");
				await Task.Run(() => WaitForProcess(_options.WaitPid));
			}
			outcome = await _service.InstallAsync(candidate, _installDir, _gameDir, _state, Report, _cancel.Token);
		}
		catch (Exception ex) when (ex is IOException || ex is HttpRequestException || ex is HashMismatchException || ex is InvalidDataException || ex is UnauthorizedAccessException)
		{
			Log.Write("install failed: " + ex);
			ShowStatus("The update did not go through: " + ex.Message + " The installed version was kept.", true);
		}
		finally
		{
			_cancel.Dispose();
			_cancel = null;
		}
		if (outcome != null)
		{
			ShowStatus(outcome.Message, outcome.Status == InstallStatus.GameIncompatible);
			if (outcome.Status == InstallStatus.Installed)
			{
				AfterInstall(candidate);
			}
		}
		SetBusy(false);
		await RefreshAfterInstall(outcome);
	}

	private async Task RefreshAfterInstall(InstallOutcome? outcome)
	{
		await RefreshAsync(false);
		if (outcome != null)
		{
			ShowStatus(outcome.Message, outcome.Status == InstallStatus.GameIncompatible);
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
			Shell.CreateLauncherShortcuts(Path.Combine(_installDir, PackageLayout.PortExe));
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
			ShowStatus("The addon is already running.");
			return;
		}
		Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = _installDir, UseShellExecute = true });
		ShowStatus("Starting Castle Story with " + Branding.ProductName + "...");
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

	private static void OpenLogs()
	{
		if (File.Exists(Paths.LogFile))
		{
			Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + Paths.LogFile + "\"") { UseShellExecute = true });
		}
		else
		{
			Process.Start(new ProcessStartInfo(Paths.Home) { UseShellExecute = true });
		}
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
				ShowStatus("Waiting for the addon to close...");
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
			ShowStatus("Could not remove everything: " + ex.Message, true);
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
		}
		base.Dispose(disposing);
	}
}
