using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using Brix.Engine;
using Brix.Game;
using Brix.Game.AI;
using Brix.Input;
using Brix.UI.GameSelector;
using CastleStoryPlus.Core;
using UnityEngine;

namespace CastleStoryPlus.Hotkeys;

// Control groups of bricktrons, as in a strategy game: with units selected, Ctrl + a digit puts them into that group
// (Ctrl + Shift + the digit adds them to it), the digit alone selects the group again, and the same digit pressed twice
// quickly also moves the camera to it. A group is the local player's own bricktrons; one that died is dropped from the
// group when it is recalled. The digits act only while nothing but units is selected (or nothing), so they do not meet
// a task's or workshop's own keys, and a digit that selects a group is left alone by the game speed keys, Sprint and
// the route overlay (KeyClaims). The idea and the double-press camera are Better Than Castle's (see CREDITS.md).
[Feature(Features.ControlGroups, Features.ControlGroupsInfo)]
internal sealed class ControlGroups : MonoBehaviour
{
	private const int Slots = 9;

	private static readonly ConfigEntry<KeyCode>[] Keys = new ConfigEntry<KeyCode>[Slots];

	private static ConfigEntry<KeyCode> _assignKey;

	private static ConfigEntry<KeyCode> _addKey;

	private static ConfigEntry<float> _doubleTapSeconds;

	private static ConfigEntry<bool> _centreCamera;

	private static readonly GroupSlots<Labor> Groups = new GroupSlots<Labor>(Slots);

	private static readonly DoubleTap Taps = new DoubleTap();

	private static List<GameObject> Selected = new List<GameObject>();

	private static List<GameObject> Everything = new List<GameObject>();

	private static void Enable()
	{
		for (int i = 0; i < Slots; i++)
		{
			Keys[i] = Plugin.Cfg.Bind("ControlGroups", "Group" + (i + 1), KeyCode.Alpha1 + i, "Key of control group " + (i + 1) + ": it selects the group (twice quickly: the camera goes to it). With the assign key held it puts the selected bricktrons into the group. Not while typing or in a menu.");
		}
		_assignKey = Plugin.Cfg.Bind("ControlGroups", "AssignKey", KeyCode.LeftControl, "Held with a group key: the selected bricktrons become that group (None: no assigning).");
		_addKey = Plugin.Cfg.Bind("ControlGroups", "AddKey", KeyCode.LeftShift, "Held with the assign key and a group key: the selected bricktrons are added to the group instead.");
		_doubleTapSeconds = Plugin.Cfg.Bind("ControlGroups", "DoubleTapSeconds", 0.35f, new ConfigDescription("A group key pressed twice within this many seconds also moves the camera to the group.", new AcceptableValueRange<float>(0.1f, 1f)));
		_centreCamera = Plugin.Cfg.Bind("ControlGroups", "CentreCamera", true, "Pressing a group's key twice quickly moves the camera to the group.");
		KeyClaims.Register(Takes);
		GameSession.OnLeave(() =>
		{
			Groups.Clear();
			Taps.Reset();
		});
		Plugin.Root.AddComponent<ControlGroups>();
	}

	// A key this feature takes now: it selects a group that holds something, so the other features that read the same key stand by.
	private static bool Takes(KeyCode key)
	{
		if (!Plugin.IsEnabled(Features.ControlGroups) || HotkeyInput.AnyModifier() || !HotkeyInput.MayAct())
		{
			return false;
		}
		for (int i = 0; i < Slots; i++)
		{
			if (Keys[i] != null && Keys[i].Value == key && Groups.SizeOf(i) > 0)
			{
				return DigitsAllowed();
			}
		}
		return false;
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
			Plugin.Log.LogWarning("ControlGroups: " + ex.Message);
		}
	}

	private static void Tick()
	{
		for (int slot = 0; slot < Slots; slot++)
		{
			KeyCode key = Keys[slot].Value;
			if (key == KeyCode.None || !Input.GetKeyDown(key))
			{
				continue;
			}
			bool assign = _assignKey.Value != KeyCode.None && HotkeyInput.Held(_assignKey.Value);
			bool add = _addKey.Value != KeyCode.None && HotkeyInput.Held(_addKey.Value);
			bool alt = HotkeyInput.Held(KeyCode.LeftAlt);
			switch (SlotRules.Decide(true, assign, add, alt))
			{
				case SlotAction.Assign:
					Put(slot, replace: true);
					break;
				case SlotAction.Add:
					Put(slot, replace: false);
					break;
				case SlotAction.Recall:
					if (DigitsAllowed())
					{
						Recall(slot);
					}
					break;
			}
			return;
		}
	}

	// Nothing but units (or nothing) is selected.
	internal static bool DigitsAllowed()
	{
		if (UIGameSelector.instance == null)
		{
			return false;
		}
		Selected.Clear();
		Everything.Clear();
		UIGameSelector.GetSelectedOfType(ref Selected, SelectionType.Unit);
		UIGameSelector.GetSelectedEverything(ref Everything);
		bool allowed = SlotRules.SelectionAllowsDigits(Everything.Count, Selected.Count);
		Selected.Clear();
		Everything.Clear();
		return allowed;
	}

	private static Faction LocalTeam()
	{
		User user = User.LocalUser;
		return (user != null) ? user.faction : null;
	}

	private static void Put(int slot, bool replace)
	{
		Faction team = LocalTeam();
		if (team == null || UIGameSelector.instance == null)
		{
			return;
		}
		Selected.Clear();
		UIGameSelector.GetSelectedOfType(ref Selected, SelectionType.Unit);
		List<Labor> units = new List<Labor>();
		foreach (GameObject unit in Selected)
		{
			Labor labor = (unit != null) ? unit.GetComponent<Labor>() : null;
			if (labor != null && labor.faction == team)
			{
				units.Add(labor);
			}
		}
		Selected.Clear();
		if (units.Count == 0)
		{
			return;
		}
		if (replace)
		{
			Groups.Assign(slot, units);
		}
		else
		{
			Groups.Add(slot, units);
		}
		Say(Loc.F("Group {0}: {1} bricktrons", slot + 1, Groups.SizeOf(slot)));
	}

	private static void Recall(int slot)
	{
		Faction team = LocalTeam();
		if (team == null || Groups.SizeOf(slot) == 0)
		{
			return;
		}
		List<Labor> alive = Groups.Recall(slot, (Labor labor) => labor != null && labor.isActiveAndEnabled && labor.faction == team);
		if (alive.Count == 0)
		{
			Say(Loc.F("Group {0} is empty", slot + 1));
			return;
		}
		List<GameObject> objects = new List<GameObject>(alive.Count);
		foreach (Labor labor in alive)
		{
			objects.Add(labor.gameObject);
		}
		UIGameSelector.Select(objects);
		if (_centreCamera.Value && Taps.Tap(slot, Time.unscaledTime, _doubleTapSeconds.Value))
		{
			CentreCamera(objects);
		}
	}

	private static void CentreCamera(List<GameObject> units)
	{
		CameraScript camera = CameraScript.Instance;
		if (camera == null || units.Count == 0)
		{
			return;
		}
		Vector3 sum = Vector3.zero;
		foreach (GameObject unit in units)
		{
			sum += unit.transform.position;
		}
		camera.LookAt(sum / units.Count);
	}

	internal static void Say(string text)
	{
		GameSignals.Invoke(GameSignals.OnAutoFadeDialog, text, 1f);
	}
}
