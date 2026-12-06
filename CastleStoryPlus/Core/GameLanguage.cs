using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Configuration;
using Brix.NewUI.UserSettings_;
using Brix.Utils;
using HarmonyLib;
using I2.Loc;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CastleStoryPlus.Core;

// The language of the game and the mod. The game has English and French (Info/Languages/<name>: language.csv and
// meta.json) and reads more languages from Info/UGC/Languages; the mod brings Russian as such a language pack
// (Localization/game/Russian, written to Info/UGC/Languages/Russian when the plugin starts) and has Russian for its
// own texts (Loc). Which language is used, in this order (LocRules.Resolve): [General] Language when it names one,
// the launcher's RU/EN switch (the file BepInEx/config/CastleStoryPlus.language), else the language the game is set
// to. A chosen language is also set in the game (Info/UserSettings/Current.json): Russian puts the game in Russian,
// English takes it out of Russian and leaves French or a Workshop language alone.
[Feature]
[HarmonyPatch(typeof(I2Helper), nameof(I2Helper.InitIfNeeded))]
internal static class GameLanguage
{
	internal const string LauncherFile = "CastleStoryPlus.language";

	private const string PackFolder = "Info/UGC/Languages/Russian";

	private const string SettingsFile = "Info/UserSettings/Current.json";

	private static bool _chosen;

	private static bool _imported;

	// Called first thing when the plugin starts: the features build their menus and Lua texts right after it.
	internal static void Start(ConfigFile config)
	{
		try
		{
			string configured = config.Bind("General", "Language", "Auto", new ConfigDescription("The language of the mod's texts and of the game: Auto (the launcher's RU/EN switch, else the language the game is set to), English or Russian. Read when the game starts.", new AcceptableValueList<string>("Auto", "English", "Russian"))).Value;
			string launcher = ReadFile(Path.Combine(BepInEx.Paths.ConfigPath, LauncherFile));
			string settingsPath = Path.Combine(UnityCompat.GameFolder, SettingsFile);
			string settings = ReadFile(settingsPath);
			string current = LocRules.GameLanguageIn(settings);
			string language = LocRules.Resolve(configured, launcher, current);
			_chosen = LocRules.Chosen(configured, launcher);
			Loc.Use(language);
			WritePack();
			if (_chosen && settings != null)
			{
				string changed = LocRules.WithGameLanguage(settings, LocRules.GameLanguageFor(language, current));
				if (changed != settings)
				{
					File.WriteAllText(settingsPath, changed);
				}
			}
			Plugin.Log.LogInfo("Language: " + language + (_chosen ? " (chosen)" : " (the game's)") + ", " + Loc.Count + " texts");
		}
		catch (Exception ex)
		{
			Plugin.Log.LogWarning("Language: " + ex.Message);
		}
	}

	private static void Enable()
	{
		SceneManager.sceneLoaded += (scene, mode) => CyrillicFonts.Prepare();
	}

	private static string ReadFile(string path)
	{
		return File.Exists(path) ? File.ReadAllText(path) : null;
	}

	// The language pack as the game's own languages are: a folder with meta.json and language.csv.
	private static void WritePack()
	{
		string folder = Path.Combine(UnityCompat.GameFolder, PackFolder);
		foreach (string name in new[] { "meta.json", "language.csv" })
		{
			string text = Loc.Resource("game.Russian." + name);
			string path = Path.Combine(folder, name);
			if (text != null && ReadFile(path) != text)
			{
				Directory.CreateDirectory(folder);
				File.WriteAllText(path, text);
			}
		}
	}

	// Before the game looks up its language for the first time (and falls back to English, saving that, when it does
	// not know the language yet): the Russian table is put into the game's translations, and a chosen language into
	// the settings the game is about to read.
	private static void Prefix(bool ____initAttempted)
	{
		if (____initAttempted || _imported)
		{
			return;
		}
		_imported = true;
		try
		{
			string csv = Loc.Resource("game.Russian.language.csv");
			LocalizationManager.UpdateSources();
			if (csv != null && LocalizationManager.Sources.Count > 0)
			{
				LocalizationManager.Sources[0].Import_CSV(null, csv, eSpreadsheetUpdateMode.Merge);
			}
			if (_chosen)
			{
				UserSettings settings = UserSettingsReader.Read();
				string wanted = LocRules.GameLanguageFor(Loc.Russian ? LocRules.Russian : LocRules.English, settings.localization.language);
				if (settings.localization.language != wanted)
				{
					settings.localization.language = wanted;
					UserSettingsReader.Save(settings);
				}
			}
		}
		catch (Exception ex)
		{
			Plugin.Log.LogWarning("Language: " + ex);
		}
	}
}

// Cyrillic letters for the game's fonts. None of them has any (Korolev, Proxima Nova, Agency FB, Plakkaat: all
// dynamic fonts with Latin letters only), so Unity draws every Russian letter from a font of the system, chosen by
// its own list, and adds letters to the font's texture as texts ask for them: a letter or size that is not there yet
// rebuilds the texture and with it every text of that font on screen. In Russian each font gets system fonts that
// look like it as its fallback, and after a scene has loaded the whole alphabet is put into the font textures at
// once, in the sizes and styles the texts of the scene use, so that playing does not add them one by one.
internal static class CyrillicFonts
{
	private const string Letters = "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя«»—№";

	private static readonly HashSet<int> Named = new HashSet<int>();

	internal static void Prepare()
	{
		if (!Loc.Russian && LocalizationManager.CurrentLanguage != LocRules.GameRussian)
		{
			return;
		}
		try
		{
			HashSet<string> requested = new HashSet<string>();
			foreach (Text text in Resources.FindObjectsOfTypeAll<Text>())
			{
				Font font = text.font;
				if (font == null || !font.dynamic)
				{
					continue;
				}
				if (Named.Add(font.InstanceId()))
				{
					font.fontNames = LocRules.FontFallbacks(font.name, font.fontNames);
				}
				Canvas canvas = text.canvas;
				int size = Mathf.CeilToInt(text.fontSize * ((canvas != null) ? canvas.scaleFactor : 1f));
				if (size > 0 && size <= 96 && requested.Add(font.InstanceId() + ":" + size + ":" + (int)text.fontStyle))
				{
					font.RequestCharactersInTexture(Letters, size, text.fontStyle);
				}
			}
		}
		catch (Exception ex)
		{
			Plugin.Log.LogWarning("Language: fonts: " + ex.Message);
		}
	}
}
