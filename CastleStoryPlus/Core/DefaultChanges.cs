using BepInEx.Configuration;

namespace CastleStoryPlus.Core;

// A setting whose default was raised: a config that still holds the old default gets the new one, once (the config
// remembers which changes it has had in [Defaults] Version). A value the player chose stays.
internal static class DefaultChanges
{
	// 1: rc4 raised RichIron Bonus 0.25 -> 1, EnergyMultiplier 1.3 -> 2, SharedStorageRange 48 -> 300.
	private const int Version = 1;

	private static ConfigEntry<int> _seen;

	private static bool _migrating;

	internal static void Raise(ConfigEntry<float> entry, float oldDefault)
	{
		if (entry == null || !Migrating() || System.Math.Abs(entry.Value - oldDefault) > 1e-4f)
		{
			return;
		}
		float now = (float)entry.DefaultValue;
		entry.Value = now;
		Plugin.Log.LogInfo("Defaults: [" + entry.Definition.Section + "] " + entry.Definition.Key + " " + oldDefault + " -> " + now + " (the new default)");
	}

	// Decided (and recorded) on the first call, so every setting raised later in the same start is raised too.
	private static bool Migrating()
	{
		if (_seen == null)
		{
			_seen = Plugin.Cfg.Bind("Defaults", "Version", 0, "Which default changes this config has had (set by the mod; do not change).");
			_migrating = _seen.Value < Version;
			if (_migrating)
			{
				_seen.Value = Version;
			}
		}
		return _migrating;
	}
}
