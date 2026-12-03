# Maker's Mark

Some factions are known for their craft. At world generation a faction may become a specialist in one kind of gear, such as blades, rifles or armour, and roll a trait within it, for example +15% armour penetration. The faction's info card shows both.

Weapons and apparel sort into categories from their stats: Blade, Blunt, Bow, Pistol, Rifle, Shotgun and Heavy for weapons, Armour, Clothing, Headgear and Utility for apparel. A faction only specialises in a category that has items at or below its tech level, so tribes never become rifle experts.

Specialist factions tag the gear they make with their tradition, keep named master craftsmen, and sell licenses and seals. A colony learns a tradition from a captured master or a license, and a colony master can reforge gear with it. The remaining planned work is listed in `.scratch/makers-mark/issues`.

## Installation

Copy the mod folder into `RimWorld/Mods`. Requires Harmony and [Maker Record](https://github.com/KyleMHB/Maker-Record). Supports RimWorld 1.6 and 1.7.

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

`None` takes the item out of every tradition. Unique (Odyssey) and persona (Royalty) weapons never take faction traditions.

### Add a trait

A specialist faction rolls one `MakersMark.CraftBonusDef` that lists its category. See `Defs/CraftBonusDefs.xml`. A trait changes one stat by 10-15%.

### Licenses

A craft license teaches the colony one faction's tradition when used. Specialist factions' traders offer it through `MakersMark.StockGenerator_License`, added to every trader kind by `Patches/LicenseStock.xml`; its `chance` is the share of stock generations that include one. The chance that a quest reward from a specialist faction includes a license is `questRewardChance` on the license def (`Defs/LicenseDefs.xml`). To sell something else from specialist traders, subclass `StockGenerator_Specialist`.

### Seals and reforging

A colony master reforges gear by adding a known tradition, or replacing a tag, and spends one seal of that faction. `MakersMark.FactionSeals.Make` is the one way to make a seal; call it from any new source. Traders sell seals through `MakersMark.StockGenerator_Seal` (`Patches/SealStock.xml`). The other sources are quest rewards, visitor gifts, hostile masters and raid leaders, and attacked settlements. Their chances and counts are on `MakersMark.CompProperties_Seal` in `Defs/SealDefs.xml`; set a chance to 0 to turn a source off. Reforging costs are the `Reforging` tunables.

### Modded factions

A faction specialises if it is humanlike, is not hidden or temporary, and declares a tech level.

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
