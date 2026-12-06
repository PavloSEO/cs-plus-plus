using CastleStoryPlusPlus.Launcher.Core;

namespace CastleStoryPlusPlus.Launcher;

// The mod's most used settings, read from and written to its config file in the addon folder. The rest are in the game:
// Settings > Castle Story++ settings.
internal sealed class SettingsPanel : Panel
{
	private readonly TableLayoutPanel _table = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, BackColor = Theme.Panel, Padding = new Padding(0, 6, 0, 6) };
	private readonly Label _note = new Label { Dock = DockStyle.Bottom, Height = 48, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleLeft };
	private readonly ThemedButton _save = new ThemedButton { Kind = ButtonKind.Outline, Size = new Size(150, 34), Margin = new Padding(0, 0, 8, 0) };
	private readonly ThemedButton _defaults = new ThemedButton { Kind = ButtonKind.Quiet, Size = new Size(100, 34) };
	private readonly ToolTip _tips = new ToolTip();
	private readonly Dictionary<SettingDef, Control> _inputs = new Dictionary<SettingDef, Control>();
	private readonly Dictionary<SettingDef, Label> _labels = new Dictionary<SettingDef, Label>();
	private string _installDir = "";

	// What the note under the settings says, kept as a recipe so a change of language can say it again.
	private Func<string> _say = () => "";

	public SettingsPanel()
	{
		BackColor = Theme.Panel;
		Padding = new Padding(4, 8, 0, 0);
		_table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 200));
		_table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
		foreach (SettingDef def in ModSettings.Common)
		{
			Control input = def.Kind == SettingKind.Switch
				? new CheckBox { AutoSize = true, FlatStyle = FlatStyle.Flat, ForeColor = Theme.Text, Margin = new Padding(0, 6, 0, 6) }
				: new NumericUpDown { Minimum = (decimal)def.Min, Maximum = (decimal)def.Max, Increment = (decimal)def.Step, DecimalPlaces = Places(def.Step), Width = 110, BackColor = Theme.Background, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 4, 0, 4) };
			var label = new Label { AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Text };
			_labels[def] = label;
			_table.Controls.Add(label);
			_table.Controls.Add(input);
			_inputs[def] = input;
		}
		var buttons = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 46, BackColor = Theme.Panel, Padding = new Padding(0, 8, 0, 0) };
		buttons.Controls.Add(_save);
		buttons.Controls.Add(_defaults);
		Controls.Add(buttons);
		Controls.Add(_table);
		Controls.Add(_note);
		buttons.BringToFront();
		_save.Click += (_, _) => Save();
		_defaults.Click += (_, _) =>
		{
			foreach (SettingDef def in ModSettings.Common)
			{
				Show(def, def.Default);
			}
			Say(() => Lang.T("Defaults set; Save settings writes them."));
		};
		ApplyTexts();
	}

	// The texts in the language chosen.
	public void ApplyTexts()
	{
		_save.Text = Lang.T("Save settings");
		_defaults.Text = Lang.T("Defaults");
		foreach (SettingDef def in ModSettings.Common)
		{
			_labels[def].Text = Lang.T(def.Label);
			string hint = Lang.T(def.Hint);
			_tips.SetToolTip(_labels[def], hint + "  [" + def.Section + "] " + def.Key);
			_tips.SetToolTip(_inputs[def], hint);
			if (_inputs[def] is CheckBox box)
			{
				box.Text = Lang.T("on");
			}
		}
		_note.Text = _say();
	}

	private void Say(Func<string> make)
	{
		_say = make;
		_note.Text = make();
	}

	private static int Places(double step) => step >= 1 ? 0 : step >= 0.1 ? 1 : 2;

	// The values in the addon's config file (the defaults for entries it does not have yet).
	public void Load(string installDir)
	{
		_installDir = installDir;
		string path = ModSettings.FilePath(installDir);
		CfgFile cfg = CfgFile.Load(path);
		foreach (SettingDef def in ModSettings.Common)
		{
			Show(def, cfg.Get(def.Section, def.Key) ?? def.Default);
		}
		bool installed = PackageLayout.InstalledVersion(installDir) != null;
		_save.Enabled = installed;
		Say(() => !installed ? Lang.T("Install the addon first.") : File.Exists(path) ? Lang.T("Read from {0}. Close the game before saving: it keeps its own copy while it runs.", path) : Lang.T("The game writes this file on its first start with the addon; saving makes it now."));
	}

	private void Show(SettingDef def, string value)
	{
		switch (_inputs[def])
		{
			case CheckBox box:
				box.Checked = value.Equals("true", StringComparison.OrdinalIgnoreCase);
				break;
			case NumericUpDown number:
				double read = CfgFile.ParseNumber(value) ?? CfgFile.ParseNumber(def.Default) ?? def.Min;
				number.Value = (decimal)Math.Clamp(read, def.Min, def.Max);
				break;
		}
	}

	private void Save()
	{
		if (ProcessWatch.IsRunningFrom(_installDir))
		{
			Say(() => Lang.T("The game is running: close it first, or it writes its own values over these."));
			return;
		}
		string path = ModSettings.FilePath(_installDir);
		try
		{
			CfgFile cfg = CfgFile.Load(path);
			foreach ((SettingDef def, Control input) in _inputs)
			{
				string value = input is CheckBox box ? (box.Checked ? "true" : "false") : CfgFile.Number((double)((NumericUpDown)input).Value);
				cfg.Set(def.Section, def.Key, value);
			}
			cfg.Save(path);
			Log.Write("settings saved to " + path);
			Say(() => Lang.T("Saved. They apply the next time the game starts."));
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			string reason = ex.Message;
			Say(() => Lang.T("Could not save: {0}", reason));
		}
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_tips.Dispose();
		}
		base.Dispose(disposing);
	}
}
