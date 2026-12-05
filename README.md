# Maker's Mark

Some factions are known for their craft. At world generation a faction may take a speciality in one kind of gear, such as blades, rifles or armour, with a trait for it, for example +15% armour penetration. The faction's info card shows both. What a faction specialises in depends on its tech level and its type: tribes lean toward bows, blades and clothing, pirates and outlanders toward guns, the Empire toward blades and armour.

Weapons and apparel sort into categories from their stats: Blade, Blunt, Bow, Pistol, Rifle, Shotgun and Heavy for weapons, Armour, Clothing, Headgear and Utility for apparel. A faction only specialises in a category that has items at or below its tech level, so tribes never become rifle experts.

Gear a specialist makes carries its speciality's trait, and every weapon and piece of apparel shows who made it. Quality sets how many traits an item holds, from one at Normal and below to four at Legendary. The info card lists them on one line; click it to see which faction each came from. Traits on different stats apply in full, and repeats on one stat shrink to half and then a quarter.

Each specialist keeps one to three named master craftsmen as real pawns. They appear in its raids and caravans, and a faction trains a replacement about a year after losing one. A colony learns a faction's speciality by capturing a master and talking with them over a few days, by using a license from the faction's trader, or by a rare quest reward. A master who joins the colony teaches theirs at once. Masters turn up through a rare wandering master quest and as caravan hires.

Only colony masters reforge gear with the specialities the colony knows. They do it at a bench or spot that can craft the gear, adding the trait of a known speciality to a free slot or overwriting a filled one. A reforge costs materials, work time and one seal of that faction. Seals come from friendly traders, quest rewards, gifts from allies, and hostile masters, raid leaders and attacked settlements.

Learned specialities, traits and item records stay when a faction is destroyed or a master dies. Removing the mod from a save is not supported, but the save still loads and plays: traits and seals stop working and the missing comps log errors.

## Installation

Copy the mod folder into `RimWorld/Mods`. Requires Harmony and [Maker Record](https://github.com/kylosu/Maker-Record). Supports RimWorld 1.6 and 1.7.

## For modders

### Move an item to another category

Gear sorts automatically. If an item lands in the wrong category, add `MakersMark.GearCategoryExtension` to its def, or patch it onto a def from another mod. `Patches/GearCategoryOverrides.xml` shows the patch.

```xml
<modExtensions>
  <li Class="MakersMark.GearCategoryExtension">
    <category>Rifle</category>
  </li>
</modExtensions>
```

`None` takes the item out of every speciality. Unique (Odyssey) and persona (Royalty) weapons never take faction traits.

### Add a trait

A specialist faction rolls one `MakersMark.CraftBonusDef` that lists its category. See `Defs/CraftBonusDefs.xml`. A trait changes one stat by 10-15%.

### Licenses

A craft license teaches the colony one faction's speciality when used. Specialist factions' traders offer it through `MakersMark.StockGenerator_License`, added to every trader kind by `Patches/LicenseStock.xml`; its `chance` is the share of stock generations that include one. The chance that a quest reward from a specialist faction includes a license is `questRewardChance` on the license def (`Defs/LicenseDefs.xml`). To sell something else from specialist traders, subclass `StockGenerator_Specialist`.

### Seals and reforging

A colony master reforges gear by adding the trait of a known speciality, or replacing a trait, and spends one seal of that faction. `MakersMark.FactionSeals.Make` is the one way to make a seal; call it from any new source. Traders sell seals through `MakersMark.StockGenerator_Seal` (`Patches/SealStock.xml`). The other sources are quest rewards, gifts from allies, hostile masters and raid leaders, and attacked settlements. Their chances and counts are on `MakersMark.CompProperties_Seal` in `Defs/SealDefs.xml`; set a chance to 0 to turn a source off. Reforging costs are the `Reforging` tunables.

### Modded factions

A faction specialises if it is humanlike, is not hidden or temporary, and declares a tech level. To make some categories likelier for it, add `MakersMark.SpecialtyAffinityExtension` to its FactionDef with a `favoured` list and an optional `weight` (default 4). `Patches/SpecialtyAffinity.xml` does this for the vanilla factions. Without one, a faction leans towards the gear its pawn kinds carry. The mod counts the gear that matches their weapon and apparel tags, and the weapon category and apparel category with the most matches are up to four times likelier. A faction with no pawn kinds, or none that match, rolls on tech level alone.

### Reforging benches

Gear is reforged at a bench or spot with a recipe that makes it, so a rifle needs a machining table. Gear that no recipe makes falls back to the benches whose def carries `MakersMark.ReforgeBenchExtension`. `Patches/ReforgeBenches.xml` adds it to the vanilla smithies, machining table and tailoring benches; copy the operation for a modded bench.

## Building from source

```
dotnet build Source/MakersMark.csproj -c Release
dotnet build Source/MakersMark.csproj -c Release -p:RimWorldVersion=1.6
```

The build references Maker Record's DLL from `E:\Coding\MakerRecord` by default; set `-p:MakerRecordRoot=...` if it lives elsewhere. `deploy.ps1` builds for 1.6 and 1.7 and copies the mod into the game's `Mods` folder. Run `git config core.hooksPath .githooks` once per clone.

## License

Released under the **GNU General Public License v3.0**. See [`LICENSE`](LICENSE) for the complete terms.

Commercial use is allowed. Distributed modified versions must remain under GPLv3 and make corresponding source available as required by the license.

## Links

Support me on Ko-fi.

[![Support me on Ko-fi](https://img.shields.io/badge/Support_me_on_Ko--fi-72a4f2?style=for-the-badge&logo=kofi&logoColor=white)](https://ko-fi.com/I7L525WMJ6)
