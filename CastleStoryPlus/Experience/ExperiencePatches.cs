using System.Collections.Generic;
using System.Reflection;
using Brix.Game.AI;
using Brix.Game.AI.Damage;
using Brix.Game.Locomotion;
using CastleStoryPlus.Core;
using CastleStoryPlus.Workers;
using HarmonyLib;
using UnityEngine;

namespace CastleStoryPlus.Experience;

// 1 general XP and mastery points per successfully finished goal task (woodcutting, mining, building, hauling...).
[Feature(Features.Experience, Features.ExperienceInfo)]
[HarmonyPatch(typeof(Goal), nameof(Goal.EndWork))]
internal static class TaskXpPatch
{
	private static void Prefix(Goal __instance, Task work)
	{
		ClearWorked(work);
		WorkerExperience.AwardGoalCompleted(work, __instance);
	}

	// The profession of the station a worker last stood at only counts for the workshop task that follows.
	internal static void ClearWorked(Task work)
	{
		WorkerStats stats = WorkerExperience.StatsOf(work?.Worker as Labor);
		if (stats != null)
		{
			stats.Worked = -1;
		}
	}
}

// Tasks that are not a goal's: the work at a workshop (Workbench, Furnace, Loom, Altar, Forge...) and hauling gave
// no XP before.
[Feature(Features.Experience, Features.ExperienceInfo)]
[HarmonyPatch(typeof(BaseLabor), nameof(BaseLabor.DefaultEndWork))]
internal static class InstructionXpPatch
{
	private static void Prefix(BaseLabor __instance, Task task)
	{
		Labor labor = __instance as Labor;
		WorkerStats stats = WorkerExperience.StatsOf(labor);
		int worked = (stats != null) ? stats.Worked : -1;
		if (stats != null)
		{
			stats.Worked = -1;
		}
		WorkerExperience.AwardInstructionCompleted(labor, task, worked);
	}
}

// Combat XP per hit on an enemy.
[Feature(Features.Experience, Features.ExperienceInfo)]
[HarmonyPatch(typeof(BricktronDamageReceiver), nameof(BricktronDamageReceiver.ReceiveAttack))]
internal static class HitXpPatch
{
	private static void Postfix(BricktronDamageReceiver __instance, float value, GameObject attacker)
	{
		if (value > 0f)
		{
			WorkerExperience.AwardCombat(attacker, __instance.gameObject, ProgressionSettings.HitXp.Value);
		}
	}
}

// Combat XP per kill.
[Feature(Features.Experience, Features.ExperienceInfo)]
[HarmonyPatch(typeof(BricktronDamageReceiver), nameof(BricktronDamageReceiver._Kill))]
internal static class KillXpPatch
{
	private static void Postfix(BricktronDamageReceiver __instance, GameObject attacker)
	{
		WorkerExperience.AwardCombat(attacker, __instance.gameObject, ProgressionSettings.KillXp.Value);
	}
}

// Melee mastery: damage.
[Feature(Features.Experience, Features.ExperienceInfo)]
[HarmonyPatch(typeof(Profession), nameof(Profession.MeleeDamage), MethodType.Getter)]
internal static class MeleeDamagePatch
{
	private static void Postfix(Profession __instance, ref int __result)
	{
		float bonus = WorkerExperience.MasteryBonus(__instance.GetComponent<Labor>(), ProgressionRules.Melee);
		if (bonus > 0f)
		{
			__result = Mathf.RoundToInt(__result * (1f + bonus));
		}
	}
}

// Archery mastery: damage.
[Feature(Features.Experience, Features.ExperienceInfo)]
[HarmonyPatch(typeof(Profession), nameof(Profession.RangeDamage), MethodType.Getter)]
internal static class RangeDamagePatch
{
	private static void Postfix(Profession __instance, ref int __result)
	{
		// Shots take it through ShotDamage, which reads RangeDamage once without it.
		if (CastleStoryPlus.Combat.ShotDamage.Raw)
		{
			return;
		}
		float bonus = WorkerExperience.MasteryBonus(__instance.GetComponent<Labor>(), ProgressionRules.Archery);
		if (bonus > 0f)
		{
			__result = Mathf.RoundToInt(__result * (1f + bonus));
		}
	}
}

// Melee mastery: attack speed (the cooldown after a strike, in frames).
[Feature(Features.Experience, Features.ExperienceInfo)]
[HarmonyPatch(typeof(Profession), nameof(Profession.RandomizedAttackCooldown), MethodType.Getter)]
internal static class MeleeCooldownPatch
{
	private static void Postfix(Profession __instance, ref int __result)
	{
		float bonus = WorkerExperience.MasteryBonus(__instance.GetComponent<Labor>(), ProgressionRules.Melee);
		if (bonus > 0f)
		{
			__result = Mathf.RoundToInt(__result / (1f + bonus));
		}
	}
}

// Archery mastery: attack speed (the time between shots, in seconds).
[Feature(Features.Experience, Features.ExperienceInfo)]
[HarmonyPatch(typeof(Profession), nameof(Profession.JobRangedCooldown), MethodType.Getter)]
internal static class RangedCooldownPatch
{
	private static void Postfix(Profession __instance, ref float __result)
	{
		float bonus = WorkerExperience.MasteryBonus(__instance.GetComponent<Labor>(), ProgressionRules.Archery);
		if (bonus > 0f)
		{
			__result /= 1f + bonus;
		}
	}
}

// Work speed is the animation speed while working (the work's hits come with the animation): the general bonus and
// the tier of the profession of the place being worked at. The place is the target of DoWork.
[Feature(Features.Experience, Features.ExperienceInfo)]
[HarmonyPatch(typeof(Locomotion4), nameof(Locomotion4.DoWork))]
internal static class WorkSpeedStartPatch
{
	private static void Postfix(Locomotion4 __instance, Location location)
	{
		Labor labor = __instance.GetComponent<Labor>();
		WorkerStats stats = WorkerExperience.StatsOf(labor);
		if (labor == null || labor.state == null)
		{
			return;
		}
		stats = WorkerStats.For(labor.state);
		stats.Practising = WorkerExperience.ProfessionOfWorkplace(location?.Object);
		stats.Worked = stats.Practising;
		WorkerExperience.SetWorkAnimationSpeed(labor, working: true);
	}
}

[Feature(Features.Experience, Features.ExperienceInfo)]
[HarmonyPatch(typeof(Locomotion4), nameof(Locomotion4.StopWork))]
internal static class WorkSpeedStopPatch
{
	private static void Prefix(Locomotion4 __instance)
	{
		Labor labor = __instance.GetComponent<Labor>();
		WorkerStats stats = WorkerExperience.StatsOf(labor);
		if (stats != null)
		{
			stats.Practising = -1;
		}
		WorkerExperience.SetWorkAnimationSpeed(labor, working: false);
	}
}

// General level: walking and running speed.
[Feature(Features.Experience, Features.ExperienceInfo)]
[HarmonyPatch]
internal static class GeneralMoveSpeedPatch
{
	private static IEnumerable<MethodBase> TargetMethods()
	{
		yield return AccessTools.PropertyGetter(typeof(Walking), "SpeedMperS");
		yield return AccessTools.PropertyGetter(typeof(Running), "SpeedMperS");
	}

	private static void Postfix(LocomotionWalkableCycleState __instance, ref float __result)
	{
		Locomotion4 locomotion = __instance.Locomotion;
		if (locomotion != null)
		{
			__result *= WorkerExperience.GeneralFactor(locomotion.Labor);
		}
	}
}

// General level: health, as less damage taken (healing and regeneration are negative and unchanged).
[Feature(Features.Experience, Features.ExperienceInfo)]
[HarmonyPatch(typeof(BricktronDamageReceiver), nameof(BricktronDamageReceiver.ApplyDamage), new[] { typeof(float), typeof(DamageType), typeof(DamageReaction), typeof(Vector3), typeof(Vector3), typeof(float), typeof(GameObject) })]
internal static class GeneralHealthPatch
{
	private static void Prefix(BricktronDamageReceiver __instance, ref float value)
	{
		if (value > 0f)
		{
			value /= WorkerExperience.GeneralFactor(__instance.Labor);
		}
	}
}
