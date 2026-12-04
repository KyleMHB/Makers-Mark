# Changelog

<!-- Agent read route: read only the newest relevant release; locate older versions by searching `^## ` headings. -->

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
