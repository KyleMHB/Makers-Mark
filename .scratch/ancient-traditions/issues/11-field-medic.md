# 11: Field medic

**Status:** ready-for-agent

**Blocked by:** None (can start immediately)

**Recommended model:** sonnet

**Spec:** [Lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-lost-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`, which holds the effect pool, the design rules and the planned traditions. Read the doc before writing a def.

**What to build:** The Field medic effect for Utility gear, and its tradition: Stretcher-Bearer's Rig (Utility,
`MakersMark_Utility_CarryingCapacity`, 25–35%). A doctor wearing it tends a patient who is not in a bed as if they were in a
good one.

- **Where tend quality is worked out.** `TendUtility.CalculateBaseTendQuality(Pawn doctor, Pawn patient, float
  medicinePotency, float medicineQualityMax)` takes the doctor's `MedicalTendQuality`, multiplies by the medicine, adds the
  patient's bed's `MedicalTendQualityOffset` when there is a bed, then clamps to the medicine's maximum. The three-argument
  overload calls it, and so does every real tend.
- **The patch.** A postfix on the four-argument overload: when the patient is not null, has no current bed, and the doctor
  wears the effect, add 0.10 and clamp again to `medicineQualityMax`. Check that 0.10 matches the hospital bed's offset in
  Core's XML and use that figure.
- A StatPart on `MedicalTendQuality` won't do, because it can't see the patient.
- The patient is null in the game's debug tables; skip those.
- Self-tending counts when the wearer is not in a bed.
- The wider range is for the carrying capacity trait, which the doc rates situational.

**For each effect:** add it to `LostEffect`, let `LostEffects.Fits` accept it only on the categories named here, give it an info card label, value and description in the English Keyed file, and keep its size as a constant beside the others in `LostEffects`. **For each def:** write the name and lore to fit the mechanics (the name here is a suggestion), pick 2–4 fragments, mark the effect Built in the doc's pool, and add a rated row to its Current traditions table. Chinese and Russian come in 12.

Game facts were read from the decompiled 1.7 `Assembly-CSharp.dll` on 2026-12-05.

## Acceptance criteria

- [ ] A doctor wearing the rig tends a patient on the ground at a higher quality than without it, by the stated amount and never above the medicine's maximum.
- [ ] Tending a patient in a bed is unchanged.
- [ ] The def loads without config errors and the info card shows the effect.
