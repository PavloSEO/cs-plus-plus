using System.Reflection;
using BepInEx.Configuration;
using Brix.Game.Components;
using Brix.Game.Rules;
using CastleStoryPlus.Core;
using HarmonyLib;
using UnityEngine;

namespace CastleStoryPlus.Economy;

// Each brewed firefly carries more energy than the blue crystals it costs, so new workers arrive faster, and at least
// [Economy] EnergyShareOfPrice (12%) of the next new bricktron's price, so the bar moves on as the team grows.
[Feature(Features.Economy, Features.EconomyInfo)]
[HarmonyPatch]
internal static class EnergyPatch
{
	private static MethodBase TargetMethod()
	{
		return AccessTools.Method(typeof(FireflyNest.Brewery), nameof(FireflyNest.Brewery.ProcessFirefly));
	}

	private static ConfigEntry<float> _share;

	private static void Enable()
	{
		_share = Plugin.Cfg.Bind("Economy", "EnergyShareOfPrice", 0.12f, "The least energy a brewed firefly carries, as a share of the next new bricktron's price (0.12: about eight brews a bricktron however big the team; 0 = off).");
	}

	private static void Postfix(FireflyNest.Brewery __instance, GameObject go)
	{
		Firefly firefly = go.GetComponent<Firefly>();
		if (firefly == null)
		{
			return;
		}
		int energy = Mathf.RoundToInt(firefly.pureEnergy * Plugin.EnergyMultiplier.Value);
		FireflyNest nest = (__instance != null) ? __instance.Nest : null;
		float share = (_share != null) ? Mathf.Clamp(_share.Value, 0f, 1f) : 0f;
		if (nest != null && share > 0f && GeneralRules.Main != null)
		{
			int price = GeneralRules.Main.GetHomeCrystalSpawnRequiredEnergy(nest.GetActiveOrSpawnableCharacterCount());
			energy = Mathf.Max(energy, Mathf.CeilToInt(price * share));
		}
		firefly.pureEnergy = energy;
	}
}
