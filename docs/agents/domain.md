# Domain Docs

How the engineering skills should consume this repo's domain documentation when exploring the codebase.

The glossary and ADRs are committed, and each also exists as a Linear project document in "SRMP calm-coop". The rest of `docs/` (research, logo work) is git-excluded and local only.

## Before exploring, read these

- **`docs/GLOSSARY.md`** (Linear: "calm-coop glossary").
- **`docs/adr/`**: read ADRs that touch the area you're about to work in (Linear: documents titled "Decision: …").

If any of these files don't exist, **proceed silently**. Don't flag their absence; don't suggest creating them upfront. The `/domain-modeling` skill (reached via `/grill-with-docs` and `/improve-codebase-architecture`) creates them lazily when terms or decisions actually get resolved.

## File structure

Single-context:

```
/
├── docs/
│   ├── GLOSSARY.md
│   ├── adr/
│   │   └── 0001-<decision>.md
│   └── research/
└── SRMP/
```

## Keep Linear in sync

Whenever a local glossary or ADR file changes, update its Linear document too (`save_document`), and the other way round. A new ADR gets a new Linear document titled "Decision: <title>" in project "SRMP calm-coop".

## Use the glossary's vocabulary

When your output names a domain concept (in an issue title, a refactor proposal, a hypothesis, a test name), use the term as defined in the glossary. Don't drift to synonyms the glossary explicitly avoids.

If the concept you need isn't in the glossary yet, that's a signal: either you're inventing language the project doesn't use (reconsider) or there's a real gap (note it for `/domain-modeling`).

## Flag ADR conflicts

If your output contradicts an existing ADR, surface it explicitly rather than silently overriding:

> _Contradicts ADR-0007 (event-sourced orders), but worth reopening because…_
