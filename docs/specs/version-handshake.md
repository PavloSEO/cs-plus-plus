# Version handshake before messages 217-220 (issue #4)

## Problem

A message that reaches a player with no handler for its number makes the network layer throw the rest of its packet
away, with the other messages in it. Releases 0.1.0 and 0.2.0 have handlers for 200 to 216 (`ModMessages`). Release 0.3
added 217 (shared storage choice), 218 (heartbeat), 219 (shared pause) and 220 (match statistics). The host sends
218-220 to everyone with `NetworkServer.SendToAll`, so a 0.2 client in a 0.3 host's game loses packets. Clients already
send only to a host of their own release (`EditionCheck.HostSameRelease`).

## Done (step 1): the rule

`CastleStoryPlus/Multiplayer/Logic/MessageVersionRules.cs`, tested in `CastleStoryPlus.UnitTests/Multiplayer`.

- `Since(message)`: the first release that reads a message. 200-216 since 0.1, 217-220 since 0.3, anything else is not
  the mod's.
- `Knows(peerVersion, message)`: whether a player of that version reads it. A player who never said its version is
  taken for 0.2, the oldest release that can join.
- `ModMessageRange.First/Last` is now the one place for the range; `ModMessages` uses it. A new message must get its
  release in `Since`, and the test `TheRangeCoversEveryNumberUpToTheLast` fails if the range grows without it.

## To do on the PC (needs the game to build)

1. **The client says its version with its heartbeat.** `NetworkWatch.BeatMessage` is empty. The client's beat writes
   `Plugin.Version` after it. A 0.3.0-rc1 host reads nothing from a beat, so the extra string is ignored there. The
   host's beat stays empty.
2. **The host keeps the version per connection** (`NetworkWatch.Clients` already holds a `PeerWatch` per connection
   id), and forgets it when the connection closes.
3. **The host sends 218, 219 and 220 only to the players who know them:** replace each `NetworkServer.SendToAll` in
   `NetworkWatch`, `SharedPause` and `MatchStats` with a loop over `NetworkServer.connections`, sending where
   `MessageVersionRules.Knows(version, message)`. Log once per connection and message: "Castle Story++: <player> has
   <version>, message <n> is not sent to them".
4. **217 (StorageSharing)** goes from client to host only, which the client already guards. Check that it has no host
   to client use.

## Done when

A co-op smoke run with a 0.2.0 client and a 0.3 host shows no lost messages and no exceptions in either log.
