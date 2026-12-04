# 06: The settlement holding the third fragment

**Status:** ready-for-agent

**Blocked by:** 05

**Recommended model:** opus

**Spec:** [Lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-lost-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** Picking up the second fragment moves the quest on and reveals a faction settlement holding the third. Pick any non-player faction with a settlement in range, weighted towards hostile ones. The colony can attack the settlement and find the fragment there, or buy it from the settlement's trader at a price set in XML.

Each lost tradition exists once, so the third fragment must never be lost. If the settlement is destroyed by anyone, abandoned, or its faction is wiped out, the quest moves the fragment to a new site: the settlement's ruins or another base of the same faction, and otherwise a new site. The quest says where it went.

## Acceptance criteria

- [ ] Picking up the second fragment reveals the holder settlement.
- [ ] Attacking the settlement yields the third fragment; buying it from the settlement's trader works too.
- [ ] Destroying the settlement or its faction before the fragment is taken moves the fragment to a new site, and the quest points to it.
- [ ] With all three fragments, the study from ticket 04 can start.
- [ ] The holder and a moved fragment survive a save and reload.
