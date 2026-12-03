using System.Collections.Generic;
using CastleStoryPlus.Hotkeys;
using NUnit.Framework;

namespace CastleStoryPlus.UnitTests.Hotkeys;

[TestFixture]
public class HotkeyRulesTests
{
	[Test]
	public void SlotKeyActionDependsOnModifiers()
	{
		Assert.That(SlotRules.Decide(true, false, false, false), Is.EqualTo(SlotAction.Recall));
		Assert.That(SlotRules.Decide(true, true, false, false), Is.EqualTo(SlotAction.Assign));
		Assert.That(SlotRules.Decide(true, true, true, false), Is.EqualTo(SlotAction.Add));
		Assert.That(SlotRules.Decide(true, false, true, false), Is.EqualTo(SlotAction.None));
		Assert.That(SlotRules.Decide(true, true, false, true), Is.EqualTo(SlotAction.None));
		Assert.That(SlotRules.Decide(false, true, false, false), Is.EqualTo(SlotAction.None));
	}

	[Test]
	public void DigitsActOnlyWithUnitsOrNothingSelected()
	{
		Assert.That(SlotRules.SelectionAllowsDigits(0, 0), Is.True);
		Assert.That(SlotRules.SelectionAllowsDigits(5, 5), Is.True);
		Assert.That(SlotRules.SelectionAllowsDigits(6, 5), Is.False);
	}

	[Test]
	public void DoubleTapNeedsTheSameSlotWithinTheWindow()
	{
		DoubleTap tap = new DoubleTap();
		Assert.That(tap.Tap(2, 10f, 0.35f), Is.False);
		Assert.That(tap.Tap(2, 10.2f, 0.35f), Is.True);
	}

	[Test]
	public void SlowOrOtherSlotTapsAreNotDouble()
	{
		DoubleTap tap = new DoubleTap();
		tap.Tap(2, 10f, 0.35f);
		Assert.That(tap.Tap(2, 10.5f, 0.35f), Is.False);
		Assert.That(tap.Tap(3, 10.6f, 0.35f), Is.False);
		Assert.That(tap.Tap(2, 10.7f, 0.35f), Is.False);
	}

	[Test]
	public void ThirdPressStartsANewTap()
	{
		DoubleTap tap = new DoubleTap();
		tap.Tap(1, 0f, 0.35f);
		Assert.That(tap.Tap(1, 0.1f, 0.35f), Is.True);
		Assert.That(tap.Tap(1, 0.2f, 0.35f), Is.False);
		Assert.That(tap.Tap(1, 0.3f, 0.35f), Is.True);
	}

	[Test]
	public void AssignReplacesAndAddKeepsWithoutDuplicates()
	{
		GroupSlots<string> slots = new GroupSlots<string>(9);
		slots.Assign(0, new[] { "a", "b" });
		slots.Add(0, new[] { "b", "c" });
		Assert.That(slots.Recall(0, s => true), Is.EqualTo(new List<string> { "a", "b", "c" }));
		slots.Assign(0, new[] { "z" });
		Assert.That(slots.Recall(0, s => true), Is.EqualTo(new List<string> { "z" }));
	}

	[Test]
	public void RecallDropsWhatIsGoneForGood()
	{
		GroupSlots<string> slots = new GroupSlots<string>(9);
		slots.Assign(4, new[] { "a", "b", "c" });
		Assert.That(slots.Recall(4, s => s != "b"), Is.EqualTo(new List<string> { "a", "c" }));
		Assert.That(slots.SizeOf(4), Is.EqualTo(2));
		Assert.That(slots.Recall(4, s => false), Is.Empty);
		Assert.That(slots.SizeOf(4), Is.EqualTo(0));
	}

	[Test]
	public void SlotsOutOfRangeAreIgnored()
	{
		GroupSlots<string> slots = new GroupSlots<string>(3);
		slots.Assign(-1, new[] { "a" });
		slots.Assign(3, new[] { "a" });
		Assert.That(slots.SizeOf(3), Is.EqualTo(0));
		Assert.That(slots.Recall(7, s => true), Is.Empty);
	}

	[Test]
	public void ClearEmptiesEverySlot()
	{
		GroupSlots<string> slots = new GroupSlots<string>(2);
		slots.Assign(0, new[] { "a" });
		slots.Assign(1, new[] { "b" });
		slots.Clear();
		Assert.That(slots.SizeOf(0) + slots.SizeOf(1), Is.EqualTo(0));
	}
}
