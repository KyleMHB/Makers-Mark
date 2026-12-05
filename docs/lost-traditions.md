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
- Carrying is two separate numbers. The `CarryingCapacity` stat (75) only sets how much one hauling trip moves
  (`Pawn_CarryTracker.MaxStackSpaceEver`, `HaulAIUtility`). Inventory and caravan capacity is `MassUtility.Capacity`,
  35 kg times body size, which never reads the stat. A carrying effect has to raise both to feel like carrying more.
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
| Hunted animals don't turn on you | no revenge on a hit | Bow | the animal's revenge chance on damage, or the wielder's `HuntingStealth` (check) | Agreed |
| Shots never hit allies | | Heavy, Shotgun, Rifle | the friendly-fire intercept chance (check) | Agreed |
| Ignores cover | | Rifle, Pistol | the cover chance in `ShotReport` (check) | Agreed |
| Wielder melee dodge | | Blade, Blunt | the wielder's `MeleeDodgeChance` (check) | Agreed |
| Wielder pain threshold | | any weapon | the wielder's `PainShockThreshold` (check) | Agreed |
| Faster skill learning | more Shooting or Melee XP | any weapon | the skill's learn factor (check) | Agreed |
| Merciful | enemies the weapon downs never die from the downing roll | Blunt | the death-on-downed chance for non-colonists in `Pawn_HealthTracker` (check) | Agreed |
| Opening shot | bonus damage against an unhurt target | Bow, Rifle | as Mechanoid damage, limited to a target with no injuries (check) | Agreed |

Big game damage stacks with Animal damage: they are different effects, so a big animal hit by a weapon with both takes both.

### Ancient apparel

| Effect | Size | Fits | Hook | State |
|---|---|---|---|---|
| Slower wear | −30% damage taken | any apparel | `ArmorUtility.ApplyArmor` | Built |
| Self-repair | 1% of hit points an hour | any apparel | | Built |
| More carrying | +50% | any apparel | the wearer's `CarryingCapacity` and `MassUtility.Capacity` | Built; replaced less mass (−20%), which barely mattered |
| Never flinches | shorter staggers | Armour, Headgear | the wearer's `StaggerDurationFactor` | Agreed |
| Wearer pain threshold | | Armour, Headgear | `PainShockThreshold` (check) | Agreed |
| Wearer melee dodge | | Armour, Utility | `MeleeDodgeChance` (check) | Agreed |
| Faster healing | | Clothing | `InjuryHealingFactor`, `ImmunityGainSpeed` (check) | Agreed |
| Work speed | | Clothing, Utility | `GeneralLaborSpeed` (check) | Agreed |
| Better trade and recruiting | | Headgear, Clothing | `NegotiationAbility`, which recruiting reads, and `TradePriceImprovement`, capped at 0.395 | Agreed |
| Rest or hunger | slower hunger or faster rest | Clothing | `RestRateMultiplier`, `HungerRateMultiplier` (check) | Agreed |
| Deflects shots | a small chance to stop a projectile | Armour | new code, like a weaker shield belt (check) | Agreed |
| Gas immunity | | Headgear | the wearer's `ToxicEnvironmentResistance`, a Core stat that also covers toxic fallout and rot stink, plus `GasUtility.IsAffectedByExposure` for Biotech tox gas; no DLC needed | Agreed |
| Fireproof | the wearer can't be set alight | Armour | the wearer's `Flammability`, or the fire attach check (check) | Agreed |
| Clear sight | no accuracy penalty from darkness, weather or smoke | Headgear | the lighting, weather and gas factors in `ShotReport` (check) | Agreed |
| Field medic | better tend quality away from a bed | Utility | the wearer's `MedicalTendQuality` (check) | Agreed |
| Sure-footed | terrain doesn't slow the wearer | Utility | the terrain path cost in the pawn's move cost (check) | Agreed; no tradition uses it yet |

### Runic

Runic traditions keep no bespoke effect. Two variations on growth, agreed with the user on 2026-12-05 and now in the Runic spec, are
ticketed in `.scratch/runic-traditions/issues/` (02 counts deeds per def; 06 hits absorbed, 07 long-range kills, 08 the name).
Kills are counted in a `Pawn.Kill` prefix, absorbed hits in a patch on the private `ArmorUtility.ApplyArmor`; the name comes
from the mod's own RulePackDef through `NameGenerator`, not `CompGeneratedNames`.

- **What counts as growth can differ by def.** The Armour war-coat grows with the hits its armour absorbs, and the Bow with
  kills made at long range, in place of the default days worn and kills.
- **A fully awakened item earns a generated name.** It changes no numbers.

### Void

Loaded only with Anomaly. Each effect has one fixed toll. See the
[Void spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-anomaly-traditions.md).

| Effect | Toll | Fits | Hook | State |
|---|---|---|---|---|
| Agony | Unease | Pistol, Rifle | a psychic pain hediff | Ticketed |
| Lifedrain | Otherworldly hunger | Blade, Blunt | | Ticketed |
| Regrowth | Pull | Armour, Clothing | | Ticketed |
| Unblinking | Unease | Headgear | on the gear sweep, `BecomeVisible` on hostile pawns near the wearer that are `IsPsychologicallyInvisible` | Ticketed |
| Marked | Otherworldly hunger | Shotgun, Bow | a hit target takes 15% more damage from everyone for 5 seconds, through a hediff that raises `IncomingDamageFactor` | Ticketed |
| Shroud | Pull | Utility | no dark mood thought (`ThoughtWorker_Dark`), no dark speed penalty (`StatPart_Glow`) and no harm from unnatural darkness; aim is left out, since darkness only changes it through Ideology precepts | Ticketed |

### Archotech

Psychic only, with no DLC needed and no stronger copy of an Ancient effect. See the
[Archotech spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-archotech-traditions.md).

| Effect | Fits | Hook | State |
|---|---|---|---|
| Psychic daze | weapons | a new mild consciousness hediff | Specced |
| Psychic attunement | apparel | `PsychicSensitivity` | Specced |
| Psychic ward | apparel | drone thoughts, daze and psychic shock | Specced |
| Mindsight | Rifle | ignores cover and darkness against a target with psychic sensitivity, and does nothing against mechanoids, in the shot report postfix Ignores cover and Clear sight share | Ticketed |
| Psychic panic | Rifle, Blade, Pistol | a small chance, scaled by the target's psychic sensitivity, of Core `PanicFlee` (check) | Agreed |
| Soothe aura | Headgear, Armour, Utility | a mood lift for colonists near the wearer, like the psychic soother (check) | Agreed |
| Calm mind | Headgear | a higher mental break tolerance through `MentalBreakThreshold` (check) | Agreed; Archotech only, so no Ancient tradition repeats it |

### Rules for new effects

- **A wearer or wielder effect counts once per pawn.** Dodge, pain threshold and the like don't add up across several items
  carrying the same effect.
- **A hit effect shows when it lands,** with a mote or a combat log line, so the player sees what the tradition did.

### Not yet shaped

Agreed as directions on 2026-12-05, with no effect or tradition written yet:

- Vanilla stats nothing touches: arrest success, tame chance, toxic resistance, caravan speed and aiming delay.
- Conditional bonuses: while no ally is adjacent, or on the first shot after standing still.

### Left out

- Wear, repair and carrying effects on weapons, because equipped weapons don't wear and are not worn.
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
| Porter's Frame Standard | Utility | Move speed | More carrying | Strong: faster hauling and bigger caravans in any colony |
| Edge of the Last Foundry | Blade | Damage | Bleeding wounds | Strong |
| Hullbreaker Cadence | Blunt | Damage | Mechanoid damage | Strong |
| Windwright's Draw | Bow | Range | Animal damage | Middling: animals are only some fights |
| Quiet Sidearm Pattern | Pistol | Accuracy | Stagger | Middling: short-range accuracy only helps up close |
| Hunter-Killer Doctrine | Rifle | Accuracy | Mechanoid damage | Strong |
| Breacher's Spread | Shotgun | Damage | Stagger | Strong |
| Siege-Gun Lattice | Heavy | Armour penetration | Mechanoid damage | Strong |

## Planned traditions

Agreed with the user on 2026-12-05 and not built. The new Ancient traditions are ticketed in
`.scratch/ancient-traditions/issues/`; the Void and Archotech additions in those flavours' own ticket folders. The changes to current traditions are ticketed in `.scratch/ancient-rebalance/issues/`.

### Changes to current traditions

| Tradition | Change | Why |
|---|---|---|
| Breacher's Spread | Stagger becomes Shots never hit allies | Shotguns already stagger a human in vanilla |
| Hullbreaker Cadence | Mechanoid damage becomes EMP on hit | Three of eight weapons had Mechanoid damage |
| Windwright's Draw | Animal damage becomes Hunted animals don't turn on you | Useful on every hunt, not only in animal fights |
| Weave of the Long Night | Range widens to 25–35%; Self-repair stays | Rule 1: cold insulation is situational |

### New Ancient traditions

| Category | Trait | Effect |
|---|---|---|
| Blade | Attack speed | Wielder melee dodge |
| Blunt | Armour penetration | Merciful |
| Bow | Aim time | Opening shot |
| Pistol | Fire rate | Wounds hurt more |
| Rifle | Range | Ignores cover |
| Rifle | Aim time | Big game damage |
| Shotgun | Fire rate | Insectoid damage |
| Heavy | Damage | Shots never hit allies |
| Armour | Heat armour | Fireproof |
| Armour | Sharp armour | Deflects shots |
| Headgear | Sharp armour | Clear sight |
| Headgear | Blunt armour | Gas immunity |
| Clothing | Heat insulation | Faster healing |
| Clothing | Cold insulation | Better trade and recruiting |
| Utility | Carrying capacity | Field medic |

### New traditions in the other flavours

| Flavour | Category | Effect |
|---|---|---|
| Void | Headgear | Unblinking |
| Void | Shotgun | Marked |
| Void | Utility | Shroud |
| Archotech | Pistol | Psychic panic |
| Archotech | Rifle | Mindsight |
