# Only the owner's game simulates an actor; other games replay what it signals

Slime Rancher only runs the areas near the local player, and its slime AI and physics are random, so no two games can simulate a slime the same way. calm-coop keeps owner authority: each actor's owner (the host for actors with no owner) runs its behaviour and sends its position and events. Every other game runs none of that actor's AI. It draws the owner's positions from a short buffer about 0.2 s behind, and plays animation events as they arrive. Effects that reach beyond the slime (explosions, rad auras, stomps, whirlwinds, tentacle grabs) are replayed on every game, and each game applies them only to its own player and the actors it owns.

## Considered options

- **Host runs every actor**: rejected, because the host's game only simulates regions near the host's own player.
- **Every game runs the AI, deterministic lockstep**: impossible, because SR1's AI uses random timers and PhysX isn't deterministic.
- **Every game runs the AI, only visible events synced (SRMP's approach)**: rejected. Each copy of a boom slime exploded on its own timer and hurt its own player, and the AI's forces fought the synced position.

## Consequences

- A slime's behaviour on a non-owner only changes through owner packets. A new slime behaviour that players should see needs its own event.
- A replayed effect can push or hurt a player a little before the slime is drawn there, because events aren't delayed to match the position buffer.
