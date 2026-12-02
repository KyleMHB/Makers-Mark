# 11: Removal and release check

**Status:** ready-for-agent

**Blocked by:** 01-10, Maker Record 01-03

**Recommended model:** sonnet

**Spec:** [Maker's Mark spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Depends on the Maker Record library (`E:\Coding\MakerRecord`); "Maker Record NN" refers to its tickets.

**What to build:** Prepare both mods for release: removal behaviour, performance and translations.

## Acceptance criteria

- [ ] A save with Maker's Mark removed loads and plays: errors are logged for missing comps and traits, tagged items lose their bonuses, seals disappear (harness case).
- [ ] The harness `perf` batch passes, and `release-check` reports every `perf.*` case passed.
- [ ] English, Simplified Chinese and Russian have zero untranslated and outdated strings in both mods.
