# 12: Translations and changelog for the Void traditions

**Status:** ready-for-agent

**Blocked by:** 01, 02, 03, 04, 05, 06, 07, 08, 09, 10, 11

**Recommended model:** sonnet

**Spec:** [Void lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-anomaly-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`.

**What to build:** The Void traditions ship in Simplified Chinese and Russian, and the changelog says what was added. 01–11 added English only.

- Translate with the `rimworld-translate` skill, to zero untranslated and zero outdated strings. `translation/glossary.md` holds the agreed terms; add the Void ones (Void, toll, and each effect's and toll's name) before translating.
- What there is to translate:
  - the nine def names and lore (01, 09, 10, 11);
  - the six effects' and three tolls' labels, card text, inspect-line states and mote text (05, 06, 07, 09, 10, 11);
  - the new hediffs and thoughts, through DefInjected (05, 06, 07, 10);
  - the shard reforge cost line, reason and hint (02), and the site part's text if 04 added one;
  - the Void wording of the chain (08).
- Keep effect and toll names distinct from the game's own translations of "psychic agony", "agony pulse" and "regeneration", as 08 asks for English.
- Add the changelog entry through the Templates repo's `template-routing.md`. Say that Void traditions need Anomaly with its content enabled, that first fragments come from studying anomalies, that reforging uses up a shard, and what each effect and its toll does.
- Check the doc: every Void effect is marked Built in the pool, each def has a rated row under Current traditions, and the Planned traditions section no longer lists what shipped.

## Acceptance criteria

- [ ] `rwtranslate.py status` and `check` report no untranslated, outdated or hard-coded strings.
- [ ] No Void effect or toll shares its translated name with a vanilla Anomaly term.
- [ ] The changelog names each effect and its toll in player terms.
- [ ] The design doc's tables match what is built.
