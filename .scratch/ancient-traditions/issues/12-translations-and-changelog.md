# 12: Translations and changelog for the new Ancient traditions

**Status:** ready-for-agent

**Blocked by:** 01, 02, 03, 04, 05, 06, 07, 08, 09, 10, 11

**Recommended model:** sonnet

**Spec:** [Lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-lost-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`, which holds the effect pool, the design rules and the planned traditions. Read the doc before writing a def.

**What to build:** The fifteen new Ancient traditions and their effects ship in Simplified Chinese and Russian, and the
changelog says what was added.

- Translate the new def names and lore and the new effect labels, values and descriptions with the `rimworld-translate`
  skill, to zero untranslated and zero outdated strings. `translation/glossary.md` holds the agreed terms.
- Add the changelog entry through the Templates repo's `template-routing.md`.
- Check the doc: every effect built in 01–11 is marked Built in the pool, each new tradition has a rated row under Current
  traditions, and the Planned traditions section no longer lists what shipped.
- A world still draws two to four Ancient traditions. With 27 defs the pool is wide enough that two worlds rarely match;
  don't change the draw here.

**Shared helpers:** Translate the `_Mote` keys the lost-effect-rules tickets add, and name the new Stagger mote in the changelog.

## Acceptance criteria

- [ ] `rwtranslate.py status` and `check` report no untranslated, outdated or hard-coded strings.
- [ ] The changelog names the new traditions' effects in player terms.
- [ ] The design doc's tables match what is built.
