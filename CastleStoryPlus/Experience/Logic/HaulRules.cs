using System;

namespace CastleStoryPlus.Experience;

// Pure rules of HaulMore (docs/specs/haul-more.md): a bricktron that has mastered hauling carries more of what is held
// in the hands (blocks, logs, ...; not what goes in the bag) per trip. Worked out from the capacity the bricktron's
// template gives a resource, on top of the general level's carrying bonus that ProgressionData already applies.
internal static class HaulRules
{
	// Most hand items per trip the setting allows: three blocks already need a giant's arms.
	public const int MaxHandItems = 4;

	// Capacity of one resource in a bricktron's own storage. original: the template's; inBag: the resource goes in the
	// bag (Apparence.BagStuff), so only the general bonus applies; generalBonus: ProgressionRules.GeneralBonus;
	// haulTier: the hauling mastery tier (0 Novice .. 3 Grandmaster); masterItems / grandmasterItems: hand items per trip
	// at Master and Grandmaster (1 = no change).
	public static int Capacity(int original, bool inBag, float generalBonus, int haulTier, int masterItems, int grandmasterItems)
	{
		original = Math.Max(0, original);
		int general = original;
		if (generalBonus > 0f && !float.IsNaN(generalBonus))
		{
			general = Math.Max(original, (int)Math.Floor(original * (1f + generalBonus) + 0.5f));
		}
		if (inBag || original == 0)
		{
			return general;
		}
		return Math.Max(general, HandItems(haulTier, masterItems, grandmasterItems));
	}

	// Hand items per trip for a hauling tier: 1 below Master.
	public static int HandItems(int haulTier, int masterItems, int grandmasterItems)
	{
		int items = (haulTier >= 3) ? Math.Max(masterItems, grandmasterItems) : (haulTier == 2) ? masterItems : 1;
		return Math.Max(1, Math.Min(MaxHandItems, items));
	}
}
