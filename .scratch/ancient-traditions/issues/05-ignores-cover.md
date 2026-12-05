# 05: Ignores cover

**Status:** ready-for-agent

**Blocked by:** None (can start immediately)

**Recommended model:** sonnet

**Spec:** [Lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-lost-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`, which holds the effect pool, the design rules and the planned traditions. Read the doc before writing a def.

**What to build:** The Ignores cover effect for Rifles and Pistols, and its tradition: Overwatch Geometry (Rifle,
`MakersMark_Bow_Range`, 20–25%). Shots from the weapon are never thrown off by the target's cover.

- **Where cover comes in.** `ShotReport.HitReportFor(Thing caster, Verb verb, LocalTargetInfo target)` fills the private
  struct fields `covers` and `coversOverallBlockChance`. `Verb_LaunchProjectile.TryCastShot` then sends the shot into a
  cover thing when `Rand.Chance(PassCoverChance)` fails.
- **The patch.** A postfix on `HitReportFor` with `ref ShotReport __result`: when `verb.EquipmentSource` has the effect, set
  `coversOverallBlockChance` to 0 and clear `covers`, through `AccessTools.FieldRefAccess`. The targeting tooltip and the
  AI's target scoring read the same report, so they agree with the real roll.
- **The limit.** A projectile can still strike a wall or sandbag in its path through `Projectile.CheckForFreeIntercept`.
  The effect removes the miss into cover, not the obstacle. Word the card so it doesn't promise shooting through walls.
- 10 patches the same method. Build the postfix so a second effect can join it.

**For each effect:** add it to `LostEffect`, let `LostEffects.Fits` accept it only on the categories named here, give it an info card label, value and description in the English Keyed file, and keep its size as a constant beside the others in `LostEffects`. **For each def:** write the name and lore to fit the mechanics (the name here is a suggestion), pick 2–4 fragments, mark the effect Built in the doc's pool, and add a rated row to its Current traditions table. Chinese and Russian come in 12.

Game facts were read from the decompiled 1.7 `Assembly-CSharp.dll` on 2026-12-05.

## Acceptance criteria

- [ ] Against a target behind sandbags, the weapon's shot report shows no cover penalty, and the tooltip's hit chance matches.
- [ ] The same shot from a weapon without the effect still shows the penalty.
- [ ] The def loads without config errors and the info card shows the effect.
