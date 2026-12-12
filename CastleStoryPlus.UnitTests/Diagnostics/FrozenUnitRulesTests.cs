using CastleStoryPlus.Diagnostics;
using NUnit.Framework;

namespace CastleStoryPlus.UnitTests.Diagnostics;

// Issue #199: the watchdog that logs a player's bricktron that looks frozen.
[TestFixture]
public class FrozenUnitRulesTests
{
	// A player's live bricktron, active, in its own live task group's crew holder.
	private static FrozenUnitRules.Facts InPlace()
	{
		return new FrozenUnitRules.Facts { Players = true, ActiveInHierarchy = true, HasGroup = true, InOwnHolder = true };
	}

	// The same on the host with the stall watch on, standing without work or a reason to wait.
	private static FrozenUnitRules.Facts Standing()
	{
		FrozenUnitRules.Facts facts = InPlace();
		facts.WatchStall = true;
		return facts;
	}

	[Test]
	public void ABricktronInPlaceIsFine()
	{
		Assert.That(FrozenUnitRules.Classify(InPlace()), Is.EqualTo(FrozenUnitRules.Kind.None));
	}

	[Test]
	public void WithoutTheStallWatchStandingStillIsFine()
	{
		FrozenUnitRules.Facts facts = Standing();
		facts.WatchStall = false;
		Assert.That(FrozenUnitRules.Classify(facts), Is.EqualTo(FrozenUnitRules.Kind.None));
	}

	[Test]
	public void WithTheStallWatchABricktronStandingWithoutWorkOrReasonIsStalled()
	{
		Assert.That(FrozenUnitRules.Classify(Standing()), Is.EqualTo(FrozenUnitRules.Kind.Stalled));
		Assert.That(FrozenUnitRules.IsAnomaly(FrozenUnitRules.Kind.Stalled), Is.False);
	}

	[Test]
	public void DeadPooledPhasedOutAndEnemyBricktronsAreNeverFrozen()
	{
		FrozenUnitRules.Facts released = Standing();
		released.Released = true;
		released.ActiveInHierarchy = false;
		FrozenUnitRules.Facts phasedOut = Standing();
		phasedOut.PhasedOut = true;
		FrozenUnitRules.Facts dead = Standing();
		dead.Dead = true;
		FrozenUnitRules.Facts enemy = Standing();
		enemy.Players = false;
		Assert.That(FrozenUnitRules.Classify(released), Is.EqualTo(FrozenUnitRules.Kind.None));
		Assert.That(FrozenUnitRules.Classify(phasedOut), Is.EqualTo(FrozenUnitRules.Kind.None));
		Assert.That(FrozenUnitRules.Classify(dead), Is.EqualTo(FrozenUnitRules.Kind.None));
		Assert.That(FrozenUnitRules.Classify(enemy), Is.EqualTo(FrozenUnitRules.Kind.None));
	}

	[Test]
	public void TheHierarchyComesFirst()
	{
		FrozenUnitRules.Facts facts = InPlace();
		facts.ActiveInHierarchy = false;
		facts.UnderReleased = true;
		facts.UnderPool = true;
		facts.HasGroup = false;
		facts.InOwnHolder = false;
		facts.HasWork = true;
		Assert.That(FrozenUnitRules.Classify(facts), Is.EqualTo(FrozenUnitRules.Kind.InReleasedTask));
		facts.UnderReleased = false;
		Assert.That(FrozenUnitRules.Classify(facts), Is.EqualTo(FrozenUnitRules.Kind.InPool));
		facts.UnderPool = false;
		Assert.That(FrozenUnitRules.Classify(facts), Is.EqualTo(FrozenUnitRules.Kind.Inactive));
		facts.ActiveInHierarchy = true;
		Assert.That(FrozenUnitRules.Classify(facts), Is.EqualTo(FrozenUnitRules.Kind.NoGroup));
		facts.HasGroup = true;
		Assert.That(FrozenUnitRules.Classify(facts), Is.EqualTo(FrozenUnitRules.Kind.WrongHolder));
		facts.InOwnHolder = true;
		Assert.That(FrozenUnitRules.Classify(facts), Is.EqualTo(FrozenUnitRules.Kind.None));
	}

	[Test]
	public void HierarchyKindsAreAnomalies()
	{
		Assert.That(FrozenUnitRules.IsAnomaly(FrozenUnitRules.Kind.Inactive), Is.True);
		Assert.That(FrozenUnitRules.IsAnomaly(FrozenUnitRules.Kind.InPool), Is.True);
		Assert.That(FrozenUnitRules.IsAnomaly(FrozenUnitRules.Kind.InReleasedTask), Is.True);
		Assert.That(FrozenUnitRules.IsAnomaly(FrozenUnitRules.Kind.NoGroup), Is.True);
		Assert.That(FrozenUnitRules.IsAnomaly(FrozenUnitRules.Kind.WrongHolder), Is.True);
		Assert.That(FrozenUnitRules.IsAnomaly(FrozenUnitRules.Kind.None), Is.False);
	}

	[Test]
	public void WorkOrAReasonToWaitIsNoStall()
	{
		FrozenUnitRules.Facts facts = Standing();
		facts.HasWork = true;
		Assert.That(FrozenUnitRules.Classify(facts), Is.EqualTo(FrozenUnitRules.Kind.None));
		facts = Standing();
		facts.InIdleGroup = true;
		Assert.That(FrozenUnitRules.Classify(facts), Is.EqualTo(FrozenUnitRules.Kind.None));
		facts = Standing();
		facts.HoldsPosition = true;
		Assert.That(FrozenUnitRules.Classify(facts), Is.EqualTo(FrozenUnitRules.Kind.None));
		facts = Standing();
		facts.Held = true;
		Assert.That(FrozenUnitRules.Classify(facts), Is.EqualTo(FrozenUnitRules.Kind.None));
		facts = Standing();
		facts.Fighting = true;
		Assert.That(FrozenUnitRules.Classify(facts), Is.EqualTo(FrozenUnitRules.Kind.None));
		facts = Standing();
		facts.Chilling = true;
		Assert.That(FrozenUnitRules.Classify(facts), Is.EqualTo(FrozenUnitRules.Kind.None));
		facts = Standing();
		facts.Moved = true;
		Assert.That(FrozenUnitRules.Classify(facts), Is.EqualTo(FrozenUnitRules.Kind.None));
	}

	[Test]
	public void AnEpisodeIsReportedOnceWhenItHasLastedLongEnough()
	{
		Assert.That(FrozenUnitRules.Report(FrozenUnitRules.Kind.Stalled, 100f, 100f + FrozenUnitRules.StallSeconds - 1f, false), Is.False);
		Assert.That(FrozenUnitRules.Report(FrozenUnitRules.Kind.Stalled, 100f, 100f + FrozenUnitRules.StallSeconds, false), Is.True);
		Assert.That(FrozenUnitRules.Report(FrozenUnitRules.Kind.Stalled, 100f, 100f + FrozenUnitRules.StallSeconds, true), Is.False);
		Assert.That(FrozenUnitRules.Report(FrozenUnitRules.Kind.Inactive, 100f, 100f + FrozenUnitRules.HierarchySeconds - 1f, false), Is.False);
		Assert.That(FrozenUnitRules.Report(FrozenUnitRules.Kind.Inactive, 100f, 100f + FrozenUnitRules.HierarchySeconds, false), Is.True);
		Assert.That(FrozenUnitRules.Report(FrozenUnitRules.Kind.WrongHolder, 100f, 100f + FrozenUnitRules.HierarchySeconds, false), Is.True);
		Assert.That(FrozenUnitRules.Report(FrozenUnitRules.Kind.None, 0f, 10000f, false), Is.False);
	}

	[Test]
	public void ARepeatedLineWaitsItsTime()
	{
		Assert.That(FrozenUnitRules.Repeat(10f, 10f + FrozenUnitRules.RepeatSeconds - 1f), Is.False);
		Assert.That(FrozenUnitRules.Repeat(10f, 10f + FrozenUnitRules.RepeatSeconds), Is.True);
	}

	[TestCase(true, true, true)]
	[TestCase(true, false, true)]
	[TestCase(false, true, true)]
	[TestCase(false, false, false)]
	public void AClientWatchesOnlyItsOwnBricktrons(bool host, bool ownTeam, bool expected)
	{
		Assert.That(FrozenUnitRules.Watches(host, ownTeam), Is.EqualTo(expected));
	}

	// The host's view of a worker in the idle group, standing without work.
	private static FrozenUnitRules.Facts IdleWorker()
	{
		FrozenUnitRules.Facts facts = InPlace();
		facts.Host = true;
		facts.Worker = true;
		facts.InIdleGroup = true;
		return facts;
	}

	[Test]
	public void AWorkerStandingWithoutWorkIsWrittenAfterAMinuteAlsoInTheIdleGroup()
	{
		// The worker that froze in the idle group and had no line in any log.
		Assert.That(FrozenUnitRules.Classify(IdleWorker()), Is.EqualTo(FrozenUnitRules.Kind.LongIdle));
		Assert.That(FrozenUnitRules.Report(FrozenUnitRules.Kind.LongIdle, 0f, 59f, false), Is.False);
		Assert.That(FrozenUnitRules.Report(FrozenUnitRules.Kind.LongIdle, 0f, 60f, false), Is.True);
		Assert.That(FrozenUnitRules.Report(FrozenUnitRules.Kind.LongIdle, 0f, 600f, true), Is.False, "once per time it stands");
		Assert.That(FrozenUnitRules.IsAnomaly(FrozenUnitRules.Kind.LongIdle), Is.False);
		FrozenUnitRules.Facts waiting = IdleWorker();
		waiting.HoldsPosition = true;
		Assert.That(FrozenUnitRules.Classify(waiting), Is.EqualTo(FrozenUnitRules.Kind.LongIdle), "waiting for an order with no task is the hourglass that never goes");
	}

	[Test]
	public void LongIdleIsNotForSoldiersClientsOrAWorkerWithAReasonToStand()
	{
		FrozenUnitRules.Facts soldier = IdleWorker();
		soldier.Worker = false;
		FrozenUnitRules.Facts client = IdleWorker();
		client.Host = false;
		FrozenUnitRules.Facts stance = IdleWorker();
		stance.HoldsStance = true;
		FrozenUnitRules.Facts sitting = IdleWorker();
		sitting.Chilling = true;
		FrozenUnitRules.Facts busy = IdleWorker();
		busy.HasWork = true;
		FrozenUnitRules.Facts walking = IdleWorker();
		walking.Moved = true;
		foreach (FrozenUnitRules.Facts facts in new[] { soldier, client, stance, sitting, busy, walking })
		{
			Assert.That(FrozenUnitRules.Classify(facts), Is.EqualTo(FrozenUnitRules.Kind.None));
		}
	}

	[Test]
	public void ABehaviourSwitchedOffIsAnAnomalyWhateverElseHolds()
	{
		FrozenUnitRules.Facts facts = IdleWorker();
		facts.BehaviourOff = true;
		facts.Chilling = true;
		Assert.That(FrozenUnitRules.Classify(facts), Is.EqualTo(FrozenUnitRules.Kind.BehaviourStopped));
		Assert.That(FrozenUnitRules.IsAnomaly(FrozenUnitRules.Kind.BehaviourStopped), Is.True);
		Assert.That(FrozenUnitRules.ReportAfter(FrozenUnitRules.Kind.BehaviourStopped), Is.EqualTo(FrozenUnitRules.HierarchySeconds));
	}
}
