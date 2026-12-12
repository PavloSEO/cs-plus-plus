using System;
using CastleStoryPlus.Core;
using Rewired;
using UnityEngine;

namespace CastleStoryPlus.Experience;

// P opens "My people"; the game's own pause sat on P too. Every keyboard binding of the game's pause action on P is
// moved to F9 (the key the game shows for the pause follows). Looked at again every few seconds, since the game
// loads its key maps late and again from the player's settings.
[Feature(Features.PeoplePanel, Features.PeoplePanelInfo)]
internal sealed class PauseKeyMove : MonoBehaviour
{
	private const KeyCode From = KeyCode.P;

	private const KeyCode To = KeyCode.F9;

	private float _next;

	private bool _logged;

	private static void Enable()
	{
		Plugin.Root.AddComponent<PauseKeyMove>();
	}

	private void Update()
	{
		if (Time.unscaledTime < _next)
		{
			return;
		}
		_next = Time.unscaledTime + 3f;
		try
		{
			if (ReInput.isReady)
			{
				Move();
			}
		}
		catch (Exception ex)
		{
			Plugin.Log.LogWarning("PauseKeyMove: " + ex.Message);
		}
	}

	private void Move()
	{
		foreach (Player player in ReInput.players.AllPlayers)
		{
			foreach (ControllerMap map in player.controllers.maps.GetAllMaps(ControllerType.Keyboard))
			{
				foreach (ActionElementMap aem in new System.Collections.Generic.List<ActionElementMap>(map.AllMaps))
				{
					if (aem.keyCode != From || aem.modifierKeyFlags != ModifierKeyFlags.None)
					{
						continue;
					}
					InputAction action = ReInput.mapping.GetAction(aem.actionId);
					string name = (action != null) ? action.name : "?";
					if (!_logged)
					{
						Plugin.Log.LogInfo("PauseKeyMove: on P: " + name);
					}
					if (name.IndexOf("pause", StringComparison.OrdinalIgnoreCase) >= 0)
					{
						int actionId = aem.actionId;
						Pole pole = aem.axisContribution;
						map.DeleteElementMap(aem.id);
						map.CreateElementMap(actionId, pole, To, ModifierKeyFlags.None);
						Plugin.Log.LogInfo("PauseKeyMove: " + name + " moved from P to F9");
					}
				}
			}
		}
		_logged = true;
	}
}
