using System;
using System.Collections.Generic;

namespace CastleStoryPlus.Experience;

// What the "My people" window sorts its rows by.
internal enum PeopleSort
{
	Level,
	Profession,
	Name,
	Age
}

// One bricktron as the "My people" window lists it: what the rows are sorted and counted by.
internal sealed class Person
{
	// Tells two units of the same name and numbers apart, so their rows do not swap from one reading to the next.
	public int Id;

	public string Name = string.Empty;

	// Work and combat XP together (the general level comes from it).
	public int Xp;

	// Mastery points per profession slot; null for a unit that has none.
	public int[] Points;

	// Seconds lived.
	public int Age;

	// What it works at now (a task's or workshop's name).
	public string Task = string.Empty;

	// The unit itself, for the window.
	public object Unit;
}

// Pure rules of the "My people" window: the order of the rows, the line of who does what, and the texts of a row.
// Tier settings come in as arguments (ProgressionRules).
internal static class PeopleRules
{
	// ---- order

	// The best first: the most XP, the most points in the profession, the longest lived; names from A. Equal ones go
	// by name, then by id.
	public static int Compare(Person a, Person b, PeopleSort sort, int profession)
	{
		int result = 0;
		switch (sort)
		{
			case PeopleSort.Level:
				result = b.Xp.CompareTo(a.Xp);
				break;
			case PeopleSort.Profession:
				result = PointsOf(b, profession).CompareTo(PointsOf(a, profession));
				if (result == 0)
				{
					result = b.Xp.CompareTo(a.Xp);
				}
				break;
			case PeopleSort.Age:
				result = b.Age.CompareTo(a.Age);
				break;
		}
		if (result == 0)
		{
			result = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
		}
		return (result != 0) ? result : a.Id.CompareTo(b.Id);
	}

	public static void Sort(List<Person> people, PeopleSort sort, int profession)
	{
		people.Sort((Person a, Person b) => Compare(a, b, sort, profession));
	}

	public static int PointsOf(Person person, int profession)
	{
		return (person.Points != null && profession >= 0 && profession < person.Points.Length) ? person.Points[profession] : 0;
	}

	// ---- who does what

	// "6 Quarry, 1 Tunnel, 1 Idle": how many work at each task, the most first (equal counts by name).
	public static string Summary(IList<Person> people)
	{
		Dictionary<string, int> counts = new Dictionary<string, int>();
		foreach (Person person in people)
		{
			string task = person.Task ?? string.Empty;
			counts.TryGetValue(task, out int count);
			counts[task] = count + 1;
		}
		List<KeyValuePair<string, int>> order = new List<KeyValuePair<string, int>>(counts);
		order.Sort((KeyValuePair<string, int> a, KeyValuePair<string, int> b) =>
		{
			int result = b.Value.CompareTo(a.Value);
			return (result != 0) ? result : string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase);
		});
		string text = string.Empty;
		foreach (KeyValuePair<string, int> entry in order)
		{
			text += ((text.Length > 0) ? ", " : string.Empty) + entry.Value + " " + entry.Key;
		}
		return text;
	}

	// ---- a row's texts

	// "42s", "12m", "1h 05m", "2d 3h".
	public static string AgeText(int seconds)
	{
		seconds = Math.Max(0, seconds);
		if (seconds < 60)
		{
			return seconds + "s";
		}
		int minutes = seconds / 60;
		if (minutes < 60)
		{
			return minutes + "m";
		}
		int hours = minutes / 60;
		if (hours < 24)
		{
			return hours + "h " + (minutes % 60).ToString("00") + "m";
		}
		return (hours / 24) + "d " + (hours % 24) + "h";
	}

	public static string LevelText(int xp)
	{
		return "Lv " + ProgressionRules.LevelFor(xp);
	}

	// "85%"; nothing for a unit whose health is not known.
	public static string HealthText(float current, float max)
	{
		if (max <= 0f)
		{
			return string.Empty;
		}
		return (int)Math.Round(100.0 * Math.Max(0f, Math.Min(current, max)) / max) + "%";
	}

	// The slots with points, the most first (equal ones in slot order); the answer is how many of `into` are filled.
	public static int Best(int[] points, int[] into)
	{
		int found = 0;
		while (points != null && found < into.Length)
		{
			int best = -1;
			for (int slot = 0; slot < points.Length && slot < ProgressionRules.SlotCount; slot++)
			{
				if (points[slot] > 0 && (best < 0 || points[slot] > points[best]) && Array.IndexOf(into, slot, 0, found) < 0)
				{
					best = slot;
				}
			}
			if (best < 0)
			{
				break;
			}
			into[found++] = best;
		}
		return found;
	}

	// "Master Mining 400/975": the tier, the profession, its points and the points of the next tier (none at the top).
	public static string MasteryText(int slot, int points, int baseXp, float ratio)
	{
		int tier = ProgressionRules.TierFor(points, baseXp, ratio);
		return ProgressionRules.TierName(tier) + " " + ProgressionRules.NameOf(slot) + " " + PointsText(points, tier, baseXp, ratio);
	}

	// The best `most` professions of a unit, "Novice" for one with no points at all.
	public static string BestText(int[] points, int most, int baseXp, float ratio)
	{
		int[] best = new int[Math.Max(1, most)];
		int found = Best(points, best);
		if (found == 0)
		{
			return ProgressionRules.TierName(0);
		}
		string text = string.Empty;
		for (int i = 0; i < found; i++)
		{
			text += ((i > 0) ? ", " : string.Empty) + MasteryText(best[i], points[best[i]], baseXp, ratio);
		}
		return text;
	}

	// Every profession on a line of its own ("Mining: Master 400/975"), the talent marked; for a row's tooltip.
	public static string AllText(int[] points, int talent, int baseXp, float ratio)
	{
		string text = string.Empty;
		for (int slot = 0; slot < ProgressionRules.SlotCount; slot++)
		{
			int value = (points != null && slot < points.Length) ? points[slot] : 0;
			int tier = ProgressionRules.TierFor(value, baseXp, ratio);
			text += ((slot > 0) ? "\n" : string.Empty) + ProgressionRules.NameOf(slot) + ": " + ProgressionRules.TierName(tier) + " " + PointsText(value, tier, baseXp, ratio) + ((slot == talent) ? " (talent)" : string.Empty);
		}
		return text;
	}

	private static string PointsText(int points, int tier, int baseXp, float ratio)
	{
		return (tier >= ProgressionRules.MaxTier) ? points.ToString() : points + "/" + ProgressionRules.PointsForTier(tier + 1, baseXp, ratio);
	}
}
