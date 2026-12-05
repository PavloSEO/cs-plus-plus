using System.Collections.Generic;
using Brix.Engine;
using Brix.Assets;
using CastleStoryPlus.Core;
using HarmonyLib;
using UnityEngine;

namespace CastleStoryPlus.Metallurgy;

// More iron ore in the deep rock ([RichIron] VeinShare): once the noises are made, the iron noise's threshold is
// lowered until it matches VeinShare times as many points of a fixed sample as the game's threshold did. The same seed
// and the same sample give the same threshold on every machine (each makes the deep rock itself, so clients need the
// mod and the same value). Only rock nobody has dug yet changes. The map's noise.json keeps the game's threshold, so
// the next load starts from it again instead of lowering it twice.
[Feature(Features.RichIron, Features.RichIronInfo)]
[HarmonyPatch(typeof(VoxelNoiseConfigurator), nameof(VoxelNoiseConfigurator.Init))]
internal static class IronVeins
{
	private const int IronType = (int)VoxelTerrainType.Iron;

	private const int Samples = 20000;

	// The iron entry changed and the game's threshold for it.
	internal static VoxelNoiseConfigurator.NoiseConfig Changed;

	internal static float Original;

	private static void Prefix(out bool __state)
	{
		VoxelNoiseConfigurator configurator = VoxelNoiseConfigurator.Instance;
		__state = configurator != null && !configurator.initialized;
	}

	private static void Postfix(bool __state)
	{
		VoxelNoiseConfigurator configurator = VoxelNoiseConfigurator.Instance;
		if (!__state || configurator == null || configurator.NoiseConfigList == null)
		{
			return;
		}
		Changed = null;
		float factor = RichIron.VeinShare;
		VoxelNoiseConfigurator.NoiseConfig iron = configurator.NoiseConfigList.Find((VoxelNoiseConfigurator.NoiseConfig c) => c != null && c.Type == IronType && c.Enabled);
		if (iron == null || iron.NoiseComponent == null || Mathf.Approximately(factor, 1f))
		{
			return;
		}
		System.Random random = new System.Random(7);
		double[] values = new double[Samples];
		for (int i = 0; i < Samples; i++)
		{
			values[i] = iron.NoiseComponent.GetValue(new Vector3(random.Next(0, 512), random.Next(0, 128), random.Next(0, 512)));
		}
		float threshold = IronRules.ThresholdFor(values, iron.Threshold, factor);
		if (Mathf.Approximately(threshold, iron.Threshold))
		{
			return;
		}
		Original = iron.Threshold;
		Changed = iron;
		iron.Threshold = threshold;
		Plugin.Log.LogInfo("IronVeins: iron noise threshold " + Original.ToString("0.0000") + " -> " + threshold.ToString("0.0000") + " (x" + factor.ToString("0.##") + " iron ore)");
	}
}

// The map's noise.json is written with the game's iron threshold. The live entry is never touched (the deep rock may
// be built on other threads while the game saves): the list handed to the writer is a copy with a copy of the iron
// entry at the game's threshold.
[Feature(Features.RichIron, Features.RichIronInfo)]
[HarmonyPatch(typeof(Asset_Map), "Disk_WriteNoiseData")]
internal static class IronVeinsSavePatch
{
	internal static bool Writing;

	private static void Prefix()
	{
		Writing = true;
	}

	private static System.Exception Finalizer(System.Exception __exception)
	{
		Writing = false;
		return __exception;
	}
}

[Feature(Features.RichIron, Features.RichIronInfo)]
[HarmonyPatch(typeof(VoxelNoiseConfigurator), nameof(VoxelNoiseConfigurator.GetAllNoiseTypes))]
internal static class IronVeinsSaveListPatch
{
	private static void Postfix(ref List<VoxelNoiseConfigurator.NoiseConfig> __result)
	{
		VoxelNoiseConfigurator.NoiseConfig changed = IronVeins.Changed;
		int index = (IronVeinsSavePatch.Writing && changed != null && __result != null) ? __result.IndexOf(changed) : -1;
		if (index < 0)
		{
			return;
		}
		List<VoxelNoiseConfigurator.NoiseConfig> copy = new List<VoxelNoiseConfigurator.NoiseConfig>(__result);
		copy[index] = new VoxelNoiseConfigurator.NoiseConfig
		{
			Enabled = changed.Enabled,
			Type = changed.Type,
			NoiseAssetKey = changed.NoiseAssetKey,
			Threshold = IronVeins.Original,
			UseRange = changed.UseRange,
			Start = changed.Start,
			End = changed.End
		};
		__result = copy;
	}
}
