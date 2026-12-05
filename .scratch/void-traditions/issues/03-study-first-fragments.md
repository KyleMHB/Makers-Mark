# 03: Void first fragments from studying anomalies

**Status:** ready-for-agent

**Blocked by:** 01

**Recommended model:** sonnet

**Spec:** [Void lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-anomaly-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** Studying an anomaly can turn up a Void first fragment.

- **The hook.** Each completed study session on a thing with vanilla's `CompStudiable` (contained entities, obelisks, the golden cube, the monolith, monolith fragments) rolls for a first fragment. Find the vanilla call that marks a session done and the anomaly knowledge it gave.
- **The chance** is a setting per point of knowledge, in XML next to the existing chain settings, so high-knowledge anomalies find one sooner. Start at a value that makes a fragment likely within a few weeks of steady study, and note it for playtesting.
- **Only Void.** The roll draws from unstarted Void traditions only, and only when one exists, Anomaly content is enabled and the 30-day cooldown shared with the other flavours has passed.
- The fragment appears next to the studier as a found fragment, so its letter is sent and its quest starts.

## Acceptance criteria

- [ ] A study session can drop a Void first fragment and start its quest; with the chance set to 1 in dev mode, every eligible session does.
- [ ] Inside the shared cooldown, with no unstarted Void tradition, or under "Anomaly incidents disabled", study drops nothing and doesn't error.
- [ ] A study roll never drops an Ancient, Runic or Archotech fragment.
- [ ] Study of a non-anomaly (a plain research project) never rolls.
