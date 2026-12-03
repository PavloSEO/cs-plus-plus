using Brix.Input;
using UnityEngine;
using UnityEngine.UI;

namespace CastleStoryPlus.Hotkeys;

// What the mod's own hotkeys (control groups, camera bookmarks, profession keys) share: whether a key may act now, and
// whether a modifier is held (the left and the right key of a pair count the same).
internal static class HotkeyInput
{
	// In a game, not placing a blueprint, no menu or dialog open and no text field being typed in.
	internal static bool MayAct()
	{
		if (Brix.Engine.Voxel.Engine == null || InputModeController._mode == InputMode.blueprint || InputModeController.IsInMenu())
		{
			return false;
		}
		UnityEngine.EventSystems.EventSystem system = UnityEngine.EventSystems.EventSystem.current;
		GameObject focused = (system != null) ? system.currentSelectedGameObject : null;
		InputField field = (focused != null) ? focused.GetComponent<InputField>() : null;
		return field == null || !field.isFocused;
	}

	// The key, or for a Ctrl, Shift or Alt the other side's key of the pair as well.
	internal static bool Held(KeyCode key)
	{
		switch (key)
		{
			case KeyCode.None:
				return false;
			case KeyCode.LeftControl:
			case KeyCode.RightControl:
				return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
			case KeyCode.LeftShift:
			case KeyCode.RightShift:
				return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
			case KeyCode.LeftAlt:
			case KeyCode.RightAlt:
				return Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
			default:
				return Input.GetKey(key);
		}
	}

	internal static bool AnyModifier()
	{
		return Held(KeyCode.LeftControl) || Held(KeyCode.LeftShift) || Held(KeyCode.LeftAlt);
	}
}
