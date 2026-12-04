using System.Collections.Generic;
using CastleStoryPlus.Experience;
using NUnit.Framework;

namespace CastleStoryPlus.UnitTests.Experience;

[TestFixture]
public class PeopleRulesTests
{
	private static Person Of(int id, string name, int xp, int mining = 0, int age = 0, string task = "Idle")
	{
		int[] points = new int[ProgressionRules.SlotCount];
		points[ProgressionRules.Mining] = mining;
		return new Person { Id = id, Name = name, Xp = xp, Points = points, Age = age, Task = task, Unit = name };
	}

	private static string Names(List<Person> people)
	{
		List<string> names = new List<string>();
		foreach (Person person in people)
		{
			names.Add(person.Name);
		}
		return string.Join(",", names);
	}

	[Test]
	public void TheHighestLevelComesFirst()
	{
		List<Person> people = new List<Person> { Of(1, "Bob", 10), Of(2, "Alice", 300), Of(3, "Carl", 50) };
		PeopleRules.Sort(people, PeopleSort.Level, -1);
		Assert.That(Names(people), Is.EqualTo("Alice,Carl,Bob"));
	}

	[Test]
	public void TheBestMinerComesFirstAndXpBreaksATie()
	{
		List<Person> people = new List<Person> { Of(1, "Bob", 10, mining: 120), Of(2, "Alice", 300), Of(3, "Carl", 50, mining: 400), Of(4, "Dora", 90, mining: 120) };
		PeopleRules.Sort(people, PeopleSort.Profession, ProgressionRules.Mining);
		Assert.That(Names(people), Is.EqualTo("Carl,Dora,Bob,Alice"));
	}

	[Test]
	public void NamesGoFromAWhateverTheirCase()
	{
		List<Person> people = new List<Person> { Of(1, "bob", 10), Of(2, "Alice", 300), Of(3, "Carl", 50) };
		PeopleRules.Sort(people, PeopleSort.Name, -1);
		Assert.That(Names(people), Is.EqualTo("Alice,bob,Carl"));
	}

	[Test]
	public void TheOldestComesFirst()
	{
		List<Person> people = new List<Person> { Of(1, "Bob", 10, age: 30), Of(2, "Alice", 300, age: 10), Of(3, "Carl", 50, age: 4000) };
		PeopleRules.Sort(people, PeopleSort.Age, -1);
		Assert.That(Names(people), Is.EqualTo("Carl,Bob,Alice"));
	}

	[Test]
	public void TwinsKeepTheirOrder()
	{
		Person first = Of(7, "Bob", 10);
		Person second = Of(9, "Bob", 10);
		Assert.That(PeopleRules.Compare(first, second, PeopleSort.Level, -1), Is.LessThan(0));
		Assert.That(PeopleRules.Compare(second, first, PeopleSort.Level, -1), Is.GreaterThan(0));
	}

	[Test]
	public void AUnitWithoutPointsSortsAsZero()
	{
		Person none = new Person { Id = 1, Name = "Bob" };
		Assert.That(PeopleRules.PointsOf(none, ProgressionRules.Mining), Is.EqualTo(0));
		Assert.That(PeopleRules.PointsOf(Of(2, "Carl", 0, mining: 5), 99), Is.EqualTo(0));
	}

	[Test]
	public void TheSummaryCountsEachTaskTheMostFirst()
	{
		List<Person> people = new List<Person>();
		for (int i = 0; i < 6; i++)
		{
			people.Add(Of(i, "M" + i, 0, task: "Quarry"));
		}
		people.Add(Of(10, "T", 0, task: "Tunnel"));
		people.Add(Of(11, "I", 0, task: "Idle"));
		Assert.That(PeopleRules.Summary(people), Is.EqualTo("6 Quarry, 1 Idle, 1 Tunnel"));
		Assert.That(PeopleRules.Summary(new List<Person>()), Is.EqualTo(string.Empty));
	}

	[TestCase(-5, "0s")]
	[TestCase(42, "42s")]
	[TestCase(60, "1m")]
	[TestCase(3599, "59m")]
	[TestCase(3900, "1h 05m")]
	[TestCase(86399, "23h 59m")]
	[TestCase(183600, "2d 3h")]
	public void AgeIsShortToRead(int seconds, string text)
	{
		Assert.That(PeopleRules.AgeText(seconds), Is.EqualTo(text));
	}

	[TestCase(85f, 100f, "85%")]
	[TestCase(150f, 100f, "100%")]
	[TestCase(-3f, 100f, "0%")]
	[TestCase(10f, 0f, "")]
	public void HealthIsAShareOfTheMost(float current, float max, string text)
	{
		Assert.That(PeopleRules.HealthText(current, max), Is.EqualTo(text));
	}

	[Test]
	public void TheBestProfessionsComeInOrderOfPoints()
	{
		int[] points = new int[ProgressionRules.SlotCount];
		points[ProgressionRules.Hauling] = 40;
		points[ProgressionRules.Mining] = 400;
		points[ProgressionRules.Woodcutting] = 40;
		int[] best = new int[2];
		Assert.That(PeopleRules.Best(points, best), Is.EqualTo(2));
		Assert.That(best, Is.EqualTo(new[] { ProgressionRules.Mining, ProgressionRules.Woodcutting }));
		Assert.That(PeopleRules.Best(points, new int[5]), Is.EqualTo(3));
		Assert.That(PeopleRules.Best(null, best), Is.EqualTo(0));
		Assert.That(PeopleRules.Best(new int[ProgressionRules.SlotCount], best), Is.EqualTo(0));
	}

	[Test]
	public void MasteryShowsTheTierAndTheWayToTheNext()
	{
		Assert.That(PeopleRules.MasteryText(ProgressionRules.Mining, 400, 100, 2.5f), Is.EqualTo("Master Mining 400/975"));
		Assert.That(PeopleRules.MasteryText(ProgressionRules.Melee, 30, 100, 2.5f), Is.EqualTo("Novice Melee 30/100"));
		Assert.That(PeopleRules.MasteryText(ProgressionRules.Forge, 2000, 100, 2.5f), Is.EqualTo("Grandmaster Forge 2000"));
	}

	[Test]
	public void TheBestTextNamesTheTopProfessions()
	{
		int[] points = new int[ProgressionRules.SlotCount];
		Assert.That(PeopleRules.BestText(points, 2, 100, 2.5f), Is.EqualTo("Novice"));
		Assert.That(PeopleRules.BestText(null, 2, 100, 2.5f), Is.EqualTo("Novice"));
		points[ProgressionRules.Mining] = 400;
		points[ProgressionRules.Hauling] = 120;
		points[ProgressionRules.Loom] = 5;
		Assert.That(PeopleRules.BestText(points, 2, 100, 2.5f), Is.EqualTo("Master Mining 400/975, Apprentice Hauling 120/350"));
	}

	[Test]
	public void TheTooltipListsEveryProfessionAndMarksTheTalent()
	{
		int[] points = new int[ProgressionRules.SlotCount];
		points[ProgressionRules.Mining] = 400;
		string[] lines = PeopleRules.AllText(points, ProgressionRules.Mining, 100, 2.5f).Split('\n');
		Assert.That(lines.Length, Is.EqualTo(ProgressionRules.SlotCount));
		Assert.That(lines[ProgressionRules.Mining], Is.EqualTo("Mining: Master 400/975 (talent)"));
		Assert.That(lines[ProgressionRules.Woodcutting], Is.EqualTo("Woodcutting: Novice 0/100"));
		Assert.That(PeopleRules.AllText(null, -1, 100, 2.5f).Split('\n').Length, Is.EqualTo(ProgressionRules.SlotCount));
	}

	[TestCase(0, "Lv 1")]
	[TestCase(50, "Lv 3")]
	public void TheLevelTextFollowsTheXp(int xp, string text)
	{
		Assert.That(PeopleRules.LevelText(xp), Is.EqualTo(text));
	}
}
