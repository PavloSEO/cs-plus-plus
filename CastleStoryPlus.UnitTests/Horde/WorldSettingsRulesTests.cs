using CastleStoryPlus.Horde;
using NUnit.Framework;
using static CastleStoryPlus.Horde.WorldSettingsRules;

namespace CastleStoryPlus.UnitTests.Horde;

[TestFixture]
public class WorldSettingsRulesTests
{
	private static Values Sample()
	{
		return new Values { PopulationCap = 25, CrystalsTogether = true, SharedStorage = true, SeparateColours = false, StrengthMultiplier = 1.5f, PerPlayerStrength = 0.25f };
	}

	private static Values Defaults()
	{
		return new Values { PopulationCap = 15, CrystalsTogether = false, SharedStorage = false, SeparateColours = true, StrengthMultiplier = 1f, PerPlayerStrength = 0.5f };
	}

	[Test]
	public void ValuesSurviveAWriteAndARead()
	{
		Values back = FromJson(ToJson(Sample()), Defaults());
		Assert.That(back, Is.Not.Null);
		Assert.That(back.PopulationCap, Is.EqualTo(25));
		Assert.That(back.CrystalsTogether, Is.True);
		Assert.That(back.SharedStorage, Is.True);
		Assert.That(back.SeparateColours, Is.False);
		Assert.That(back.StrengthMultiplier, Is.EqualTo(1.5f).Within(0.001f));
		Assert.That(back.PerPlayerStrength, Is.EqualTo(0.25f).Within(0.001f));
	}

	[Test]
	public void NoFileOrAnEmptyOneIsNoSettings()
	{
		Assert.That(FromJson(null, Defaults()), Is.Null);
		Assert.That(FromJson("", Defaults()), Is.Null);
		Assert.That(FromJson("   ", Defaults()), Is.Null);
	}

	[Test]
	public void ABrokenFileOrOfAnotherLayoutIsNotRead()
	{
		Assert.That(FromJson("{not json", Defaults()), Is.Null);
		Assert.That(FromJson("[1,2]", Defaults()), Is.Null);
		Assert.That(FromJson("{\"populationCap\":30}", Defaults()), Is.Null);
		Assert.That(FromJson("{\"format\":99,\"populationCap\":30}", Defaults()), Is.Null);
	}

	[Test]
	public void AMissingOrWrongTypedValueIsTheFallbacks()
	{
		Values back = FromJson("{\"format\":1,\"populationCap\":\"lots\",\"sharedStorage\":true}", Defaults());
		Assert.That(back.PopulationCap, Is.EqualTo(15));
		Assert.That(back.SharedStorage, Is.True);
		Assert.That(back.SeparateColours, Is.True);
		Assert.That(back.StrengthMultiplier, Is.EqualTo(1f));
		Assert.That(back.PerPlayerStrength, Is.EqualTo(0.5f));
	}

	[Test]
	public void ValuesOutsideTheirRangeAreBroughtInside()
	{
		Values back = FromJson("{\"format\":1,\"populationCap\":999,\"strengthMultiplier\":50,\"perPlayerStrength\":-3}", Defaults());
		Assert.That(back.PopulationCap, Is.EqualTo(HordeRules.MostCap));
		Assert.That(back.StrengthMultiplier, Is.EqualTo(HordeRules.MostStrength));
		Assert.That(back.PerPlayerStrength, Is.EqualTo(HordeRules.LeastPerPlayer));
	}

	[Test]
	public void AnAcceptedFileHoldsOnlyKnownKeysOfTheLayout()
	{
		string json = ToJson(Sample());
		Assert.That(json, Does.Contain("\"format\":1"));
		Assert.That(json, Does.Contain("\"populationCap\":25"));
		Assert.That(json, Does.Not.Contain("\n"));
	}
}
