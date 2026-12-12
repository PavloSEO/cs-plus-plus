namespace CastleStoryPlus.Multiplayer;

// Which mod messages a player of a given release can read (issue #4), as a pure function. A message reaching a player
// with no handler for its number makes the network layer throw the rest of the packet away, other messages with it, so
// the host sends a message only to a player whose release knows it. Releases before 0.3 had handlers for 200 to 216
// (ModMessages); 217 to 221 came with 0.3 (221, the host's settings, during its release candidates: the host sends it
// only to a player who asked for it, HostSettings); 222 and 223 (the system log's bricktrons, from Castle Story Plus 0.11.4)
// came with 0.4, and the host answers 223 only to a player who asked with 222. A player who never said its version is taken for the oldest release that
// can join (0.2): it is an older client, since every 0.3 client says it with its heartbeat. Unit tests:
// CastleStoryPlus.UnitTests/Multiplayer.
internal static class MessageVersionRules
{
	// The release a player is taken for when its version is not known.
	internal const int UnknownMajor = 0;

	internal const int UnknownMinor = 2;

	// The first release that reads the message: (major, minor); false for a number that is not the mod's.
	internal static bool Since(short message, out int major, out int minor)
	{
		major = 0;
		minor = 0;
		if (message < ModMessageRange.First || message > ModMessageRange.Last)
		{
			return false;
		}
		minor = (message <= 216) ? 1 : (message <= 221) ? 3 : 4;
		return true;
	}

	// Whether a player with this version (null or unreadable: not known) can read the message.
	internal static bool Knows(string peerVersion, short message)
	{
		if (!Since(message, out int major, out int minor))
		{
			return false;
		}
		if (!VersionRules.TryRelease(peerVersion, out int peerMajor, out int peerMinor))
		{
			peerMajor = UnknownMajor;
			peerMinor = UnknownMinor;
		}
		return peerMajor > major || (peerMajor == major && peerMinor >= minor);
	}
}

// The mod's message numbers, shared by ModMessages and the rules (no Unity here).
internal static class ModMessageRange
{
	internal const short First = 200;

	internal const short Last = 223;
}
