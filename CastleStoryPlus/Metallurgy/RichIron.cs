using BepInEx.Configuration;
using Brix.Engine.Nature;
using Brix.External.Factories;
using Brix.Game.AI;
using Brix.Game.AI.Damage;
using Brix.Legacy;
using CastleStoryPlus.Core;
using CastleStoryPlus.Upgrades;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Networking;

namespace CastleStoryPlus.Metallurgy;

// The ground holds more iron:
// - every raw iron that comes out of iron ore a worker digs, or out of an iron deposit a worker mines, comes with
//   [RichIron] Bonus more on average (1: twice as much; a fraction is a chance of one more). On top of Efficient
//   Mining's research bonus. Host only: the extra items are spawned like the game's own.
// - the deep rock has [RichIron] VeinShare times as much iron ore (IronVeins), and iron wins over coal where both
//   match ([RichIron] IronOverCoal, CoalVeins), on every machine;
// - a new random world has [RichIron] SurfaceDeposits times as many iron deposits (WorldGenerator).
[Feature(Features.RichIron, Features.RichIronInfo)]
internal static class RichIron
{
	private static ConfigEntry<float> _bonus;

	private static ConfigEntry<float> _veinShare;

	private static ConfigEntry<float> _surfaceDeposits;

	private static ConfigEntry<bool> _ironOverCoal;

	// A worker is breaking terrain right now.
	private static bool _breaking;

	private static void Enable()
	{
		_bonus = Plugin.Cfg.Bind("RichIron", "Bonus", 1f, new ConfigDescription("Extra raw iron from iron ore and iron deposits, on average (1: twice as much, 0.25: a quarter more).", new AcceptableValueRange<float>(0f, 2f)));
		DefaultChanges.Raise(_bonus, 0.25f);
		_veinShare = Plugin.Cfg.Bind("RichIron", "VeinShare", 1.4f, new ConfigDescription("Iron ore in the deep rock, times the game's (1.4: 40% more). Rock nobody has dug yet, from the next map load. Every player needs the same value: each machine makes the deep rock itself.", new AcceptableValueRange<float>(0.5f, 3f)));
		_ironOverCoal = Plugin.Cfg.Bind("RichIron", "IronOverCoal", true, "Where the deep rock would hold both, it holds iron ore instead of coal (coal took a fifth of the iron ore). Rock nobody has dug yet, from the next map load. Every player needs the same value.");
		_surfaceDeposits = Plugin.Cfg.Bind("RichIron", "SurfaceDeposits", 1.5f, new ConfigDescription("Iron deposits on the surface of a new random world, times as many clusters (1.5: half as many again).", new AcceptableValueRange<float>(0.5f, 3f)));
	}

	internal static float VeinShare => (_veinShare != null && Plugin.IsEnabled(Features.RichIron)) ? _veinShare.Value : 1f;

	internal static bool IronOverCoal => _ironOverCoal != null && _ironOverCoal.Value && Plugin.IsEnabled(Features.RichIron);

	internal static float SurfaceDeposits => (_surfaceDeposits != null && Plugin.IsEnabled(Features.RichIron)) ? _surfaceDeposits.Value : 1f;

	// count raw iron came out: some more, each with the bonus' chance (above 1: whole ones plus a chance).
	private static void More(Vector3 position, int count)
	{
		float bonus = _bonus.Value;
		int extra = 0;
		for (int i = 0; i < count; i++)
		{
			extra += Mathf.FloorToInt(bonus) + ((Random.value < bonus - Mathf.Floor(bonus)) ? 1 : 0);
		}
		EfficientMining.Spawn(position, extra, RawResources.RawIron);
	}

	[Feature(Features.RichIron, Features.RichIronInfo)]
	[HarmonyPatch(typeof(TerrainDamageReceiver), nameof(TerrainDamageReceiver.ReceiveAttack))]
	private static class TerrainPatch
	{
		private static void Prefix(GameObject attacker)
		{
			_breaking = NetworkServer.active && attacker != null && attacker.GetComponent<Labor>() != null;
		}

		private static System.Exception Finalizer(System.Exception __exception)
		{
			_breaking = false;
			return __exception;
		}
	}

	[Feature(Features.RichIron, Features.RichIronInfo)]
	[HarmonyPatch(typeof(Garnotte), nameof(Garnotte.Nouvelle))]
	private static class SpawnPatch
	{
		private static void Postfix(Vector3 position, int qte, Factory.AssetKey assetKey)
		{
			if (_breaking && !EfficientMining.Spawning && assetKey == RawResources.RawIron)
			{
				More(position, qte);
			}
		}
	}

	// A hit on an iron deposit gives one raw iron (MineralRegistry.Harvest), spawned a moment later on every machine.
	[Feature(Features.RichIron, Features.RichIronInfo)]
	[HarmonyPatch(typeof(NatureHarvestGoal), "HarvestHitAction")]
	private static class DepositPatch
	{
		private static void Prefix(NatureHarvestGoal __instance, Labor labor)
		{
			NatureData data = __instance.NData;
			if (!NetworkServer.active || labor == null || data == null || !data.Registered() || IronRegistry.GetMineral(data.RootPos) == null)
			{
				return;
			}
			More(data.RootPos.ToVector3() + new Vector3(0f, 0.5f, 0f), 1);
		}
	}
}
