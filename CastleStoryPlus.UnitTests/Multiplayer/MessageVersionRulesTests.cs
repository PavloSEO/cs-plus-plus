using CastleStoryPlus.Multiplayer;
using NUnit.Framework;

namespace CastleStoryPlus.UnitTests.Multiplayer;

[TestFixture]
public class MessageVersionRulesTests
{
	[TestCase((short)200, 0, 1)]
	[TestCase((short)216, 0, 1)]
	[TestCase((short)217, 0, 3)]
	[TestCase((short)218, 0, 3)]
	[TestCase((short)220, 0, 3)]
	[TestCase((short)221, 0, 3)]
	[TestCase((short)223, 0, 4)]
	public void EachMessageHasTheReleaseThatBroughtIt(short message, int major, int minor)
	{
		Assert.That(MessageVersionRules.Since(message, out int a, out int b), Is.True);
		Assert.That((a, b), Is.EqualTo((major, minor)));
	}

	[TestCase((short)63)]
	[TestCase((short)199)]
	[TestCase((short)224)]
	public void OtherNumbersAreNotTheMods(short message)
	{
		Assert.That(MessageVersionRules.Since(message, out _, out _), Is.False);
		Assert.That(MessageVersionRules.Knows("9.9.9", message), Is.False);
	}

	[TestCase("0.2.0", (short)216, true)]
	[TestCase("0.2.0", (short)217, false)]
	[TestCase("0.2.0", (short)218, false)]
	[TestCase("0.2.0", (short)220, false)]
	[TestCase("0.1.0", (short)200, true)]
	[TestCase("0.3.0-rc1", (short)218, true)]
	[TestCase("0.3.0", (short)220, true)]
	[TestCase("v0.4.1", (short)219, true)]
	[TestCase("1.0.0", (short)218, true)]
	public void APlayerReadsWhatItsReleaseKnows(string version, short message, bool knows)
	{
		Assert.That(MessageVersionRules.Knows(version, message), Is.EqualTo(knows));
	}

	[TestCase(null)]
	[TestCase("")]
	[TestCase("garbage")]
	public void AnUnknownVersionIsTakenForTheOldestThatCanJoin(string version)
	{
		Assert.That(MessageVersionRules.Knows(version, 216), Is.True);
		Assert.That(MessageVersionRules.Knows(version, 218), Is.False);
		Assert.That(MessageVersionRules.Knows(version, 219), Is.False);
		Assert.That(MessageVersionRules.Knows(version, 220), Is.False);
	}

	[Test]
	public void TheRangeCoversEveryNumberUpToTheLast()
	{
		for (short id = ModMessageRange.First; id <= ModMessageRange.Last; id++)
		{
			Assert.That(MessageVersionRules.Since(id, out _, out _), Is.True, "message " + id);
		}
	}
}
