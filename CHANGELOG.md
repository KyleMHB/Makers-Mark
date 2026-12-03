# Changelog

<!-- Agent read route: read only the newest relevant release; locate older versions by searching `^## ` headings. -->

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
