# 01: A pawn has an effect once

**Status:** ready-for-agent

**Blocked by:** None (can start immediately). Ancient-traditions 02 (Wielder melee dodge) and ancient-rebalance 03 (Windwright's Draw) use the lookup this ticket builds; if either is built first, it adds the wielded lookup as written here and this ticket switches the rest over to it.

**Recommended model:** sonnet

**Spec:** [Lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-lost-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`, "Rules for new effects", agreed on 2026-12-05: a wearer or wielder effect counts once per pawn.

**What to build:** One lookup that answers "does this pawn have effect X" across the weapon they wield and the apparel they wear, as a yes or no. Every effect that changes the pawn's own stats or state reads it, so two items with the same effect never add up.

**Where the rule already holds today:**

- `LostEffects.Has` stops at the first matching tag, so two lost traditions with the same effect on one item count once (the effects batch's Once case checks it).
- `LostEffects.Worn` is a yes or no over all worn apparel, so two worn pieces with More carrying give x1.5, not x2.25.
- `LostEffects.WeaponWith` works on one hit from one weapon. Hit effects are not pawn effects, and rule 1 doesn't touch them.
- `StatPart_LostCarry` reads `req.Thing`, the pawn whose stat it is, so one pawn's gear never changes another pawn's stat.

**Where it would break:** the planned effects that a pawn can get from both hands and body. The doc lists Wielder melee dodge (Blade, Blunt) and Wearer melee dodge (Armour, Utility), and Wielder and Wearer pain threshold, as separate rows. Built as two enum values with two StatParts, a pawn holding a dodge blade and wearing dodge armour would get both bonuses.

**The lookup:**

- `LostEffects.Wielded(pawn, effect)`: true when `pawn.equipment?.Primary` has the effect. Only the primary weapon counts, not a weapon in the inventory. This is the "wielded-effect lookup" ancient-traditions 02 asks for; build it here.
- `LostEffects.OnPawn(pawn, effect)`: `Wielded` or `Worn`, a yes or no. Null-safe for a pawn without equipment or apparel trackers, like `Worn`.
- Switch `StatPart_LostCarry` and `Patch_MassUtility_Capacity_MoreCarry` to `OnPawn`. Nothing changes in play, since `Fits` keeps More carrying off weapons, but every pawn effect then reads the same lookup.
- Keep `Worn` and `Wielded` public: an effect that must come from one place only (Deflects shots, Shroud) may still call them.
- Doc comment on `OnPawn` says it is the one place a pawn effect is looked up, and why: the rule in the doc.

**Wielder and wearer variants are one effect.** Recommended: one enum value per pawn stat, named for what it does and not for the slot (`MeleeDodge`, `PainThreshold`), with `Fits` accepting it on both the weapon and the apparel categories. One value read through `OnPawn` makes rule 1 hold by construction, gives the stat explanation one line, and needs one set of Keyed strings. Two values would need every StatPart to remember to check both. Label it for both uses ("Melee dodge"); the card's description can say "the wielder or wearer". The doc keeps its two rows, since they record which categories the effect fits; add a note under "Rules for new effects" that a wielder and a wearer effect on the same stat are one `LostEffect` value.

**For planned tickets:** every StatPart or patch on a pawn's own stat or state reads `OnPawn` (or `Worn`/`Wielded` where the effect fits one side only), never its own loop over gear. An effect that reaches other pawns, such as Soothe aura, gives each affected pawn the effect once however many wearers are near, and is not an item stat offset that would add up per item.

Game facts were read from the decompiled 1.7 `Assembly-CSharp.dll` on 2026-12-05.

## Acceptance criteria

- [ ] `OnPawn` is true for a pawn whose primary weapon has the effect, true for one wearing apparel with it, and false once both are removed.
- [ ] A colonist wearing two pieces with More carrying has x1.5 carrying capacity and caravan capacity, not x2.25, and each explanation shows the lost tradition line once.
- [ ] A colonist wielding a weapon tagged with Porter's Frame Standard (a test item; `Fits` doesn't allow it in play) and wearing apparel with it also has x1.5, not x2.25. The effects batch's `Make` adds a tag without checking `Fits`, so this is writable.
- [ ] No pawn effect has its own loop over a pawn's apparel or equipment; the self-repair sweep, which mends items, is not a pawn effect and stays as it is.
- [ ] The doc's "Rules for new effects" says how wielder and wearer variants are built, and the effects batch passes.
