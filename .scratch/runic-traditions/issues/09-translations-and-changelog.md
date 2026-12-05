# 09: Translations and changelog for the Runic traditions

**Status:** ready-for-agent

**Blocked by:** 01, 02, 03, 04, 05, 06, 07, 08

**Recommended model:** sonnet

**Spec:** [Runic lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-runic-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`.

**What to build:** The Runic traditions ship in Simplified Chinese and Russian, and the changelog says what was added. 01–08 added English only.

- Translate with the `rimworld-translate` skill, to zero untranslated and zero outdated strings. `translation/glossary.md` holds the agreed terms; add the Runic ones (Runic, fully awakened, each deed's progress word) before translating, so they are used the same way throughout.
- What there is to translate:
  - the six def names and lore (01);
  - the growth line, its per-deed progress words and the awakening letter and card text (02, 03, 06, 07);
  - the Runic wording of the chain: letter, quest, sites, holder, fragments and study messages (05);
  - the name rule pack's rules, through DefInjected, and the Keyed label format (08). Translate the rule pack so its names read as carved stones and sagas in each language, not as transliterated English.
- Add the changelog entry through the Templates repo's `template-routing.md`. Say that Runic traditions need Ideology, where their first fragments come from, and that their bonus grows with deeds and ends in a name.
- Check the doc: its Runic section and Current traditions table match what is built.

## Acceptance criteria

- [ ] `rwtranslate.py status` and `check` report no untranslated, outdated or hard-coded strings.
- [ ] A generated awakened name reads naturally in Chinese and in Russian.
- [ ] The changelog describes the Runic traditions in player terms.
- [ ] The design doc matches what is built.
