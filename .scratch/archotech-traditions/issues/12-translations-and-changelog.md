# 12: Translations and changelog for the Archotech traditions

**Status:** ready-for-agent

**Blocked by:** 01, 02, 03, 04, 05, 06, 07, 08, 09, 10, 11

**Recommended model:** sonnet

**Spec:** [Archotech lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-archotech-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`.

**What to build:** The Archotech traditions ship in Simplified Chinese and Russian, and the changelog says what was added. 01–11 added English only.

- Translate with the `rimworld-translate` skill, to zero untranslated and zero outdated strings. `translation/glossary.md` holds the agreed terms; add the Archotech ones (Archotech as a flavour, and each effect's name) before translating. Use the game's own translations for persona core, psychic sensitivity, psychic drone and psychic shock.
- What there is to translate:
  - the eight def names and lore (01, 10, 11);
  - the seven effects' labels, card text and mote text (05, 06, 07, 08, 11);
  - the daze hediff and any thought the Soothe aura adds, through DefInjected (05, 08);
  - the persona core reforge cost line, reason and hint (02);
  - the Archotech wording of the chain (09).
- Add the changelog entry through the Templates repo's `template-routing.md`. Every existing save draws one Archotech tradition on its next load, so say that plainly, along with where its first fragment comes from, that reforging uses up a persona core, and what each effect does.
- Check the doc: every Archotech effect is marked Built in the pool, each def has a rated row under Current traditions, and the Planned traditions section no longer lists what shipped.

## Acceptance criteria

- [ ] `rwtranslate.py status` and `check` report no untranslated, outdated or hard-coded strings.
- [ ] The changelog says existing saves gain an Archotech tradition, and names each effect in player terms.
- [ ] The design doc's tables match what is built.
