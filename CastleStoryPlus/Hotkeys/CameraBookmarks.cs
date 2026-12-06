using System;
using BepInEx.Configuration;
using Brix.Input;
using CastleStoryPlus.Core;
using UnityEngine;

namespace CastleStoryPlus.Hotkeys;

// Five camera bookmarks: Ctrl + F1 to F5 keeps where the camera is (its place, angle and zoom), F1 to F5 takes it back
// there. Kept for the game being played, not in the save. The keys can be changed in the settings; a slot with no key
// (None) is not used. Better Than Castle had bookmarks of this kind (see CREDITS.md).
[Feature(Features.CameraBookmarks, Features.CameraBookmarksInfo)]
internal sealed class CameraBookmarks : MonoBehaviour
{
	private const int Slots = 5;

	private struct Bookmark
	{
		public bool Set;

		public Vector3 Position;

		public Quaternion Rotation;

		public float Distance;
	}

	private static readonly ConfigEntry<KeyCode>[] Keys = new ConfigEntry<KeyCode>[Slots];

	private static ConfigEntry<KeyCode> _saveKey;

	private static readonly Bookmark[] Saved = new Bookmark[Slots];

	private static void Enable()
	{
		for (int i = 0; i < Slots; i++)
		{
			Keys[i] = Plugin.Cfg.Bind("CameraBookmarks", "Bookmark" + (i + 1), KeyCode.F1 + i, "Key of camera bookmark " + (i + 1) + ": the camera goes back to the place kept there. With the save key held it keeps the camera's place instead. Not while typing or in a menu.");
		}
		_saveKey = Plugin.Cfg.Bind("CameraBookmarks", "SaveKey", KeyCode.LeftControl, "Held with a bookmark's key: the camera's place is kept in that bookmark.");
		GameSession.OnLeave(() => Array.Clear(Saved, 0, Slots));
		Plugin.Root.AddComponent<CameraBookmarks>();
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
			Plugin.Log.LogWarning("CameraBookmarks: " + ex.Message);
		}
	}

	private static void Tick()
	{
		CameraScript camera = CameraScript.Instance;
		if (camera == null)
		{
			return;
		}
		for (int slot = 0; slot < Slots; slot++)
		{
			KeyCode key = Keys[slot].Value;
			if (key == KeyCode.None || !Input.GetKeyDown(key))
			{
				continue;
			}
			bool save = _saveKey.Value != KeyCode.None && HotkeyInput.Held(_saveKey.Value);
			// Shift and Alt with the key are for other hotkeys (Recall only: Shift is the "add" modifier of slots).
			switch (SlotRules.Decide(true, save, false, HotkeyInput.Held(KeyCode.LeftAlt) || HotkeyInput.Held(KeyCode.LeftShift)))
			{
				case SlotAction.Assign:
					Saved[slot] = new Bookmark { Set = true, Position = camera.transform.position, Rotation = camera.transform.rotation, Distance = camera.Distance };
					ControlGroups.Say(Loc.F("Camera bookmark {0} kept", slot + 1));
					break;
				case SlotAction.Recall:
					if (Saved[slot].Set)
					{
						camera.Positionner(Saved[slot].Position, Saved[slot].Rotation, Saved[slot].Distance);
					}
					else
					{
						ControlGroups.Say(Loc.F("Camera bookmark {0} is empty (Ctrl + its key keeps one)", slot + 1));
					}
					break;
			}
			return;
		}
	}
}
