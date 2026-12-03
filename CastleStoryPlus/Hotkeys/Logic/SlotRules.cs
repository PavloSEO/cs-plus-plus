namespace CastleStoryPlus.Hotkeys;

internal enum SlotAction
{
	None,
	// Put the selection into the slot, replacing what it held.
	Assign,
	// Add the selection to what the slot holds.
	Add,
	// Select what the slot holds (a camera bookmark: go to it).
	Recall
}

// What a slot key (a control group's digit, a camera bookmark's F key) does, from the modifier keys held. Pure.
internal static class SlotRules
{
	// keyDown: the slot's key went down this frame. assignHeld: the assign modifier (Ctrl). addHeld: the add modifier
	// (Shift). otherHeld: a modifier another hotkey uses with this key (Alt: the profession keys), so nothing happens.
	internal static SlotAction Decide(bool keyDown, bool assignHeld, bool addHeld, bool otherHeld)
	{
		if (!keyDown || otherHeld)
		{
			return SlotAction.None;
		}
		if (assignHeld)
		{
			return addHeld ? SlotAction.Add : SlotAction.Assign;
		}
		return addHeld ? SlotAction.None : SlotAction.Recall;
	}

	// The digit keys act on the selection only while it is empty or holds units alone: with a task, a building or a
	// workshop selected the digits are another menu's.
	internal static bool SelectionAllowsDigits(int selectedTotal, int selectedUnits)
	{
		return selectedTotal == selectedUnits;
	}
}
