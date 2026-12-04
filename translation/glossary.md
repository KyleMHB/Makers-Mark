# Maker's Mark translation glossary

Use these terms in every translation. Add a row before using a new recurring term.

Rows under "From vanilla" copy the game's own ChineseSimplified and Russian text, read on 2026-12-03 from the RimWorld 1.7 Core language archives in `Data/Core/Languages` (DefInjected StatDef labels). Rows under "Mod terms" are this mod's own choices.

## From vanilla

| English | ChineseSimplified | Russian | Source |
| --- | --- | --- | --- |
| carrying capacity | 携带能力 | грузоподъёмность | StatDef `CarryingCapacity.label` |
| move speed | 移动速度 | скорость передвижения | StatDef `MoveSpeed.label` |
| aim time | 瞄准时间 | время прицеливания | StatDef `AimingDelayFactor.label` |
| accuracy | 射击精度 | точность стрельбы | StatDef `ShootingAccuracyPawn.label` |
| sharp armour | 护甲 - 利器 | броня: проникновение | StatDef `ArmorRating_Sharp.label` (our label is lower case and standalone) |
| blunt armour | 护甲 - 钝器 | броня: удар | StatDef `ArmorRating_Blunt.label` |
| heat armour | 护甲 - 热能 | броня: нагрев | StatDef `ArmorRating_Heat.label` |
| cold insulation | 隔温 - 寒冷 | изоляция: холод | StatDef `Insulation_Cold.label` |
| heat insulation | 隔温 - 炎热 | изоляция: тепло | StatDef `Insulation_Heat.label` |
| mass | 重量 | масса | StatDef `Mass.label` |
| deterioration | 老化 | ветшание | StatDef `DeteriorationRate.label` (老化速率 / скорость ветшания) |
| research bench | 研究台 | стол для исследований | ThingDef `SimpleResearchBench.label` 基础研究台 / простой стол для исследований; `HiTechResearchBench.label` 高级研究台 / высокотехнологичный стол для исследований |
| ancient danger | 远古威胁 | древняя опасность | Keyed `LetterLabelAncientShrineWarning` |
| mechanoid | 机械族 | механоид | PawnKindDef / FactionDef labels |
| settlement | 定居点 | поселение | As in vanilla's world map. |
| trader | 商人 | торговец | As in vanilla. |

## Mod terms

| English | ChineseSimplified | Russian | Notes |
| --- | --- | --- | --- |
| faction | 派系 | фракция | As in vanilla. |
| speciality | 专长 | специализация | A faction's category and trait. What a colony learns from a master, license or quest. |
| trait (on an item, from a speciality) | 特质 | черта | Plural 特质 / черты. Not a pawn trait. |
| master craftsman | 工艺大师 | мастер-ремесленник | The trait and the person. |
| faction seal | 派系印章 | печать фракции | Item. "seal" alone is 印章 / печать. |
| craft license | 工艺许可证 | лицензия на ремесло | Item. "license" alone is 许可证 / лицензия. |
| reforge | 重铸 | перековка | Noun and verb; gerund 重铸中 / перековка. |
| gear | 装备 | снаряжение | Weapons and apparel together. |
| colony | 殖民地 | колония | |
| warden | 监管员 | надзиратель | A colonist working the Warden work type. |
| prisoner | 囚犯 | заключённый | |
| smithy | 铁匠台 | кузница | |
| slot (a trait slot) | 槽位 | ячейка | |
| order (a reforge order) | 订单 | заказ | What the Reforge window places; Cancel order 取消订单 / Отменить заказ. |
| available (can be reforged now) | 可用 | доступно | Row and group state in the Reforge window. |
| quest | 任务 | задание | As in vanilla's Quests tab. |
| candidate | 候选人 | кандидат | The crafter a colony quest names. |
| successor | 继任者 | преемник | A candidate named after the last was lost or switched. |
| judge | 评审 | судья | The visitor who inspects the colony's work. |
| elder | 长老 | старейшина | A faction elder sent as judge. |
| journeyman | 学徒工匠 | подмастерье | The quest that trains a further master. |
| body of work | 作品集 | собрание работ | The count of Excellent-or-better items. |
| masterpiece | 杰作 | шедевр | A Masterwork or Legendary item. |
| Excellent / Masterwork / Legendary | 极佳 / 大师级 / 传奇级 | отлично / шедевр / легенда | Vanilla `QualityCategory_*` keys. |
| Crafting (skill) | 手工 | Ремесло | Vanilla SkillDef `Crafting.label`. |
| category (gear category) | 类别 | категория | |
| former speciality | 旧专长 | прежняя специализация | "(former)" is （旧） / (прежняя). |
| found (a speciality) | 创立 | основать | |
| proving ritual | 考验仪式 | ритуал испытания | |
| Self-made: loved | 自力更生：热爱 | самодельщики: обожание | Makers and Takers' own precept label (`GearOrigin_SelfMade_Loved`). |
| ideoligion | 文化 | идеолигия | Vanilla Keyed `Ideo`. |
| lost tradition | 失传技艺 | утраченная традиция | A pre-collapse craft recovered from three fragments. Its names (Ironclad Protocol and so on) are translated as proper names. |
| fragment (of a lost tradition) | 残片 | фрагмент | Item. "fragment 2 of 3" is 第2/3块残片 / фрагмент 2 из 3. |
| ancient relic part | 远古遗物零件 | древняя реликтовая деталь | Item, spent to reforge a lost tradition. "relic part" alone is 遗物零件 / реликтовая деталь. |
| ancient archive | 远古档案库 | древний архив | The world site holding a fragment. |
| the collapse | 大崩溃 | Крах | The fall of the old world; capitalised in Russian as a proper noun. |
| study (the fragments) | 研究 | изучение | Noun; verb 研究 / изучать. |

## Style

- **ChineseSimplified:** labels are short nouns with no trailing punctuation. Descriptions are plain sentences ending in 。. Faction and pawn names stay as given.
- **Russian:** def labels are lower case, as vanilla's are, except lost tradition names, which are proper names and keep their capitals (Железный протокол); info card labels and button labels start with a capital where English does. Descriptions end in a full stop. Use "колония" and the second person ("вашей колонии") sparingly; prefer neutral phrasing.
