# 01: Runic traditions exist with Ideology

**Status:** ready-for-agent

**Blocked by:** None (can start immediately)

**Recommended model:** sonnet

**Spec:** [Runic lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-runic-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** A lost tradition gets a flavour, Ancient or Runic, and the Runic flavour comes into worlds that run Ideology.

- A Runic def has no bespoke effect. Instead of a rolled size, it sets a fixed start (10%) and cap (30%). The config checks accept that for Runic defs and keep their current rules for Ancient ones.
- Runic defs load only with Ideology. Without it, nothing Runic exists and nothing errors.
- A world draws 1–2 Runic traditions, without repeats, separately from its 2–4 Ancient ones. A save that has none drawn yet draws them on its next load with Ideology active, even if it already drew its Ancient ones. That covers saves from before this feature and turning Ideology on mid-save.
- Write the six Runic defs: two Blade, Blunt, Bow, Headgear and Armour (a shield-wall war-coat). Each has a name, lore and a stat that fit the old ways, and a fragment count like the Ancient defs. Write the war-coat's lore around the blows it turns aside and the Bow's around kills at long range, since those are the deeds they grow by (06 and 07). Leave the deed field to those tickets.
- A Runic chain runs on the existing machinery through fragments, sites, holder, study and reforging with a relic part. The new tag sits at its start bonus. Growth comes in 02 and 03.
- If Ideology is removed from a save, its Runic tags and drawn Runic traditions load without errors and go quiet.

This ticket doesn't change the first-fragment sources (that's 04), so test the chain with the existing dev actions.

## Acceptance criteria

- [ ] With Ideology, the six Runic defs load without config errors. Without it, none load and the Ancient defs are unchanged.
- [ ] A new world with Ideology draws 1–2 Runic and 2–4 Ancient traditions, no def twice. Without Ideology it draws only Ancient ones.
- [ ] A save that already drew its Ancient traditions draws Runic ones on its first load with Ideology, once.
- [ ] Through dev actions, a Runic tradition runs from first fragment to a reforged item, which shows its start bonus on the info card.
- [ ] A save with Runic tags loads without errors after Ideology is turned off.
- [ ] Drawn Runic traditions survive a save and reload.
