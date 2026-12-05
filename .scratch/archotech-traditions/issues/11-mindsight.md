# 11: Mindsight

**Status:** ready-for-agent

**Blocked by:** 01, ancient-traditions 05 and 10 (the shot report postfix, with Ignores cover and Clear sight)

**Recommended model:** sonnet

**Spec:** [Archotech lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-archotech-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`. This effect was agreed on 2026-12-05, after the spec, and is recorded in the doc's Archotech pool.

**What to build:** An eighth Archotech tradition and its effect. A Rifle def with Mindsight: the weapon aims at the target's mind, so cover, weather and smoke don't spoil a shot at anything that has one, and it gains nothing against a target that doesn't.

- **The effect** joins the `ShotReport.HitReportFor` postfix that Ancient 05 and 10 build. When `verb.EquipmentSource` has Mindsight and the target has a mind, do what Ignores cover does (zero `coversOverallBlockChance`, clear `covers`) and what Clear sight does (set `factorFromWeather` and `factorFromCoveringGas` to 1, raise a negative `offsetFromDarkness` to 0).
- **A mind** means a pawn that is not a mechanoid and whose `PsychicSensitivity` is above zero: the same test Psychic daze uses for immunity in 05. Share that check. Against mechanoids, psychically deaf pawns, turrets and buildings the weapon shoots as any rifle does.
- **Not a stronger Ancient effect.** It is two Ancient effects at once on a narrower set of targets, which is why it is the Archotech one. An item can't carry it twice, and with Ignores cover or Clear sight on the same pawn nothing adds up: the factors are already at their best.
- **The same limit as Ignores cover:** a wall or sandbag in the bullet's path can still stop it. The card must not promise shooting through walls.
- Write the def as 01 writes its six: a name and lore that fit archotech design, a 25–30% range and 4 fragments. 01 already has a Rifle def with Psychic daze, so give this one a different stat; `MakersMark_Bow_Range` also rolls on Rifles.
- `Fits` accepts Mindsight on Rifle only. Give it info card text and add a rated row to the doc's Current traditions table. English keys only.

## Acceptance criteria

- [ ] Against a human behind sandbags in rain, the weapon's shot report shows no cover or weather penalty.
- [ ] Against a mechanoid or a psychically deaf pawn in the same spot, the report shows both penalties.
- [ ] A shot through blind smoke at a pawn with a mind has no gas penalty.
- [ ] The def loads without config errors, with and without DLCs, and the info card shows the effect.
