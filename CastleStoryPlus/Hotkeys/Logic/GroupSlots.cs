using System;
using System.Collections.Generic;

namespace CastleStoryPlus.Hotkeys;

// The numbered slots of the control groups: each slot holds the things (bricktrons) a player put into it. A thing that
// is gone by the time the slot is recalled (killed, pooled) is dropped from it then. Pure, so the rules are tested
// without the game (the game's objects come in as T).
internal sealed class GroupSlots<T> where T : class
{
	private readonly List<T>[] _slots;

	internal GroupSlots(int count)
	{
		_slots = new List<T>[count];
		for (int i = 0; i < count; i++)
		{
			_slots[i] = new List<T>();
		}
	}

	internal int Count
	{
		get { return _slots.Length; }
	}

	internal int SizeOf(int slot)
	{
		return InRange(slot) ? _slots[slot].Count : 0;
	}

	// The slot now holds exactly these (an empty list empties it).
	internal void Assign(int slot, IEnumerable<T> items)
	{
		if (!InRange(slot))
		{
			return;
		}
		_slots[slot].Clear();
		Add(slot, items);
	}

	// These are added to the slot; one it already holds is not added twice.
	internal void Add(int slot, IEnumerable<T> items)
	{
		if (!InRange(slot) || items == null)
		{
			return;
		}
		List<T> list = _slots[slot];
		foreach (T item in items)
		{
			if (item != null && !list.Contains(item))
			{
				list.Add(item);
			}
		}
	}

	// What the slot holds that is still there, in the order they were put in; what is gone is dropped from the slot.
	internal List<T> Recall(int slot, Func<T, bool> alive)
	{
		List<T> result = new List<T>();
		if (!InRange(slot))
		{
			return result;
		}
		List<T> list = _slots[slot];
		for (int i = list.Count - 1; i >= 0; i--)
		{
			if (!alive(list[i]))
			{
				list.RemoveAt(i);
			}
		}
		result.AddRange(list);
		return result;
	}

	internal void Clear()
	{
		foreach (List<T> list in _slots)
		{
			list.Clear();
		}
	}

	private bool InRange(int slot)
	{
		return slot >= 0 && slot < _slots.Length;
	}
}
