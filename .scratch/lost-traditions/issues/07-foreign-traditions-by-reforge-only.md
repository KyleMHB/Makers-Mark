# 07: Foreign traditions go on only by reforging

**Status:** ready-for-agent

**Blocked by:** None (can start immediately)

**Recommended model:** sonnet

**Spec:** [Lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-lost-traditions.md), with the matching decisions in the [Maker's Mark spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark.md) (Traditions and master craftsmen) and the [colony speciality spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-colony-speciality.md) (The colony speciality). Idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26).

**What to build:** A colony master's craft carries only the colony's own specialities, current and former, and never a learned faction tradition. Today `MasterCrafting` (in `ColonyTraditions.cs`) adds every known tradition that fits, strongest first. Limit it to the colony's own. Learned faction traditions then go on colony gear only by reforging, each using up a seal, as reforging already works. This changes released behaviour.

Gear a faction makes still carries that faction's own tag; `GearTagger` is unchanged. Tags already on items in existing saves stay. Update the Dev Tests cases that expect a master's craft to carry a learned faction tradition, and add a CHANGELOG entry saying that learned specialities are now added by reforging only. Update the same claim wherever it appears:

- In game: the craft license description in `Defs/LicenseDefs.xml` ("a colony master can then give its trait to the gear they make") and `MakersMark_MasterJoinerText` in `Languages/English/Keyed/MakersMarkMasters.xml` ("they can give its trait to the gear they make"). Say that masters reforge gear with the trait. Update their Chinese and Russian translations to match.
- Public text: `About/About.xml` ("Your own masters craft with the specialities you know"), `steam-description.md` ("any master in your colony crafts with it") and `README.md` ("Only colony masters craft with the specialities the colony knows").

## Acceptance criteria

- [ ] A colony master's craft in the colony speciality's category carries the colony tag; a craft in a learned faction tradition's category carries no faction tag.
- [ ] A former colony speciality still goes on at craft.
- [ ] Reforging a learned faction tradition onto colony gear still works and uses up a seal.
- [ ] Faction-made gear (raiders, traders, settlements) still carries its faction's tag.
- [ ] A save with tagged colony gear loads with every tag intact.
- [ ] No in-game or public text still says masters apply learned specialities when crafting, in English, Chinese or Russian.
