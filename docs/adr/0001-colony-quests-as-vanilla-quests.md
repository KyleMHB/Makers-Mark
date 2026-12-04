# Colony speciality quests are vanilla quests

Decided 2026-12-04 by the user, settling the spec's open question "Quest implementation".

The founding, journeyman and change quests are vanilla quests: a `QuestScriptDef` each, with custom `QuestPart`s for the goals, the candidate and successor, and the trait picker. They show in the Quests tab with vanilla accept and fail handling, and the judge's visit reuses vanilla's hospitality-style quest parts (`LordJob_VisitColony` and the visitor/lodger nodes).

The alternative was a custom tracker in a world component, with letters and a window opened from the colony's faction info. It would make state and saving simpler, but the quests would not appear in the Quests tab, where players look for goals and progress.

## Consequences

- Goal progress lives in quest part state and is saved with the quest; the colony tradition itself stays in `ColonyTraditions`.
- The offer on a new game or first load is a `GameComponent` that generates the founding quest once, not a storyteller incident.
- Successor, visit retry and pause rules are quest parts reacting to signals, so each later ticket adds parts rather than a new tracker.
