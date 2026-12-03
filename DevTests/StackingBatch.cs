using System;
using System.Collections.Generic;
using System.Linq;
using MakerRecord;
using RimWorld;
using RimWorld.Planet;
using RimWorldDevTests;
using Verse;

namespace MakersMark.DevTests;

// Quality sets how many tags an item holds, tags on different stats stack in full and repeats on one stat shrink, and
// stat calculations for a colony of fully tagged gear stay cheap.
public sealed class StackingBatch : Batch
{
    private const string P = "makersmark.stacking.";
    private const string Slots = P + "slots-by-quality", Stacking = P + "stacking-and-card";
    // Budget for perf.tagged-colony-stats: one full recalculation, in ms, of every tag-affected stat for 30 pawns each carrying
    // 4-tag gear, over and above the same pass on untagged twins. A real tick recalculates a small part of this.
    public const string Perf = "perf.tagged-colony-stats";
    private const double PerfBudgetMs = 0.5;

    public override string Id => "makersmark-stacking";
    public override int SegmentCount => 1;
    public override int MapSize => 50;

    public override IReadOnlyList<PlannedCase> Plan => new[]
    {
        new PlannedCase(Slots, Levels.Mechanical, "an item holds 1 tag at Awful to Normal, 2 at Good and Excellent, 3 at Masterwork and 4 at Legendary, the colony's origin mark takes no slot, and a full item takes a tag only by overwriting"),
        new PlannedCase(Stacking, Levels.PlayerWorkflow, "tags on different stats both apply in full, two on one stat count 100% + 50% whatever the order, and the info card shows the share and the slots used"),
        new PlannedCase(Perf, Levels.Diagnostic, $"stat calculations for 30 pawns each carrying 4-tag gear add under {PerfBudgetMs} ms to a full pass"),
    };

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        yield return Wait.Ticks(2);

        {
            var c = ctx.Begin(Slots);
            var expected = new Dictionary<QualityCategory, int>
            {
                [QualityCategory.Awful] = 1, [QualityCategory.Poor] = 1, [QualityCategory.Normal] = 1, [QualityCategory.Good] = 2,
                [QualityCategory.Excellent] = 2, [QualityCategory.Masterwork] = 3, [QualityCategory.Legendary] = 4,
            };
            var sword = Sword();
            int wrong = 0;
            foreach (var kv in expected)
            {
                var item = MakeAt(sword, kv.Key);
                var comp = CompMakerTags.Of(item);
                int accepted = 0;
                for (int i = 0; i < 6; i++) if (comp.Add(Fake(i, GearCategory.Blade, "MakersMark_Blade_Damage", 10))) accepted++;
                c.Note($"{kv.Key}: capacity {comp.SlotCapacity}, took {accepted}, holds {comp.Tags.Count}");
                if (comp.SlotCapacity != kv.Value || accepted != kv.Value || comp.Tags.Count != kv.Value || comp.HasFreeSlot) wrong++;
            }
            c.Step(wrong == 0, "every quality holds its table's number of tags, and a full item takes no more");

            // The colony's own mark takes no slot: a player-faction craft carries no tag and keeps every slot free.
            var legendary = MakeAt(sword, QualityCategory.Legendary);
            MakerRecords.Stamp(legendary, Faction.OfPlayer, null, Faction.OfPlayer.Name, null, null);
            var comp2 = CompMakerTags.Of(legendary);
            c.Observe("colonyMark", MakerRecords.Get(legendary)?.FactionName).Observe("tags", comp2.Tags.Count).Observe("freeSlots", comp2.FreeSlots);
            c.Step(MakerRecords.Get(legendary)?.FactionName == Faction.OfPlayer.Name, "the colony's craft carries the colony's mark");
            c.Step(comp2.Tags.Count == 0 && comp2.FreeSlots == 4, "the mark takes no slot: a Legendary craft still has all 4 free");

            // A crafting step adds every known tradition at the stamp, before quality is set; setting the quality keeps the first ones
            // that fit.
            int trimWrong = 0;
            foreach (var kv in expected)
            {
                var crafted = ThingMaker.MakeThing(sword, GenStuff.DefaultStuffFor(sword));
                var cc = CompMakerTags.Of(crafted);
                for (int i = 0; i < 4; i++) cc.AddBeforeQuality(Fake(i, GearCategory.Blade, "MakersMark_Blade_Damage", 10 + i));
                crafted.TryGetComp<CompQuality>().SetQuality(kv.Key, ArtGenerationContext.Colony);
                bool kept = cc.Tags.Count == kv.Value && cc.Tags.Select((t, i) => t.factionLoadId == 900000 + i).All(b => b);
                c.Note($"crafted {kv.Key}: stamped 4, holds {cc.Tags.Count}, first ones kept {kept}");
                if (!kept) trimWrong++;
            }
            c.Step(trimWrong == 0, "tags added before the quality is set are trimmed to the quality's slots, keeping the earliest");

            // A master crafting with several traditions adds one per different stat before any repeat, so a 2-slot item gets two
            // stats rather than the two strongest of one.
            var known = new List<Tradition>
            {
                Fake(0, GearCategory.Blade, "MakersMark_Blade_Damage", 14), Fake(1, GearCategory.Blade, "MakersMark_Blade_Damage", 13),
                Fake(2, GearCategory.Blade, "MakersMark_Blade_Penetration", 11),
            };
            var spread = MasterCrafting.SpreadFirst(known);
            c.Observe("order", string.Join(", ", spread.Select(t => t.factionLoadId - 900000)));
            c.Step(spread.Select(t => t.factionLoadId - 900000).SequenceEqual(new[] { 0, 2, 1 }), "a repeat of a stat goes after the first tradition on each other stat");
            var twoSlot = ThingMaker.MakeThing(sword, GenStuff.DefaultStuffFor(sword));
            var tc = CompMakerTags.Of(twoSlot);
            foreach (var t in spread) tc.AddBeforeQuality(t);
            twoSlot.TryGetComp<CompQuality>().SetQuality(QualityCategory.Good, ArtGenerationContext.Colony);
            c.Step(tc.Tags.Count == 2 && tc.ShareOf(0) == 1f && tc.ShareOf(1) == 1f, "so a Good sword holds a damage and a penetration tag, both in full");

            // A full item: overwrite replaces a filled slot, and refuses a tradition it already holds.
            var full = MakeAt(sword, QualityCategory.Normal);
            var fc = CompMakerTags.Of(full);
            fc.Add(Fake(0, GearCategory.Blade, "MakersMark_Blade_Damage", 10));
            var other = Fake(1, GearCategory.Blade, "MakersMark_Blade_Penetration", 12);
            c.Step(!fc.Add(other), "a full item takes no tag by Add");
            c.Step(fc.Overwrite(0, other) && fc.Tags.Count == 1 && fc.Tags[0].factionLoadId == other.factionLoadId, "Overwrite replaces the filled slot's tag");
            c.Step(!fc.Overwrite(1, other) && !fc.Overwrite(-1, other), "Overwrite refuses a slot that is not filled");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Stacking);
            var sword = Sword();
            var damage = Fake(0, GearCategory.Blade, "MakersMark_Blade_Damage", 12);
            var damage2 = Fake(1, GearCategory.Blade, "MakersMark_Blade_Damage", 10);
            var penetration = Fake(2, GearCategory.Blade, "MakersMark_Blade_Penetration", 15);
            var plain = MakeAt(sword, QualityCategory.Legendary);
            float baseDamage = plain.GetStatValue(StatDefOf.MeleeWeapon_DamageMultiplier), basePen = plain.GetStatValue(AveragePenetration);

            // Different stats stack in full.
            var both = MakeAt(sword, QualityCategory.Legendary);
            CompMakerTags.Of(both).Add(damage);
            CompMakerTags.Of(both).Add(penetration);
            c.Observe("damage", both.GetStatValue(StatDefOf.MeleeWeapon_DamageMultiplier)).Observe("penetration", both.GetStatValue(AveragePenetration));
            c.Step(Close(both.GetStatValue(StatDefOf.MeleeWeapon_DamageMultiplier), baseDamage * 1.12f), "the damage tag applies in full beside a penetration tag");
            // The game scales a weapon's armour penetration by its damage multiplier, so the reference is the penetration of the same
            // sword with the damage tag alone.
            var damageOnly = MakeAt(sword, QualityCategory.Legendary);
            CompMakerTags.Of(damageOnly).Add(damage);
            float penWithDamage = damageOnly.GetStatValue(AveragePenetration);
            c.Observe("penetrationBase", basePen).Observe("penetrationWithDamageTag", penWithDamage);
            c.Step(Close(both.GetStatValue(AveragePenetration), penWithDamage * 1.15f), "the penetration tag applies in full beside a damage tag");
            c.Step(CompMakerTags.Of(both).ShareOf(0) == 1f && CompMakerTags.Of(both).ShareOf(1) == 1f, "neither tag is reduced");

            // Two on one stat: the stronger counts in full, the other at half, in either order.
            float expected = baseDamage * 1.12f * (1f + 0.10f * 0.5f);
            foreach (var order in new[] { new[] { damage, damage2 }, new[] { damage2, damage } })
            {
                var item = MakeAt(sword, QualityCategory.Legendary);
                foreach (var t in order) CompMakerTags.Of(item).Add(t);
                float value = item.GetStatValue(StatDefOf.MeleeWeapon_DamageMultiplier);
                c.Observe("twoOnOneStat" + order[0].percent, value);
                c.Step(Close(value, expected), $"+{order[0].percent}% then +{order[1].percent}% damage gives 100% of +12% and 50% of +10% (x{expected / baseDamage:0.###})");
            }
            var stacked = MakeAt(sword, QualityCategory.Legendary);
            var comp = CompMakerTags.Of(stacked);
            comp.Add(damage2);
            comp.Add(damage);
            comp.Add(penetration);
            c.Step(comp.ShareOf(0) == 0.5f && comp.ShareOf(1) == 1f && comp.ShareOf(2) == 1f, "the weaker damage tag counts 50%, the stronger damage tag and the penetration tag count 100%");
            var damagePair = MakeAt(sword, QualityCategory.Legendary);
            CompMakerTags.Of(damagePair).Add(damage2);
            CompMakerTags.Of(damagePair).Add(damage);
            c.Step(Close(stacked.GetStatValue(AveragePenetration), damagePair.GetStatValue(AveragePenetration) * 1.15f), "a repeat on one stat leaves the other stat's tag in full");

            var entries = stacked.SpecialDisplayStats().Where(e => e.LabelCap.ToString() == "Tradition tags").ToList();
            c.Observe("cardValues", string.Join(" | ", entries.Select(e => e.ValueString)));
            c.Step(entries.Count == 1 && entries[0].ValueString == string.Join(", ", comp.Tags.Select(t => t.factionName)), "the info card has one tradition tags line naming each tag's faction");
            string explanation = entries.Count == 1 ? entries[0].GetExplanationText(StatRequest.ForEmpty()) : "";
            c.Observe("explanation", explanation.Replace("\n", " | "));
            var tagLines = explanation.Split('\n').Where(l => l.StartsWith("- ")).ToList();
            c.Step(tagLines.Count == 3 && tagLines[0].Contains("counts 50%") && !tagLines[1].Contains("counts") && !tagLines[2].Contains("counts"),
                "clicking the line lists each tag, marking the reduced one 'counts 50%' and no other");
            c.Step(explanation.Contains("only part of it applies") && explanation.Contains("3 of 4"), "the text explains the reduction and shows 3 of 4 slots used");
            string breakdown = StatDefOf.MeleeWeapon_DamageMultiplier.Worker.GetExplanationFull(StatRequest.For(stacked), StatDefOf.MeleeWeapon_DamageMultiplier.toStringNumberSense, stacked.GetStatValue(StatDefOf.MeleeWeapon_DamageMultiplier));
            c.Step(breakdown.IndexOf("Tradition tag: x" + (1.12f * 1.05f).ToString("0.###"), StringComparison.OrdinalIgnoreCase) >= 0, "the stat's breakdown lists the combined factor x" + (1.12f * 1.05f).ToString("0.###"));
            c.Conclude();
        }

        // 30 pawns, each wearing and wielding Legendary gear with 4 tags: tags cycle through the category's traits, so some repeat a stat.
        {
            var c = ctx.Begin(Perf);
            var pawns = new List<Pawn>();
            var tagged = new List<Thing>();
            var untagged = new List<Thing>();
            try
            {
                var apparelDefs = new[] { "Apparel_ShieldBelt", "Apparel_Parka", "Apparel_FlakVest", "Apparel_AdvancedHelmet", "Apparel_Pants" }
                    .Select(n => DefDatabase<ThingDef>.GetNamedSilentFail(n)).Where(d => d != null && GearClassifier.TakesTags(d)).ToList();
                var weapon = Sword();
                for (int i = 0; i < 30; i++)
                {
                    var pawn = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
                    pawns.Add(pawn);
                    pawn.apparel.DestroyAll();
                    pawn.equipment.DestroyAllEquipment();
                    var items = new List<ThingWithComps> { (ThingWithComps)MakeAt(weapon, QualityCategory.Legendary) };
                    foreach (var def in apparelDefs)
                    {
                        var apparel = (Apparel)MakeAt(def, QualityCategory.Legendary);
                        if (pawn.apparel.WornApparel.All(w => ApparelUtility.CanWearTogether(w.def, def, pawn.RaceProps.body))) pawn.apparel.Wear(apparel, false);
                        else continue;
                        items.Add(apparel);
                    }
                    pawn.equipment.AddEquipment((ThingWithComps)items[0]);
                    foreach (var item in items)
                    {
                        var category = GearClassifier.Classify(item.def);
                        var bonuses = SpecialtyRoller.BonusesFor(category).ToList();
                        var comp = CompMakerTags.Of(item);
                        for (int t = 0; t < 4; t++) comp.Add(Fake(t, category, bonuses[t % bonuses.Count].defName, 12));
                        tagged.Add(item);
                        // The same item without tags, for the baseline pass.
                        untagged.Add(MakeAt(item.def, QualityCategory.Legendary));
                    }
                }
                var stats = DefDatabase<CraftBonusDef>.AllDefsListForReading.Where(b => b.kind == BonusKind.Stat).Select(b => b.stat).Distinct().ToList();
                var pawnStats = new[] { StatDefOf.MoveSpeed, StatDefOf.CarryingCapacity };
                int held = tagged.Sum(t => CompMakerTags.Of(t).Tags.Count);
                c.Observe("pawns", pawns.Count).Observe("items", tagged.Count).Observe("tagsHeld", held).Observe("statsTimed", stats.Count + pawnStats.Length);
                c.Step(held >= 30 * 4 * 3, "the colony's gear carries 4 tags per item");

                // Worker.GetValueUnfinalized runs the stat parts every time, where GetStatValue would answer from the stat cache.
                void Pass(List<Thing> items)
                {
                    foreach (var item in items)
                        foreach (var stat in stats) stat.Worker.GetValueUnfinalized(StatRequest.For(item), false);
                    foreach (var pawn in pawns)
                        foreach (var stat in pawnStats) stat.Worker.GetValueUnfinalized(StatRequest.For(pawn), false);
                }
                double withTags = PerfTiming.MsPerCall(() => Pass(tagged), 5);
                double without = PerfTiming.MsPerCall(() => Pass(untagged), 5);
                double added = withTags - without;
                c.Observe("passWithTagsMs", withTags).Observe("passWithoutTagsMs", without).Observe("addedMs", added)
                    .Observe("situation", "one full pass of every tag-affected stat for 30 pawns each carrying 4-tag gear");
                c.Expect("addedMs", $"< {PerfBudgetMs}");
                c.Check(added < PerfBudgetMs, $"tags add {added:F3} ms to a full pass, over the {PerfBudgetMs} ms budget");
            }
            finally
            {
                foreach (var pawn in pawns) if (!Find.WorldPawns.Contains(pawn)) Find.WorldPawns.PassToWorld(pawn, PawnDiscardDecideMode.Discard);
            }
        }
    }

    private static ThingDef Sword() => DefDatabase<ThingDef>.GetNamed("MeleeWeapon_LongSword");

    private static Thing MakeAt(ThingDef def, QualityCategory quality)
    {
        var thing = ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def));
        thing.TryGetComp<CompQuality>().SetQuality(quality, ArtGenerationContext.Outsider);
        return thing;
    }

    // A tradition from a made-up faction, so one item can hold several. Their ids sit far above any real faction's.
    private static Tradition Fake(int n, GearCategory category, string bonus, int percent) => new Tradition
    {
        factionLoadId = 900000 + n,
        factionName = "Test Guild " + (n + 1),
        category = category,
        bonusDefName = bonus,
        percent = percent,
        techLevel = TechLevel.Ultra,
    };

    private static StatDef AveragePenetration => DefDatabase<StatDef>.GetNamed("MeleeWeapon_AverageArmorPenetration");

    private static bool Close(float a, float b) => Math.Abs(a - b) <= 1e-3f * Math.Max(1f, Math.Abs(b));
}
