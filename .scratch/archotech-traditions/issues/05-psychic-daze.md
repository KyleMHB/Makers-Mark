# 05: Psychic daze

**Status:** ready-for-agent

**Blocked by:** 01

**Recommended model:** sonnet

**Spec:** [Archotech lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-archotech-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** The Psychic daze effect for weapons.

- A hit with the weapon has a chance, about 15% multiplied by the target's `PsychicSensitivity`, to give the target a new mild hediff: consciousness −25% for about 20 seconds. All numbers in XML, beside the other effect settings.
- A new daze refreshes the timer and never stacks.
- Mechanoids and pawns with zero psychic sensitivity are immune.
- It's an offset, not a cap, so a healthy pawn is never downed by it. Don't use vanilla `PsychicShock`, which caps consciousness at 10% and downs the target.
- The info card line names the effect and its chance, as the other hit effects do.
- Put the immunity check where 06's Psychic ward can add to it.

**Shared helpers:** Call `LostEffects.ShowLanded` (lost-effect-rules 02) on a new daze, not on a refresh.

## Acceptance criteria

- [ ] With the chance set to 1 in dev mode, a hit dazes a pawn that has psychic sensitivity; a mechanoid or a psychically deaf pawn gets nothing.
- [ ] A second hit refreshes the daze and doesn't stack it.
- [ ] A healthy pawn stays standing while dazed; the daze ends after its time.
- [ ] The daze hediff survives a save and reload.
