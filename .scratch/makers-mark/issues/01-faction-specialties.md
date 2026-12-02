# 01: Faction specialties

**Status:** ready-for-agent

**Blocked by:** Maker Record 01

**Recommended model:** sonnet

**Spec:** [Maker's Mark spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Depends on the Maker Record library (`E:\Coding\MakerRecord`); "Maker Record NN" refers to its tickets.

**What to build:** Set up the Maker's Mark mod, depending on Maker Record. Weapons and apparel sort automatically into categories (Blade, Blunt, Bow, Pistol, Rifle, Shotgun, Heavy; Armour, Clothing, Headgear, Utility) from their stats, with an XML override. At world generation some factions roll a specialty and a trait within it under the era rule. The faction's info tab shows the specialty and trait.

## Acceptance criteria

- [ ] Every vanilla weapon and apparel item lands in a sensible category; an XML override moves an item to another category.
- [ ] Factions only roll categories with items at or below their tech level; tribes never get Rifle (harness case across vanilla factions and one modded faction).
- [ ] Each specialist faction's trait is a +10-15% percentage bonus to one stat relevant to its category.
- [ ] The faction info tab shows specialty and trait.
- [ ] Specialties survive save and reload.
