using BepInEx.Configuration;

namespace CastleStoryPlus.Core;

// A setting whose default changed: a config that still holds the old default gets the new one, once (the config
// remembers which changes it has had in [Defaults] Version). A value the player chose stays.
internal static class DefaultChanges
{
	// 1: rc4 raised RichIron Bonus 0.25 -> 1, EnergyMultiplier 1.3 -> 2, SharedStorageRange 48 -> 300.
	// 2: rc5 gave the bricktrons their yellow back: TeamBodies NeutralScarves true -> false.
	// 3: rc7 giant Size 1.25 -> 1.3, HoldRules MoveSeconds 60 -> 20, GeneralBonusPerLevel 0.01 -> 0.02.
	// 4: 0.4.0 EnergyMultiplier 2 -> 5, a new bricktron's price grows 70% as fast, respawns free and one a minute.
	private const int Version = 5;

	private static ConfigEntry<int> _seen;

	private static int _had = -1;

	internal static void Raise(ConfigEntry<float> entry, float oldDefault, int change = 1)
	{
		if (entry == null || !Due(change) || System.Math.Abs(entry.Value - oldDefault) > 1e-4f)
		{
			return;
		}
		entry.Value = (float)entry.DefaultValue;
		Log(entry, oldDefault.ToString());
	}

	internal static void Change(ConfigEntry<bool> entry, bool oldDefault, int change)
	{
		if (entry == null || !Due(change) || entry.Value != oldDefault)
		{
			return;
		}
		entry.Value = (bool)entry.DefaultValue;
		Log(entry, oldDefault.ToString());
	}

	private static void Log(ConfigEntryBase entry, string old)
	{
		Plugin.Log.LogInfo("Defaults: [" + entry.Definition.Section + "] " + entry.Definition.Key + " " + old + " -> " + entry.BoxedValue + " (the new default)");
	}

	// Whether this config has not had that change yet. The version it had is read (and the new one recorded) on the
	// first call, so every setting looked at later in the same start is judged by it too.
	private static bool Due(int change)
	{
		if (_seen == null)
		{
			_seen = Plugin.Cfg.Bind("Defaults", "Version", 0, "Which default changes this config has had (set by the mod; do not change).");
			_had = _seen.Value;
			if (_seen.Value < Version)
			{
				_seen.Value = Version;
			}
		}
		return _had < change;
	}
}
