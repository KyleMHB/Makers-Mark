# 01: Archotech traditions exist in every world

**Status:** ready-for-agent

**Blocked by:** runic-traditions 01 (the flavour field it adds)

**Recommended model:** sonnet

**Spec:** [Archotech lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-archotech-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** The Archotech flavour joins the flavours Runic 01 adds, and every world, with or without DLCs, draws exactly one Archotech tradition.

- **One flavour mechanism.** Add Archotech to the flavour Runic 01 introduces, as Void 01 does; don't add a second mechanism. An Archotech def has a bespoke effect and a rolled bonus, like an Ancient def, so the Ancient config checks apply, with a 25–30% range.
- **Fragments.** Archotech defs default to 4 fragments. A def with fewer than 3 is a config error, so the chain always has a guarded site to hold its persona core (04).
- **Loading.** Archotech defs need no DLC.
- **The draw.** A world draws exactly one Archotech tradition, separately from its other flavours. A save that has none drawn yet draws one on its next load, once, even if it already drew its other flavours and has their chains in progress. Since no DLC gates it, every existing save gets one; its other draws and chains must be left as they were.
- **Keep it out of the other flavours' rolls.** The ancient-danger loot roll, hacked terminals and, once Runic 04 adds it, the relic hunt never draw the Archotech tradition. Its only source is 03.
- **The six defs**, one per Archotech effect. Each has a name, lore and a stat that fit archotech design, and 4 fragments:
  - Rifle, with Psychic daze.
  - Blade, with Psychic panic.
  - Headgear, with Psychic attunement.
  - Headgear, with Calm mind.
  - Armour, with Psychic ward.
  - Utility, with Soothe aura.

  Follow `docs/lost-traditions.md`: no category repeats a trait and effect pair, and add a rating row for each def. Ask the user before keeping one you'd rate weak.
- **Effects.** Add the six effects to `LostEffect` with no behaviour yet, and let `LostEffects.Fits` accept each only on its categories, as listed in `docs/lost-traditions.md`. Psychic daze fits weapons, attunement and ward fit apparel, panic fits Rifle and Blade, Soothe aura fits Headgear, Armour and Utility, and Calm mind fits Headgear. Their behaviour comes in 05–08.
- **The chain** runs on the existing machinery: fragments, sites, holder, study and reforging. Reforging takes a relic part until 02, and sites keep the stash threat until 04.

This ticket doesn't add the first-fragment source (that's 03), so test the chain with the existing dev actions.

## Acceptance criteria

- [ ] The six Archotech defs load without config errors, with and without DLCs. A def with 2 fragments is a config error.
- [ ] A new world draws exactly one Archotech tradition alongside the other flavours, no def twice.
- [ ] An existing save with Ancient chains in progress draws exactly one Archotech tradition on its first load, once, and its Ancient traditions and chains are unchanged.
- [ ] An ancient danger's loot roll and a hacked terminal never drop an Archotech fragment.
- [ ] Through dev actions, the Archotech tradition runs from first fragment to a reforged item that shows its 25–30% bonus and effect name on the info card.
- [ ] The drawn Archotech tradition survives a save and reload.
