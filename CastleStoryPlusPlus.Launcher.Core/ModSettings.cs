using System.Globalization;
using System.Text;

namespace CastleStoryPlusPlus.Launcher.Core;

public enum SettingKind
{
	Switch,
	Number
}

// One setting of the mod's config file the launcher offers: where it is, what it is called on screen, its bounds. Label and Hint are English templates: the settings panel shows them through Lang.T.
public sealed record SettingDef(string Section, string Key, string Label, SettingKind Kind, string Default, double Min = 0, double Max = 0, double Step = 1, string Hint = "");

public static class ModSettings
{
	// The file the mod writes on its first start (BepInEx\config\<plugin guid>.cfg).
	public const string FileName = "com.tricky12321.castlestoryplus.cfg";

	// The settings players change most; the rest stay in the game's Settings > Castle Story++ settings.
	public static readonly IReadOnlyList<SettingDef> Common = new[]
	{
		new SettingDef("Economy", "EnergyMultiplier", "Energy per firefly", SettingKind.Number, "2", 0.5, 10, 0.5, "Energy per brewed firefly, relative to the blue crystal it costs."),
		new SettingDef("Features", "Rain", "Rain", SettingKind.Switch, "true", Hint: "Now and then it rains (the host decides). Applies after a restart of the game."),
		new SettingDef("Rain", "DaysBetween", "Days between rains", SettingKind.Number, "3", 0, 30, 1, "Game days between rains on average; 0: no rain by itself."),
		new SettingDef("GiantBricktron", "Size", "Giant size", SettingKind.Number, "1.3", 1, 1.6, 0.05, "Drawn size of a giant bricktron."),
		new SettingDef("Horde", "StrengthMultiplier", "Horde strength", SettingKind.Number, "1", 0.5, 3, 0.1, "Corruptron health, damage and wave size relative to the game's own."),
		new SettingDef("Horde", "PerPlayerStrength", "Strength per extra player", SettingKind.Number, "0.5", 0, 1, 0.05, "Enemies get this much stronger for every player beyond the first."),
		new SettingDef("Horde", "PopulationCap", "Bricktrons per player", SettingKind.Number, "15", 15, 30, 1, "Before research (the game's own cap is 15)."),
		new SettingDef("Saving", "AutosaveMinutes", "Autosave every (min)", SettingKind.Number, "2", 0, 60, 1, "Minutes of play between autosaves; 0: off."),
	};

	public static string FilePath(string installDir) => Path.Combine(installDir, "BepInEx", "config", FileName);
}

// A BepInEx .cfg read and changed line by line: comments, order and the other entries stay as they are.
public sealed class CfgFile
{
	private readonly List<string> _lines;

	public CfgFile(string text)
	{
		_lines = text.Replace("\r\n", "\n").Split('\n').ToList();
		if (_lines.Count > 0 && _lines[^1].Length == 0)
		{
			_lines.RemoveAt(_lines.Count - 1);
		}
	}

	public static CfgFile Load(string path) => new CfgFile(File.Exists(path) ? File.ReadAllText(path) : "");

	public string? Get(string section, string key)
	{
		int at = Find(section, key, out _);
		return at < 0 ? null : ValueOf(_lines[at]);
	}

	// Changes the entry; one not in the file is added at the end of its section (the section is made when missing).
	public void Set(string section, string key, string value)
	{
		int at = Find(section, key, out int sectionEnd);
		string line = key + " = " + value;
		if (at >= 0)
		{
			_lines[at] = line;
		}
		else if (sectionEnd >= 0)
		{
			_lines.Insert(sectionEnd, line);
		}
		else
		{
			if (_lines.Count > 0 && _lines[^1].Trim().Length > 0)
			{
				_lines.Add("");
			}
			_lines.Add("[" + section + "]");
			_lines.Add("");
			_lines.Add(line);
		}
	}

	public override string ToString()
	{
		var text = new StringBuilder();
		foreach (string line in _lines)
		{
			text.Append(line).Append("\r\n");
		}
		return text.ToString();
	}

	public void Save(string path)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		string temp = path + ".tmp";
		File.WriteAllText(temp, ToString());
		File.Move(temp, path, true);
	}

	// The line of the entry (-1: none), and where a new entry of the section goes (-1: no such section).
	private int Find(string section, string key, out int sectionEnd)
	{
		sectionEnd = -1;
		bool inside = false;
		int lastEntry = -1;
		for (int i = 0; i < _lines.Count; i++)
		{
			string trimmed = _lines[i].Trim();
			if (trimmed.StartsWith('[') && trimmed.EndsWith(']'))
			{
				if (inside)
				{
					sectionEnd = lastEntry + 1;
					return -1;
				}
				inside = string.Equals(trimmed[1..^1].Trim(), section, StringComparison.OrdinalIgnoreCase);
				lastEntry = i;
				continue;
			}
			if (!inside || trimmed.Length == 0 || trimmed.StartsWith('#'))
			{
				continue;
			}
			lastEntry = i;
			int eq = trimmed.IndexOf('=');
			if (eq > 0 && string.Equals(trimmed[..eq].Trim(), key, StringComparison.OrdinalIgnoreCase))
			{
				return i;
			}
		}
		if (inside)
		{
			sectionEnd = lastEntry + 1;
		}
		return -1;
	}

	private static string ValueOf(string line)
	{
		int eq = line.IndexOf('=');
		return eq < 0 ? "" : line[(eq + 1)..].Trim();
	}

	public static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

	public static double? ParseNumber(string? text) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : null;
}
