using BepInEx.Configuration;
using CastleStoryPlus.Core;

namespace CastleStoryPlus.Experience;

// The numbers of the two-layer progression ([Progression] in the config). Every peer reads its own copy, so a
// multiplayer game should use the same values on all machines (as for the other features' settings).
[Feature(Features.Experience, Features.ExperienceInfo)]
internal static class ProgressionSettings
{
	internal static ConfigEntry<float> GeneralBonusPerLevel;

	internal static ConfigEntry<float> ApprenticeBonus;

	internal static ConfigEntry<float> MasterBonus;

	internal static ConfigEntry<float> GrandmasterBonus;

	internal static ConfigEntry<int> TierBaseXp;

	internal static ConfigEntry<float> TierGrowth;

	internal static ConfigEntry<int> TaskXp;

	internal static ConfigEntry<int> HaulingTaskXp;

	internal static ConfigEntry<int> HitXp;

	internal static ConfigEntry<int> KillXp;

	private static void Enable()
	{
		GeneralBonusPerLevel = Plugin.Cfg.Bind("Progression", "GeneralBonusPerLevel", 0.02f, "General level (all XP, 1-10): bonus per level above 1 to walking speed, health, carrying capacity and work speed.");
		Core.DefaultChanges.Raise(GeneralBonusPerLevel, 0.01f, 3);
		ApprenticeBonus = Plugin.Cfg.Bind("Progression", "ApprenticeBonus", 0.10f, "Apprentice tier of a profession or of fighting: bonus to its work speed or damage and attack speed.");
		MasterBonus = Plugin.Cfg.Bind("Progression", "MasterBonus", 0.15f, "Master tier bonus.");
		GrandmasterBonus = Plugin.Cfg.Bind("Progression", "GrandmasterBonus", 0.20f, "Grandmaster tier bonus.");
		TierBaseXp = Plugin.Cfg.Bind("Progression", "TierBaseXp", 100, "Mastery points for the first tier (Apprentice).");
		TierGrowth = Plugin.Cfg.Bind("Progression", "TierGrowth", 2.5f, "Every following tier needs this many times the points of the one before.");
		TaskXp = Plugin.Cfg.Bind("Progression", "TaskXp", 4, "Mastery points for a finished task of a profession (woodcutting, mining, building, a workshop's work).");
		HaulingTaskXp = Plugin.Cfg.Bind("Progression", "HaulingTaskXp", 1, "Mastery points for a finished hauling task (they are far more frequent than the others).");
		HitXp = Plugin.Cfg.Bind("Progression", "HitXp", 1, "Combat mastery points per hit on an enemy.");
		KillXp = Plugin.Cfg.Bind("Progression", "KillXp", 5, "Combat mastery points per kill.");
	}
}
