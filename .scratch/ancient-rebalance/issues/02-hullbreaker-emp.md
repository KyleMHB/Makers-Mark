# 02: Hullbreaker Cadence stuns machines

**Status:** ready-for-agent

**Blocked by:** None (can start immediately)

**Recommended model:** sonnet

**Spec:** [Lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-lost-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`, whose "Changes to current traditions" table records this change, agreed on 2026-12-05.

**What to build:** The EMP on hit effect, and Hullbreaker Cadence (Blunt) swaps Mechanoid damage for it. Three of the eight
weapon traditions carried Mechanoid damage; this leaves it on the Rifle and the Heavy weapon and gives the mace its own
answer to machines.

- **The effect** (Rifle, Heavy, Blunt). In the existing `Pawn.PostApplyDamage` postfix, beside Stagger, a hit from the weapon
  deals a second, separate hit of Core's `DamageDefOf.EMP` to the target, with the attacker as instigator and no weapon, so
  `WeaponWith` doesn't match it and it can't trigger itself.
- **How long it stuns.** `StunHandler.Notify_DamageApplied` stuns for 30 ticks per point of EMP damage. Use 4 points, a
  2-second stun, as a constant beside the others.
- **Why it can't stunlock.** EMP has `stunAdaptationTicks` of 2,200: after one stun a mechanoid shrugs off EMP for about 37
  seconds and shows vanilla's "adapted" mote. So the mace buys one opening per machine per fight. Leave that as it is.
- **Who it affects.** `StunHandler.CanBeStunnedByDamage` decides; read it and name on the card what EMP stuns in 1.7
  (mechanoids and turrets at least). EMP does no health damage. It also breaks a shield belt (`CompShield`), which a melee
  hit passes through anyway.
- The stun shows vanilla's stun mote and battle log entry, which meets the doc's rule that a hit effect shows when it lands.
- Add the effect to `LostEffect`, let `Fits` accept it on Rifle, Heavy and Blunt, and give it info card text.
- Hullbreaker's lore, about cracking a war machine's plating, still fits; adjust it only if it promises extra damage.

**In every save,** items already reforged with the tradition get the new effect in place of the old one; nothing needs migrating, because a tag names its def and the def names the effect. Rewrite the def's lore where it describes the old effect, update its row in the doc's Current traditions table and remove its row from the planned changes. English only; Chinese, Russian and the changelog come in 04.

Game facts were read from the decompiled 1.7 `Assembly-CSharp.dll` and Core's XML on 2026-12-05.

## Acceptance criteria

- [ ] A hit from the weapon stuns a mechanoid for about 2 seconds; a second hit within the adaptation time doesn't stun it again.
- [ ] A hit on a human does the weapon's usual damage and nothing more, apart from breaking a shield belt.
- [ ] The extra EMP hit doesn't trigger the effect again or any other lost effect.
- [ ] Hullbreaker Cadence no longer adds mechanoid damage, and its info card shows the new effect.
- [ ] The def loads without config errors and the effects batch passes.
