# 08: A fully awakened item earns a name

**Status:** ready-for-agent

**Blocked by:** 02, 03

**Recommended model:** sonnet

**Spec:** [Runic lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-runic-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`. This was agreed on 2026-12-05, after the spec, and is recorded in the doc under Runic. It replaces the spec's "The label doesn't change."

**What to build:** When a Runic tag reaches its cap, the item gets a generated name, such as "Oathbreaker (steel longsword)". The name changes no numbers.

- **Making the name.** In 02's awakening method, call `NameGenerator.GenerateName(RulePackDef rootPack, Predicate<string> validator, ...)` with a new RulePackDef of the mod's. It may include Core's `NamerAnimalUtility` for syllables and person names; don't include `NamerWeaponBladelink`, which is Royalty's. Its words should fit carved stones and sagas. The rule strings are translated through DefInjected, so no English is in code.
- **Not `CompGeneratedNames`.** It is Core code but only Royalty's bladelink weapons use it, it names the item when it is made, and its `GenerateName` hard-codes the `r_weapon_name` keyword.
- **Where it lives.** A string on the Runic tag (`Tradition`), saved with it and null until awakening, so it is lost when the tag is reforged off, like growth. A tag that is already awakened in a save from before this ticket gets its name on load.
- **The label.** Override `ThingComp.TransformLabel` on `CompMakerTags`. `ThingWithComps.LabelNoCount` and `GetCustomLabelNoCount` pass the label through each comp's `TransformLabel`. Build it with a Keyed format string, so translators can put the name where their language needs it.
- **Relics keep their name.** Relics need Ideology, as Runic does, so a reforged relic is a real case. `Precept_Relic.TransformThingLabel`, reached through `CompStyleable`, replaces the label with the relic's name. When the item's `StyleSourcePrecept` is a relic, leave the label alone and show the Runic name only on the info card. Persona and unique weapons never take tags, so `CompGeneratedNames` never meets this.
- The awakening letter names the item by its new name. The info card's tag line shows the name.

**Check first:** `MakerTagComps` appends `CompMakerTags` to the end of `def.comps`, so its `TransformLabel` runs after `CompStyleable`'s. Confirm that order on a relic in game.

Game facts were read from the decompiled 1.7 `Assembly-CSharp.dll` and Royalty's `MeleeBladelink.xml` on 2026-12-05.

## Acceptance criteria

- [ ] An item that reaches its cap gets a name, shown in its label, the letter and the info card. Its bonus is unchanged.
- [ ] The name survives a save and reload and a change of owner.
- [ ] Reforging the Runic tag off removes the name; awakening again later gives a new one.
- [ ] A relic that awakens keeps its relic label and shows the Runic name on the card.
- [ ] The RulePackDef's rules can be translated through DefInjected, and the label format is a Keyed string.
