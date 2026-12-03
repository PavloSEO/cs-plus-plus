using System;
using System.Collections.Generic;
using UnityEngine;

namespace CastleStoryPlus.Core;

// A key one feature takes for a moment (a digit that selects a control group) and the other features that use the same
// key (the game speed keys, Sprint, the route overlay) must leave alone then. A feature that takes keys registers a
// function; a feature that reads a key asks Taken first. Kept in Core, so the features that ask do not depend on the one
// that takes (it is not in every edition).
internal static class KeyClaims
{
	private static readonly List<Func<KeyCode, bool>> Claimers = new List<Func<KeyCode, bool>>();

	internal static void Register(Func<KeyCode, bool> claimer)
	{
		if (!Claimers.Contains(claimer))
		{
			Claimers.Add(claimer);
		}
	}

	internal static bool Taken(KeyCode key)
	{
		for (int i = 0; i < Claimers.Count; i++)
		{
			if (Claimers[i](key))
			{
				return true;
			}
		}
		return false;
	}
}
