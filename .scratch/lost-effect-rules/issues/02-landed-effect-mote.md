# 02: A hit effect shows when it lands

**Status:** ready-for-agent

**Blocked by:** None (can start immediately). The planned hit effect tickets (ancient-traditions 01, 03 and 09, void-traditions 05 and 10, archotech-traditions 05 and 07) call this ticket's helper if it exists; if one is built first, it adds the helper as written here.

**Recommended model:** sonnet

**Spec:** [Lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-lost-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`, "Rules for new effects", agreed on 2026-12-05: a hit effect shows when it lands, with a mote or a combat log line.

**What to build:** One helper the hit effects call to show that a lost tradition did something, with a cooldown so a burst doesn't stack text, and the built Stagger wired to it.

**A text mote, not a combat log line.** Vanilla shows its own per-hit outcomes with a text mote and no log line: "Headshot" (`DamageWorker_AddInjury`), "Dodge" (`Verb_MeleeAttack`), "Adapted" (`StunHandler`), "Resisted" and "Immune" (psycasts). A mote is one call with a Keyed string, which the mod's translation files already handle. A log line (`Find.BattleLog.Add(new BattleLogEntry_Event(...))`) would need a `RulePackDef` per effect like Core's `Event_Stun`, translated through DefInjected, and the entry saves that def into the save file. Where vanilla already logs the event (EMP's stun in ancient-rebalance 02), that counts and no mote is added.

**The helper,** `LostEffects.ShowLanded(Pawn target, LostEffect effect)`, on the pawn the effect landed on:

- **Visibility.** `MoteMaker.ThrowText(Vector3, Map, string, Color, float)` checks only `InBounds`: it fails on a null map and spawns a mote on a map the player isn't viewing. Fog is only checked when drawing (`ThingOverlays` skips fogged cells). So the helper does nothing unless the target is spawned, `ShouldSpawnMotesAt(map)` is true for its position (current map, in bounds) and the cell isn't fogged.
- **Where.** At `target.DrawPos`, white, default fade, as "Resisted" does.
- **Cooldown.** One mote per target pawn and effect every 180 ticks (3 seconds at normal speed). `Mote_Text` stays solid for 2.2 real seconds (`realTime` in Core's XML), so at normal speed this keeps one line on screen at a time; at 3x a little overlap is fine. The cooldown stays in game ticks, so a batch can test it. Vanilla has no rate limit, but its motes are occasional; an LMG burst with a 15% Deflects shots chance, or a pistol re-staggering every hit, would stack several lines over one pawn. Start the cooldown only when a mote is thrown. Keep the last-shown ticks in `LostEffectsSweep` (an unsaved field, so a loaded game starts empty), keyed by the pawn's `thingIDNumber` and the effect, and keep the constant beside the others in `LostEffects`.
- **Text.** `MakersMark_LostEffect_<Effect>_Mote`, built from the enum name as `Label()` builds its key, in `Languages/English/Keyed/MakersMarkLostTraditionEffects.xml`. Short, like vanilla's: "Staggered", "Deflected", "Spared". English only; Chinese, Russian and the changelog line for the Stagger mote come in ancient-traditions 12.
- The helper costs nothing on a hit where no effect landed: the hit patches call it only after the effect did something.

**Which effects show.** A hit effect that lands on a chance or changes the target's state shows a mote; a flat bonus on every qualifying hit doesn't, because a mote on every hit tells the player nothing and the info card already names it. Add this as one sentence under the doc's rule.

- **Built, wired now:** Stagger. Vanilla's `StaggerHandler.StaggerFor` shows nothing (only `Notify_BulletImpact` spawns an effecter, for races that define one). It returns a bool the current postfix drops; show the mote when it returns true.
- **Built, no mote:** Bleed, Mechanoid damage, Animal damage.
- **Planned, mote:** Merciful (when it spares a pawn), Deflects shots, Opening shot (the boosted hit), Marked and Agony (the first application, not a refresh or stack), Psychic daze (a new daze), Psychic panic (when panic starts, unless vanilla already shows a mote or message for it; not checked).
- **Planned, no mote:** Insectoid and Big game damage, Wounds hurt more, Lifedrain, Shots never hit allies, and the stat and shot-report effects (Ignores cover, Clear sight, Mindsight, Hunted animals don't turn on you). EMP on hit is shown by vanilla.

Game facts were read from the decompiled 1.7 `Assembly-CSharp.dll` and Core's XML on 2026-12-05.

## Acceptance criteria

- [ ] A wounding hit from a Stagger weapon on a pawn in view shows one "Staggered" text mote over it.
- [ ] A second Stagger hit on the same pawn within 3 seconds shows no new mote; one after 3 seconds does. Another pawn hit in the same second gets its own.
- [ ] A hit on a pawn in a fogged cell, or on a map the player isn't viewing, throws no mote and doesn't start the cooldown; an unspawned pawn gives no error.
- [ ] Bleed, Mechanoid damage and Animal damage hits throw no mote.
- [ ] The mote text comes from the English Keyed file; no English is hard-coded.
- [ ] The doc's "Rules for new effects" says which hit effects show a mote.
- [ ] The effects batch passes, including its hit-patch timing budget.
