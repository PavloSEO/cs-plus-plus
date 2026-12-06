using System.Collections.Generic;
using BepInEx.Configuration;
using Brix.Game.Components;
using Brix.Game.Rules;
using UnityEngine;
using CastleStoryPlus.Core;
using HarmonyLib;

namespace CastleStoryPlus.Respawn;

// Server: a dead bricktron's firefly respawns for a flat amount of energy ([Respawn] Energy, 0 by default: free), not
// the price of the next new bricktron, and one at a time: at most one respawn per crystal every [Respawn] Seconds
// (60), so two dead come back after one minute and after two. New bricktrons keep the game's growing price (see
// SpawnPrice for how fast it grows).
[Feature(Features.RespawnCost, Features.RespawnCostInfo)]
[HarmonyPatch(typeof(FireflyNest), "FeedQueuedFireflies")]
internal static class RespawnCost
{
	internal static bool Enabled;

	private static ConfigEntry<int> _energy;

	private static ConfigEntry<float> _seconds;

	private static readonly Dictionary<FireflyNest, float> NextAt = new Dictionary<FireflyNest, float>();

	internal static int Energy => (_energy != null) ? Mathf.Max(0, _energy.Value) : 0;

	internal static float Seconds => (_seconds != null) ? Mathf.Max(0f, _seconds.Value) : 60f;

	private static void Enable()
	{
		Enabled = true;
		_energy = Plugin.Cfg.Bind("Respawn", "Energy", 0, "Energy a dead worker's respawn costs (0 = free).");
		_seconds = Plugin.Cfg.Bind("Respawn", "Seconds", 60f, "Seconds between two respawns at one crystal: the dead come back one after another, one each this often.");
	}

	// Seconds until this crystal may respawn the next one (0: now).
	internal static float Wait(FireflyNest nest)
	{
		return (nest != null && NextAt.TryGetValue(nest, out float at)) ? Mathf.Max(0f, at - Time.time) : 0f;
	}

	// The game's loop, with the flat price and the pace.
	private static bool Prefix(FireflyNest __instance)
	{
		if (Wait(__instance) > 0f)
		{
			return false;
		}
		int price = Energy;
		if (__instance.GetAvailablePurifiedEnergy() < price)
		{
			return false;
		}
		Firefly firefly = __instance.GetFireflyOfCondition((Firefly ff) => ff.queued && !ff.IsSpawning && ff.captureTimer.Check());
		if (firefly == null)
		{
			return false;
		}
		if (price > 0)
		{
			__instance.ConsumeUnnamedFirefliesUpTo(price);
		}
		__instance.SpawnBricktronFromFirefly(firefly);
		NextAt[__instance] = Time.time + Seconds;
		return false;
	}
}

// A new bricktron's price grows [Economy] SpawnPriceGrowth as fast as in the game (0.7: 70%): the game asks 100
// energy, then 60 more for each bricktron past the sixth.
[Feature(Features.RespawnCost, Features.RespawnCostInfo)]
[HarmonyPatch(typeof(GeneralRules), nameof(GeneralRules.GetHomeCrystalSpawnRequiredEnergy))]
[HarmonyPriority(Priority.First)]
internal static class SpawnPrice
{
	private static ConfigEntry<float> _growth;

	private static void Enable()
	{
		_growth = Plugin.Cfg.Bind("Economy", "SpawnPriceGrowth", 0.7f, "How fast a new bricktron's price grows with the number of bricktrons, relative to the game (1 = the game's 60 energy per bricktron past the sixth).");
	}

	private static void Postfix(GeneralRules __instance, int activeCharacters, ref int __result)
	{
		float growth = (_growth != null) ? Mathf.Clamp(_growth.Value, 0f, 1f) : 1f;
		int extra = __instance.homeCrystalSpawnRequiredEnergyFactor * Mathf.Max(activeCharacters - __instance.homeCrystalSpawnRequiredEnergyBeginCount, 0);
		__result -= Mathf.RoundToInt(extra * (1f - growth));
	}
}

// A player's dead bricktron carries no refund home (by default the game refunds the full price of a new bricktron,
// which would pay for the respawn and more), so the respawn really costs the flat price. Fireflies of AI factions
// keep their refund: they go to the killer as plain energy.
[Feature(Features.RespawnCost, Features.RespawnCostInfo)]
[HarmonyPatch(typeof(Corpse), "GetRefundEnergy")]
internal static class RespawnCostRefundPatch
{
	private static void Postfix(Corpse __instance, ref int __result)
	{
		if (__instance.originalFaction != null && !__instance.originalFaction.isAI)
		{
			__result = 0;
		}
	}
}
