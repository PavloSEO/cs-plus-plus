using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using CastleStoryPlus.Core;
using HarmonyLib;

namespace CastleStoryPlus;

[BepInPlugin(Guid, Name, Version)]
public class Plugin : BaseUnityPlugin
{
	public const string Guid = "com.tricky12321.castlestoryplus";

#if ESSENTIALS
	public const string Name = "Castle Story++ - Essentials";
#else
	public const string Name = "Castle Story++";
#endif

	public const string Version = "0.4.0";

	// The Castle Story Plus release this fork is based on.
	public const string BaseVersion = "0.11.2";

	// The folder the installer puts the port in, beside the game's own files.
	public const string PortFolder = "CastleStoryPlusPlus-Unity6";

	// The folder the port had before the rename (the launcher and the installer move it to PortFolder).
	public const string LegacyPortFolder = "SpiderHeadAddon-Unity6";

	internal static ManualLogSource Log;

	internal static ConfigFile Cfg;

	// The BepInEx manager object (survives scene loads); features add their MonoBehaviours here.
	internal static UnityEngine.GameObject Root;

#if !ESSENTIALS
	internal static ConfigEntry<float> EnergyMultiplier;
#endif

	// The plugin's folder (its Assets, Lua and the menu assembly). A reloaded copy (ModReload) has no file of its own.
	internal static string Directory;

	// The [Features] switches, and whether each feature is on now (FeatureToggle switches it while the game runs).
	internal static readonly List<ConfigEntry<bool>> FeatureSwitches = new List<ConfigEntry<bool>>();

	internal static readonly Dictionary<string, bool> LoadedFeatures = new Dictionary<string, bool>();

	internal static bool IsEnabled(string feature)
	{
		return LoadedFeatures.TryGetValue(feature, out bool enabled) && enabled;
	}

	private void Awake()
	{
		ModReload.Remember(typeof(Plugin).Assembly, Info.Location);
		Initialize(Logger, Config, gameObject, System.IO.Path.GetDirectoryName(Info.Location));
	}

	// Binds the settings and patches every enabled feature. Called by Awake, and by ModReload on a new copy of this
	// assembly (that copy has no plugin component of its own: it gets the startup plugin's log, config and object).
	internal static void Initialize(ManualLogSource log, ConfigFile config, UnityEngine.GameObject root, string directory)
	{
		Directory = directory;
		Log = log;
		Cfg = config;
		Root = root;
		// First: the features build their menus and texts in the language this decides.
		GameLanguage.Start(config);
#if !ESSENTIALS
		EnergyMultiplier = config.Bind("Economy", "EnergyMultiplier", 5f, "Energy carried by each brewed firefly, relative to the blue crystal it costs. 5 = new workers arrive five times as fast as in the game.");
		Core.DefaultChanges.Raise(EnergyMultiplier, 1.3f);
		Core.DefaultChanges.Raise(EnergyMultiplier, 2f, 4);
#endif
		Horde.HordeSettings.Bind(config);
		Harmony harmony = new Harmony(Guid);
		int patched = 0;
		foreach (Type type in typeof(Plugin).Assembly.GetTypes())
		{
			FeatureAttribute feature = (FeatureAttribute)Attribute.GetCustomAttribute(type, typeof(FeatureAttribute));
			if (feature == null)
			{
				continue;
			}
			// Infrastructure used by several features has no name and is always on.
			bool enabled = true;
			if (feature.Name != null && !LoadedFeatures.TryGetValue(feature.Name, out enabled))
			{
				ConfigEntry<bool> entry = config.Bind("Features", feature.Name, true, feature.Description);
				FeatureSwitches.Add(entry);
				enabled = entry.Value;
				LoadedFeatures[feature.Name] = enabled;
				FeatureToggle.Watch(entry, feature.Name);
			}
			if (feature.Name != null)
			{
				FeatureToggle.Register(harmony, feature.Name, type);
				if (enabled)
				{
					FeatureToggle.MarkStarted(feature.Name);
				}
			}
			if (!enabled)
			{
				continue;
			}
			try
			{
				if (Attribute.IsDefined(type, typeof(HarmonyPatch)))
				{
					harmony.CreateClassProcessor(type).Patch();
					patched++;
				}
				type.GetMethod("Enable", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null)?.Invoke(null, null);
			}
			catch (Exception ex)
			{
				Log.LogError("Feature '" + feature.Name + "' failed in " + type.Name + ": " + ex);
			}
		}
		// The Essentials edition says so in its Name ("Castle Story Plus - Essentials").
		Log.LogInfo(Name + " " + Version + " loaded (" + patched + " patch classes)");
	}
}
