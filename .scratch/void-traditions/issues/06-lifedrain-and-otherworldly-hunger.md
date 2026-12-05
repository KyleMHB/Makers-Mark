# 06: Lifedrain, with Otherworldly hunger

**Status:** ready-for-agent

**Blocked by:** 05

**Recommended model:** sonnet

**Spec:** [Void lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-anomaly-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** The Lifedrain effect and its toll, using 05's toll machinery.

- **Lifedrain** (Blade, Blunt). Each hit with the weapon heals the wielder's wounds by about 20% of the damage it deals. Numbers in XML.
- **Otherworldly hunger.** The weapon must be fed a kill every 10 days. Any kill made with it counts, animals included. The timer belongs to the item's tag and is saved with it. When it runs out, Lifedrain stops (the stat bonus stays) and the wielder gets a flat −3 mood thought until the next kill with the weapon feeds it.
- **State on the inspect line and card,** such as "Fed: 6 days left" or "Hungry". No letter or alert.
- A newly reforged item starts fed.
- **Saved on the tag.** `Tradition.Copy()` lists its fields by hand, and every current caller copies a known tradition onto an item, so a tag added that way starts fed. Keep the timer out of `SameAs`, so a hungry tag still matches its tradition. Reforging the tag off loses the timer. If runic-traditions 02 is done, save the timer the way it saves growth.
- **One kill hook.** Runic 02 builds a prefix on `Pawn.Kill(DamageInfo? dinfo, Hediff exactCulprit)` that finds the killer's weapon as `LostEffects.WeaponWith` does and credits the kill only if the victim ends up dead. If it is done, feed the weapon from that prefix. If not, add the prefix as Runic 02 describes, so Runic 02 can join it. Unlike Runic growth, any victim counts here.

## Acceptance criteria

- [ ] A hit with a fed Lifedrain weapon heals the wielder by the expected share; a hungry one heals nothing.
- [ ] Any kill with the weapon, an animal included, resets the timer to 10 days.
- [ ] After 10 days without a kill the weapon is hungry and the wielder has −3 mood; a kill ends both.
- [ ] The timer survives a change of wielder and a save and reload.
- [ ] No letter or alert is sent for the toll.
