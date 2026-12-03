using Brix.Game.Rules;
using CastleStoryPlus.Core;
using HarmonyLib;

namespace CastleStoryPlus.Horde;

// The base bricktron limit per home crystal is the population cap setting (HordeSettings.CurrentPopulationCap, the
// game: 15), in the game modes that have one (SettingScopeRules: Invasion, Conquest, Sandbox; not the tutorial, the credit
// island or the editor). The limit is one field of the game's rules (_bricktronCap): the game mode script sets it when the map loads, a saved game
// brings its own, BricktronCapSync sends the host's to the clients, and the Housing research adds to it where it is read
// (ResearchEffects.Cap). So this only raises the field: a limit the mode or a custom preset set higher stays, and
// research and sync work on the result as before. Every machine has the same setting (HordeSync), so each raises its own
// copy the same way, also when the host's update has not reached a client yet.
[Feature(Features.HordeLobby, Features.HordeLobbyInfo)]
[HarmonyPatch(typeof(GeneralRules), nameof(GeneralRules.bricktronCap), MethodType.Setter)]
internal static class PopulationCap
{
	private static void Enable()
	{
		GameSession.OnLevelReady(Apply);
	}

	// The game mode script setting the limit.
	private static void Prefix(ref int value)
	{
		if (!SettingScope.Applies(SettingScopeRules.Setting.PopulationCap))
		{
			return;
		}
		value = HordeRules.BaseCap(value, HordeSettings.CurrentPopulationCap);
	}

	// A map that is ready: its limit (the mode's, or a saved game's that no setter ran for) is raised to the setting.
	// Through the setter, so the host's update goes out to the clients.
	private static void Apply()
	{
		GeneralRules rules = GeneralRules.Main;
		if (rules == null || !SettingScope.Applies(SettingScopeRules.Setting.PopulationCap))
		{
			return;
		}
		int cap = HordeRules.BaseCap(rules._bricktronCap, HordeSettings.CurrentPopulationCap);
		if (cap != rules._bricktronCap)
		{
			rules.bricktronCap = cap;
			Plugin.Log.LogInfo("HordeLobby: base bricktron limit " + cap);
		}
	}
}
