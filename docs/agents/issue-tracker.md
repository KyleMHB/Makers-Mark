# Issue tracker: Local Markdown

Issues for this repo live as markdown files in `.scratch/`. Specs live in the private `KyleMHB/mod-ideas` repo (local checkout `E:\Coding\mod-ideas`), under `specs/`, and each ticket links to its spec.

## Conventions

- One feature per directory: `.scratch/<feature-slug>/`
- The spec is `specs/<slug>.md` in mod-ideas, not in this repo. Read it from the local checkout when available.
- Implementation issues are one file per ticket at `.scratch/<feature-slug>/issues/<NN>-<slug>.md`, numbered from `01`, never a single combined tickets file
- Each ticket carries `**Status:**`, `**Blocked by:**`, `**Recommended model:**` and `**Spec:**` lines near the top
- Triage state is recorded on the `Status:` line (see `triage-labels.md` for the role strings)
- A finished ticket is closed by setting `**Status:** done` and ticking its acceptance criteria
- Comments and conversation history append to the bottom of the file under a `## Comments` heading
- To list what is open: `python E:\Coding\Templates\tools\tickets\tickets.py . --open`

## When a skill says "publish to the issue tracker"

Create a new file under `.scratch/<feature-slug>/` (creating the directory if needed).

## When a skill says "fetch the relevant ticket"

Read the file at the referenced path. The user will normally pass the path or the issue number directly.

## Wayfinding operations

Used by `/wayfinder`. The **map** is a file with one **child** file per ticket.

- **Map**: `.scratch/<effort>/map.md` (the Notes / Decisions-so-far / Fog body).
- **Child ticket**: `.scratch/<effort>/issues/NN-<slug>.md`, numbered from `01`, with the question in the body. A `Type:` line records the ticket type (`research`/`prototype`/`grilling`/`task`); a `Status:` line records `claimed`/`resolved`.
- **Blocking**: a `Blocked by: NN, NN` line near the top. A ticket is unblocked when every file it lists is `resolved`.
- **Frontier**: scan `.scratch/<effort>/issues/` for files that are open, unblocked, and unclaimed; first by number wins.
- **Claim**: set `Status: claimed` and save before any work.
- **Resolve**: append the answer under an `## Answer` heading, set `Status: resolved`, then append a context pointer (gist + link) to the map's Decisions-so-far in `map.md`.
