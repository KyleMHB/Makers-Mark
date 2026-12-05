# 10: A Psychic panic pistol

**Status:** ready-for-agent

**Blocked by:** 07 (Psychic panic)

**Recommended model:** sonnet

**Spec:** [Archotech lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-archotech-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`. This def was agreed on 2026-12-05, after the spec, and is recorded in the doc's planned traditions.

**What to build:** A seventh Archotech tradition: a Pistol def with Psychic panic.

- Let `LostEffects.Fits` accept Psychic panic on Pistol as well as Rifle and Blade. The effect itself is 07's and doesn't change.
- Write the def as 01 writes its six: a name and lore that fit archotech design, a 25–30% range and 4 fragments. Suggested stat: `MakersMark_Pistol_Accuracy`.
- **Check the chance on a fast weapon.** Panic rolls on each hit, and a pistol hits more often than a rifle. If one pistol ends a fight by itself in play, give the def its own lower chance in XML and leave the Rifle's and Blade's alone.
- The world still draws exactly one Archotech tradition, now from seven or more.
- Add a rated row to the doc's Current traditions table. English keys only.

## Acceptance criteria

- [ ] The def loads without config errors, with and without DLCs.
- [ ] With the chance set to 1 in dev mode, a hit from a pistol reforged with it sends a hostile humanlike fleeing.
- [ ] A world can draw it as its one Archotech tradition, and its chain runs to a reforged pistol that shows the bonus and effect.
