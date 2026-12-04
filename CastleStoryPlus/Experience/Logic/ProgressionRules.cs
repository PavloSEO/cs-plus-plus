using System;

namespace CastleStoryPlus.Experience;

// Pure rules of the two-layer progression: the general level (all XP), the mastery of one profession (only XP from
// practising it) with its tiers, and the starting talent. Settings come in as arguments.
internal static class ProgressionRules
{
	// Mastery slots: eight kinds of work, then the two ways of fighting.
	public const int Woodcutting = 0;
	public const int Mining = 1;
	public const int Crafting = 2;
	public const int Loom = 3;
	public const int Altar = 4;
	public const int Forge = 5;
	public const int Building = 6;
	public const int Hauling = 7;
	public const int Melee = 8;
	public const int Archery = 9;

	public const int WorkProfessions = 8;
	public const int SlotCount = 10;
	public const int MaxTier = 3;
	public const int MaxGeneralLevel = 10;

	private const int FirstLevelXp = 20;
	private const int ExtraXpPerLevel = 10;

	private static readonly string[] Names = { "Woodcutting", "Mining", "Crafting", "Loom", "Altar", "Forge", "Building", "Hauling", "Melee", "Archery" };

	private static readonly string[] TierNames = { "Novice", "Apprentice", "Master", "Grandmaster" };

	public static string NameOf(int slot)
	{
		return (slot >= 0 && slot < SlotCount) ? Names[slot] : "?";
	}

	public static string TierName(int tier)
	{
		return TierNames[Math.Max(0, Math.Min(MaxTier, tier))];
	}

	// ---- general level (from all XP): total XP to reach a level: L2 = 20, L3 = 50, L4 = 90 ... L10 = 540.

	public static int XpForLevel(int level)
	{
		int steps = Math.Max(1, Math.Min(MaxGeneralLevel, level)) - 1;
		return steps * FirstLevelXp + ExtraXpPerLevel * steps * (steps - 1) / 2;
	}

	public static int LevelFor(int xp)
	{
		int level = 1;
		while (level < MaxGeneralLevel && xp >= XpForLevel(level + 1))
		{
			level++;
		}
		return level;
	}

	// 0..1 from the current level towards the next; full at the top.
	public static float LevelProgress(int xp)
	{
		int level = LevelFor(xp);
		if (level >= MaxGeneralLevel)
		{
			return 1f;
		}
		int from = XpForLevel(level);
		return Clamp01((float)(xp - from) / (XpForLevel(level + 1) - from));
	}

	// Level 1 has no bonus; the cap is level 10.
	public static float GeneralBonus(int level, float perLevel)
	{
		return perLevel * (Math.Max(1, Math.Min(MaxGeneralLevel, level)) - 1);
	}

	// ---- mastery tiers: a geometric curve, every tier takes `ratio` times as many points as the one before.

	// Total points to reach a tier: base, base * (1 + ratio), base * (1 + ratio + ratio^2).
	public static int PointsForTier(int tier, int baseXp, float ratio)
	{
		double total = 0;
		double step = baseXp;
		for (int i = 0; i < Math.Min(tier, MaxTier); i++)
		{
			total += step;
			step *= ratio;
		}
		return (int)Math.Round(total);
	}

	public static int TierFor(int points, int baseXp, float ratio)
	{
		int tier = 0;
		while (tier < MaxTier && points >= PointsForTier(tier + 1, baseXp, ratio))
		{
			tier++;
		}
		return tier;
	}

	public static float TierProgress(int points, int baseXp, float ratio)
	{
		int tier = TierFor(points, baseXp, ratio);
		if (tier >= MaxTier)
		{
			return 1f;
		}
		int from = PointsForTier(tier, baseXp, ratio);
		return Clamp01((float)(points - from) / Math.Max(1, PointsForTier(tier + 1, baseXp, ratio) - from));
	}

	// The speed or yield bonus of a tier (0 for a novice).
	public static float TierBonus(int tier, float apprentice, float master, float grandmaster)
	{
		switch (tier)
		{
			case 1: return apprentice;
			case 2: return master;
			case 3: return grandmaster;
			default: return 0f;
		}
	}

	// ---- starting talent

	// A work profession that starts one tier up, rolled from a seed every machine knows (the unit's network id), so
	// the same unit gets the same talent wherever it is worked out. An integer hash, not System.Random: the
	// sequence of that differs between runtimes.
	public static int RollTalent(uint seed)
	{
		unchecked
		{
			uint x = seed * 2654435761u + 0x9E3779B9u;
			x ^= x >> 15;
			x *= 2246822519u;
			x ^= x >> 13;
			x *= 3266489917u;
			x ^= x >> 16;
			return (int)(x % (uint)WorkProfessions);
		}
	}

	// ---- which instruction is which profession

	// A task that did not come from a goal, by the instruction's name. `worked` is the profession of the station
	// the worker stood at (for "WorkOnRecipe"), or -1. -1 = no mastery.
	public static int ProfessionOfInstruction(string description, int worked)
	{
		switch (description)
		{
			case "CutNewTree":
			case "TransformLog":
				return Woodcutting;
			case "GoDig":
				return Mining;
			case "WorkOnRecipe":
				return (worked >= Crafting && worked <= Forge) ? worked : -1;
			case "GoStoreInto":
			case "GoStore":
			case "GoStoreOrDrop":
			case "GoStoreOrDropAt":
			case "GoPickUpOne":
			case "GoPickUpFrom":
			case "SmartTransfer":
			case "FindIngredients":
			case "CleanUp":
			case "HarvestNature":
				return Hauling;
			default:
				return -1;
		}
	}

	// ---- save text: "talent,xp0,xp1,..." (the mastery points per slot)

	public static string ToText(int talent, int[] points)
	{
		string text = talent.ToString();
		for (int i = 0; i < SlotCount; i++)
		{
			text += "," + (i < points.Length ? points[i] : 0);
		}
		return text;
	}

	// Fills `points` and returns the talent; a bad text gives 0 and zero points.
	public static int FromText(string text, int[] points)
	{
		Array.Clear(points, 0, points.Length);
		if (string.IsNullOrEmpty(text))
		{
			return 0;
		}
		string[] parts = text.Split(',');
		int talent;
		if (!int.TryParse(parts[0], out talent) || talent < 0 || talent > WorkProfessions)
		{
			return 0;
		}
		for (int i = 0; i < SlotCount && i + 1 < parts.Length; i++)
		{
			int value;
			points[i] = (int.TryParse(parts[i + 1], out value) && value > 0) ? value : 0;
		}
		return talent;
	}

	private static float Clamp01(float value)
	{
		return value < 0f ? 0f : (value > 1f ? 1f : value);
	}
}
