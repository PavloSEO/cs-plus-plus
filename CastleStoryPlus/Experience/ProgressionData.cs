using System;
using System.Collections.Generic;
using Brix.Game.AI;
using Brix.Game.Semantique;
using Brix.IO.Serialization.Contracts;
using CastleStoryPlus.Core;
using CastleStoryPlus.Workers;
using HarmonyLib;
using Newtonsoft.Json.Serialization;
using UnityEngine;
using UnityEngine.Networking;

namespace CastleStoryPlus.Experience;

// The progression data of a bricktron (WorkerStats.Mastery and Talent) travels with the other stats, the same two
// ways as there: appended to CharacterState's network data and saved as an extra property on its component. They
// are separate patches so that WorkerStats' own ones stay as they are: priority Last puts them after those, in
// writing and in reading alike.

[Feature(Features.Experience, Features.ExperienceInfo)]
[HarmonyPatch(typeof(CharacterState), nameof(CharacterState.OnSerialize))]
[HarmonyPriority(Priority.Last)]
internal static class ProgressionNetwork
{
	private static void Postfix(CharacterState __instance, NetworkWriter writer, ref bool __result)
	{
		WorkerStats stats = WorkerStats.Peek(__instance);
		writer.WritePackedUInt32((uint)(stats?.Talent ?? 0));
		for (int i = 0; i < ProgressionRules.SlotCount; i++)
		{
			writer.WritePackedUInt32((uint)(stats?.Mastery[i] ?? 0));
		}
		__result = true;
	}
}

[Feature(Features.Experience, Features.ExperienceInfo)]
[HarmonyPatch(typeof(CharacterState), nameof(CharacterState.OnDeserialize))]
[HarmonyPriority(Priority.Last)]
internal static class ProgressionNetworkRead
{
	private static void Postfix(CharacterState __instance, NetworkReader reader)
	{
		int talent = (int)reader.ReadPackedUInt32();
		WorkerStats stats = WorkerStats.For(__instance);
		bool changed = stats.Talent != talent;
		stats.Talent = talent;
		for (int i = 0; i < ProgressionRules.SlotCount; i++)
		{
			int points = (int)reader.ReadPackedUInt32();
			changed |= stats.Mastery[i] != points;
			stats.Mastery[i] = points;
		}
		if (changed)
		{
			WorkerStats.RaiseChanged(__instance);
		}
	}
}

// Saved as one text property "progression" ("talent,points0,points1,..."); the unmodded game ignores it.
[Feature(Features.Experience, Features.ExperienceInfo)]
[HarmonyPatch(typeof(DefaultGameContractResolver), nameof(DefaultGameContractResolver.GenerateDefaultMonoBehaviourContract))]
internal static class ProgressionSave
{
	private class TextProvider : IValueProvider
	{
		public object GetValue(object target)
		{
			WorkerStats stats = WorkerStats.Peek(target as CharacterState);
			return (stats == null) ? string.Empty : ProgressionRules.ToText(stats.Talent, stats.Mastery);
		}

		public void SetValue(object target, object value)
		{
			CharacterState state = target as CharacterState;
			WorkerStats stats = WorkerStats.For(state);
			if (stats != null)
			{
				stats.Talent = ProgressionRules.FromText(value as string, stats.Mastery);
			}
		}
	}

	private static void Postfix(Type objectType, JsonObjectContract __result)
	{
		if (objectType != typeof(CharacterState) || __result == null || __result.Properties.Contains("progression"))
		{
			return;
		}
		__result.Properties.AddProperty(new JsonProperty
		{
			PropertyName = "progression",
			UnderlyingName = "progression",
			PropertyType = typeof(string),
			DeclaringType = typeof(CharacterState),
			ValueProvider = new TextProvider(),
			Readable = true,
			Writable = true
		});
	}
}

// Host: new bricktrons get their starting talent once they have a network id (the seed), and every peer keeps the
// general level's carrying bonus up to date (also for units that a save has just loaded).
[Feature(Features.Experience, Features.ExperienceInfo)]
[HarmonyPatch(typeof(Labor), nameof(Labor.OnRequested))]
internal class ProgressionTicker : MonoBehaviour
{
	private class Carried
	{
		public int Level = 1;

		public Dictionary<Type, int> Original;
	}

	private const float TickSeconds = 1f;

	private static readonly HashSet<CharacterState> NeedTalent = new HashSet<CharacterState>();

	private static readonly List<CharacterState> Rolled = new List<CharacterState>();

	private static readonly Dictionary<CharacterState, Carried> CarryApplied = new Dictionary<CharacterState, Carried>();

	private float _next;

	private static void Enable()
	{
		Plugin.Root.AddComponent<ProgressionTicker>();
		GameSession.OnLeave(() =>
		{
			NeedTalent.Clear();
			CarryApplied.Clear();
		});
	}

	private static void Postfix(Labor __instance)
	{
		if (NetworkServer.active && __instance.state != null)
		{
			NeedTalent.Add(__instance.state);
		}
	}

	private void Update()
	{
		if (Time.unscaledTime < _next)
		{
			return;
		}
		_next = Time.unscaledTime + TickSeconds;
		if (NetworkServer.active)
		{
			RollTalents();
		}
		foreach (KeyValuePair<CharacterState, WorkerStats> entry in WorkerStats.Entries)
		{
			if (entry.Key != null)
			{
				SyncCarry(entry.Key, entry.Value);
			}
		}
	}

	private static void RollTalents()
	{
		Rolled.Clear();
		foreach (CharacterState state in NeedTalent)
		{
			if (state == null)
			{
				Rolled.Add(state);
			}
			else if (state.netId.Value != 0)
			{
				Rolled.Add(state);
				WorkerStats stats = WorkerStats.Peek(state);
				if (stats == null || stats.Talent == 0)
				{
					WorkerStats.Modify(state, (WorkerStats s) => WorkerExperience.RollTalent(state, s));
				}
			}
		}
		foreach (CharacterState state in Rolled)
		{
			NeedTalent.Remove(state);
		}
	}

	// Its own storage holds more of every resource (not tools) by the general bonus, rounded; a giant bricktron has
	// its own (GiantBricktron) and is left alone. The original capacity is kept to put back when the level changes.
	private static void SyncCarry(CharacterState state, WorkerStats stats)
	{
		CarryApplied.TryGetValue(state, out Carried carried);
		int level = (stats.Tier > 0) ? 1 : WorkerExperience.GeneralLevel(stats);
		if ((carried?.Level ?? 1) == level)
		{
			return;
		}
		Labor labor = state.GetComponent<Labor>();
		Recepteur recepteur = (labor != null) ? labor.recepteur : null;
		if (recepteur == null)
		{
			return;
		}
		Description capacity = recepteur._baseCapacity;
		if (carried == null)
		{
			carried = new Carried();
			CarryApplied[state] = carried;
		}
		if (carried.Original != null)
		{
			foreach (KeyValuePair<Type, int> original in carried.Original)
			{
				SetCapacity(capacity, original.Key, original.Value);
			}
		}
		carried.Original = null;
		carried.Level = level;
		float bonus = ProgressionRules.GeneralBonus(level, ProgressionSettings.GeneralBonusPerLevel.Value);
		if (bonus > 0f)
		{
			carried.Original = new Dictionary<Type, int>();
			foreach (KeyValuePair<Type, Adjectif> entry in new List<KeyValuePair<Type, Adjectif>>(capacity.DicoAdjectif))
			{
				if (entry.Value == null || entry.Value.quantifiable == null || typeof(Outil).IsAssignableFrom(entry.Key))
				{
					continue;
				}
				int amount = entry.Value.quantifiable.valeur;
				carried.Original[entry.Key] = amount;
				SetCapacity(capacity, entry.Key, Mathf.Max(amount, Mathf.FloorToInt(amount * (1f + bonus) + 0.5f)));
			}
		}
		recepteur.ResetDescriptions();
	}

	// A new entry, not a changed one: the old Adjectif may be shared with the bricktron's template.
	private static void SetCapacity(Description capacity, Type type, int amount)
	{
		capacity.DicoAdjectif.Remove(type);
		capacity.DicoAdjectif.Add(Adjectif.New(type, amount));
		capacity.DicoAdjectif.Preloaded = false;
	}
}
