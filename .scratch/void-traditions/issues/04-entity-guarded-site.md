# 04: Entities guard a Void chain's site

**Status:** ready-for-agent

**Blocked by:** 01

**Recommended model:** sonnet

**Spec:** [Void lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-anomaly-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** A Void chain's guarded site is guarded by Anomaly entities in place of the vanilla item stash threat.

- The lost chain quest picks site parts by the `ItemStashQuestThreat` tag (`LostChainDefs.xml`). For a Void tradition, guard the site with Anomaly's `Entities` faction using its vanilla pawn group kinds: shamblers, fleshbeasts, sightstealers, noctols or gorehulks, scaled by threat points.
- Check first whether a vanilla site part already spawns an `Entities` group outside its own quest. If not, add a Maker's Mark site part that does, loaded only with Anomaly.
- The site still holds the second fragment and the chance of relic parts, as now. Ancient chains keep the item stash threat.

## Acceptance criteria

- [ ] A Void chain's guarded site spawns hostile entities from one of the listed groups, and no item stash threat.
- [ ] The site's fragment and relic-part loot are unchanged.
- [ ] An Ancient chain's site is unchanged.
- [ ] Without Anomaly the new site part doesn't load and nothing errors.
