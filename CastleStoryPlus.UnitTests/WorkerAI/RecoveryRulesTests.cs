using System.Collections.Generic;
using CastleStoryPlus.WorkerAI;
using NUnit.Framework;

namespace CastleStoryPlus.UnitTests.WorkerAI;

[TestFixture]
public class RecoveryRulesTests
{
	[Test]
	public void FailuresInARowMakeALoop()
	{
		List<float> failures = new List<float>();
		Assert.That(RecoveryRules.RecordOutcome(failures, 0f, true), Is.False);
		Assert.That(RecoveryRules.RecordOutcome(failures, 5f, true), Is.False);
		Assert.That(RecoveryRules.RecordOutcome(failures, 10f, true), Is.False);
		Assert.That(RecoveryRules.RecordOutcome(failures, 15f, true), Is.True);
		Assert.That(failures, Is.Empty);
	}

	[Test]
	public void ATaskDoneWellEndsTheRun()
	{
		List<float> failures = new List<float>();
		RecoveryRules.RecordOutcome(failures, 0f, true);
		RecoveryRules.RecordOutcome(failures, 5f, true);
		RecoveryRules.RecordOutcome(failures, 10f, true);
		Assert.That(RecoveryRules.RecordOutcome(failures, 12f, false), Is.False);
		Assert.That(RecoveryRules.RecordOutcome(failures, 15f, true), Is.False);
	}

	[Test]
	public void SlowFailuresAreNoLoop()
	{
		List<float> failures = new List<float>();
		for (int i = 0; i < 20; i++)
		{
			Assert.That(RecoveryRules.RecordOutcome(failures, i * 30f, true), Is.False);
		}
	}

	[TestCase(-1f, 50f, false)]
	[TestCase(0f, 100f, true)]
	[TestCase(0f, 121f, false)]
	public void ARepeatedLoopEscalates(float last, float now, bool expected)
	{
		Assert.That(RecoveryRules.Escalates(last, now), Is.EqualTo(expected));
	}

	[TestCase(5f, false)]
	[TestCase(-19f, false)]
	[TestCase(-21f, true)]
	[TestCase(float.NaN, true)]
	public void BelowTheMapIsTheVoid(float y, bool expected)
	{
		Assert.That(RecoveryRules.InVoid(y), Is.EqualTo(expected));
	}

	[TestCase(true, -1f, 10f, true)]
	[TestCase(false, -1f, 10f, false)]
	[TestCase(true, 9f, 10f, false)]
	[TestCase(true, 7f, 10f, true)]
	public void AResetCommandNeedsATeamAndIsRateLimited(bool hasTeam, float last, float now, bool expected)
	{
		Assert.That(RecoveryRules.AcceptResetCommand(hasTeam, last, now), Is.EqualTo(expected));
	}

	[TestCase(0, 0, 0)]
	[TestCase(5, 5, 0)]
	[TestCase(8, 5, 3)]
	[TestCase(3, 5, 0)]
	public void ForeignPiecesAreTheOnesNotDug(int total, int dug, int expected)
	{
		Assert.That(RecoveryRules.ForeignCount(total, dug), Is.EqualTo(expected));
	}

	[TestCase(10f, 12f, false)]
	[TestCase(10f, 15f, false)]
	[TestCase(10f, 15.5f, true)]
	public void ALongGapWithoutATaskEndsTheStuckWatch(float lastSeen, float now, bool expected)
	{
		Assert.That(RecoveryRules.GapEndsWatch(lastSeen, now), Is.EqualTo(expected));
	}

	[TestCase(true, false, 10f)]
	[TestCase(false, true, 10f)]
	[TestCase(true, true, 10f)]
	[TestCase(false, false, 60f)]
	public void ARetryLoopGetsTheShortStuckLimit(bool walk, bool severalTasks, float expected)
	{
		Assert.That(RecoveryRules.StuckLimit(walk, severalTasks, 10f, 60f), Is.EqualTo(expected));
	}

	[TestCase(true, true, true)]
	[TestCase(true, false, true)]
	[TestCase(false, false, true)]
	[TestCase(false, true, false)]
	public void ABlueprintIsOnlyMarkedUnreachableAfterAFailedWalk(bool walkFailed, bool blueprint, bool expected)
	{
		Assert.That(RecoveryRules.MarksStoodStillGoal(walkFailed, blueprint), Is.EqualTo(expected));
	}

	[TestCase(0f, false)]
	[TestCase(1f, true)]
	[TestCase(0.25f, true)]
	[TestCase(20f, true)]
	public void TheResetWaitsWhileThePauseLasts(float timeScale, bool expected)
	{
		Assert.That(RecoveryRules.CanResetNow(timeScale), Is.EqualTo(expected));
	}

	[Test]
	public void APlayersOrderWaitsLessForTheLegsThanAnyOtherTask()
	{
		Assert.That(RecoveryRules.LegsWaitLimit(true), Is.EqualTo(RecoveryRules.OrderWaitSeconds));
		Assert.That(RecoveryRules.LegsWaitLimit(false), Is.EqualTo(RecoveryRules.LongWaitSeconds));
		Assert.That(RecoveryRules.LegsWaitLimit(true), Is.LessThan(RecoveryRules.LegsWaitLimit(false)));
		Assert.That(RecoveryRules.LegsWaitLimit(true), Is.GreaterThan(0f));
	}

	[TestCase(false, false, false, false, false, 0f, true)]
	[TestCase(true, false, false, false, false, 0f, false)]
	[TestCase(false, true, false, false, false, 0f, false)]
	[TestCase(false, false, true, false, false, 0f, false)]
	[TestCase(false, false, false, true, false, 0f, false)]
	[TestCase(false, false, false, false, true, 0.1f, true)]
	[TestCase(false, false, false, false, true, 0.5f, false)]
	[TestCase(false, false, false, false, true, 3f, false)]
	[TestCase(false, false, false, false, false, 3f, true)]
	public void LegsAreResetOnlyWhenNothingElseHoldsThem(bool dead, bool grabbed, bool phasedOut, bool climbing, bool flailing, float speed, bool expected)
	{
		Assert.That(RecoveryRules.LegsMayBeReset(dead, grabbed, phasedOut, climbing, flailing, speed), Is.EqualTo(expected));
	}

	[TestCase(false, true, false, true)]
	[TestCase(true, true, false, false)]
	[TestCase(false, false, false, false)]
	[TestCase(false, true, true, false)]
	public void LegsWaitingWhileTheAnimationStandsAreOutOfStep(bool canMove, bool stands, bool inTransition, bool expected)
	{
		Assert.That(RecoveryRules.LegsOutOfStep(canMove, stands, inTransition), Is.EqualTo(expected));
	}

	[Test]
	public void AShootOrderHangsOnlyAfterItsTime()
	{
		Assert.That(RecoveryRules.ShootOrderHung(100f, 100f + RecoveryRules.ShootOrderSeconds), Is.False);
		Assert.That(RecoveryRules.ShootOrderHung(100f, 100f + RecoveryRules.ShootOrderSeconds + 0.5f), Is.True);
		Assert.That(RecoveryRules.ShootOrderHung(0f, 1000f), Is.False);
	}

	[Test]
	public void ACancelIsIgnoredOnceTheLimitHasPassed()
	{
		Assert.That(RecoveryRules.CancelIgnored(29f, RecoveryRules.DefaultHardSeconds), Is.False);
		Assert.That(RecoveryRules.CancelIgnored(30f, RecoveryRules.DefaultHardSeconds), Is.True);
		Assert.That(RecoveryRules.CancelIgnored(500f, 0f), Is.False, "0 switches it off");
	}

	[Test]
	public void AnOrderIsBlockedOnlyByATaskThatCanBeInterruptedAndStaysSet()
	{
		Assert.That(RecoveryRules.OrderBlocked(true, 1f), Is.False, "the game cancels a task within a tick or two");
		Assert.That(RecoveryRules.OrderBlocked(true, RecoveryRules.OrderBlockedSeconds), Is.True);
		Assert.That(RecoveryRules.OrderBlocked(false, 60f), Is.False, "a task that heard the cancel (flag cleared) is on its way out; one that cannot be interrupted is left to finish");
	}

	[TestCase(true, false, true, 20f, true)]
	[TestCase(true, false, true, 5f, false)]
	[TestCase(true, true, true, 60f, false)]
	[TestCase(true, false, false, 60f, false)]
	[TestCase(false, false, true, 60f, false)]
	public void AWaitWithNoTaskIsHandedBack(bool waiting, bool hasTask, bool idle, float seconds, bool handBack)
	{
		Assert.That(RecoveryRules.OrphanedWait(waiting, hasTask, idle, seconds), Is.EqualTo(handBack));
	}

	[Test]
	public void AStoppedBehaviourIsRestartedAtOnceThenAfterLongerWaits()
	{
		Assert.That(RecoveryRules.ReviveNow(0, float.MaxValue), Is.True, "the first time: at once");
		Assert.That(RecoveryRules.ReviveNow(1, 1f), Is.False, "the error came back: not every second");
		Assert.That(RecoveryRules.ReviveNow(1, 5f), Is.True);
		Assert.That(RecoveryRules.ReviveNow(2, 10f), Is.False);
		Assert.That(RecoveryRules.ReviveNow(2, 30f), Is.True);
		Assert.That(RecoveryRules.ReviveNow(9, 59f), Is.False);
		Assert.That(RecoveryRules.ReviveNow(9, 60f), Is.True);
	}

	[Test]
	public void OldRestartsNoLongerCount()
	{
		Assert.That(RecoveryRules.RevivalsCounted(3, 100f), Is.EqualTo(3));
		Assert.That(RecoveryRules.RevivalsCounted(3, RecoveryRules.ReviveForgetSeconds + 1f), Is.EqualTo(0));
	}

	[Test]
	public void AnErrorIsSummedUpByWhatItWasAndTheModsFirstFrame()
	{
		// The error that froze five idle workers at once (a destroyed item in the idle cleanup's sort).
		string text = "System.InvalidOperationException: Failed to compare two elements in the array. ---> System.NullReferenceException: Object reference not set to an instance of an object.\n"
			+ "  at UnityEngine.GameObject.get_transform () [0x00006] in <13288fb0f60a48f09e4b163cc8574a47>:0 \n"
			+ "  at CastleStoryPlus.WorkerAI.AutoCleanup+<>c.<.cctor>b__43_0 (UnityEngine.GameObject a, UnityEngine.GameObject b) [0x00000] in <30dafbd737a7442d8b1d2ad4b818a6e2>:0 \n"
			+ "  at CastleStoryPlus.WorkerAI.AutoCleanup.TryPlan (Brix.Game.AI.Labor labor) [0x000a4] in <30dafbd737a7442d8b1d2ad4b818a6e2>:0 \n";
		string summary = RecoveryRules.ErrorSummary(text);
		Assert.That(summary, Does.StartWith("System.InvalidOperationException: Failed to compare"));
		Assert.That(summary, Does.EndWith(" at CastleStoryPlus.WorkerAI.AutoCleanup+<>c.<.cctor>b__43_0"));
		Assert.That(summary.Length, Is.LessThan(240));
	}

	[Test]
	public void AnErrorOutsideTheModIsSummedUpByItsTopFrame()
	{
		string text = "System.NullReferenceException: no\r\n  at Brix.Game.AI.Labor.Look () [0x00001] in <x>:0 \r\n  at Motus.Behavior.NodeRun.Run () [0x0003c] in <x>:0 ";
		Assert.That(RecoveryRules.ErrorSummary(text), Is.EqualTo("System.NullReferenceException: no at Brix.Game.AI.Labor.Look"));
		Assert.That(RecoveryRules.ErrorSummary("Boom"), Is.EqualTo("Boom"));
		Assert.That(RecoveryRules.ErrorSummary(null), Is.EqualTo("unknown error"));
	}
}
