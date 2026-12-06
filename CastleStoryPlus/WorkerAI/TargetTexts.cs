namespace CastleStoryPlus.WorkerAI;

// The texts of the "Priorities" window and its button, in one place for the translation.
internal static class TargetTexts
{
	internal static string Button => Core.Loc.T("Priorities");

	internal static string Title => Core.Loc.T("Priorities and targets");

	internal static string AutoColumn => Core.Loc.T("Auto");

	internal static string AutoColumnTip => Core.Loc.T("Whether the workshops queue this resource on their own (with \"Queue recipes themselves\"). Off: only you queue it.");

	internal static string Hint => Core.Loc.T("Minimum: under it the work that yields the resource is wanted most. Maximum: over it that work waits. Both at \"-\": as before.");

	internal static string Workshops => Core.Loc.T("Workshops");

	internal static string ModeAuto => Core.Loc.T("Set up work themselves");

	internal static string ModePriority => Core.Loc.T("Priority only");

	internal static string ModeAutoTip => Core.Loc.T("Workshops queue what is short up to the maximum, spread over every workshop that can make it, and a small harvest task is set up near the base for logs, plants, stones, raw iron or brimstone under their minimum; taken off again when there is enough. Your own recipes and tasks are left alone.");

	internal static string ModePriorityTip => Core.Loc.T("Nothing is queued for you: the recipes you queued are weighed by the targets, like every other task.");

	internal static string Reset => Core.Loc.T("Reset targets");

	internal static string Resource => Core.Loc.T("Resource");

	internal static string Stock => Core.Loc.T("Stock");

	internal static string Min => Core.Loc.T("Minimum");

	internal static string Max => Core.Loc.T("Maximum");

	internal static string Level => Core.Loc.T("Stock against target");

	internal static string Priority => Core.Loc.T("Priority (0 = never)");

	internal static string Effective => Core.Loc.T("Now");

	internal static string EffectiveTip => Core.Loc.T("The priority the workers go by now: yours, moved by the target (2 steps up under the minimum, 2 down over the maximum) or by a shortage.");

	internal const string None = "-";
}
