# Changelog

<!-- Agent read route: read only the newest relevant release; locate older versions by searching `^## ` headings. -->

## Unreleased

### Added

- Lost traditions are crafts no faction teaches any more. Each is split into two to four fragments. The first lies in an ancient danger or comes from a hacked ancient terminal. Picking it up sends a letter and starts a quest. Each fragment between the first and the last lies in its own ancient site with a guarding threat, and each one you bring home points to the next. The fragment before the last shows which settlement holds the last. Its trader sells it for 1,500 silver, or you can raid the settlement. If the holder is lost, the fragment moves to another settlement of its faction or to a new site, and the quest follows it.
- With all of a tradition's fragments on your map, any colonist can study them at a research bench. The better the bench, the shorter the study, and progress is kept if the work stops. Finishing teaches the tradition to your colony.
- Reforging a lost tradition onto gear costs an ancient relic part in place of a seal. Parts turn up in ancient dangers and in the ancient sites the quest sends you to.
- Each lost tradition gives gear an effect besides its trait. Apparel gets slower wear (30% less damage taken and less deterioration), self-repair (1% of hit points an hour) or 50% more carrying, both per hauling trip and in the inventory and on caravans. Weapons get 25% more damage to mechanoids or to animals, wounds that bleed 50% more, or hits that stagger the target for 3 seconds. The stagger also lands on targets too big for a bullet to stagger. A creature bigger than a person recovers sooner, and a thrumbo is staggered for under a second. Effects show on the item's info card.
- Added item art for lost tradition fragments, a torn piece of an old diagram, and for ancient relic parts, a worn blue-green hinge.

### Changed

- A colony master's craft now carries only the colony's own specialities, the current one and any former ones. Traits your colony learned from other factions are no longer added to new gear. You now add them by reforging, which uses up one of that faction's seals as before. Gear a faction makes still carries its own trait, and tags already on your gear stay.
- A trait no longer goes on gear it cannot change. A ring takes no insulation trait and a top hat takes no armour trait, from a faction's craft, a colony master's craft or a reforge. Tags already on gear stay. If you placed a reforge order before this version for a trait that would do nothing, masters skip it until you cancel it.
- New factions are less likely to specialise in a category with few items at their tech level, and a faction's trait is always one that changes some of that gear. Specialities already rolled in a save stay as they are.
- A faction from another mod now leans towards the gear its own pawns carry, as the vanilla factions lean towards theirs. Its most-carried weapon category and apparel category are up to four times likelier.
- Ranged weapons sort better across mods. Thrown weapons from before gunpowder, such as shuriken and throwing axes, count as Bow, and so does the nerve spiker. A long burst alone no longer makes a gun Heavy, so tommy guns and light assault rifles are Pistol or Rifle. Single-beam weapons such as the beam graser are sorted by weight and range, which makes the graser a Rifle. Tags already on these weapons stay, but new traits follow the new category.

## 0.3.0 - 2026-12-04

### Added

- Every colony can now earn a speciality of its own. On the first day of a new game, or the first time a save loads with this version, a letter offers the founding quest. You pick a gear category and name a crafter who isn't a master yet.
- The founding quest has three goals, met in any order: the candidate reaches Crafting 14, crafts 12 items at Excellent or better in the category, and crafts a Masterwork or Legendary in it. Progress shows in the Quests tab, such as "Blades: 7/12 items at Excellent or better". Items made before the candidate reached Crafting 14 count.
- Once the goals are met, a judge visits for three days to inspect the colony's work. The judge is a master from a non-hostile specialist faction, otherwise an elder of a non-hostile faction, or a wanderer with no faction if every faction is hostile. Host them and keep them safe. If the judge dies, is captured, turns hostile or leaves early, a new judge comes 15 days later and the goals stay met.
- When the judge leaves satisfied, the candidate becomes a master craftsman and you pick the colony's trait from the category's traits. Its size rolls once within the trait's range. The colony's speciality shows on its faction info. Gear a colony master crafts in the category carries the colony's trait, at any tech level, and colony masters reforge with it without a seal.
- The trait picker can be closed and reopened from the quest. It also lets you decline the category. Declining fails the quest, takes back the master trait and starts a new founding quest from nothing. If the new master is lost before picking, only declining is left.
- If the candidate dies, is kidnapped, banished or leaves the colony, the quest asks for a successor, and you can switch candidate at any time from the Quests tab. The item count carries over. Crafting 14 and the masterpiece must be the successor's own. A rescued candidate can be named again.
- After the founding, while the colony has fewer than three masters, a journeyman quest offers to train another. It has the same goals in any category you pick, with no visit, and the colony keeps its speciality. Recruited masters from other factions count towards the three.
- A year after the founding, a letter says the speciality can be changed. A change quest, started from the Quests tab or the known specialities window, asks a colony master for 12 Excellent-or-better items and a masterpiece in any category, the current one included, followed by a judge's visit. You then pick a new trait. The old speciality stays usable as a former speciality at two thirds of its size, rounded down, and gear already made keeps the trait it has. Failing or declining keeps the current speciality.
- With Makers and Takers, a candidate whose ideoligion has the Self-made meme needs 8 items instead of 12.
- With Makers and Takers and a primary ideoligion that loves Self-made gear, the candidate can hold a proving ritual in place of the judge's visit. The better the ritual, the likelier it succeeds: about 30% at the lowest quality and 80% at the highest. A failed ritual reopens the stage after 15 days. The ritual is added to the ideoligion automatically and is absent without Makers and Takers.
- Chinese (Simplified) and Russian translations cover all the new text.

### Changed

- A trait your colony learns from a faction now reaches your colony's era. Colony masters can craft or reforge it onto gear up to the most advanced tech level your colony has researched, not only up to the faction's own. A medieval faction's armour trait goes on marine armour once you research spacer tech. Factions' own gear still carries their trait only at or below their tech level.

## 0.2.1 - 2026-12-04

### Fixed

- Gear is reforged only at a bench or spot that can craft it, so a rifle needs a machining table and no longer goes to a smithy. Loot-only gear can still be reforged at a smithy, machining table or tailoring bench. With no suitable bench, the Reforge window names the benches the gear needs.
- In the Reforge window, a repeat note such as "(counts 50%)" no longer runs into the seal count, and a slot being replaced shows its old and new trait in full.
- The Reforge window shows attack speed and fire rate as the change, such as "none → +12%". Before, it showed the cooldown going down, as in "100% → 88%", which read as slower.

## 0.2.0 - 2026-12-04

### Changed

- The Reforge button opens a window in place of a menu. Every trait slot is listed on the left, free and filled, and each can be given a speciality from the list on the right: a free slot gets a new trait and a filled one has its trait replaced. Picking a speciality moves on to the next empty slot, and a cross clears a slot's pick. One order covers all the picks, and a master reforges them one job at a time, each at full cost. A pick still waiting for its seal doesn't hold up the others. Specialities are grouped by the stat they change, with the strongest shown on each group's line, a search box, a "Can reforge now" filter and sorting by stat or strength. Each row shows its faction's seals in the colony, and rows that can't be reforged now are greyed out with the reason in a tooltip. A speciality picked for one slot is not offered for another, as gear takes one trait from each faction. A repeat of a stat the gear already has is marked with how much of it counts.
- The window shows the item's icon and traits, each slot as a card with its faction's icon in the faction's colour, and the item's current values for the stats on offer. Each row has the faction's icon, a bar for where the trait falls in its range, the seal count and a short reason when it can't be reforged now. The strongest speciality that can be reforged now is marked, and goes in the first free slot when the window opens. Filter and sort are remembered between openings.
- The window previews all the picks together in the item's real values, such as "Range 34.6 → 36.3 (+12% → +17.6%)", in green for a gain and red for a loss, counting how repeats on one stat shrink. Hovering over a row previews it in the selected slot without picking it. Beside the buttons, one Requirements list shows a master craftsman, the nearest ready bench (such as "Fueled smithy"), the material and the seals with what the colony has, each with a green tick or a red cross, and the total work as time. Rows that can be reforged now say "Available".
- Hovering a speciality the colony has no seal for says where that faction's seals come from: its traders and quests, gifts once allied, or its masters, raid leaders and settlements while hostile. A coloured mark on each faction's icon shows whether it is hostile, neutral or an ally.
- Under "Current values" each stat has a bar split by the traits that make it up, in their factions' colours and sized by how much each counts. While a choice is previewed the bar shows the result, with the new trait in gold and a tick where the stat stands now, and a trait a pick would overwrite is struck through in red on its slot.
- Gear with a reforge order keeps its Reforge button. The window opens with the order's picks in their slots, shows the order in a banner with a Cancel order button, and its main button becomes Change order. Orders in saves from 0.1.0 load as one pick. Enter places or changes the order.
- When no other known speciality fits the gear, the window says how the colony learns more: craft licenses, captured masters a warden talks to, and masters who join.

## 0.1.0 - 2026-12-03

### Added

- Weapons and apparel sort into categories from their stats: Blade, Blunt, Bow, Pistol, Rifle, Shotgun and Heavy, and Armour, Clothing, Headgear and Utility. A def extension moves any item to another category.
- At world generation about 60% of factions become specialists in one category and roll a trait of 10-15% to one stat. A faction can only roll a category that has items at or below its tech level, so tribes never roll Rifle.
- The faction's info card shows its speciality and trait.
- Specialities are saved with the world. Factions added mid-game, or to an older save, roll the same way.
- Gear a specialist faction makes, in its speciality and at or below its tech level, carries the speciality's trait. The trait changes the item's stat and is saved with the item. The info card lists an item's traits on one line under the maker; clicking it shows which faction's speciality each came from. Unique and persona weapons take no trait.
- Each specialist faction keeps one to three named master craftsmen, with the master craftsman trait and high Crafting. The trait is never earned. Gear the faction makes in its speciality names one of its masters as the maker, and its masters can turn up in its raids and trader caravans. World-pawn cleanup keeps them.
- When a master dies, joins another faction or is taken prisoner, their faction trains a replacement about a year later, up to its usual number. A released master goes back to their faction's roster.
- A defeated faction keeps no masters. World-pawn cleanup no longer keeps its former masters, and items that name them keep their maker and traits.
- A faction added during play gets its speciality and masters right away.
- A specialist faction's traders sometimes sell a craft license (6% of stock generations by default), and its quest rewards sometimes include one (4%). Using the license teaches the colony that faction's speciality, with or without a master in the colony. A license for a speciality the colony already knows is never offered. Both rates are set in XML.
- A very rare wandering master craftsman asks to join the colony, and a specialist faction's trade caravan sometimes (3% by default) brings one of its masters to hire or buy like a slave. Either way the master teaches the colony their speciality the moment they join, and they leave their faction's roster, which then trains a replacement. Both rates are set in XML.
- A friendly specialist faction's traders sometimes sell its seals, one to three at a time (35% of stock generations by default). Seals of different factions never stack. A hostile faction's traders sell none.
- A colony master can reforge a piece of gear that takes traits at a smithy, machining table or tailoring bench. Reforging adds the trait of a speciality the colony knows to a free trait slot, or replaces a chosen trait. It costs materials, work and one seal of that faction. It is refused without a seal or a master, on unique and persona weapons, and for gear above the faction's tech level.
- Seals also come from quest rewards of a specialist faction (8%), from the gifts of a visiting allied specialist (35%), from a hostile specialist's masters and raid leaders (60% and 25%), who drop them when they fall, and from attacked specialist settlements (60%). A faction that is always hostile can only be reached through the last two. All rates are set in XML.
- A faction's type tilts what it specialises in: tribes favour bows, blades, blunt weapons and clothing, pirates and outlanders favour guns, and the Empire and Traders Guild favour blades, rifles and armour. A faction can still only roll what its tech level allows, and specialities already rolled in a save stay. A faction def can carry an affinity extension to set its own favourites.
- Reforging can overwrite a filled trait slot even when the gear has a free one. Any bench that carries the reforge bench extension can be used, so modded smithies and tailoring benches can opt in.
- Hovering over gear with traits, such as a row in a pawn's Gear tab, shows its traits on one line, as the info card does.
- The melee damage per second and armour penetration breakdowns on the info card name the traits their figures include. Before, a damage, attack speed or penetration trait changed those numbers without saying so.

### Changed

- Seals no longer come from the gifts of friendly factions that are not allies, and an attacked settlement drops seals only when its faction is hostile.
- A colony master crafting with several known specialities picks one per different stat first, so a two-slot item gets two stats instead of two repeats of one.
- A released master goes back to their roster without pushing it past its cap: if a replacement was already made, the newest replacement leaves the roster.
- A master the colony holds prisoner can still teach their speciality after their faction is defeated.
- An enslaved master rejoins their faction's roster when emancipated, and walks home to that faction instead of staying in yours. Imprisoning an enslaved master also hands them back to their faction's roster, as a held prisoner.
- Seals have new art and lie on the map at half their old size.
- The craft license and the reforge command have new art, and a license lies on the map at a little over half a cell.

### Fixed

- Gear stamped just after a faction is defeated no longer names its masters.
- A master taken for a raid or caravan group is returned to the world even if generating that group fails.
