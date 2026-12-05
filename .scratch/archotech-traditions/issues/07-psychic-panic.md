# 07: Psychic panic

**Status:** ready-for-agent

**Blocked by:** 01

**Recommended model:** sonnet

**Spec:** [Archotech lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-archotech-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** The Psychic panic effect for Rifles and Blades.

- A hit has a small chance, set in XML and multiplied by the target's `PsychicSensitivity`, to put the target in Core's `PanicFlee` mental state.
- Mechanoids and pawns with zero psychic sensitivity are immune, as for daze.
- **Check first** that `PanicFlee` can be started on a hostile raider mid-fight in 1.7, that the raider leaves the map or recovers cleanly, and that it doesn't start on a pawn already in a mental state.
- The info card line names the effect and its chance.

**Shared helpers:** Call `LostEffects.ShowLanded` (lost-effect-rules 02) when panic starts, unless vanilla already shows something for it.

## Acceptance criteria

- [ ] With the chance set to 1 in dev mode, a hit sends a hostile humanlike fleeing; a mechanoid or psychically deaf pawn is unaffected.
- [ ] A fleeing raider leaves or recovers without errors.
- [ ] A pawn already in a mental state isn't given a second one.
