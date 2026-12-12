# calm-coop glossary

**Host**: the player whose save is the shared world. Their game runs the server and also plays.

**Guest**: a player who joins a host's world. Their own saves are never touched. The code calls this a "client"; say "guest" in UI and docs.

**Hosting port**: the UDP port a host listens on. It's 16500 by default. If 16500 is busy, it's the first free port from 16501 to 16509. Players never type it in normal use.

**Port mapping**: a rule on the host's router, created through UPnP, that lets guests from outside the host's home network reach the hosting port. It's temporary and removed when hosting stops. Not the same as **port forwarding**, which is a rule the player sets up by hand in their router.

**Public address**: the host's internet-facing IP address, read from their router through UPnP. A friend outside the home network joins with it. It's hidden on screen until the host chooses to show it.

**LAN game**: a host on the same home network, found automatically by discovery.

**Recent host**: a host the player joined successfully before. It's remembered so they can rejoin without typing. The Multiplayer screen lists them under "Recent games".

**Server code**: a short code that stands for a host, so a guest can join without knowing the host's IP address. Server codes need a server-code service, which is planned but doesn't exist yet.

**Owner** (of an actor): the player whose game simulates that slime, item or drone and sends its state to everyone else.
