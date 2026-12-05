# 03: Merciful

**Status:** ready-for-agent

**Blocked by:** None (can start immediately)

**Recommended model:** sonnet

**Spec:** [Lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-lost-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`, which holds the effect pool, the design rules and the planned traditions. Read the doc before writing a def.

**What to build:** The Merciful effect for Blunts, and its tradition: Gaoler's Mercy (Blunt,
`MakersMark_Blunt_Penetration`, 20–25%). An enemy this weapon downs never dies from the game's death-on-downed roll, so the
colony can capture it.

- **The roll** is inline in `Pawn_HealthTracker.CheckForStateChange(DamageInfo? dinfo, Hediff hediff)`: when a non-player
  pawn is downed by violence, `Rand.Chance(num)` may call `pawn.Kill(dinfo)`. The chance comes first from the public field
  `overrideDeathOnDownedChance` (−1 when unset).
- **The patch.** A prefix that, when `LostEffects.WeaponWith(dinfo.Value, Merciful)` finds the weapon, sets
  `overrideDeathOnDownedChance` to 0 and keeps the old value in `__state`; a postfix (or finalizer) puts it back. The field
  is saved with the pawn, so it must always be restored.
- **What it doesn't cover,** and the card should not promise: a pawn kind with `forceDeathOnDowned`, a hit that kills
  outright, and bleeding out afterwards. Mechanoids are covered by the override, which is harmless.
- When the effect saves a pawn, show a mote or a combat log line, per the doc's rule for hit effects.

**For each effect:** add it to `LostEffect`, let `LostEffects.Fits` accept it only on the categories named here, give it an info card label, value and description in the English Keyed file, and keep its size as a constant beside the others in `LostEffects`. **For each def:** write the name and lore to fit the mechanics (the name here is a suggestion), pick 2–4 fragments, mark the effect Built in the doc's pool, and add a rated row to its Current traditions table. Chinese and Russian come in 12.

Game facts were read from the decompiled 1.7 `Assembly-CSharp.dll` on 2026-12-05.

**Shared helpers:** Show the saved pawn through `LostEffects.ShowLanded` (lost-effect-rules 02), or add that helper as it says if it isn't done.

## Acceptance criteria

- [ ] With the death-on-downed chance forced to 1 in a test, a hostile humanlike downed by the weapon stays alive; downed by another weapon, it dies.
- [ ] After the hit, the pawn's `overrideDeathOnDownedChance` is what it was before.
- [ ] A hit that kills outright still kills.
- [ ] The def loads without config errors and the info card shows the effect.
