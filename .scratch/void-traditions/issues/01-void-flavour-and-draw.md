# 01: Void traditions exist with Anomaly

**Status:** ready-for-agent

**Blocked by:** runic-traditions 01 (the flavour field it adds)

**Recommended model:** sonnet

**Spec:** [Void lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-anomaly-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** The Void flavour joins the flavours Runic 01 adds, and Void traditions come into worlds that run Anomaly with its content enabled.

- **One flavour mechanism.** Add Void to the flavour Runic 01 introduces; don't add a second mechanism. A Void def has a bespoke effect and a rolled 20–25% bonus, like an Ancient def, so the Ancient config checks apply to it.
- **Loading.** Void defs load only with Anomaly, through `MayRequire`. Without Anomaly, nothing Void exists and nothing errors.
- **The draw.** A world draws 1–2 Void traditions, without repeats, separately from its other flavours, but only when the Anomaly playstyle enables Anomaly content (Standard or Ambient horror, not "Anomaly incidents disabled"). A save that has none drawn yet draws them on its next load that meets those conditions, once.
- **Keep it out of the other flavours' rolls.** The ancient-danger loot roll, hacked terminals and, once Runic 04 adds it, the relic hunt never draw a Void tradition. Its only source is 03.
- **The six defs:** Blade and Blunt (Lifedrain), Pistol and Rifle (Agony), Armour and Clothing (Regrowth; the Clothing def is a cult robe). Each has a name, lore and a stat that fit dark study, and three fragments. Add the three effects to `LostEffect` with no behaviour yet, and let `LostEffects.Fits` accept each only on its categories. Their behaviour comes in 05–07.
- **The chain** runs on the existing machinery: fragments, site, holder, study and reforging. Reforging still takes a relic part until 02.
- **Anomaly removed** from a save: Void tags and drawn Void traditions load without errors and go quiet.

This ticket doesn't change the first-fragment sources (that's 03), so test the chain with the existing dev actions.

## Acceptance criteria

- [ ] With Anomaly, the six Void defs load without config errors. Without it, none load and the other flavours' defs are unchanged.
- [ ] A new world with Anomaly content enabled draws 1–2 Void traditions alongside the other flavours, no def twice. Under "Anomaly incidents disabled", or without Anomaly, it draws none.
- [ ] A save with no Void traditions draws them once on its first load with Anomaly content enabled.
- [ ] An ancient danger's loot roll and a hacked terminal never drop a Void fragment.
- [ ] Through dev actions, a Void tradition runs from first fragment to a reforged item that shows its bonus and effect name on the info card.
- [ ] A save with Void tags loads without errors after Anomaly is turned off.
- [ ] Drawn Void traditions survive a save and reload.
