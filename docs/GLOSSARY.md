# calm-coop glossary

**Host**: the player whose save is the shared world. Their game runs the server and also plays.

**Guest**: a player who joins a host's world. Their own saves are never touched. The code calls this a "client"; say "guest" in UI and docs.

**Hosting port**: the UDP port a host listens on. It's 16500 by default. If 16500 is busy, it's the first free port from 16501 to 16509. Players never type it in normal use.

**Port mapping**: a rule on the host's router, created through UPnP, that lets guests from outside the host's home network reach the hosting port. It's temporary and removed when hosting stops. Not the same as **port forwarding**, which is a rule the player sets up by hand in their router.

**Public address**: the host's internet-facing IP address, read from their router through UPnP. A friend outside the home network joins with it. It's hidden on screen until the host chooses to show it.

**LAN game**: a host on the same home network, found automatically by discovery.

**Recent host**: a host the player joined successfully before. It's remembered so they can rejoin without typing. The Multiplayer screen lists them under "Recent games".

**Invite code**: a short code the host sends to friends that stands for the host's public address and hosting port. No service is involved, so it only works where joining by IP would (UPnP or a forwarded port).

**Server code**: the old SRMP way to join through Saty's server-code service, which is offline. Replaced by invite codes.

**Guest progress**: what a guest carries between sessions in one host's world, starting with their vacpack. The host's save keeps it per guest; the guest's own saves are never touched.

**Rejoin**: connecting again to the host a guest just lost, without going back through the Multiplayer screen.

**Password**: an optional word the host sets; a guest must enter it to join, whichever way they join.

**Steam join**: joining a host through Steam (a friend's game or an invite) instead of an IP address. It needs no ports opened and works only between Steam copies of the game.

**Version**: the calm-coop release a player has installed, such as 0.2.0. Players read it in the Multiplayer screen, the release title and the zip name. Avoid "build number" for new releases.

**Protocol number**: a whole number a guest sends when joining. The host lets them in only if it matches its own. It goes up with every release, so players on different releases can't join each other.

**Required mod**: a mod that changes the shared world, so host and guest must both have it, at the same version, to play together.

**Client-only mod**: a mod that only changes one player's own view or controls, such as a UI mod. It doesn't need to match between host and guest.

**Owner** (of an actor): the player whose game simulates that slime, item or drone and sends its state to everyone else. Only the owner's game runs the actor's behaviour; everyone else sees the result. An actor with no owner is simulated by the host.

**Replayed effect**: a slime action that reaches beyond the slime, such as an explosion, a whirlwind or a tentacle grab. The owner's game signals it, every other game runs it again, and each game applies it only to its own player and the actors it owns.
