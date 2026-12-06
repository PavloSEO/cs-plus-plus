using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace CastleStoryPlus.Core;

// The mod's language, as pure logic (no Unity, no game): which language to show, which language the game itself is
// set to, and the translation tables. Unit tests: CastleStoryPlus.UnitTests/Core/LocRulesTests.
//
// A table is text of "English<TAB>Russian" lines (Localization/ru/*.tsv): the English text is the key, so a text
// without a translation is simply shown in English. In a column \t, \n and \\ stand for a tab, a line break and a
// backslash; a line starting with # is a comment.
internal static class LocRules
{
	internal const string English = "en";

	internal const string Russian = "ru";

	// The game names a language by the id in its meta.json (Info/Languages/<name>/meta.json, __LANGUAGE_NAME), and
	// keeps the chosen one in Info/UserSettings/Current.json (localization.language).
	internal const string GameEnglish = "5263688b-f726-4f38-be74-6101e1cd1566";

	// The mod's own Russian language pack (Localization/game/Russian).
	internal const string GameRussian = "7d0c2b6e-4f1a-4b83-9a55-c5d1e0a7b3f2";

	// "ru", "en" or null from what a person or a file wrote ("Russian", "RU", "ru-RU", " en\n", "Auto").
	internal static string Parse(string value)
	{
		string text = (value ?? string.Empty).Trim().ToLowerInvariant();
		if (text.StartsWith("ru") || text.StartsWith("рус"))
		{
			return Russian;
		}
		if (text.StartsWith("en") || text.StartsWith("анг"))
		{
			return English;
		}
		return null;
	}

	// The language the mod shows. The config ([General] Language) wins when it names one, then the launcher's choice
	// (its RU/EN switch), then the language the game is set to.
	internal static string Resolve(string config, string launcher, string gameLanguage)
	{
		return Parse(config) ?? Parse(launcher) ?? ((gameLanguage ?? string.Empty).Trim() == GameRussian ? Russian : English);
	}

	// True when the language was chosen for the mod (config or launcher), not just read from the game.
	internal static bool Chosen(string config, string launcher)
	{
		return Parse(config) != null || Parse(launcher) != null;
	}

	// The language the game is to be set to for a chosen mod language: Russian puts the game in Russian; English
	// takes the game out of Russian and leaves any other language (French, a Workshop language) alone.
	internal static string GameLanguageFor(string language, string current)
	{
		string now = (current ?? string.Empty).Trim();
		if (language == Russian)
		{
			return GameRussian;
		}
		return (now == GameRussian || now.Length == 0) ? GameEnglish : current;
	}

	// Reads a table into the dictionary (a later line of the same English text wins). Answers the lines it could not
	// read (no tab, or an empty side).
	internal static List<string> Read(string text, Dictionary<string, string> into)
	{
		List<string> bad = new List<string>();
		foreach (string raw in (text ?? string.Empty).Split('\n'))
		{
			string line = raw.TrimEnd('\r');
			if (line.Length == 0 || line[0] == '#')
			{
				continue;
			}
			int tab = line.IndexOf('\t');
			if (tab <= 0 || tab == line.Length - 1 || line.IndexOf('\t', tab + 1) >= 0)
			{
				bad.Add(line);
				continue;
			}
			into[Unescape(line.Substring(0, tab))] = Unescape(line.Substring(tab + 1));
		}
		return bad;
	}

	internal static string Unescape(string text)
	{
		if (text.IndexOf('\\') < 0)
		{
			return text;
		}
		StringBuilder result = new StringBuilder(text.Length);
		for (int i = 0; i < text.Length; i++)
		{
			char c = text[i];
			if (c == '\\' && i + 1 < text.Length)
			{
				char next = text[++i];
				result.Append(next == 'n' ? '\n' : next == 't' ? '\t' : next);
			}
			else
			{
				result.Append(c);
			}
		}
		return result.ToString();
	}

	// The text in the table's language, or the English text itself.
	internal static string Translate(Dictionary<string, string> table, string english)
	{
		return (table != null && !string.IsNullOrEmpty(english) && table.TryGetValue(english, out string translated)) ? translated : english;
	}

	// string.Format that never throws: a translation with a wrong placeholder falls back to the English format.
	internal static string Format(Dictionary<string, string> table, string english, object[] args)
	{
		string format = Translate(table, english);
		try
		{
			return string.Format(format, args);
		}
		catch (FormatException)
		{
			return string.Format(english, args);
		}
	}

	// The language id in the game's settings file (Info/UserSettings/Current.json: "localization": { "language":
	// "<id>" }), or null when the text has none.
	internal static string GameLanguageIn(string settingsJson)
	{
		Match match = LanguageField.Match(settingsJson ?? string.Empty);
		return match.Success ? match.Groups[2].Value : null;
	}

	// The settings file's text with another language id; nothing else in it changes.
	internal static string WithGameLanguage(string settingsJson, string language)
	{
		if (string.IsNullOrEmpty(settingsJson) || string.IsNullOrEmpty(language))
		{
			return settingsJson;
		}
		return LanguageField.Replace(settingsJson, match => match.Groups[1].Value + language + match.Groups[3].Value, 1);
	}

	private static readonly Regex LanguageField = new Regex("(\"localization\"\\s*:\\s*\\{[^{}]*?\"language\"\\s*:\\s*\")([^\"]*)(\")", RegexOptions.Singleline);

	// The system fonts a game font falls back to for letters it lacks, before the ones it had: narrow faces for the
	// narrow headline fonts (Korolev, Agency FB, Plakkaat), plain ones for the text font (Proxima Nova).
	internal static string[] FontFallbacks(string fontName, string[] had)
	{
		string name = (fontName ?? string.Empty).ToLowerInvariant();
		bool narrow = name.Contains("korolev") || name.Contains("agency") || name.Contains("plakkaat");
		List<string> names = new List<string>();
		if (had != null && had.Length > 0)
		{
			names.Add(had[0]);
		}
		names.AddRange(narrow ? new[] { "Bahnschrift SemiCondensed", "Bahnschrift", "Arial Narrow", "Arial" } : new[] { "Segoe UI", "Arial" });
		if (had != null)
		{
			for (int i = 1; i < had.Length; i++)
			{
				if (!names.Contains(had[i]))
				{
					names.Add(had[i]);
				}
			}
		}
		return names.ToArray();
	}
}
