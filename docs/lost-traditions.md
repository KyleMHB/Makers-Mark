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
  rifle's. A stagger effect has to beat that: the lost one lasts 180 ticks and ignores size.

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
