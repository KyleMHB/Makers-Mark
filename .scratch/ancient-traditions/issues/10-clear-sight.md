# 10: Clear sight

**Status:** ready-for-agent

**Blocked by:** 05 (the shot report postfix it joins)

**Recommended model:** sonnet

**Spec:** [Lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-lost-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`, which holds the effect pool, the design rules and the planned traditions. Read the doc before writing a def.

**What to build:** The Clear sight effect for Headgear, and its tradition: Stormwatch Visor (Headgear,
`MakersMark_Armour_Sharp`, 20–25%). The wearer shoots with no accuracy penalty from weather, smoke or darkness.

- **The factors,** all private fields on the `ShotReport` struct that `HitReportFor` returns:
  - `factorFromWeather`: the weather's accuracy multiplier, when shooter or target is unroofed.
  - `factorFromCoveringGas`: 0.7 when blind smoke lies on the line of fire.
  - `offsetFromDarkness`: an offset from the shooter's lit and dark accuracy stats. Only Ideology precepts and genes set
    those, so without Ideology darkness never affects aim.
- **The patch.** In 05's postfix, when the shooter (`verb.CasterPawn`) wears the effect, set the two factors to 1 and raise
  a negative `offsetFromDarkness` to 0. Leave a positive offset alone, so a darkness-loving ideoligion keeps its bonus.
- Vanilla's unique weapons have an `IgnoreAccuracyMaluses` trait that skips the weather and gas factors the same way.
- The card names weather and smoke first; darkness matters only to some ideoligions.
- It shares its trait with Ironclad Protocol's stat on a different category.

**For each effect:** add it to `LostEffect`, let `LostEffects.Fits` accept it only on the categories named here, give it an info card label, value and description in the English Keyed file, and keep its size as a constant beside the others in `LostEffects`. **For each def:** write the name and lore to fit the mechanics (the name here is a suggestion), pick 2–4 fragments, mark the effect Built in the doc's pool, and add a rated row to its Current traditions table. Chinese and Russian come in 12.

Game facts were read from the decompiled 1.7 `Assembly-CSharp.dll` on 2026-12-05.

## Acceptance criteria

- [ ] In rain or fog, the wearer's shot report has a weather factor of 1, and the same pawn without the headgear has the weather's penalty.
- [ ] A shot through blind smoke has no gas penalty for the wearer.
- [ ] A negative darkness offset becomes 0 for the wearer and a positive one is unchanged.
- [ ] The def loads without config errors and the info card shows the effect.
