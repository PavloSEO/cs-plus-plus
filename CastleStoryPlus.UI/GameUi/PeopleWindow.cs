using System.Collections.Generic;
using Brix.Game;
using Brix.Game.AI;
using Brix.Game.AI.Damage;
using Brix.Game.Bricktron;
using Brix.Game.Components;
using Brix.Game.Network;
using CastleStoryPlus.Core;
using CastleStoryPlus.Experience;
using CastleStoryPlus.LuaUi;
using CastleStoryPlus.UI;
using CastleStoryPlus.Workers;
using UnityEngine;
using UnityEngine.UI;

namespace CastleStoryPlus.GameUi;

// The "My people" window (PeoplePanel): every bricktron of the local player's team on a row of its own, with its
// occupation, general level, best professions, talent, task, time lived and health, under a line that counts who
// works at what. Sorted by level, name, time lived, or by one profession's mastery (the buttons under the title). A
// click on a row selects the bricktron and moves the camera to it; the row's tooltip lists all its professions. Read
// four times a second while shown, nothing while closed; the rows are made once and filled again. Placed in the
// middle of the screen and dragged like the station windows. All it shows is synced, so a client sees its own team
// as the host does.
internal class CsPeopleWindow : MonoBehaviour
{
	private sealed class Row
	{
		public GameObject Root;

		public Labor Labor;

		public Text Name;

		public Text Job;

		public Text Level;

		public LuiProgressBar Bar;

		public Text Mastery;

		public Text Talent;

		public Text Task;

		public Text Age;

		public Text Health;

		public LuiHoverTip Tip;
	}

	private sealed class SortButton
	{
		public Button Button;

		public PeopleSort Sort;

		public int Profession;
	}

	private const float Width = 980f;

	private const float RowHeight = 24f;

	private const float ReadSeconds = 0.25f;

	// The list scrolls past this many rows, or sooner on a small screen (what is round the list takes Chrome).
	private const int MostRows = 16;

	private const float Chrome = 320f;

	private const float NameWidth = 124f;

	private const float JobWidth = 66f;

	private const float LevelWidth = 40f;

	private const float BarWidth = 52f;

	private const float TalentWidth = 88f;

	private const float TaskWidth = 116f;

	private const float AgeWidth = 64f;

	private const float HealthWidth = 44f;

	private const int FontSize = 13;

	private readonly List<Row> _rows = new List<Row>();

	private readonly List<SortButton> _sorts = new List<SortButton>();

	private readonly List<Labor> _units = new List<Labor>();

	private readonly List<Person> _people = new List<Person>();

	private RectTransform _rect;

	private RectTransform _body;

	private Image _background;

	private CsWindowDrag _drag;

	private Text _title;

	private Text _summary;

	private Text _masteryCaption;

	private Transform _list;

	private LayoutElement _listSize;

	private PeopleSort _sort = PeopleSort.Level;

	private int _profession = -1;

	private float _readAt;

	private bool _shown;

	// How many rows the window was last laid out for (-1: not since it was shown).
	private int _laidOut = -1;

	public static CsPeopleWindow Create(Transform parent)
	{
		CsPeopleWindow window = new GameObject("CS people", typeof(RectTransform)).AddComponent<CsPeopleWindow>();
		window.Setup(parent);
		return window;
	}

	private void Setup(Transform parent)
	{
		_rect = (RectTransform)transform;
		_rect.SetParent(parent, false);
		_rect.anchorMin = _rect.anchorMax = new Vector2(0f, 0f);
		_rect.pivot = new Vector2(0f, 0f);
		_rect.sizeDelta = new Vector2(Width, 0f);
		_drag = CsWindowDrag.Add(_rect, "CS people");
		_background = gameObject.AddComponent<Image>();
		UiTheme.Round(_background, UiTheme.BgPopup, UiTheme.PanelRadius);
		VerticalLayoutGroup layout = gameObject.AddComponent<VerticalLayoutGroup>();
		layout.padding = new RectOffset(12, 12, 10, 12);
		layout.childControlWidth = true;
		layout.childControlHeight = true;
		layout.childForceExpandWidth = true;
		layout.childForceExpandHeight = false;
		ContentSizeFitter fitter = gameObject.AddComponent<ContentSizeFitter>();
		fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
		_body = LuiWidgets.Vertical(_rect, 6f, 0);
		DestroyImmediate(_body.GetComponent<ContentSizeFitter>());
		_body.GetComponent<VerticalLayoutGroup>().childForceExpandWidth = true;

		Transform header = UiKit.CreateRow(_body, 26f);
		_title = LuiWidgets.Label(header, Loc.T("My people"), LuiStyle.TitleFontSize, LuiStyle.CastleYellow, TextAnchor.MiddleLeft, LuiStyle.Title);
		UiKit.Flexible(_title.gameObject);
		Look(UiKit.CreateButton(header, "X", 26f, PeoplePanel.Close));
		_summary = LuiWidgets.Label(_body, string.Empty, FontSize, UiTheme.TextMuted, TextAnchor.UpperLeft, LuiStyle.Regular);

		Transform order = UiKit.CreateRow(_body, RowHeight);
		Caption(order, Loc.T("Sort by"), 56f);
		AddSort(order, Loc.T("Level"), PeopleSort.Level, -1, 70f);
		AddSort(order, Loc.T("Name"), PeopleSort.Name, -1, 70f);
		AddSort(order, Loc.T("Lived"), PeopleSort.Age, -1, 70f);
		Transform professions = UiKit.CreateRow(_body, RowHeight);
		Caption(professions, Loc.T("Best at"), 56f);
		for (int slot = 0; slot < ProgressionRules.SlotCount; slot++)
		{
			AddSort(professions, ProgressionRules.NameOf(slot), PeopleSort.Profession, slot, 0f);
		}

		// The captions stand over the rows' columns: the list's and the row's own padding come first.
		Transform captions = UiKit.CreateRow(_body, 16f);
		captions.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(10, 10, 0, 0);
		Caption(captions, Loc.T("Name"), NameWidth);
		Caption(captions, Loc.T("Occupation"), JobWidth);
		Caption(captions, Loc.T("Level"), LevelWidth + 6f + BarWidth);
		_masteryCaption = Caption(captions, string.Empty, 0f);
		Caption(captions, Loc.T("Talent"), TalentWidth);
		Caption(captions, Loc.T("Task"), TaskWidth);
		Caption(captions, Loc.T("Lived"), AgeWidth);
		Caption(captions, Loc.T("Health"), HealthWidth);
		_list = LuiWidgets.ScrollList(_body, RowHeight, out _listSize);

		_body.gameObject.SetActive(false);
		_background.enabled = false;
	}

	// A small grey caption; width 0: it takes the room that is left.
	private static Text Caption(Transform row, string text, float width)
	{
		Text caption = LuiWidgets.Label(row, text, LuiStyle.SmallFontSize, UiTheme.TextDim, TextAnchor.MiddleLeft, LuiStyle.Regular);
		Size(caption, width);
		return caption;
	}

	// One line of a fixed width (0: what is left); a text too long for it is cut, not run over its neighbour.
	private static void Size(Text text, float width)
	{
		text.horizontalOverflow = HorizontalWrapMode.Wrap;
		text.verticalOverflow = VerticalWrapMode.Truncate;
		if (width > 0f)
		{
			UiKit.Fixed(text.gameObject, width, RowHeight - 4f);
		}
		else
		{
			UiKit.Flexible(text.gameObject);
			text.GetComponent<LayoutElement>().preferredHeight = RowHeight - 4f;
		}
	}

	private void AddSort(Transform row, string label, PeopleSort sort, int profession, float width)
	{
		Button button = UiKit.CreateButton(row, label, width, () =>
		{
			_sort = sort;
			_profession = profession;
			_readAt = 0f;
		});
		Look(button);
		if (width <= 0f)
		{
			UiKit.Flexible(button.gameObject);
		}
		_sorts.Add(new SortButton { Button = button, Sort = sort, Profession = profession });
	}

	private static void Look(Button button)
	{
		Image image = button.GetComponent<Image>();
		image.sprite = UiTheme.Fill(UiTheme.SlotRadius);
		image.type = Image.Type.Sliced;
		ColorBlock colors = button.colors;
		colors.normalColor = UiTheme.BgSlot;
		colors.highlightedColor = new Color(1f, 1f, 1f, 0.16f);
		colors.pressedColor = new Color(1f, 197f / 255f, 10f / 255f, 0.35f);
		button.colors = colors;
	}

	private Row AddRow()
	{
		Row row = new Row();
		Transform root = UiKit.CreateRow(_list, RowHeight);
		row.Root = root.gameObject;
		root.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(6, 6, 0, 0);
		Image image = row.Root.AddComponent<Image>();
		Button button = row.Root.AddComponent<Button>();
		button.targetGraphic = image;
		button.onClick.AddListener(() => PeoplePanel.Focus(row.Labor));
		Look(button);
		row.Tip = LuiHoverTip.Add(row.Root, string.Empty);
		row.Name = Cell(root, NameWidth, LuiStyle.White, LuiStyle.Bold);
		row.Job = Cell(root, JobWidth, UiTheme.TextMuted, LuiStyle.Regular);
		row.Level = Cell(root, LevelWidth, LuiStyle.CastleYellow, LuiStyle.Bold);
		row.Bar = LuiWidgets.ProgressBar(root, BarWidth, 6f);
		row.Mastery = Cell(root, 0f, LuiStyle.White, LuiStyle.Regular);
		row.Talent = Cell(root, TalentWidth, UiTheme.TextMuted, LuiStyle.Regular);
		row.Task = Cell(root, TaskWidth, LuiStyle.White, LuiStyle.Regular);
		row.Age = Cell(root, AgeWidth, UiTheme.TextMuted, LuiStyle.Regular);
		row.Health = Cell(root, HealthWidth, UiTheme.Good, LuiStyle.Regular);
		_rows.Add(row);
		return row;
	}

	private static Text Cell(Transform row, float width, Color color, Font font)
	{
		Text text = LuiWidgets.Label(row, string.Empty, FontSize, color, TextAnchor.MiddleLeft, font);
		Size(text, width);
		return text;
	}

	private void Update()
	{
		bool shown = PeoplePanel.Enabled && PeoplePanel.Shown;
		if (shown != _shown)
		{
			_shown = shown;
			_body.gameObject.SetActive(shown);
			_background.enabled = shown;
			_readAt = 0f;
			_laidOut = -1;
		}
		if (!shown)
		{
			return;
		}
		if (Time.unscaledTime - _readAt > ReadSeconds)
		{
			_readAt = Time.unscaledTime;
			Read();
			// The window's height follows the list: laid out at once, so it is placed by its new size this frame.
			if (_laidOut != _people.Count)
			{
				_laidOut = _people.Count;
				LayoutRebuilder.ForceRebuildLayoutImmediate(_rect);
			}
		}
		RectTransform parent = (RectTransform)_rect.parent;
		_rect.anchoredPosition = _drag.TryPlace(out Vector2 moved) ? moved : new Vector2(Mathf.Max(0f, (parent.rect.width - _rect.rect.width) / 2f), Mathf.Max(0f, (parent.rect.height - _rect.rect.height) / 2f));
	}

	private void Read()
	{
		Faction team = (User.LocalUser != null) ? User.LocalUser.faction : null;
		Live<Labor>.Active(_units);
		_people.Clear();
		foreach (Labor labor in _units)
		{
			if (team == null || labor.faction != team || labor.state == null)
			{
				continue;
			}
			WorkerStats stats = WorkerExperience.StatsOf(labor);
			Nom nom = labor.GetComponent<Nom>();
			_people.Add(new Person
			{
				Id = labor.InstanceId(),
				Name = (nom != null) ? nom.GetNom() : labor.name,
				Xp = (stats != null) ? stats.WorkXp + stats.CombatXp : 0,
				Points = (stats != null) ? stats.Mastery : null,
				Age = (stats != null) ? stats.Age : 0,
				Task = TaskOf(labor),
				Unit = labor
			});
		}
		_units.Clear();
		PeopleRules.Sort(_people, _sort, _profession);

		Set(_title, Loc.F("My people ({0})", _people.Count));
		Set(_summary, PeopleRules.Summary(_people));
		Set(_masteryCaption, (_sort == PeopleSort.Profession) ? ProgressionRules.NameOf(_profession) : Loc.T("Best professions"));
		foreach (SortButton sort in _sorts)
		{
			bool chosen = sort.Sort == _sort && sort.Profession == _profession;
			Text label = sort.Button.GetComponentInChildren<Text>();
			label.color = chosen ? LuiStyle.CastleYellow : UiTheme.TextMuted;
			ColorBlock colors = sort.Button.colors;
			colors.normalColor = chosen ? new Color(1f, 197f / 255f, 10f / 255f, 0.22f) : UiTheme.BgSlot;
			sort.Button.colors = colors;
		}

		// Without the progression there are no tiers to name (its settings are not there either).
		bool progression = Plugin.IsEnabled(Features.Experience);
		int baseXp = progression ? ProgressionSettings.TierBaseXp.Value : 0;
		float growth = progression ? ProgressionSettings.TierGrowth.Value : 0f;
		for (int i = 0; i < _people.Count || i < _rows.Count; i++)
		{
			Row row = (i < _rows.Count) ? _rows[i] : AddRow();
			bool used = i < _people.Count;
			if (row.Root.activeSelf != used)
			{
				row.Root.SetActive(used);
			}
			if (!used)
			{
				row.Labor = null;
				continue;
			}
			Fill(row, _people[i], progression, baseXp, growth);
		}
		RectTransform parent = (RectTransform)_rect.parent;
		int visible = Mathf.Clamp(Mathf.FloorToInt((parent.rect.height - Chrome) / (RowHeight + 2f)), 3, MostRows);
		float height = Mathf.Max(1, Mathf.Min(_people.Count, visible)) * (RowHeight + 2f) + 2f;
		_listSize.minHeight = height;
		_listSize.preferredHeight = height;
	}

	private void Fill(Row row, Person person, bool progression, int baseXp, float growth)
	{
		Labor labor = (Labor)person.Unit;
		row.Labor = labor;
		WorkerStats stats = WorkerExperience.StatsOf(labor);
		int talent = (stats != null) ? stats.Talent - 1 : -1;
		Set(row.Name, person.Name);
		Set(row.Job, (labor.Occupation != null) ? labor.Occupation.CurrentOccupation.ToString() : string.Empty);
		Set(row.Level, PeopleRules.LevelText(person.Xp));
		row.Bar.Set(ProgressionRules.LevelProgress(person.Xp), null);
		if (!progression)
		{
			Set(row.Mastery, "-");
			row.Tip.Text = string.Empty;
		}
		else
		{
			Set(row.Mastery, (_sort == PeopleSort.Profession) ? PeopleRules.MasteryText(_profession, PeopleRules.PointsOf(person, _profession), baseXp, growth) : PeopleRules.BestText(person.Points, 2, baseXp, growth));
			row.Tip.Text = PeopleRules.AllText(person.Points, talent, baseXp, growth);
		}
		Set(row.Talent, (talent >= 0) ? ProgressionRules.NameOf(talent) : "-");
		Set(row.Task, person.Task);
		Set(row.Age, PeopleRules.AgeText(person.Age));
		DamageReceiver health = labor.GetComponent<BricktronDamageReceiver>();
		Set(row.Health, (health != null) ? PeopleRules.HealthText(health.CurrentHP, health.MaxHP) : string.Empty);
		row.Health.color = (health != null && health.CurrentHP < health.MaxHP * 0.5f) ? LuiStyle.CastleRed : UiTheme.Good;
	}

	// What the unit works at, in the game's own words: the workshop it mans, else its task (the idle one too); a
	// soldier with no task is with the army, as the task list has it.
	private static string TaskOf(Labor labor)
	{
		CraftingStation station = labor.Operable as CraftingStation;
		if (station != null)
		{
			return GameTaskList.WorkshopName(station);
		}
		Project project = labor.Project;
		if (project == null)
		{
			return Loc.T("No task");
		}
		Occupation occupation = labor.Occupation;
		if (project is IdleProject && occupation != null && occupation.CurrentOccupation != Occupation.Type.Builder)
		{
			return GameUiState.Text((occupation.CurrentOccupation == Occupation.Type.Archer) ? "##gamemenu_taskbar_rangedunits" : "##gamemenu_taskbar_meleeunits");
		}
		string name = GameMenuTexts.TaskName(project);
		return string.IsNullOrEmpty(name) ? project.GetType().Name : name;
	}

	// Set only when it changed: a text that is set is laid out and drawn again.
	private static void Set(Text text, string value)
	{
		value = value ?? string.Empty;
		if (text.text != value)
		{
			text.text = value;
		}
	}
}
