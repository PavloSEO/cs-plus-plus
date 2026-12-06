using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace CastleStoryPlus.Core;

// The mod's texts in the player's language: Loc.T("English text") answers the Russian text when the mod runs in
// Russian (GameLanguage decides that when the plugin starts), else the English text itself. The Russian tables are
// Localization/ru/*.tsv, built into the assembly (format: LocRules). A text the tables lack is shown in English.
internal static class Loc
{
	private static Dictionary<string, string> _table;

	internal static bool Russian => _table != null;

	internal static int Count => (_table != null) ? _table.Count : 0;

	internal static string T(string english)
	{
		return (_table == null) ? english : LocRules.Translate(_table, english);
	}

	// A text whose English has two meanings: the table's "English|context" line, else the plain one.
	internal static string T(string english, string context)
	{
		return (_table != null && _table.TryGetValue(english + "|" + context, out string translated)) ? translated : T(english);
	}

	internal static string F(string english, params object[] args)
	{
		return LocRules.Format(_table, english, args);
	}

	// Switches the mod's texts to a language ("ru" loads the tables, anything else is English).
	internal static void Use(string language)
	{
		if (language != LocRules.Russian)
		{
			_table = null;
			return;
		}
		Dictionary<string, string> table = new Dictionary<string, string>(StringComparer.Ordinal);
		Assembly assembly = typeof(Loc).Assembly;
		foreach (string name in assembly.GetManifestResourceNames())
		{
			if (!name.EndsWith(".tsv", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			foreach (string bad in LocRules.Read(Resource(assembly, name), table))
			{
				Plugin.Log.LogWarning("Localization: unreadable line in " + name + ": " + bad);
			}
		}
		_table = table;
	}

	// A file built into the assembly whose name ends with the given text, or null.
	internal static string Resource(string ending)
	{
		Assembly assembly = typeof(Loc).Assembly;
		foreach (string name in assembly.GetManifestResourceNames())
		{
			if (name.EndsWith(ending, StringComparison.OrdinalIgnoreCase))
			{
				return Resource(assembly, name);
			}
		}
		return null;
	}

	private static string Resource(Assembly assembly, string name)
	{
		using (Stream stream = assembly.GetManifestResourceStream(name))
		using (StreamReader reader = new StreamReader(stream, System.Text.Encoding.UTF8))
		{
			return reader.ReadToEnd();
		}
	}
}
