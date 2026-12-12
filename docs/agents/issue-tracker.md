# Issue tracker: Linear

Issues, specs and decisions for calm-coop live in Linear: team **Scyu**, project **SRMP calm-coop**, prefix **SCY**. Use the Linear MCP tools (`mcp__linear-server__*`). Don't use GitHub Issues; they're off on the fork.

## Conventions

- **Create**: `save_issue` with `team: "Scyu"`, `project: "SRMP calm-coop"` and one type label (`Bug`, `Feature`, `Improvement`). Check `list_issues` for a duplicate first.
- **Read**: `get_issue` (add `includeRelations`). Comments are separate: `list_comments`.
- **List**: `list_issues` with `project`, `state`, `label` and `query`. Follow `cursor` while `hasNextPage` is true.
- **Sub-issue**: `save_issue` with `parentId: "SCY-n"`.
- **Comment**: `save_comment` with `issueId`.
- **Labels**: `addLabels` / `removeLabels`, not `labels`, which replaces the whole set.
- **Close**: `save_issue` with `state: "Done"`, `"Canceled"` or `"Duplicate"` (plus `duplicateOf`), and a closing comment.
- **Statuses**: Backlog, Todo, In Progress, Done, Canceled, Duplicate. There's no Triage status; triage uses labels.
- Long agent detail (plans, file lists, logs) goes in a collapsible `>>> Agent notes` section at the end of the description.

## Specs, research and decisions

Specs, research and ADRs are Linear **project documents** (`save_document` in project "SRMP calm-coop"), titled "Spec: …", "Research: …" or "Decision: …". ADRs are also committed in `docs/adr/`; research can have a local copy in `docs/research/` (git-excluded). Keep each copy in sync with Linear.

## When a skill says "publish to the issue tracker"

Create a Linear issue as above.

## When a skill says "fetch the relevant ticket"

`get_issue` plus `list_comments`.

## Wayfinding operations

- **Map**: a parent issue labelled `wayfinder:map`.
- **Child ticket**: an issue with `parentId` set to the map, labelled `wayfinder:<type>`.
- **Blocking**: native relations (`blockedBy` on `save_issue`). A ticket is unblocked when every blocker is Done, Canceled or Duplicate.
- **Frontier**: `list_issues` with `parentId` set to the map, minus anything with an open blocker or an assignee. The first in map order wins.
- **Claim**: `save_issue` with `assignee: "me"`, as the first write.
- **Resolve**: comment with the answer, set it to Done, then add a pointer (a summary and a link) to the map's Decisions-so-far with a `patch`.

Published text (issues, comments, docs) goes through the avoid-ai-writing skill and never names the user.
