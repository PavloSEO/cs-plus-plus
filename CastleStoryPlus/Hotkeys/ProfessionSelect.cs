using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using Brix.Game;
using Brix.Game.AI;
using Brix.UI.GameSelector;
using CastleStoryPlus.Core;
using UnityEngine;

namespace CastleStoryPlus.Hotkeys;

// Select every bricktron of a profession with one key: Alt + 1 builders, 2 halberdiers, 3 knights, 4 archers, 5
// arbalists, 6 alchemists, 7 artificers (the local player's own; all keys and the Alt modifier can be changed in the
// settings). Nothing happens, and the selection stays, when there is none of that profession. Like the control group
// digits it acts only while nothing but units is selected. Better Than Castle's select-by-job keys are the model (see
// CREDITS.md).
[Feature(Features.ProfessionSelect, Features.ProfessionSelectInfo)]
internal sealed class ProfessionSelect : MonoBehaviour
{
	private static readonly Occupation.Job[] Jobs =
	{
		Occupation.Job.Builder,
		Occupation.Job.Halberdier,
		Occupation.Job.Knight,
		Occupation.Job.Archer,
		Occupation.Job.Arbalist,
		Occupation.Job.Alchemist,
		Occupation.Job.Artificer
	};

	private static readonly string[] Names = { "Builders", "Halberdiers", "Knights", "Archers", "Arbalists", "Alchemists", "Artificers" };

	private static readonly ConfigEntry<KeyCode>[] Keys = new ConfigEntry<KeyCode>[Jobs.Length];

	private static ConfigEntry<KeyCode> _modifier;

	private static void Enable()
	{
		_modifier = Plugin.Cfg.Bind("ProfessionSelect", "Modifier", KeyCode.LeftAlt, "Held with a profession's key (None: the key alone).");
		for (int i = 0; i < Jobs.Length; i++)
		{
			Keys[i] = Plugin.Cfg.Bind("ProfessionSelect", Jobs[i].ToString(), KeyCode.Alpha1 + i, "Key that selects every " + Names[i].ToLowerInvariant().TrimEnd('s') + " of the local player (with the modifier held). Not while typing or in a menu.");
		}
		Plugin.Root.AddComponent<ProfessionSelect>();
	}

	private void Update()
	{
		try
		{
			if (Keys[0] != null && HotkeyInput.MayAct())
			{
				Tick();
			}
		}
		catch (Exception ex)
		{
			Plugin.Log.LogWarning("ProfessionSelect: " + ex.Message);
		}
	}

	private static void Tick()
	{
		for (int i = 0; i < Jobs.Length; i++)
		{
			KeyCode key = Keys[i].Value;
			if (key == KeyCode.None || !Input.GetKeyDown(key))
			{
				continue;
			}
			if (_modifier.Value != KeyCode.None && !HotkeyInput.Held(_modifier.Value))
			{
				continue;
			}
			if (ControlGroups.DigitsAllowed())
			{
				Select(i);
			}
			return;
		}
	}

	private static void Select(int index)
	{
		User user = User.LocalUser;
		Faction team = (user != null) ? user.faction : null;
		if (team == null || UIGameObserver.bricktrons == null)
		{
			return;
		}
		List<GameObject> units = new List<GameObject>();
		foreach (Labor labor in UIGameObserver.bricktrons.CheckCreation())
		{
			if (labor != null && labor.faction == team && labor.Occupation != null && labor.Occupation.CurrentJob == Jobs[index])
			{
				units.Add(labor.gameObject);
			}
		}
		if (units.Count == 0)
		{
			ControlGroups.Say(Loc.T("No " + Names[index].ToLowerInvariant()));
			return;
		}
		UIGameSelector.Select(units);
		ControlGroups.Say(Loc.T(Names[index]) + ": " + units.Count);
	}
}
