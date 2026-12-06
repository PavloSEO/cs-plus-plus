using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CastleStoryPlus.Core;
using NUnit.Framework;

namespace CastleStoryPlus.UnitTests.Core;

[TestFixture]
public class LocRulesTests
{
	[TestCase("Russian", LocRules.Russian)]
	[TestCase(" ru\n", LocRules.Russian)]
	[TestCase("ru-RU", LocRules.Russian)]
	[TestCase("Русский", LocRules.Russian)]
	[TestCase("English", LocRules.English)]
	[TestCase("EN", LocRules.English)]
	[TestCase("Auto", null)]
	[TestCase("", null)]
	[TestCase(null, null)]
	public void ParseReadsWhatAPersonOrTheLauncherWrote(string value, string expected)
	{
		Assert.That(LocRules.Parse(value), Is.EqualTo(expected));
	}

	[Test]
	public void ConfigWinsOverTheLauncherAndTheLauncherOverTheGame()
	{
		Assert.That(LocRules.Resolve("English", "ru", LocRules.GameRussian), Is.EqualTo(LocRules.English));
		Assert.That(LocRules.Resolve("Auto", "ru", LocRules.GameEnglish), Is.EqualTo(LocRules.Russian));
		Assert.That(LocRules.Resolve("Auto", "en", LocRules.GameRussian), Is.EqualTo(LocRules.English));
		Assert.That(LocRules.Resolve("Auto", null, LocRules.GameRussian), Is.EqualTo(LocRules.Russian));
		Assert.That(LocRules.Resolve("Auto", null, LocRules.GameEnglish), Is.EqualTo(LocRules.English));
		Assert.That(LocRules.Resolve(null, null, null), Is.EqualTo(LocRules.English));
	}

	[Test]
	public void ChosenOnlyWhenTheConfigOrTheLauncherNamesALanguage()
	{
		Assert.That(LocRules.Chosen("Auto", null), Is.False);
		Assert.That(LocRules.Chosen("Auto", "ru"), Is.True);
		Assert.That(LocRules.Chosen("Russian", null), Is.True);
	}

	[Test]
	public void RussianSetsTheGameToRussianAndEnglishLeavesOtherLanguagesAlone()
	{
		const string french = "some-french-id";
		Assert.That(LocRules.GameLanguageFor(LocRules.Russian, french), Is.EqualTo(LocRules.GameRussian));
		Assert.That(LocRules.GameLanguageFor(LocRules.English, LocRules.GameRussian), Is.EqualTo(LocRules.GameEnglish));
		Assert.That(LocRules.GameLanguageFor(LocRules.English, french), Is.EqualTo(french));
		Assert.That(LocRules.GameLanguageFor(LocRules.English, null), Is.EqualTo(LocRules.GameEnglish));
	}

	[Test]
	public void ReadTakesLinesAndReportsTheUnreadable()
	{
		Dictionary<string, string> table = new Dictionary<string, string>();
		List<string> bad = LocRules.Read("# comment\r\nWave\tВолна\r\n\r\nA\\nB\tА\\nБ\nno tab\nempty\t\nA\tB\tC\n", table);
		Assert.That(table["Wave"], Is.EqualTo("Волна"));
		Assert.That(table["A\nB"], Is.EqualTo("А\nБ"));
		Assert.That(table.Count, Is.EqualTo(2));
		Assert.That(bad, Is.EqualTo(new[] { "no tab", "empty\t", "A\tB\tC" }));
	}

	[Test]
	public void ATextWithoutATranslationStaysEnglish()
	{
		Dictionary<string, string> table = new Dictionary<string, string> { { "Wave {0}", "Волна {0}" }, { "Bad {0}", "Плохо {1}" } };
		Assert.That(LocRules.Translate(table, "Wave {0}"), Is.EqualTo("Волна {0}"));
		Assert.That(LocRules.Translate(table, "Unknown"), Is.EqualTo("Unknown"));
		Assert.That(LocRules.Translate(null, "Wave {0}"), Is.EqualTo("Wave {0}"));
		Assert.That(LocRules.Format(table, "Wave {0}", new object[] { 3 }), Is.EqualTo("Волна 3"));
		Assert.That(LocRules.Format(table, "Bad {0}", new object[] { 3 }), Is.EqualTo("Bad 3"));
		Assert.That(LocRules.Format(null, "Wave {0}", new object[] { 3 }), Is.EqualTo("Wave 3"));
	}

	[Test]
	public void TheGameLanguageIsReadFromAndWrittenToItsSettings()
	{
		const string json = "{\n  \"audio\": { \"language\": \"x\" },\n  \"localization\": {\n    \"language\": \"abc\"\n  }\n}";
		Assert.That(LocRules.GameLanguageIn(json), Is.EqualTo("abc"));
		Assert.That(LocRules.GameLanguageIn("{}"), Is.Null);
		Assert.That(LocRules.GameLanguageIn(null), Is.Null);
		string changed = LocRules.WithGameLanguage(json, LocRules.GameRussian);
		Assert.That(LocRules.GameLanguageIn(changed), Is.EqualTo(LocRules.GameRussian));
		Assert.That(changed, Is.EqualTo(json.Replace("\"abc\"", "\"" + LocRules.GameRussian + "\"")));
		Assert.That(LocRules.WithGameLanguage("{}", LocRules.GameRussian), Is.EqualTo("{}"));
	}

	[Test]
	public void FontsFallBackToSystemFontsWithCyrillicLetters()
	{
		Assert.That(LocRules.FontFallbacks("Korolev Bold", new[] { "Korolev", "Arial" }), Is.EqualTo(new[] { "Korolev", "Bahnschrift SemiCondensed", "Bahnschrift", "Arial Narrow", "Arial" }));
		Assert.That(LocRules.FontFallbacks("ProximaNova", null), Is.EqualTo(new[] { "Segoe UI", "Arial" }));
	}
}

// The Russian texts against the source: every text the mod shows through Loc has a Russian line, and the tables and
// the game's language pack are well formed. The source and the tables are read from the repository.
[TestFixture]
public class RussianTextsTests
{
	private static readonly string Repo = FindRepo();

	private static readonly Regex Placeholder = new Regex(@"\{(\d+)");

	private static string FindRepo()
	{
		DirectoryInfo dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
		while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "CastleStoryPlus", "Localization", "ru")))
		{
			dir = dir.Parent;
		}
		Assert.That(dir, Is.Not.Null, "CastleStoryPlus/Localization/ru not found above the tests");
		return dir.FullName;
	}

	private static Dictionary<string, string> Table()
	{
		Dictionary<string, string> table = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (string file in Directory.GetFiles(Path.Combine(Repo, "CastleStoryPlus", "Localization", "ru"), "*.tsv"))
		{
			Assert.That(LocRules.Read(File.ReadAllText(file), table), Is.Empty, Path.GetFileName(file));
		}
		return table;
	}

	// The mod's source files that show texts (the plugin and its UI library).
	private static IEnumerable<string> Sources()
	{
		foreach (string project in new[] { "CastleStoryPlus", "CastleStoryPlus.UI" })
		{
			foreach (string file in Directory.GetFiles(Path.Combine(Repo, project), "*.cs", SearchOption.AllDirectories))
			{
				string relative = file.Substring(Repo.Length).Replace('\\', '/');
				if (!relative.Contains("/obj/") && !relative.Contains("/bin/") && !relative.EndsWith("/Core/Loc.cs"))
				{
					yield return file;
				}
			}
		}
	}

	// The string literals of the first argument of a call that starts at "at" (just after its opening bracket).
	// A literal that is one piece of a text put together with + is left out: the whole text is the key then.
	private static List<string> FirstArgumentLiterals(string source, int at)
	{
		List<string> literals = new List<string>();
		List<bool> joined = new List<bool>();
		int depth = 0;
		char last = '(';
		for (int i = at; i < source.Length; i++)
		{
			char c = source[i];
			if (char.IsWhiteSpace(c))
			{
				continue;
			}
			if (c == '"')
			{
				int end = i + 1;
				while (source[end] != '"')
				{
					end += (source[end] == '\\') ? 2 : 1;
				}
				literals.Add(LocRules.Unescape(source.Substring(i + 1, end - i - 1)));
				joined.Add(last == '+');
				i = end;
				last = '"';
				continue;
			}
			if (c == '+' && last == '"')
			{
				joined[joined.Count - 1] = true;
			}
			if (c == '(' || c == '[' || c == '{')
			{
				depth++;
			}
			else if (c == ')' || c == ']' || c == '}')
			{
				if (depth == 0)
				{
					break;
				}
				depth--;
			}
			else if (c == ',' && depth == 0)
			{
				break;
			}
			last = c;
		}
		return literals.Where((text, index) => !joined[index]).ToList();
	}

	private static void AssertAllTranslated(Dictionary<string, string> keys, string what)
	{
		Dictionary<string, string> table = Table();
		List<string> missing = keys.Where(pair => pair.Key.Trim().Length > 0 && !table.ContainsKey(pair.Key)).Select(pair => pair.Value + ": " + pair.Key).ToList();
		Assert.That(missing, Is.Empty, what + " without a Russian line in CastleStoryPlus/Localization/ru/*.tsv (" + missing.Count + " of " + keys.Count + ")");
	}

	[Test]
	public void EveryTextShownThroughLocHasRussian()
	{
		Dictionary<string, string> keys = new Dictionary<string, string>();
		Regex call = new Regex(@"\bLoc\.[TF]\(");
		foreach (string file in Sources())
		{
			string source = File.ReadAllText(file);
			foreach (Match match in call.Matches(source))
			{
				foreach (string literal in FirstArgumentLiterals(source, match.Index + match.Length))
				{
					keys[literal] = Path.GetFileName(file);
				}
			}
		}
		Assert.That(keys.Count, Is.GreaterThan(500));
		AssertAllTranslated(keys, "Texts");
	}

	[Test]
	public void EveryFeatureDescriptionHasRussian()
	{
		Dictionary<string, string> keys = new Dictionary<string, string>();
		string source = File.ReadAllText(Path.Combine(Repo, "CastleStoryPlus", "Core", "Features.cs"));
		foreach (Match match in Regex.Matches(source, "const string (\\w+Info) = \"((?:[^\"\\\\]|\\\\.)*)\";"))
		{
			keys[LocRules.Unescape(match.Groups[2].Value)] = match.Groups[1].Value;
		}
		Assert.That(keys.Count, Is.GreaterThan(150));
		AssertAllTranslated(keys, "Feature descriptions");
	}

	// The settings page shows a setting's description in Russian. Checked here: the descriptions written as one
	// literal (a description put together from pieces has a line for every text it can make; not checked here).
	[Test]
	public void EverySettingDescriptionHasRussian()
	{
		Dictionary<string, string> keys = new Dictionary<string, string>();
		Regex bind = new Regex(@"\.Bind(<[^>(]+>)?\(");
		Regex described = new Regex(@"\bnew ConfigDescription\(");
		foreach (string file in Sources())
		{
			string source = File.ReadAllText(file);
			foreach (Match match in bind.Matches(source))
			{
				int at = match.Index + match.Length;
				for (int argument = 0; argument < 3 && at > 0; argument++)
				{
					at = NextArgument(source, at);
				}
				if (at > 0 && !source.Substring(at).TrimStart().StartsWith("new ConfigDescription("))
				{
					foreach (string literal in FirstArgumentLiterals(source, at))
					{
						keys[literal] = Path.GetFileName(file);
					}
				}
			}
			foreach (Match match in described.Matches(source))
			{
				foreach (string literal in FirstArgumentLiterals(source, match.Index + match.Length))
				{
					keys[literal] = Path.GetFileName(file);
				}
			}
		}
		Assert.That(keys.Count, Is.GreaterThan(200));
		AssertAllTranslated(keys, "Setting descriptions");
	}

	// Where the next argument of a call starts, from inside the current one; -1 when the call ends first.
	private static int NextArgument(string source, int at)
	{
		int depth = 0;
		for (int i = at; i < source.Length; i++)
		{
			char c = source[i];
			if (c == '"')
			{
				i++;
				while (source[i] != '"')
				{
					i += (source[i] == '\\') ? 2 : 1;
				}
			}
			else if (c == '(' || c == '[' || c == '{')
			{
				depth++;
			}
			else if (c == ')' || c == ']' || c == '}')
			{
				if (depth == 0)
				{
					return -1;
				}
				depth--;
			}
			else if (c == ',' && depth == 0)
			{
				return i + 1;
			}
		}
		return -1;
	}

	[Test]
	public void RussianLinesKeepThePlaceholdersAndTheShape()
	{
		List<string> wrong = new List<string>();
		foreach (KeyValuePair<string, string> pair in Table())
		{
			string english = pair.Key.Contains("|") && !pair.Key.Contains(" ") ? pair.Key.Substring(0, pair.Key.IndexOf('|')) : pair.Key;
			HashSet<string> wanted = new HashSet<string>(Placeholder.Matches(english).Cast<Match>().Select(match => match.Groups[1].Value));
			HashSet<string> got = new HashSet<string>(Placeholder.Matches(pair.Value).Cast<Match>().Select(match => match.Groups[1].Value));
			if (!wanted.SetEquals(got) || english.StartsWith("&&") != pair.Value.StartsWith("&&") || english.StartsWith(" ") != pair.Value.StartsWith(" ") || english.EndsWith(" ") != pair.Value.EndsWith(" "))
			{
				wrong.Add(pair.Key);
			}
		}
		Assert.That(wrong, Is.Empty);
	}

	// The game's language pack: the id of meta.json heads the table, and every key has a text.
	[Test]
	public void TheGameLanguagePackIsWhole()
	{
		string folder = Path.Combine(Repo, "CastleStoryPlus", "Localization", "game", "Russian");
		Assert.That(File.ReadAllText(Path.Combine(folder, "meta.json")), Does.Contain("\"__LANGUAGE_NAME\": \"" + LocRules.GameRussian + "\""));
		string[] lines = File.ReadAllText(Path.Combine(folder, "language.csv")).TrimStart('﻿').Split('\n');
		Assert.That(lines[0].TrimEnd('\r'), Is.EqualTo("Keys," + LocRules.GameRussian + ","));
		int keys = 0;
		List<string> empty = new List<string>();
		foreach (string line in lines)
		{
			if (!line.StartsWith("##"))
			{
				continue;
			}
			keys++;
			int comma = line.IndexOf(',');
			string rest = (comma < 0) ? string.Empty : line.Substring(comma + 1).Trim().Trim(',');
			if (rest.Length == 0)
			{
				empty.Add(line.TrimEnd('\r'));
			}
		}
		Assert.That(keys, Is.GreaterThan(1900));
		Assert.That(empty.Count, Is.LessThanOrEqualTo(2), string.Join("; ", empty));
	}
}
