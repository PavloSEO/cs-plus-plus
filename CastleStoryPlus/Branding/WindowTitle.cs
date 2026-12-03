using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using CastleStoryPlus.Core;
using UnityEngine;

namespace CastleStoryPlus.Branding;

// The player's window is titled with its Unity product name ("Castle Story Plus"), which is set when the player is
// built. On Windows the title is set to the addon's own name once the plugin loads, and again if the game resets it
// (switching between window and fullscreen).
[Feature]
internal class WindowTitle : MonoBehaviour
{
	internal const string Title = "Castle Story " + "—" + " " + Plugin.Name;

	private float _next;

	private static void Enable()
	{
		if (Application.platform == RuntimePlatform.WindowsPlayer)
		{
			Plugin.Root.AddComponent<WindowTitle>();
		}
	}

	private void Update()
	{
		if (Time.unscaledTime < _next)
		{
			return;
		}
		_next = Time.unscaledTime + 2f;
		try
		{
			IntPtr window = OwnWindow();
			if (window == IntPtr.Zero)
			{
				return;
			}
			StringBuilder current = new StringBuilder(256);
			GetWindowText(window, current, current.Capacity);
			if (current.ToString() != Title)
			{
				SetWindowText(window, Title);
			}
		}
		catch (Exception ex)
		{
			Plugin.Log.LogWarning("WindowTitle: " + ex.Message + "; leaving the title as it is");
			enabled = false;
		}
	}

	// The visible top-level window of this process (Unity's main window).
	private static IntPtr OwnWindow()
	{
		uint self = (uint)Process.GetCurrentProcess().Id;
		IntPtr found = IntPtr.Zero;
		EnumWindows((IntPtr window, IntPtr _) =>
		{
			GetWindowThreadProcessId(window, out uint pid);
			if (pid == self && IsWindowVisible(window) && GetWindow(window, 4) == IntPtr.Zero)
			{
				found = window;
				return false;
			}
			return true;
		}, IntPtr.Zero);
		return found;
	}

	private delegate bool EnumWindowsProc(IntPtr window, IntPtr parameter);

	[DllImport("user32.dll")]
	private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr parameter);

	[DllImport("user32.dll")]
	private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

	[DllImport("user32.dll")]
	private static extern bool IsWindowVisible(IntPtr window);

	[DllImport("user32.dll")]
	private static extern IntPtr GetWindow(IntPtr window, uint command);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetWindowText(IntPtr window, StringBuilder text, int length);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern bool SetWindowText(IntPtr window, string text);
}
