# 06: Shots never hit allies

**Status:** ready-for-agent

**Blocked by:** None (can start immediately)

**Recommended model:** sonnet

**Spec:** [Lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-lost-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`, which holds the effect pool, the design rules and the planned traditions. Read the doc before writing a def.

**What to build:** The Shots never hit allies effect for Heavy weapons, Shotguns and Rifles, and its tradition: Close
Support Discipline (Heavy, `MakersMark_Gun_Damage`, 20–25%). The weapon's shots and blasts never harm a pawn whose faction is
not hostile to the shooter's.

- **Bullets.** `Projectile` keeps the launching weapon in its protected `equipment` field. A postfix on the protected
  `Projectile.CanHit(Thing)` returns false when that weapon has the effect and the thing is a pawn with a faction that is not
  hostile to the launcher's. `CanHit` gates the free intercept, the intended target and the landing cell, so this covers
  stray shots and a minigun's forced misses. Vanilla's own `preventFriendlyFire` flag only covers the free intercept, so
  don't rely on it.
- **Blasts.** An explosion keeps only the instigator and the weapon def, and never asks `CanHit`. Cover it in the
  `Pawn.PreApplyDamage` prefix: when `WeaponWith(dinfo, effect)` matches, the damage def is ranged or explosive, and the
  target's faction is not hostile to the attacker's, set `absorbed` and skip the original. The prefix needs the method's
  `out bool absorbed` parameter added. Check that `Thing.TakeDamage` returns cleanly after an absorbed hit.
- **Who counts as an ally:** a pawn with a faction that is not hostile to the shooter's, which includes the colony's tamed
  animals. Wild animals have no faction and prisoners keep theirs, so both can still be hit.
- Blasts still wreck the colony's walls, gear and turrets. The card says pawns, not everything.
- Melee hits with the weapon are untouched.

**For each effect:** add it to `LostEffect`, let `LostEffects.Fits` accept it only on the categories named here, give it an info card label, value and description in the English Keyed file, and keep its size as a constant beside the others in `LostEffects`. **For each def:** write the name and lore to fit the mechanics (the name here is a suggestion), pick 2–4 fragments, mark the effect Built in the doc's pool, and add a rated row to its Current traditions table. Chinese and Russian come in 12.

Game facts were read from the decompiled 1.7 `Assembly-CSharp.dll` on 2026-12-05.

## Acceptance criteria

- [ ] A colonist standing in the weapon's line of fire is never hit over many shots, while one in another weapon's line of fire sometimes is.
- [ ] With an explosive Heavy weapon, a colonist inside the blast takes no damage and an enemy beside them does.
- [ ] A hostile pawn, a wild animal and a prisoner can all still be hit.
- [ ] The def loads without config errors and the info card shows the effect.
