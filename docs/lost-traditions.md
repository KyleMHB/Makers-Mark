# Designing lost traditions

Read this before adding a lost tradition or changing one's category, trait, effect or percent range in
`1.7/Defs/LostTraditions/LostTraditionDefs.xml`. A lost tradition is a rare reward, so every one should be worth chasing.
The first set was built for lore and an even spread of effects, and 7 of its 12 traditions had to be rebalanced.

## Rules

Design the mechanics first, then write the lore to fit them.

1. **The trait matters in most colonies, most of the time.** Core combat stats qualify: damage, armour penetration,
   accuracy, range, sharp or blunt armour, attack speed, move speed. A situational stat (heat armour, cold or heat
   insulation, carrying capacity) needs a wider percent range or an effect that makes up for it.
2. **The effect works during the gear's normal use.** `LostEffects.Fits` enforces the weapon or apparel split, and a
   mismatch is a config error. Within that split, prefer the effect a player will notice: self-repair and slower wear
   on gear that gets hit, hit effects on weapons that hit often.
3. **No category repeats a trait and effect pair.** Two traditions in one category should play differently.
4. **Every tradition rates strong or middling in the table below.** Add a row for each new tradition. Ask the user
   before shipping one you would rate weak.

## Game facts behind the effects

These were checked against the 1.7 game code. The Templates repository's
`tools/rimworld-dev-tests/docs/game-facts.md` names the methods.

- Equipped weapons take no damage when they're used. They lose hit points only on the ground, to rot, fire and
  explosions. Worn apparel takes damage whenever its armour absorbs a hit.
- Gear mass counts only towards caravan and transport loads and a pawn's carrying capacity. It doesn't slow the pawn.
- Vanilla staggers a target for 95 ticks on melee hits, explosions, and bullets whose stopping power reaches the
  target's body size. A human (size 1) is staggered by the revolver, LMG, bows, bolt-action and sniper rifles and the
  shotgun (stopping power 1 to 3), but not by bullets left at the default 0.5, such as the autopistol's and the assault
  rifle's. A stagger effect has to beat that: the lost one lasts 180 ticks and lands on any size, but shortens above body size 1
  (a thrumbo, size 4, gets 45 ticks). At full length, three stagger revolvers kept a manhunting thrumbo from ever reaching
  them; run `makersmark-staggerplay` after changing the stagger.

## Effect pool

The effects a lost tradition def can name, agreed with the user on 2026-12-05. A def picks one from its flavour's pool and its
category's fit. Effects marked "built" exist in `LostEffect`. The rest are agreed but not built yet: each hook marked "check"
must be read in the 1.7 game code before its ticket is written. Runic traditions have no bespoke effect.

An effect is left out of the pool when it only raises a stat a faction trait already rolls (`Defs/CraftBonusDefs.xml`):
damage, armour penetration, accuracy, cooldown, warmup, range, the three armour types, insulation, carrying capacity and move
speed. A lost tradition must do something factions can't, not the same thing at a bigger size.

### Ancient weapons

| Effect | Size | Fits | Hook | State |
|---|---|---|---|---|
| Mechanoid damage | +25% | any weapon | | Built |
| Animal damage | +25% | any weapon | | Built |
| Stagger | 180 ticks | any weapon | `StaggerHandler.StaggerFor` | Built |
| Bleed | +50% bleed rate | any weapon | | Built |
| Big game damage | +35% against big animals | Rifle | as Animal damage, limited by body size, with the threshold in XML (check) | Agreed |
| Insectoid damage | +25% | Blade, Blunt, Shotgun, Heavy | as Mechanoid damage (check) | Agreed |
| Entity damage | +25% | any weapon | Anomaly pawns; the def needs `MayRequire` on Anomaly (check) | Agreed |
| EMP on hit | an extra EMP hit | Rifle, Heavy, Blunt | Core EMP damage (check) | Agreed |
| Wounds hurt more | more pain per wound | Pistol, Bow | the injury's pain, tied to the weapon that made it (check whether an injury knows more than the weapon def) | Agreed |
| Hunted animals don't turn on you | no revenge on a hit | Bow | the animal's revenge chance on damage (check) | Agreed |
| Shots never hit allies | | Heavy, Shotgun, Rifle | the friendly-fire intercept chance (check) | Agreed |
| Ignores cover | | Rifle, Pistol | the cover chance in `ShotReport` (check) | Agreed |
| Wielder melee dodge | | Blade, Blunt | the wielder's `MeleeDodgeChance` (check) | Agreed |
| Wielder pain threshold | | any weapon | the wielder's `PainShockThreshold` (check) | Agreed |
| Faster skill learning | more Shooting or Melee XP | any weapon | the skill's learn factor (check) | Agreed |

Big game damage stacks with Animal damage: they are different effects, so a big animal hit by a weapon with both takes both.

### Ancient apparel

| Effect | Size | Fits | Hook | State |
|---|---|---|---|---|
| Slower wear | −30% damage taken | any apparel | `ArmorUtility.ApplyArmor` | Built |
| Self-repair | 1% of hit points an hour | any apparel | | Built |
| Less mass | −20% | any apparel | `MassUtility.GearMass` | Built |
| Never flinches | shorter staggers | Armour, Headgear | the wearer's `StaggerDurationFactor` | Agreed |
| Wearer pain threshold | | Armour, Headgear | `PainShockThreshold` (check) | Agreed |
| Wearer melee dodge | | Armour, Utility | `MeleeDodgeChance` (check) | Agreed |
| Faster healing | | Clothing | `InjuryHealingFactor`, `ImmunityGainSpeed` (check) | Agreed |
| Work speed | | Clothing, Utility | `GeneralLaborSpeed` (check) | Agreed |
| Better trade and recruiting | | Headgear, Clothing | `SocialImpact`, `TradePriceImprovement` (check) | Agreed |
| Rest or hunger | slower hunger or faster rest | Clothing | `RestRateMultiplier`, `HungerRateMultiplier` (check) | Agreed |
| Deflects shots | a small chance to stop a projectile | Armour | new code, like a weaker shield belt (check) | Agreed |
| Gas immunity | | Headgear | Biotech tox gas; the def needs `MayRequire` on Biotech (check) | Agreed |

### Archotech

Psychic only, with no DLC needed and no stronger copy of an Ancient effect. See the
[Archotech spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-archotech-traditions.md).

| Effect | Fits | Hook | State |
|---|---|---|---|
| Psychic daze | weapons | a new mild consciousness hediff | Specced |
| Psychic attunement | apparel | `PsychicSensitivity` | Specced |
| Psychic ward | apparel | drone thoughts, daze and psychic shock | Specced |
| Psychic panic | Rifle, Blade | a small chance, scaled by the target's psychic sensitivity, of Core `PanicFlee` (check) | Agreed |
| Soothe aura | Headgear, Armour, Utility | a mood lift for colonists near the wearer, like the psychic soother (check) | Agreed |
| Calm mind | Headgear | a higher mental break tolerance through `MentalBreakThreshold` (check) | Agreed; Archotech only, so no Ancient tradition repeats it |

### Left out

- Wear, repair and mass effects on weapons, because equipped weapons don't wear and mass doesn't slow anyone.
- Mood on kill.
- Fire on hit, which burns the colony's own base.
- Lifesteal, healing on kill and instant-kill chances.
- Infection and dismemberment, which matter after the fight, mostly to prisoners.
- Slow on hit, which repeats Stagger.
- No mood penalty for tattered apparel, which Self-repair already covers.
- For Archotech: berserk on hit, which is as swingy as psychic shock, and psyfocus or neural heat effects, which need Royalty.

## Current traditions

| Tradition | Category | Trait | Effect | Rating |
|---|---|---|---|---|
| Ironclad Protocol | Armour | Sharp armour | Slower wear | Strong |
| Sunplate Ceramic | Armour | Blunt armour | Slower wear | Strong |
| Crown of the Watch | Headgear | Blunt armour | Self-repair | Strong |
| Weave of the Long Night | Clothing | Cold insulation | Self-repair | Middling: the trait depends on the biome |
| Porter's Frame Standard | Utility | Move speed | Less mass | Middling: the effect is small |
| Edge of the Last Foundry | Blade | Damage | Bleeding wounds | Strong |
| Hullbreaker Cadence | Blunt | Damage | Mechanoid damage | Strong |
| Windwright's Draw | Bow | Range | Animal damage | Middling: animals are only some fights |
| Quiet Sidearm Pattern | Pistol | Accuracy | Stagger | Middling: short-range accuracy only helps up close |
| Hunter-Killer Doctrine | Rifle | Accuracy | Mechanoid damage | Strong |
| Breacher's Spread | Shotgun | Damage | Stagger | Strong |
| Siege-Gun Lattice | Heavy | Armour penetration | Mechanoid damage | Strong |
