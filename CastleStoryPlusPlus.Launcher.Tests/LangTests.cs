using NUnit.Framework;
using CastleStoryPlusPlus.Launcher.Core;

namespace CastleStoryPlusPlus.Launcher.Tests;

public class LangTests
{
	[TearDown]
	public void English()
	{
		Lang.Russian = false;
	}

	[Test]
	public void EnglishIsTheDefaultAndFormatsItsArguments()
	{
		Lang.Russian = false;
		Assert.That(Lang.T("Roll back to {0}", "v0.2.0"), Is.EqualTo("Roll back to v0.2.0"));
		Assert.That(Lang.T("PLAY"), Is.EqualTo("PLAY"));
	}

	[Test]
	public void RussianUsesTheRussianTemplate()
	{
		Lang.Russian = true;
		Assert.That(Lang.T("PLAY"), Is.EqualTo("ИГРАТЬ"));
		Assert.That(Lang.T("Roll back to {0}", "v0.2.0"), Is.EqualTo("Откатить до v0.2.0"));
		Assert.That(Lang.T("{0} of {1}", "1 MB", "5 MB"), Is.EqualTo("1 MB из 5 MB"));
	}

	[Test]
	public void AnUnknownTextStaysEnglishAndStillFormats()
	{
		Lang.Russian = true;
		Assert.That(Lang.T("No such text {0}", 5), Is.EqualTo("No such text 5"));
	}

	[Test]
	public void TheDefaultFollowsTheSavedChoiceThenWindows()
	{
		Assert.That(Lang.DefaultRussian("en"), Is.False);
		Assert.That(Lang.DefaultRussian("ru"), Is.True);
		Assert.That(Lang.DefaultRussian(null), Is.EqualTo(System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru"));
	}
}
