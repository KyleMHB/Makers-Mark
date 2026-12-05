# 07: The Bow grows with long-range kills

**Status:** ready-for-agent

**Blocked by:** 02

**Recommended model:** sonnet

**Spec:** [Runic lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-runic-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`. This deed was agreed on 2026-12-05, after the spec, and is recorded in the doc under Runic. The spec has every weapon grow with any qualifying kill.

**What to build:** A long-range-kills deed, and the Bow def from 01 set to it. The Bow grows only with kills made at long range, in place of every kill. Its count to the cap is 30 kills by default, in the def's XML.

- **What counts:** a kill that 02 would count, made when the killer stood at least three quarters of the weapon's own range from the victim. The share (0.75) is in the def's XML. The range is the weapon def's first verb's `range`.
- **Why a share of range.** Core bows reach 22.9 (short bow), 25.9 (recurve) and 29.9 (greatbow) tiles. The mod's Bow category also takes the pila (18.9) and modded neolithic or thrown weapons. A fixed 18 tiles would leave the pila almost no chance; three quarters asks the same of each: about 17, 19, 22 and 14 tiles.
- **Measuring it.** In 02's `Pawn.Kill` prefix, before the victim leaves the map, take the straight distance from the killer's `Position` to the victim's `PositionHeld`. An arrow in flight may land after the target has moved, so this is the distance at the moment of the kill, which is what the player sees.
- The card shows progress in long-range kills, through 02's per-deed key. Kills closer in neither count nor reset anything.
- English keys only.

**Check first:** the 30-kill count assumes roughly half of a bowman's 50 kills come at long range. It needs a playtest.

Game facts were read from the decompiled 1.7 `Assembly-CSharp.dll` and Core's `RangedNeolithic.xml` on 2026-12-05.

## Acceptance criteria

- [ ] A Runic Bow's kill of a hostile humanlike from three quarters of its range or more raises its bonus by one step. A kill from closer doesn't.
- [ ] Animals, prisoners and executions don't count at any range.
- [ ] Other Runic weapons still grow with every qualifying kill.
- [ ] The card shows the long-range kill progress, and at the cap the Bow is fully awakened as in 02.
