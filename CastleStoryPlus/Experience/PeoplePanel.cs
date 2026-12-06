using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using Brix.Engine;
using Brix.Game;
using Brix.Game.AI;
using Brix.Input;
using Brix.UI.GameSelector;
using CastleStoryPlus.Core;
using CastleStoryPlus.Hotkeys;
using CastleStoryPlus.Workers;
using UnityEngine;
using UnityEngine.Networking;

namespace CastleStoryPlus.Experience;

// The "My people" window: every bricktron of the local player's team with its level, professions, talent, task, time
// lived and health, sorted as the player chooses (the window itself is CsPeopleWindow, in the menu assembly). Here:
// the "People" button on the right-hand bar and the key that open it, and the clock the time lived is counted by
// (WorkerStats.Age): the game keeps no age, so the host counts from the moment the mod first sees a unit, and saves
// and sends that with the other stats.
[Feature(Features.PeoplePanel, Features.PeoplePanelInfo)]
internal sealed class PeoplePanel : MonoBehaviour
{
	private const float SeeSeconds = 1f;

	private static ConfigEntry<KeyCode> _key;

	private static readonly List<Labor> Units = new List<Labor>();

	private float _seeAt;

	internal static bool Enabled { get; private set; }

	internal static bool Shown { get; private set; }

	private static void Enable()
	{
		Enabled = true;
		_key = Plugin.Cfg.Bind("PeoplePanel", "Key", KeyCode.P, "Key that opens and closes the \"My people\" window (None: the button on the right-hand bar only). Not while typing or in a menu.");
		GameSession.OnLeave(() => Shown = false);
		GameUi.GameMenuItems.Extend((GameUi.GameMenuModel menu) =>
		{
			int index = -1;
			foreach (string id in new string[] { "resourcePriority", "resourceList", "settings" })
			{
				index = menu.RightBar.FindIndex((GameUi.UiItem i) => i != null && i.Id == id);
				if (index >= 0)
				{
					break;
				}
			}
			menu.RightBar.Insert(index + 1, new GameUi.UiButton
			{
				Id = "people",
				Label = () => Loc.T("People"),
				Icon = () => GameUi.GameUiState.Icon(Brix.UI.Icons.IconKeys._Bricktron),
				Hotkey = () => (_key.Value != KeyCode.None) ? _key.Value.ToString() : null,
				Highlight = () => Shown,
				OnClick = (bool shift, bool ctrl) => Toggle()
			});
		});
		Plugin.Root.AddComponent<PeoplePanel>();
	}

	internal static void Toggle()
	{
		Shown = !Shown;
	}

	internal static void Close()
	{
		Shown = false;
	}

	// A click on a row: the unit is selected and the camera goes to it.
	internal static void Focus(Labor labor)
	{
		if (labor == null || !labor.isActiveAndEnabled)
		{
			return;
		}
		if (UIGameSelector.instance != null)
		{
			UIGameSelector.Select(new List<GameObject> { labor.gameObject });
		}
		CameraScript camera = CameraScript.Instance;
		if (camera != null)
		{
			camera.LookAt(labor.transform.position);
		}
	}

	private void Update()
	{
		WorkerStats.Now = Time.time;
		try
		{
			if (_key.Value != KeyCode.None && Input.GetKeyDown(_key.Value) && !HotkeyInput.AnyModifier() && HotkeyInput.MayAct())
			{
				Toggle();
			}
			if (NetworkServer.active && Time.unscaledTime >= _seeAt)
			{
				_seeAt = Time.unscaledTime + SeeSeconds;
				See();
			}
		}
		catch (Exception ex)
		{
			Plugin.Log.LogWarning("PeoplePanel: " + ex.Message);
		}
	}

	// The host: a unit's time lived starts when its stats are made, so every unit gets them once it is seen (one
	// that has earned no XP has none yet).
	private static void See()
	{
		Live<Labor>.Active(Units);
		foreach (Labor labor in Units)
		{
			WorkerStats.For(labor.state);
		}
		Units.Clear();
	}
}
