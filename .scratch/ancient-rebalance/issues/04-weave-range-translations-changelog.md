# 04: Widen the Weave's range, then translations and changelog

**Status:** ready-for-agent

**Blocked by:** 01, 02, 03

**Recommended model:** sonnet

**Spec:** [Lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-lost-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`, whose "Changes to current traditions" table records this change, agreed on 2026-12-05.

**What to build:** The last change to the current traditions, and the pass that ships all four.

- **Weave of the Long Night** rolls 25–35% in place of 20–25%. Rule 1 of the doc asks a wider range for a situational
  trait, and cold insulation depends on the biome. Self-repair stays. Its rating in the doc stays middling unless the wider
  range changes your view; say why either way.
- **Existing worlds keep their roll.** The size is rolled once when a world draws the tradition and saved, so only a world
  that draws the Weave after this change gets the wider range. Don't re-roll saved worlds.
- **Translations.** Bring the reworded lore of Breacher's Spread, Hullbreaker Cadence and Windwright's Draw, and the two new
  effects' card text, to zero untranslated and outdated strings in Simplified Chinese and Russian with the
  `rimworld-translate` skill.
- **Changelog.** Add the entry through the Templates repo's `template-routing.md`. Players with reforged gear will see its
  effect change, so name each tradition and what it does now.
- Check the doc: the "Changes to current traditions" table is empty or gone, and the Current traditions table matches the
  defs.

## Acceptance criteria

- [ ] A new world that draws Weave of the Long Night rolls it between 25% and 35%; a saved world's roll is unchanged.
- [ ] `rwtranslate.py status` and `check` report no untranslated, outdated or hard-coded strings.
- [ ] The changelog names the three changed effects and the wider range in player terms.
- [ ] The design doc's tables match what is built.
