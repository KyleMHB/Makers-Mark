# 02: Runic weapons grow with kills

**Status:** ready-for-agent

**Blocked by:** 01

**Recommended model:** opus

**Spec:** [Runic lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-runic-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation. One departure, agreed on 2026-12-05, after the spec, and recorded in `docs/lost-traditions.md` under Runic: the deed a def grows by can differ per def (06 and 07), so the growth state here counts deeds rather than kills.

**What to build:** A Runic tag on a weapon grows. Each qualifying kill made with it raises the bonus in a straight line from the def's start to its cap, over the def's deed count (50 kills by default). Everything goes in XML.

- **Growth counts deeds.** The def names its deed in XML: kills, long-range kills, days worn or hits absorbed. Left out, a weapon def counts kills and an apparel def counts days worn. This ticket builds kills; 03, 06 and 07 add the others on the same state, so none of them changes what is saved.
- **Growth belongs to the item's tag.** The deed count and the awakened flag are saved on the tag (`Tradition`), kept when the item passes to another wielder, a trader or a captor. Reforging the Runic tag off loses them. Reforging it on again starts at the start bonus.
- **What counts:** a kill of a hostile humanlike or mechanoid made with the weapon while someone wields it, whoever that is. Animals, prisoners and executions don't count.
- **The hook.** A prefix on `Pawn.Kill(DamageInfo? dinfo, Hediff exactCulprit)`: `__instance` is the victim, still with its faction, prisoner state and position; `dinfo.Value.Instigator` is the killer; `LostEffects.WeaponWith`'s test (the killer's `equipment.Primary` def equals `dinfo.Weapon`) finds the weapon. Credit the kill only if the victim ends up `Dead`. A death with no `DamageInfo`, such as bleeding out, doesn't count. Don't use `ThingComp.Notify_KilledPawn(Pawn)`: it receives the killer, not the victim, has no `DamageInfo`, and `Pawn_EquipmentTracker.Notify_KilledPawn()` calls it on every equipped item.
- **One place gives the current bonus.** Today each tag stores one fixed percent, read in about ten places. Give the tag one accessor that returns the current bonus, growth included, and move every reader to it, so the stat, the info card and the reforge window agree. For faction, colony and Ancient tags it returns the stored percent, as now.
- **Copies.** `Tradition.Copy()` lists its fields by hand, and every current caller copies a known tradition onto an item. A tag added that way starts fresh. Growth fields stay out of `SameAs`, so a grown tag still matches its tradition.
- **Info card:** the Runic tag's line shows the current bonus, the cap and the progress, such as "18% (22 / 50 kills)". The progress word is a translation key per deed.
- **Fully awakened:** when the cap is reached, send one letter naming the item, and the card says it is fully awakened. The letter never repeats for that tag. Keep the awakening in one method, since 08 names the item there.

This is opus because a mistake here silently loses saved growth or changes existing tags' bonuses.

Game facts were read from the decompiled 1.7 `Assembly-CSharp.dll` on 2026-12-05.

## Acceptance criteria

- [ ] Killing a hostile humanlike or mechanoid with a Runic weapon raises its bonus by one step. Killing an animal or a prisoner, or an execution, doesn't.
- [ ] The bonus stops at the cap. The awakening letter fires once and the card says fully awakened.
- [ ] The info card shows the current bonus, the cap and the kill progress.
- [ ] Growth survives a change of wielder and a save and reload.
- [ ] Reforging the Runic tag off and on again resets it to the start bonus.
- [ ] A def with no deed in XML counts kills on a weapon and days worn on apparel.
- [ ] Faction, colony and Ancient tags, in new games and in saves from before this ticket, keep exactly the bonus they had.
