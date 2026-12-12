# calm-coop

## Working agreements

- **The wiki ships with the feature.** Any change players can see (UI, hosting, joining, settings, errors, install steps) updates the [wiki](https://github.com/DevScyu/calm-coop/wiki) and the README in the same piece of work, not later. Grep both for the old wording, setting names and port numbers, and fix every hit. Replace screenshots that show the old UI. Until a release includes the change, keep a one-line note for players on the latest release where they'd see something different. Clone the wiki with `git clone https://github.com/DevScyu/calm-coop.wiki.git`.
- **All player-facing text goes through the `avoid-ai-writing` skill**: UI strings, error messages, the wiki, the README, release notes and Discord posts. Draft it, run the skill on the draft, then commit.
- **UPnP is the first answer for playing over the internet.** It's the easiest for players: hosting opens the port with no setup. Wherever players read about playing outside their home network, lead with the automatic UPnP route and the host panel's messages. Port forwarding and virtual LANs such as Tailscale are the fallbacks for when the router won't open the port.

## Agent skills

### Issue tracker

Issues live in Linear: team Scyu, project "SRMP calm-coop", prefix SCY, used through the Linear MCP tools. See `docs/agents/issue-tracker.md`.

### Triage labels

The five default triage labels, in a "Triage" label group in Linear's Scyu team. See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: `docs/GLOSSARY.md` and `docs/adr/`, each mirrored as a Linear project document. See `docs/agents/domain.md`.
