# 01: Breacher's Spread never hits allies

**Status:** ready-for-agent

**Blocked by:** ancient-traditions 06 (Shots never hit allies)

**Recommended model:** sonnet

**Spec:** [Lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-lost-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`, whose "Changes to current traditions" table records this change, agreed on 2026-12-05.

**What to build:** Breacher's Spread (Shotgun) swaps Stagger for Shots never hit allies. A shotgun already staggers a human
in vanilla (stopping power 3), so the lost Stagger added little to it; firing past the colony's own melee fighters is new.

- Change the def's `lostEffect`. `Fits` already accepts the effect on Shotguns after ancient-traditions 06.
- Its lore speaks of whoever stood behind the hatch being "thrown back reeling". Rewrite it around a breaching team firing
  past its own point man.
- Stagger stays in the game on Quiet Sidearm Pattern.

**In every save,** items already reforged with the tradition get the new effect in place of the old one; nothing needs migrating, because a tag names its def and the def names the effect. Rewrite the def's lore where it describes the old effect, update its row in the doc's Current traditions table and remove its row from the planned changes. English only; Chinese, Russian and the changelog come in 04.

## Acceptance criteria

- [ ] A shotgun reforged with Breacher's Spread never hits a colonist in its line of fire, and no longer gives the long stagger.
- [ ] Its info card shows Shots never hit allies.
- [ ] The def loads without config errors and the effects batch still passes.
