using Assets.Standard_Assets.Brix.Game.Components;
using Brix.Game;
using Brix.Game.AI;
using Brix.Game.Components;
using CastleStoryPlus.Core;
using CastleStoryPlus.Giant;
using CastleStoryPlus.Workers;
using UnityEngine;
using UnityEngine.Networking;

namespace CastleStoryPlus.Experience;

// Two-layer progression on top of the work and combat XP. The general level grows from all XP (WorkXp + CombatXp) and
// gives a small bonus to everything. Mastery points per profession (WorkerStats.Mastery, see ProgressionRules) grow
// only from practising it and give tiers with a bonus to that work (speed) or to fighting (damage, attack speed).
// XP is counted on the host only and synced with the rest of the stats.
//
// Profession <-> the game's work:
//   Woodcutting TreeGoal, TransformGoal, the chopping block, instructions CutNewTree / TransformLog
//   Mining      DigGoal (quarries too), LandscapeGoal, instruction GoDig
//   Crafting    Workbench, Furnace, Lab, MachineShop (station work: instruction WorkOnRecipe)
//   Loom, Altar, Forge   the station of that name (Forge is also the anvil)
//   Building    BuildGoal, BuildStairsGoal, RepairGoal
//   Hauling     NatureHarvestGoal, CleanUpGoal, LitterGoal, instructions GoStore*, GoPickUp*, SmartTransfer, FindIngredients, CleanUp
//   Melee / Archery   hits and kills on an enemy, by what the unit fights with
internal static class WorkerExperience
{
	public const int WorkXpPerTask = 1;

	// ---- general level

	public static int XpForLevel(int level)
	{
		return ProgressionRules.XpForLevel(level);
	}

	public static int LevelFor(int xp)
	{
		return ProgressionRules.LevelFor(xp);
	}

	public static float Progress(int xp)
	{
		return ProgressionRules.LevelProgress(xp);
	}

	public static WorkerStats StatsOf(Labor labor)
	{
		return (labor != null) ? WorkerStats.Peek(labor.state) : null;
	}

	// Level of the work XP alone and of the combat XP alone (the call to arms list and critical hits read them).
	public static int WorkLevel(Labor labor)
	{
		WorkerStats stats = StatsOf(labor);
		return LevelFor((stats != null) ? stats.WorkXp : 0);
	}

	public static int CombatLevel(Labor labor)
	{
		WorkerStats stats = StatsOf(labor);
		return LevelFor((stats != null) ? stats.CombatXp : 0);
	}

	public static int GeneralLevel(WorkerStats stats)
	{
		return LevelFor((stats != null) ? stats.WorkXp + stats.CombatXp : 0);
	}

	public static int GeneralLevel(Labor labor)
	{
		return GeneralLevel(StatsOf(labor));
	}

	// 1 + the general bonus: walking speed, health, carrying and work speed.
	public static float GeneralFactor(Labor labor)
	{
		return 1f + ProgressionRules.GeneralBonus(GeneralLevel(labor), ProgressionSettings.GeneralBonusPerLevel.Value);
	}

	// ---- mastery (the read API: the job assignment and the displays use these)

	// Tier 0 (Novice) to 3 (Grandmaster) of a profession (ProgressionRules.Woodcutting ... Archery).
	public static int Mastery(Labor labor, int profession)
	{
		return TierOf(StatsOf(labor), profession);
	}

	// The speed (work) or damage and attack speed (fighting) bonus of that tier, 0 for a novice.
	public static float MasteryBonus(Labor labor, int profession)
	{
		return TierBonus(Mastery(labor, profession));
	}

	public static int TierOf(WorkerStats stats, int profession)
	{
		if (stats == null || profession < 0 || profession >= ProgressionRules.SlotCount)
		{
			return 0;
		}
		return ProgressionRules.TierFor(stats.Mastery[profession], ProgressionSettings.TierBaseXp.Value, ProgressionSettings.TierGrowth.Value);
	}

	public static float TierBonus(int tier)
	{
		return ProgressionRules.TierBonus(tier, ProgressionSettings.ApprenticeBonus.Value, ProgressionSettings.MasterBonus.Value, ProgressionSettings.GrandmasterBonus.Value);
	}

	// The slot with the most points (-1 when there are none) and the progress of it to its next tier.
	public static int Best(WorkerStats stats, out float progress)
	{
		progress = 0f;
		int best = -1;
		if (stats == null)
		{
			return best;
		}
		for (int i = 0; i < ProgressionRules.SlotCount; i++)
		{
			if (stats.Mastery[i] > 0 && (best < 0 || stats.Mastery[i] > stats.Mastery[best]))
			{
				best = i;
			}
		}
		if (best >= 0)
		{
			progress = ProgressionRules.TierProgress(stats.Mastery[best], ProgressionSettings.TierBaseXp.Value, ProgressionSettings.TierGrowth.Value);
		}
		return best;
	}

	// "[Lv 4 Master Woodcutting]": the general level and the best profession (as long as it is above novice).
	public static string LevelSuffix(Labor labor)
	{
		if (labor == null || labor.state == null)
		{
			return string.Empty;
		}
		WorkerStats stats = StatsOf(labor);
		int best = Best(stats, out float _);
		int tier = TierOf(stats, best);
		string text = " [" + Loc.F("Lv {0}", GeneralLevel(stats));
		if (best >= 0 && tier > 0)
		{
			text += " " + Loc.T(ProgressionRules.TierName(tier)) + " " + Loc.T(ProgressionRules.NameOf(best));
		}
		return text + "]";
	}

	// ---- which profession a place of work belongs to

	public static int ProfessionOfWorkplace(GameObject target)
	{
		if (target == null)
		{
			return -1;
		}
		CraftingStation station = target.GetComponent<CraftingStation>();
		if (station != null)
		{
			return ProfessionOfStation(station);
		}
		Goal goal = target.GetComponent<Goal>();
		return (goal != null) ? ProfessionOfGoal(goal) : -1;
	}

	public static int ProfessionOfStation(CraftingStation station)
	{
		if (station is Loom)
		{
			return ProgressionRules.Loom;
		}
		if (station is Altar)
		{
			return ProgressionRules.Altar;
		}
		if (station is Forge)
		{
			return ProgressionRules.Forge;
		}
		return (station is ChoppingBlock) ? ProgressionRules.Woodcutting : ProgressionRules.Crafting;
	}

	public static int ProfessionOfGoal(Goal goal)
	{
		if (goal is TreeGoal || goal is TransformGoal)
		{
			return ProgressionRules.Woodcutting;
		}
		if (goal is DigGoal || goal is LandscapeGoal)
		{
			return ProgressionRules.Mining;
		}
		if (goal is BuildGoal || goal is BuildStairsGoal || goal is RepairGoal)
		{
			return ProgressionRules.Building;
		}
		return (goal is NatureHarvestGoal || goal is CleanUpGoal || goal is LitterGoal) ? ProgressionRules.Hauling : -1;
	}

	// ---- awards (host only)

	// A finished goal task: 1 general XP and mastery points of its profession. Fighting goals give nothing here
	// (combat XP comes per hit).
	public static void AwardGoalCompleted(Task work, Goal goal)
	{
		if (!Finished(work) || goal is AttackCharacterGoal)
		{
			return;
		}
		Labor labor = work.Worker as Labor;
		if (labor != null && labor.state != null)
		{
			AwardWork(labor, ProfessionOfGoal(goal));
		}
	}

	// A finished task that is not a goal's (workshops, hauling): `worked` is the profession of the station the
	// worker last stood at.
	public static void AwardInstructionCompleted(Labor labor, Task work, int worked)
	{
		if (!Finished(work) || labor == null || labor.state == null)
		{
			return;
		}
		int profession = ProgressionRules.ProfessionOfInstruction(work.Description ?? string.Empty, worked);
		if (profession >= 0)
		{
			AwardWork(labor, profession);
		}
	}

	private static bool Finished(Task work)
	{
		return NetworkServer.active && work != null && work.result == TaskResult.Succes && work.Status == TaskProgression.Finished;
	}

	private static void AwardWork(Labor labor, int profession)
	{
		int points = (profession == ProgressionRules.Hauling) ? ProgressionSettings.HaulingTaskXp.Value : ProgressionSettings.TaskXp.Value;
		WorkerStats.Modify(labor.state, (WorkerStats s) =>
		{
			RollTalent(labor.state, s);
			s.WorkXp += WorkXpPerTask;
			if (profession >= 0)
			{
				s.Mastery[profession] += points;
			}
		});
	}

	public static void AwardCombat(GameObject attacker, GameObject victim, int amount)
	{
		if (!NetworkServer.active)
		{
			return;
		}
		Labor labor = EnemyAttackerOf(attacker, victim);
		if (labor != null)
		{
			// Mastery points follow the XP of the hit; what the unit fights with decides which kind.
			int slot = (labor.Profession != null && labor.Profession.ProjectileAttackAvailable()) ? ProgressionRules.Archery : ProgressionRules.Melee;
			WorkerStats.Modify(labor.state, (WorkerStats s) =>
			{
				RollTalent(labor.state, s);
				s.CombatXp += amount;
				s.Mastery[slot] += amount;
			});
		}
	}

	// The starting talent, once: a work profession starts at the first tier. The seed is the unit's network id (the
	// same on every peer); a unit that has none yet waits.
	public static bool RollTalent(CharacterState state, WorkerStats stats)
	{
		if (stats.Talent != 0 || state == null || state.netId.Value == 0)
		{
			return false;
		}
		int talent = ProgressionRules.RollTalent(state.netId.Value);
		stats.Talent = talent + 1;
		int start = ProgressionRules.PointsForTier(1, ProgressionSettings.TierBaseXp.Value, ProgressionSettings.TierGrowth.Value);
		stats.Mastery[talent] = Mathf.Max(stats.Mastery[talent], start);
		return true;
	}

	// ---- effects

	// Work animation speed: the general bonus and the tier of the profession being practised.
	public static float WorkSpeedFactor(Labor labor)
	{
		WorkerStats stats = StatsOf(labor);
		float factor = 1f + ProgressionRules.GeneralBonus(GeneralLevel(stats), ProgressionSettings.GeneralBonusPerLevel.Value);
		if (stats != null && stats.Practising >= 0)
		{
			factor *= 1f + TierBonus(TierOf(stats, stats.Practising));
		}
		return factor;
	}

	public static void SetWorkAnimationSpeed(Labor labor, bool working)
	{
		if (labor == null || labor.navigation == null)
		{
			return;
		}
		Locomotion4 locomotion = labor.navigation.Locomotion;
		Animator animator = (locomotion != null) ? locomotion.animator : null;
		if (animator != null)
		{
			animator.speed = GiantBricktron.SpeedFactor(labor) * (working ? WorkSpeedFactor(labor) : 1f);
		}
	}

	// Only fighting the enemy counts; friendly fire and hitting neutral objects give nothing.
	private static Labor EnemyAttackerOf(GameObject attacker, GameObject victim)
	{
		if (attacker == null || victim == null || attacker == victim || !Affiliation.IsEnemy(attacker, victim))
		{
			return null;
		}
		Labor labor = attacker.GetComponent<Labor>();
		return (labor != null && labor.state != null) ? labor : null;
	}
}
