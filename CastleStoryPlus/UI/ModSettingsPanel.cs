using Brix.UI.Icons;
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using CastleStoryPlus.Building;
using CastleStoryPlus.Combat;
using CastleStoryPlus.Core;
using CastleStoryPlus.Giant;
using CastleStoryPlus.Market;
using CastleStoryPlus.Menus;
using CastleStoryPlus.Multiplayer;
using CastleStoryPlus.Nature;
using CastleStoryPlus.Pathfinding;
using CastleStoryPlus.Rendering;
using CastleStoryPlus.Saving;
using CastleStoryPlus.WorkerAI;
using UnityEngine;
using UnityEngine.UI;
using static CastleStoryPlus.UI.UiKit;

namespace CastleStoryPlus.UI;

// "Castle Story++ settings" window, opened from the in-game Settings menu. Every value is a BepInEx
// config entry, so a change here is written to BepInEx/config/com.tricky12321.castlestoryplus.cfg at once.
// Autosave, firefly energy, giant bricktron values, debug mode, keys and feature switches (FeatureToggle) apply immediately.
// On a client of a multiplayer game the game's settings and features are the host's (HostSettings): their rows say
// "set by the host" and cannot be changed; the player's own (graphics, sounds, keys, windows) stay editable.
[Feature]
internal class ModSettingsPanel : MonoBehaviour
{
	private class KeyRow
	{
		public ConfigEntry<KeyCode> Entry;

		public string Prefix;

		public Text Label;
	}

	private class FeatureRow
	{
		public ConfigEntry<bool> Entry;

		public Text Label;

		public Button Button;
	}

#if !ESSENTIALS
	private const float EnergyStep = 0.25f;

	private const float EnergyMin = 1f;

	private const float EnergyMax = 10f;
#endif

	private static readonly Color On = new Color(0.45f, 0.85f, 0.4f, 1f);

	private static readonly Color Off = new Color(0.9f, 0.3f, 0.22f, 1f);

	private static ModSettingsPanel _instance;

	private GameObject _window;

	private Transform _body;

#if !ESSENTIALS
	private Text _autosaveText;
#endif

#if !ESSENTIALS
	private Text _energyText;
#endif

	private Text _feedbackText;

	private readonly List<KeyRow> _keyRows = new List<KeyRow>();

	private readonly List<FeatureRow> _featureRows = new List<FeatureRow>();

	private readonly List<Action> _refreshers = new List<Action>();

	private KeyRow _capturing;

	private int _captureFrame;

	// The HostSettings.Revision the rows were last refreshed for.
	private int _hostRevision;

	private static void Enable()
	{
		LuaInjection.AddAction("ModSettings", Toggle);
		// The C# in-game menu: in the settings sidebar.
		GameUi.GameMenuItems.Extend((GameUi.GameMenuModel menu) => menu.Settings.Find("settings").Add(new GameUi.UiButton
		{
			Id = "modsettings",
			Label = () => Loc.T("Castle Story++ settings"),
			Icon = () => GameUi.GameUiState.Icon(IconKeys.UI_Settings),
			OnClick = (bool shift, bool ctrl) => Toggle()
		}));
		// After the quicksave button (and the "if not multiplayer" block around it), so it is there in multiplayer too.
		LuaInjection.AddPatch("ModSettings", "LUI/Menus/GameMenu.lua", "h.OnAction = ||MenuCalls.QuickSave()\n\n\t_m.mg.settings:AddChild(h)\n\t_m.mh.settings.onLoad:AddListener(function(m) m.AddMenuHandleToggle(h, _m.sh.settings) end)\n\tend\nend\n", LuaInjection.Mode.InsertAfter, @"
---Castle Story++ settings (autosave, firefly energy, keys, feature switches)
do
local h = ButtonHandle.New()
h.Icon = ||IconKeys.UI_Settings:Get64()
h.IconColor = ||CastleYellow
h.IconSize = ||32
h.Label = ||""" + Loc.T("Castle Story++ settings") + @"""
h.hasFgLabel = true
h.OnAction = ||CastleStoryPlus.ModSettings()

_m.mg.settings:AddChild(h)
_m.mh.settings.onLoad:AddListener(function(m) m.AddMenuHandleToggle(h, _m.sh.settings) end)
end
");
	}

	public static void Toggle()
	{
		if (_instance == null)
		{
			GameObject go = new GameObject("ModSettingsPanel");
			_instance = go.AddComponent<ModSettingsPanel>();
			_instance.SetVisible(true);
			return;
		}
		_instance.SetVisible(!_instance._window.activeSelf);
	}

	private void Awake()
	{
		BuildWindow();
		SetVisible(false);
	}

	private void OnDestroy()
	{
		if (_instance == this)
		{
			_instance = null;
		}
	}

	private void SetVisible(bool visible)
	{
		_capturing = null;
		_window.SetActive(visible);
		if (visible)
		{
			_feedbackText.text = string.Empty;
			Refresh();
		}
	}

	private void Update()
	{
		if (!_window.activeSelf)
		{
			return;
		}
		// The host's settings came, changed or went while the window is open.
		if (_hostRevision != HostSettings.Revision)
		{
			Refresh();
		}
		if (_capturing != null)
		{
			UpdateCapture();
		}
		else if (UnityEngine.Input.GetKeyDown(KeyCode.Escape))
		{
			SetVisible(false);
		}
	}

	private void Refresh()
	{
		_hostRevision = HostSettings.Revision;
#if !ESSENTIALS
		if (_autosaveText != null)
		{
			_autosaveText.text = AutoSave.Describe(AutoSave.Minutes.Value);
		}
		_energyText.text = "x" + Plugin.EnergyMultiplier.Value.ToString("0.00");
#endif
		foreach (Action refresher in _refreshers)
		{
			refresher();
		}
		foreach (KeyRow row in _keyRows)
		{
			row.Label.text = (row == _capturing) ? Loc.T("Press a key...") : (row.Prefix + row.Entry.Value);
		}
		bool restartNeeded = false;
		foreach (FeatureRow row in _featureRows)
		{
			bool value = row.Entry.Value;
			bool locked = HostSettings.Locked(row.Entry.Definition);
			row.Label.text = row.Entry.Definition.Key + ": " + (value ? Loc.T("ON") : Loc.T("OFF")) + (locked ? " (" + Loc.T("host") + ")" : string.Empty);
			row.Label.color = value ? On : Off;
			row.Button.interactable = !locked;
			if (Plugin.LoadedFeatures.TryGetValue(row.Entry.Definition.Key, out bool loaded) && loaded != value)
			{
				restartNeeded = true;
			}
		}
		if (restartNeeded)
		{
			_feedbackText.text = Loc.T("Restart the game to apply the feature changes.");
		}
	}

	// ---- actions

#if !ESSENTIALS
	private void StepAutosave(int direction)
	{
		int current = Array.IndexOf(AutoSave.Choices, AutoSave.Minutes.Value);
		if (current < 0)
		{
			// A custom value from the config file: continue from the nearest choice.
			current = 0;
			while (current < AutoSave.Choices.Length - 1 && AutoSave.Choices[current] < AutoSave.Minutes.Value)
			{
				current++;
			}
			if (direction > 0 && AutoSave.Choices[current] > AutoSave.Minutes.Value)
			{
				current--;
			}
		}
		int next = Mathf.Clamp(current + direction, 0, AutoSave.Choices.Length - 1);
		AutoSave.Minutes.Value = AutoSave.Choices[next];
		Refresh();
	}

	private void StepEnergy(int direction)
	{
		float value = Mathf.Round(Plugin.EnergyMultiplier.Value / EnergyStep) * EnergyStep + direction * EnergyStep;
		Plugin.EnergyMultiplier.Value = Mathf.Clamp(value, EnergyMin, EnergyMax);
		Refresh();
	}
#endif

	private void StartCapture(KeyRow row)
	{
		_capturing = row;
		_captureFrame = Time.frameCount;
		Refresh();
	}

	private void UpdateCapture()
	{
		if (Time.frameCount == _captureFrame)
		{
			return;
		}
		if (UnityEngine.Input.GetKeyDown(KeyCode.Escape))
		{
			_capturing = null;
			Refresh();
			return;
		}
		if (!UnityEngine.Input.anyKeyDown)
		{
			return;
		}
		foreach (KeyCode key in Enum.GetValues(typeof(KeyCode)))
		{
			if (key >= KeyCode.Mouse0 && key <= KeyCode.Mouse6)
			{
				continue;
			}
			if (UnityEngine.Input.GetKeyDown(key))
			{
				_capturing.Entry.Value = key;
				_capturing = null;
				Refresh();
				return;
			}
		}
	}

	private void ToggleFeature(FeatureRow row)
	{
		row.Entry.Value = !row.Entry.Value;
		_feedbackText.text = string.Empty;
		Refresh();
	}

	// ---- window

	private void BuildWindow()
	{
		GameObject canvasGo = CreateCanvas("ModSettingsCanvas", transform, 910);
		_window = CreateWindow(canvasGo.transform, 500f);
		Draggable(_window);
		RectTransform windowRect = _window.GetComponent<RectTransform>();
		windowRect.anchorMin = new Vector2(0.5f, 0.5f);
		windowRect.anchorMax = new Vector2(0.5f, 0.5f);
		windowRect.pivot = new Vector2(0.5f, 0.5f);
		windowRect.anchoredPosition = Vector2.zero;

		Transform header = CreateRow(_window.transform, 30f);
		Text title = CreateText(header, Plugin.Name.ToUpper() + " " + Plugin.Version, 18, Yellow, TextAnchor.MiddleLeft);
		title.fontStyle = FontStyle.Bold;
		Flexible(title.gameObject);
		CreateButton(header, "X", 28f, () => SetVisible(false));

		// Every value of the config file, not only the ones below.
		Transform allRow = CreateRow(_window.transform, 28f);
		Button all = CreateButton(allRow, Loc.T("All settings (every value in the config file)..."), 0f, () =>
		{
			SetVisible(false);
			AllSettingsPanel.Toggle();
		});
		Flexible(all.gameObject);

		// A client of a multiplayer game: whose settings these are.
		Text hostNote = CreateText(_window.transform, "You are in another player's game: the game's settings and features are " + HostSettings.Note + " and cannot be changed here. Your own values are kept for your own games; graphics, sounds, keys and windows stay yours.", 12, Yellow, TextAnchor.UpperLeft);
		hostNote.horizontalOverflow = HorizontalWrapMode.Wrap;
		_refreshers.Add(() => hostNote.gameObject.SetActive(HostSettings.Active));

		// The window has more settings than fit on a screen: the body scrolls, the title stays put.
		_body = CreateScrollList(_window.transform, out LayoutElement bodySize);
		bodySize.minHeight = 720f;
		bodySize.preferredHeight = 720f;
		bodySize.flexibleHeight = 0f;

		AddUpdateRows();

#if !ESSENTIALS
		if (AutoSave.Minutes != null)
		{
			AddSection(Loc.T("SAVING"));
			_autosaveText = AddStepperRow(Loc.T("Autosave every"), StepAutosave);
		}

		AddSection(Loc.T("ECONOMY"));
		_energyText = AddStepperRow(Loc.T("Energy per brewed firefly"), StepEnergy, Plugin.EnergyMultiplier);
#endif

		if (HeuristicPatch.Weight != null)
		{
			AddSection(Loc.T("PATHFINDING"));
			AddIntStepper(Loc.T("Route search (12 shortest, 45 game)"), HeuristicPatch.Weight, 1, 12, 45);
			if (ImproveSearchLimit.Limit != null)
			{
				AddIntStepper(Loc.T("Route straightening nodes (game 100)"), ImproveSearchLimit.Limit, 100, 100, 5000);
			}
			if (HeuristicPatch.EnemyWeight != null)
			{
				AddIntStepper(Loc.T("Enemy route search (12 shortest, 45 game)"), HeuristicPatch.EnemyWeight, 1, 12, 45);
				AddIntStepper(Loc.T("Enemy search steps per update (game 20)"), HeuristicPatch.EnemyBudget, 10, 20, 200);
			}
		}

#if !ESSENTIALS
		if (TaskCrewSize.Setting != null)
		{
			AddSection(Loc.T("TASKS"));
			AddIntStepper(Loc.T("Max bricktrons per task (game 8; multiplayer: the host's)"), TaskCrewSize.Setting, 1, 1, TaskCrewSize.Most);
		}

		if (AutoCleanup.Radius != null)
		{
			AddSection(Loc.T("AUTO CLEANUP"));
			AddIntStepper(Loc.T("Pick up loose items within (blocks)"), AutoCleanup.Radius, 5, BaseRanges.Min, BaseRanges.Max);
		}

		if (Economy.WorkshopFetchRange.Default != null)
		{
			AddSection(Loc.T("WORKSHOPS"));
			AddIntStepper(Loc.T("Fetch ingredients within (blocks, 0 no limit)"), Economy.WorkshopFetchRange.Default, 5, 0, 1000);
		}

		if (AutoRepair.Radius != null)
		{
			AddSection(Loc.T("AUTO REPAIR"));
			AddIntStepper(Loc.T("Repair damaged blocks within (blocks)"), AutoRepair.Radius, 5, BaseRanges.Min, BaseRanges.Max);
		}

		if (TreeStumps.WorkMultiplier != null)
		{
			AddSection(Loc.T("TREE STUMPS"));
			AddFloatStepper(Loc.T("Work to remove, compared to a tree"), TreeStumps.WorkMultiplier, 0.5f, 0.5f, 10f, "x0.0");
			AddIntStepper(Loc.T("Logs from a stump (a tree gives 3)"), TreeStumps.Logs, 1, 0, 3);
		}

		if (Retreat.HealthThreshold != null)
		{
			AddSection(Loc.T("RETREAT (MELEE)"));
			AddFloatStepper(Loc.T("Retreat below health"), Retreat.HealthThreshold, 0.05f, 0.05f, 0.9f, "0%");
			AddFloatStepper(Loc.T("Fight again at health"), Retreat.ResumeThreshold, 0.05f, 0.1f, 1f, "0%");
		}

		if (WorkerFear.Distance != null)
		{
			AddSection("FEAR (UNARMED WORKERS)");
			AddChoiceRow("Afraid when an enemy is", WorkerFear.Trigger);
			AddIntStepper("Near means within (blocks)", WorkerFear.Distance, 1, 3, 40);
			AddChoiceRow("Run to", WorkerFear.Shelter);
			AddChoiceRow("With no way to safety", WorkerFear.Fallback);
			AddFloatStepper("Back to work after calm (seconds)", WorkerFear.CalmSeconds, 1f, 1f, 120f, "0");
		}

		if (MarketPrices.Fee != null)
		{
			AddSection(Loc.T("MARKET"));
			AddFloatStepper(Loc.T("Fee per trade"), MarketPrices.Fee, 0.05f, 0.05f, 0.9f, "0%");
			AddFloatStepper(Loc.T("Extra price halves every (minutes)"), MarketPrices.RecoveryMinutes, 1f, 1f, 60f, "0");
		}

#if !ESSENTIALS
		if (Weather.Rain.SoundEntry != null)
		{
			AddSection(Loc.T("RAIN"));
			AddToggleRow(Loc.T("Rain sound"), Weather.Rain.SoundEntry);
			AddFloatStepper(Loc.T("Game days between rains (0: none)"), Weather.Rain.DaysBetweenEntry, 1f, 0f, 30f, "0");
			Transform rainRow = CreateRow(_body, 26f);
			Flexible(CreateRect("Spacer", rainRow).gameObject);
			Button stop = CreateButton(rainRow, Loc.T("Stop the rain now (host)"), 230f, () =>
			{
				Weather.Rain.Begin(Weather.WeatherKind.None, 0f);
				Refresh();
			});
			_refreshers.Add(() => stop.interactable = UnityEngine.Networking.NetworkServer.active);
		}
#endif

		if (GiantBricktron.Speed != null)
		{
			AddSection(Loc.T("GIANT BRICKTRON"));
			AddFloatStepper(Loc.T("Speed of everything it does"), GiantBricktron.Speed, 0.5f, 1f, 5f, "x0.0");
			AddFloatStepper(Loc.T("Health"), GiantBricktron.Health, 0.5f, 1f, 5f, "x0.0");
			AddFloatStepper(Loc.T("Size"), GiantBricktron.Size, 0.05f, 1f, 1.6f, "x0.00");
			if (GiantBricktron.UsesDarkCrystals)
			{
				AddIntStepper(Loc.T("Cost (dark crystals)"), GiantBricktron.DarkCrystalCost, 5, 0, 500);
			}
			else
			{
				AddFloatStepper(Loc.T("Cost (energy of new bricktrons)"), GiantBricktron.CostMultiplier, 0.25f, 0f, 5f, "x0.00");
			}
			AddIntStepper(Loc.T("Bricktrons per giant bricktron"), GiantBricktron.BricktronsPerGiant, 1, 1, 30);
		}

		if (SpeedKeys.Speed2 != null)
		{
			AddSection(Loc.T("GAME SPEED (SINGLE PLAYER)"));
			AddFloatStepper(Loc.T("Speed of the second speed key"), SpeedKeys.Speed2, 0.5f, 1f, 10f, "0.0x");
			AddFloatStepper(Loc.T("Speed of the third speed key"), SpeedKeys.Speed3, 0.5f, 1f, 10f, "0.0x");
		}
#endif

		bool lanternRows = false;
#if UNITY6
		lanternRows = Performance.WardEffects.LanternsAlwaysLit != null;
#endif
		if (RendererChoice.Available || lanternRows)
		{
			// The rows shown only while WardEffects runs (the header too when nothing else is in the section).
			int firstWardRow = _body.childCount;
			AddSection(Loc.T("GRAPHICS"));
			if (RendererChoice.Available)
			{
				AddRendererRows();
				firstWardRow = _body.childCount;
			}
#if UNITY6
			// The ward light limits of WardEffects (#212): lanterns light the base at night. They only matter while
			// WardEffects runs (FrameSavers on and [Performance] WardEffects on), which can change while the game runs.
			if (lanternRows)
			{
				AddToggleRow(Loc.T("Lanterns always lit at night (not limited by distance or count)"), Performance.WardEffects.LanternsAlwaysLit);
				AddIntStepper(Loc.T("Ward lights shown at once, nearest first (0: all)"), Performance.WardEffects.MaxLights, 1, 0, 200);
				List<GameObject> wardRows = new List<GameObject>();
				for (int i = firstWardRow; i < _body.childCount; i++)
				{
					wardRows.Add(_body.GetChild(i).gameObject);
				}
				_refreshers.Add(() =>
				{
					bool active = Plugin.IsEnabled(Features.FrameSavers) && Performance.WardEffects.Enabled.Value;
					foreach (GameObject wardRow in wardRows)
					{
						wardRow.SetActive(active);
					}
				});
			}
#endif
		}

		if (WardAnimations.NoDefenseAnimation != null)
		{
			AddSection(Loc.T("WARDS (YOUR VIEW ONLY, APPLY AT ONCE)"));
			AddToggleRow(Loc.T("No sentinel defense animation (spin-up, glow, recoil)"), WardAnimations.NoDefenseAnimation);
			AddToggleRow(Loc.T("Fewer healing ward particles (a quarter)"), WardAnimations.FewerHealParticles);
			AddToggleRow(Loc.T("Ward and pylon lines do not sway"), WardAnimations.StillLinks);
		}

#if !ESSENTIALS
		if (BuildShortage.Icons != null)
		{
			AddSection(Loc.T("MISSING MATERIAL ICONS"));
			AddChoiceRow(Loc.T("Icons over blueprints (Alt)"), BuildShortage.Icons);
		}
#endif

		if (RouteOverlay.Shown != null)
		{
			AddSection(Loc.T("ROUTES"));
			AddToggleRow(Loc.T("Routes of the selected bricktrons (blue walk, amber climb, red stuck)"), RouteOverlay.Shown);
		}

		AddSection(Loc.T("DEBUG"));
		AddToggleRow(Loc.T("Debug mode (F7, F8 and F11 windows)"), DebugMode.Entry);

		AddSection(Loc.T("KEYS"));
		AddKeyRow(Loc.T("Move a building (hold + click)"), "Building", "MoveStructureKey", string.Empty);
		AddKeyRow(Loc.T("Demolish a building (hold + click)"), "Building", "DemolishKey", string.Empty);
		AddKeyRow(Loc.T("Copy an area"), "Building", "CopyKey", "Ctrl+");
		AddKeyRow(Loc.T("Paste the copy"), "Building", "PasteKey", "Ctrl+");
		AddKeyRow(Loc.T("Normal game speed"), "GameSpeed", "NormalSpeedKey", string.Empty);
		AddKeyRow(Loc.T("Second game speed"), "GameSpeed", "Speed2Key", string.Empty);
		AddKeyRow(Loc.T("Third game speed"), "GameSpeed", "Speed3Key", string.Empty);
		AddKeyRow(Loc.T("Show or hide the routes of the selected bricktrons"), "RouteOverlay", "Key", string.Empty);

		AddSection(Loc.T("FEATURES (APPLY AT ONCE; GAME MENUS AT THEIR NEXT LOAD)"));
		List<ConfigEntry<bool>> switches = new List<ConfigEntry<bool>>(Plugin.FeatureSwitches);
		switches.Sort((ConfigEntry<bool> a, ConfigEntry<bool> b) => string.CompareOrdinal(a.Definition.Key, b.Definition.Key));
		Transform row = null;
		for (int i = 0; i < switches.Count; i++)
		{
			if (i % 2 == 0)
			{
				row = CreateRow(_body, 28f);
			}
			FeatureRow featureRow = new FeatureRow { Entry = switches[i] };
			Button button = CreateButton(row, string.Empty, 0f, () => ToggleFeature(featureRow));
			featureRow.Button = button;
			Flexible(button.gameObject);
			featureRow.Label = button.GetComponentInChildren<Text>();
			featureRow.Label.fontSize = 12;
			_featureRows.Add(featureRow);
		}
		if (switches.Count % 2 == 1)
		{
			Flexible(CreateRect("Spacer", row).gameObject);
		}

		_feedbackText = AddNote(string.Empty);
		_feedbackText.color = Yellow;
		AddNote(Loc.T("Saved to BepInEx/config/com.tricky12321.castlestoryplus.cfg."));
	}

	private void AddSection(string text)
	{
		Transform row = CreateRow(_body, 26f);
		Text label = CreateText(row, text, 12, Grey, TextAnchor.LowerLeft);
		Flexible(label.gameObject);
	}

	private Text AddNote(string text)
	{
		Text note = CreateText(_body, text, 12, Grey, TextAnchor.UpperLeft);
		note.horizontalOverflow = HorizontalWrapMode.Wrap;
		return note;
	}

	private Text AddStepperRow(string name, Action<int> step, ConfigEntryBase entry = null)
	{
		Transform row = CreateRow(_body, 26f);
		Text label = CreateText(row, name, 14, TextColor, TextAnchor.MiddleLeft);
		Flexible(label.gameObject);
		CreateButton(row, "-", 26f, () => step(-1));
		Text value = CreateText(row, string.Empty, 15, Yellow, TextAnchor.MiddleRight);
		Fixed(value.gameObject, 70f, 26f);
		CreateButton(row, "+", 26f, () => step(1));
		HostRow(entry, label, row);
		return value;
	}

	// A row of a setting that is the host's on a client (HostSettings): its name says so and its buttons are off.
	private void HostRow(ConfigEntryBase entry, Text label, Transform row)
	{
		if (entry == null)
		{
			return;
		}
		string name = label.text;
		Button[] buttons = row.GetComponentsInChildren<Button>(true);
		_refreshers.Add(() =>
		{
			bool locked = HostSettings.Locked(entry.Definition);
			label.text = locked ? name + " (" + HostSettings.Note + ")" : name;
			label.color = locked ? Grey : TextColor;
			foreach (Button button in buttons)
			{
				button.interactable = !locked;
			}
		});
	}

	// UPDATES: the installed and newest version, a check for a new release, the update itself (the game is saved, closed,
	// updated and started again) and the title screen's notice switched back on for a release it was hidden for.
	private void AddUpdateRows()
	{
		AddSection(Loc.T("UPDATES"));
		Transform row = CreateRow(_body, 26f);
		Text status = CreateText(row, string.Empty, 14, TextColor, TextAnchor.MiddleLeft);
		Flexible(status.gameObject);
		Button check = CreateButton(row, Loc.T("Check now"), 110f, () =>
		{
			Updates.UpdateCheck.CheckNow();
			Refresh();
		});
		Transform actions = CreateRow(_body, 26f);
		Flexible(CreateRect("Spacer", actions).gameObject);
		Button notice = CreateButton(actions, Loc.T("Show the update notice again"), 230f, () =>
		{
			Updates.UpdateCheck.Skipped = string.Empty;
			Refresh();
		});
		Button install = CreateButton(actions, string.Empty, 190f, () =>
		{
			SetVisible(false);
			Updates.UpdateCheck.Install();
		});
		Text installLabel = install.GetComponentInChildren<Text>();
		_refreshers.Add(() =>
		{
			string latest = Updates.UpdateCheck.Latest;
			status.text = Loc.F("Installed v{0}: ", Plugin.Version) + Updates.UpdateCheck.Status;
			check.interactable = !Updates.UpdateCheck.Busy;
			install.gameObject.SetActive(latest != null);
			installLabel.text = Loc.F("Update to {0}", latest);
			install.interactable = !Updates.UpdateCheck.Busy;
			notice.gameObject.SetActive(!string.IsNullOrEmpty(Updates.UpdateCheck.Skipped));
		});
	}

	// An ON/OFF button that applies at once (unlike the feature switches).
	private void AddToggleRow(string name, ConfigEntry<bool> entry)
	{
		Transform row = CreateRow(_body, 26f);
		Text label = CreateText(row, name, 14, TextColor, TextAnchor.MiddleLeft);
		Flexible(label.gameObject);
		Button button = CreateButton(row, string.Empty, 70f, () =>
		{
			entry.Value = !entry.Value;
			Refresh();
		});
		Text value = button.GetComponentInChildren<Text>();
		_refreshers.Add(() =>
		{
			value.text = entry.Value ? Loc.T("ON") : Loc.T("OFF");
			value.color = entry.Value ? On : Off;
		});
		HostRow(entry, label, row);
	}

	// The graphics API to start with (Default, OpenGL, Vulkan), and a button that saves and starts the game again with it
	// while it differs from the running one.
	private void AddRendererRows()
	{
		Transform row = CreateRow(_body, 26f);
		Text label = CreateText(row, string.Empty, 14, TextColor, TextAnchor.MiddleLeft);
		Flexible(label.gameObject);
		Button button = CreateButton(row, string.Empty, 90f, () =>
		{
			RendererChoice.Cycle();
			Refresh();
		});
		Text value = button.GetComponentInChildren<Text>();
		Transform restartRow = CreateRow(_body, 26f);
		Flexible(CreateRect("Spacer", restartRow).gameObject);
		Button restart = CreateButton(restartRow, Loc.T("Save and restart now"), 190f, () =>
		{
			if (!RendererChoice.Restart(true))
			{
				_feedbackText.text = Loc.T("Could not restart (see the log); the choice applies at the next start.");
			}
		});
		_refreshers.Add(() =>
		{
			label.text = Loc.F("Renderer (now {0})", RendererChoice.Current);
			value.text = RendererChoice.Entry.Value;
			value.color = Yellow;
			restart.gameObject.SetActive(RendererChoice.NeedsRestart);
		});
	}

	private void AddFloatStepper(string name, ConfigEntry<float> entry, float step, float min, float max, string format)
	{
		Text value = AddStepperRow(name, (int direction) =>
		{
			entry.Value = Mathf.Clamp(Mathf.Round(entry.Value / step) * step + direction * step, min, max);
			Refresh();
		}, entry);
		_refreshers.Add(() => value.text = entry.Value.ToString(format));
	}

	private void AddIntStepper(string name, ConfigEntry<int> entry, int step, int min, int max)
	{
		Text value = AddStepperRow(name, (int direction) =>
		{
			entry.Value = Mathf.Clamp(entry.Value + direction * step, min, max);
			Refresh();
		}, entry);
		_refreshers.Add(() => value.text = entry.Value.ToString());
	}

	// A button that steps through the choices of an enum setting.
	private void AddChoiceRow<T>(string name, ConfigEntry<T> entry) where T : struct
	{
		Transform row = CreateRow(_body, 26f);
		Text label = CreateText(row, name, 14, TextColor, TextAnchor.MiddleLeft);
		Flexible(label.gameObject);
		T[] choices = (T[])Enum.GetValues(typeof(T));
		Button button = CreateButton(row, string.Empty, 90f, () =>
		{
			int index = Array.IndexOf(choices, entry.Value);
			entry.Value = choices[(index + 1) % choices.Length];
			Refresh();
		});
		Text value = button.GetComponentInChildren<Text>();
		_refreshers.Add(() =>
		{
			value.text = entry.Value.ToString().ToUpperInvariant();
			value.color = On;
		});
		HostRow(entry, label, row);
	}

	// Only shown when the feature that owns the key is on (its entry is bound at startup).
	private void AddKeyRow(string name, string section, string key, string prefix)
	{
		if (!Plugin.Cfg.TryGetEntry(new ConfigDefinition(section, key), out ConfigEntry<KeyCode> entry))
		{
			return;
		}
		Transform row = CreateRow(_body, 26f);
		Text label = CreateText(row, name, 14, TextColor, TextAnchor.MiddleLeft);
		Flexible(label.gameObject);
		KeyRow keyRow = new KeyRow { Entry = entry, Prefix = prefix };
		Button button = CreateButton(row, string.Empty, 130f, () => StartCapture(keyRow));
		keyRow.Label = button.GetComponentInChildren<Text>();
		_keyRows.Add(keyRow);
	}
}
