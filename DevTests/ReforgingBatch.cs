using System.Collections.Generic;
using System.Linq;
using MakerRecord;
using RimWorld;
using RimWorldDevTests;
using Verse;

namespace MakersMark.DevTests;

// Faction seals and reforging. Friendly specialist traders stock seals; a colony master reforges a known tradition
// onto gear at a smithy, spending a seal and materials; a filled slot can be overwritten; it is refused without a seal, without
// a master, on unique or persona weapons and above the faction's tech level.
public sealed class ReforgingBatch : Batch
{
    private const string P = "makersmark.reforging.";
    private const string Canary = P + "canary", Stock = P + "traders-stock-seals-for-friendly-specialists", Flow = P + "capture-learn-reforge-second-tag",
        Refused = P + "refused-without-seal-master-or-on-unique-and-above-tech", Overwrite = P + "overwriting-a-filled-slot-replaces-that-tag";

    public override string Id => "makersmark-reforging";
    public override int SegmentCount => 1;
    public override int MapSize => 50;

    public override IReadOnlyList<PlannedCase> Plan => new[]
    {
        new PlannedCase(Canary, Levels.Mechanical, "the seal, designation, work giver and job are loaded, and the trader kinds carry the seal generator"),
        new PlannedCase(Stock, Levels.Mechanical, "the seal generator offers a few seals of a friendly specialist faction, and none for a hostile faction, a non-specialist or no faction"),
        new PlannedCase(Flow, Levels.PlayerWorkflow, "a warden learns a captured master's tradition, a colony master's craft carries no learned tradition, then reforges a second tradition onto gear at a bench using a seal and materials"),
        new PlannedCase(Refused, Levels.Mechanical, "a reforge is refused with no seal, with no master, on a unique or persona weapon, and above the faction's tech level"),
        new PlannedCase(Overwrite, Levels.PlayerWorkflow, "reforging full gear over a chosen slot replaces that tag, keeps the others and the quality, and spends a seal"),
    };

    // Offsets here were laid out from the map centre; they now count from the cleared patch (3 and 2 are the old origin).
    // Another faction's tradition in the same category and trait as the original, at its own strength.
    private static Tradition Variant(Tradition original, int factionLoadId, string factionName, int percent)
    {
        var copy = original.Copy();
        copy.factionLoadId = factionLoadId;
        copy.factionName = factionName;
        copy.percent = percent;
        return copy;
    }

    private static IntVec3 Shop(CellRect shop, int dx, int dz) => new IntVec3(shop.minX + dx - 3, 0, shop.minZ + dz - 2);

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        yield return Wait.Ticks(2);
        var world = MakersMarkWorld.Current;
        var colony = ColonyTraditions.Current;
        var map = ctx.Map;
        var traderKinds = DefDatabase<TraderKindDef>.AllDefsListForReading;
        List<Faction> specialists = null;
        {
            var c = ctx.Begin(Canary);
            c.Step(MakersMarkSealDefOf.MakersMark_Seal != null && MakersMarkSealDefOf.MakersMark_Reforge != null && MakersMarkSealDefOf.MakersMark_Reforge_Job != null,
                "the seal, the designation and the job are loaded");
            c.Step(DefDatabase<WorkGiverDef>.GetNamedSilentFail("MakersMark_Reforge") != null, "the work giver is loaded");
            var withGenerator = traderKinds.Where(t => t.stockGenerators != null && t.stockGenerators.Any(g => g is StockGenerator_Seal)).ToList();
            var without = traderKinds.Where(t => t.stockGenerators != null && !t.stockGenerators.Any(g => g is StockGenerator_Seal)).ToList();
            c.Observe("trader kinds with and without", withGenerator.Count + " / " + without.Count);
            c.Step(withGenerator.Count > 0 && without.Count == 0, "every trader kind with stock carries the seal generator");
            c.Step(colony != null && ReforgeOrders.Current != null && world != null, "the colony traditions and reforge orders components exist");
            if (colony == null || world == null) yield break;
            specialists = Find.FactionManager.AllFactionsListForReading.Where(f => world.MastersOf(f).Any(m => m.pawn != null && !m.pawn.Dead)).ToList();
            c.Step(specialists.Count >= 2, "two specialist factions have masters");
            if (specialists.Count < 2) yield break;
            c.Conclude();
        }

        {
            var c = ctx.Begin(Stock);
            var friendly = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => !f.IsPlayer && !f.HostileTo(Faction.OfPlayer) && world.SpecialtyOf(f) != null);
            if (friendly == null)
            {
                friendly = specialists.FirstOrDefault(f => !f.def.permanentEnemy);
                friendly?.TryAffectGoodwillWith(Faction.OfPlayer, 200, false, false, null, null);
            }
            if (!Kit.Require(ctx, Stock, (friendly != null && !friendly.HostileTo(Faction.OfPlayer), "a friendly specialist faction exists"))) yield break;
            var hostile = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => !f.IsPlayer && f.HostileTo(Faction.OfPlayer) && world.SpecialtyOf(f) != null);
            var plain = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => !f.IsPlayer && world.SpecialtyOf(f) == null);
            var generator = new StockGenerator_Seal { chance = 1f };
            var friendlyOffer = generator.GenerateThings(map.Tile, friendly).ToList();
            c.Observe("offer", string.Join(", ", friendlyOffer.Select(t => t.LabelCap + " x" + t.stackCount)));
            int total = friendlyOffer.Sum(t => t.stackCount);
            c.Step(total >= 1 && total <= 3, "a friendly specialist offers one to three seals");
            c.Step(friendlyOffer.All(t => FactionSeals.IsSealOf(t, friendly.loadID)), "they are that faction's seals");
            c.Step(generator.HandlesThingDef(MakersMarkSealDefOf.MakersMark_Seal), "the trade screen counts seals as this generator's stock");
            if (hostile != null) c.Step(!generator.GenerateThings(map.Tile, hostile).Any(), "a hostile faction offers none");
            else c.Note("no hostile specialist faction in this world");
            if (plain != null) c.Step(!generator.GenerateThings(map.Tile, plain).Any(), "a faction without a specialty offers none");
            else c.Note("every faction in this world is a specialist");
            c.Step(!generator.GenerateThings(map.Tile, null).Any(), "a trader with no faction offers none");
            var a = FactionSeals.Make(friendly, 2);
            var b = FactionSeals.Make(Find.FactionManager.AllFactionsListForReading.First(f => !f.IsPlayer && f != friendly), 2);
            c.Step(!a.CanStackWith(b), "seals of different factions do not stack");
            c.Step(a.CanStackWith(FactionSeals.Make(friendly, 1)), "seals of the same faction stack");
            c.Conclude();
        }

        // Capture a master and learn their tradition.
        var captiveEntry = world.MastersOf(specialists[0])[0];
        var captive = captiveEntry.pawn;
        var t1 = captiveEntry.tradition;
        int needed = ColonyTraditions.SessionsNeeded;
        ColonyTraditions.SessionsNeeded = 1;
        var shop = default(CellRect);
        var item = (Thing)null;
        var smith = (Pawn)null;
        ThingDef sealFaction2 = null;
        Faction f2 = specialists[1];
        Tradition t2 = null;
        {
            var c = ctx.Begin(Flow);
            var area = Kit.Area(ctx, 9, 9);
            Kit.Room(ctx, area, new IntVec3(area.CenterCell.x, 0, area.minZ));
            GenSpawn.Spawn(captive, area.CenterCell + new IntVec3(2, 0, 0), map);
            captive.guest.SetGuestStatus(Faction.OfPlayer, GuestStatus.Prisoner);
            captive.guest.ToggleNonExclusiveInteraction(MakersMarkLearnDefOf.MakersMark_LearnTradition, true);
            var warden = Kit.Worker(ctx, area.CenterCell + new IntVec3(-2, 0, 0), WorkTypeDefOf.Warden, SkillDefOf.Social);
            ctx.Setup($"{captive.LabelShort}, a {specialists[0].Name} master, is a prisoner; {warden.LabelShort} is the warden");
            c.Step(!colony.Knows(t1), "the colony does not know the captured master's tradition yet");
            for (int t = 0; t < 24 && !colony.Knows(t1); t++) yield return Wait.Ticks(500);
            c.Step(colony.Knows(t1), "the warden learned the captured master's tradition");
            captive.guest.ToggleNonExclusiveInteraction(MakersMarkLearnDefOf.MakersMark_LearnTradition, false);
            warden.workSettings.SetPriority(WorkTypeDefOf.Warden, 0);
            ColonyTraditions.SessionsNeeded = needed;

            // A colony master crafts gear with the learned tradition, at a bench in a clear patch of ground (the map is random).
            shop = Kit.Area(ctx, 7, 6);
            smith = Kit.Worker(ctx, Shop(shop, 6, 6), WorkTypeDefOf.Smithing, SkillDefOf.Crafting);
            smith.story.traits.GainTrait(new Trait(MakersMarkTraitDefOf.MakersMark_MasterCraftsman, 0, true));
            c.Step(ColonyTraditions.IsColonyMaster(smith), "the colony has a master craftsman");
            var def = GearClassifier.DefsIn(t1.category).FirstOrDefault(t1.AppliesTo);
            if (!Kit.Require(ctx, Flow, (def != null, "the tradition's category has gear at the faction's tech level"))) yield break;
            item = Make(def);
            MakerRecords.Stamp(item, Faction.OfPlayer, smith, Faction.OfPlayer.Name, null, smith.Name.ToStringFull);
            item.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Excellent, ArtGenerationContext.Colony);
            var tags = CompMakerTags.Of(item);
            c.Step(tags.Tags.Count == 0, "the master's gear carries no learned faction tradition: it goes on by reforging only");
            // The first tradition goes on as it would on gear a faction made; the later cases need a filled slot and a free one.
            tags.Add(t1);
            c.Observe("item", item.LabelCap + " with " + tags.Tags.Count + " of " + tags.SlotCapacity + " slots");
            c.Step(tags.Tags.Count == 1 && tags.Tags[0].SameAs(t1), "the gear now carries the first tradition in one of two slots");

            // A second tradition: another faction's, in the same category, learned from a license-like route.
            t2 = Variant(t1, f2.loadID, f2.Name, t1.percent + 2);
            colony.Learn(t2);
            // One slot is free and one is filled: the menu offers adding to the free one and overwriting the filled one.
            var offered = Reforging.Options(item);
            c.Observe("menu", string.Join(" | ", offered.Select(o => o.Label)));
            c.Step(tags.HasFreeSlot && offered.Count == 2 && offered.Select(o => o.Label).Distinct().Count() == 2, "gear with a free slot is offered both adding the new tag and overwriting the filled slot");
            var quality = item.TryGetComp<CompQuality>().Quality;
            GenSpawn.Spawn(item, Shop(shop, 4, 6), map);
            // Only a bench that crafts the gear will do: a rifle goes to the machining table, never the smithy.
            var benchDefs = Reforging.BenchesFor(item.def);
            c.Observe("benches", string.Join(", ", benchDefs.Select(b => b.defName)));
            var smithy = DefDatabase<ThingDef>.GetNamedSilentFail("FueledSmithy");
            if (smithy != null && !smithy.AllRecipes.Any(r => r.products.Any(p => p.thingDef == item.def)))
                c.Step(!Reforging.CanReforgeAt(smithy, item.def), "a smithy that cannot craft the gear cannot reforge it");
            var benchDef = benchDefs.First();
            var bench = Kit.Place(ctx, benchDef, Shop(shop, 8, 6), Rot4.North, benchDef.MadeFromStuff ? GenStuff.DefaultStuffFor(benchDef) : null);
            if (bench.TryGetComp<CompPowerTrader>() != null) Kit.HoldPower(ctx, bench, true);
            bench.TryGetComp<CompRefuelable>()?.Refuel(1000f);
            var cost = Reforging.Cost(item);
            c.Observe("cost", cost.count + " " + cost.thingDef.label + ", " + Reforging.WorkFor(item) + " work");
            var materials = ThingMaker.MakeThing(cost.thingDef);
            materials.stackCount = cost.count + 5;
            if (materials.stackCount > cost.thingDef.stackLimit) materials.stackCount = cost.thingDef.stackLimit;
            GenSpawn.Spawn(materials, Shop(shop, 5, 4), map);
            c.Step(!Reforging.CheckAll(item, t2, -1, map).Accepted, "the reforge is refused while the colony has no seal");
            GenSpawn.Spawn(FactionSeals.Make(f2, 2), Shop(shop, 6, 4), map);
            var report = Reforging.CheckAll(item, t2, -1, map);
            c.Step(report.Accepted, "and allowed once a seal and the materials are in the colony" + (report.Accepted ? "" : " (" + report.Reason + ")"));
            int stuffBefore = Reforging.MaterialsOn(map, cost.thingDef);
            ReforgeOrders.Current.Place(item, t2, -1);
            c.Step(map.designationManager.DesignationOn(item, MakersMarkSealDefOf.MakersMark_Reforge) != null, "the gear is marked for reforging");
            for (int t = 0; t < 40 && !tags.Has(t2); t++) yield return Wait.Ticks(300);
            c.Observe("smith job", smith.CurJob?.def?.defName);
            c.Step(tags.Has(t2), "the master reforged the second tradition onto the gear");
            c.Step(tags.Tags.Count == 2 && tags.Has(t1), "the first tradition is still there");
            c.Step(item.TryGetComp<CompQuality>().Quality == quality, "the quality did not change");
            c.Step(FactionSeals.Count(map, f2.loadID) == 1, "one seal of the faction was used up");
            c.Step(Reforging.MaterialsOn(map, cost.thingDef) == stuffBefore - cost.count, "the materials were used up");
            c.Step(ReforgeOrders.Current.OrderFor(item) == null && item.Spawned, "the order is cleared and the gear is back on the ground");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Refused);
            var tags = CompMakerTags.Of(item);
            var t3 = Variant(t1, 777001, "Test Folk", 9);
            colony.Learn(t3);
            var fresh = Make(item.def);
            fresh.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Good, ArtGenerationContext.Colony);
            // No seal of this faction anywhere.
            var noSeal = Reforging.CheckAll(fresh, t3, -1, map);
            c.Observe("no seal", noSeal.Accepted ? "accepted" : noSeal.Reason);
            c.Step(!noSeal.Accepted, "refused without a seal");
            GenSpawn.Spawn(FactionSeals.Make(777001, "Test Folk", 1), Shop(shop, 6, 3), map);
            var freshCost = Reforging.Cost(fresh);
            var freshMaterials = ThingMaker.MakeThing(freshCost.thingDef);
            freshMaterials.stackCount = System.Math.Min(freshCost.count + 5, freshCost.thingDef.stackLimit);
            GenSpawn.Spawn(freshMaterials, Shop(shop, 5, 3), map);
            var withSeal = Reforging.CheckAll(fresh, t3, -1, map);
            c.Step(withSeal.Accepted, "allowed once the seal and materials exist" + (withSeal.Accepted ? "" : " (" + withSeal.Reason + ")"));
            // No master.
            var trait = smith.story.traits.GetTrait(MakersMarkTraitDefOf.MakersMark_MasterCraftsman);
            smith.story.traits.RemoveTrait(trait);
            var noMaster = Reforging.CheckAll(fresh, t3, -1, map);
            c.Observe("no master", noMaster.Accepted ? "accepted" : noMaster.Reason);
            c.Step(!noMaster.Accepted, "refused with no master craftsman in the colony");
            smith.story.traits.GainTrait(new Trait(MakersMarkTraitDefOf.MakersMark_MasterCraftsman, 0, true));
            var again = Reforging.CheckAll(fresh, t3, -1, map);
            c.Step(again.Accepted, "allowed again with a master" + (again.Accepted ? "" : " (" + again.Reason + ")"));
            // Unique or persona weapons.
            var unique = DefDatabase<ThingDef>.AllDefsListForReading.FirstOrDefault(d => d.IsWeapon && !GearClassifier.TakesTags(d) && d.comps != null
                && d.comps.Any(p => p.compClass != null && (p.compClass.Name.Contains("Bladelink") || p.compClass.Name.Contains("UniqueWeapon"))));
            if (unique == null) c.Note("no unique or persona weapon is loaded in this mod set");
            else
            {
                var weapon = Make(unique);
                var r = Reforging.CheckAll(weapon, t3, -1, map);
                c.Observe("unique", unique.defName + ": " + (r.Accepted ? "accepted" : r.Reason));
                c.Step(!r.Accepted, "refused on a unique or persona weapon");
            }
            // Above both the colony's era and the faction's tech level.
            var era = ColonyTraditions.ColonyEra;
            var reach = era > t3.techLevel ? era : t3.techLevel;
            var above = DefDatabase<ThingDef>.AllDefsListForReading.FirstOrDefault(d => GearClassifier.TakesTags(d) && GearClassifier.Classify(d) == t3.category
                && !GearClassifier.AtOrBelow(d, reach));
            if (above == null) c.Note("no gear in the category sits above both the colony's era and the faction's tech level");
            else
            {
                var r = Reforging.Check(Make(above), t3, -1);
                c.Observe("above tech", above.defName + " (colony " + era + ", faction " + t3.techLevel + "): " + (r.Accepted ? "accepted" : r.Reason));
                c.Step(!r.Accepted && r.Reason == "MakersMark_ReforgeTooAdvanced".Translate().Resolve(), "refused above the colony's era and the faction's tech level");
            }
            // A tradition from an earlier era still reaches gear of the colony's era.
            var early = t3.Copy();
            early.techLevel = TechLevel.Neolithic;
            var ours = DefDatabase<ThingDef>.AllDefsListForReading.FirstOrDefault(d => GearClassifier.TakesTags(d) && GearClassifier.Classify(d) == t3.category
                && GearClassifier.AtOrBelow(d, era) && !GearClassifier.AtOrBelow(d, early.techLevel));
            if (ours == null) c.Note("no gear in the category sits above the neolithic era but within the colony's");
            else
            {
                var r = Reforging.Check(Make(ours), early, -1);
                c.Observe("colony era", ours.defName + " (colony " + era + ", tradition Neolithic): " + (r.Accepted ? "accepted" : r.Reason));
                c.Step(r.Reason != "MakersMark_ReforgeTooAdvanced".Translate().Resolve(), "a neolithic tradition reaches gear of the colony's era");
            }
            // Full gear needs a chosen slot.
            c.Step(!Reforging.Check(item, t3, -1).Accepted, "full gear refuses a free-slot reforge");
            c.Step(!Reforging.Check(item, t2, 0).Accepted, "a tradition the gear already carries is refused");
            c.Conclude();
            // The seal made for the refusal check is not for later cases.
            foreach (var s in FactionSeals.Count(map, 777001) > 0 ? map.listerThings.ThingsOfDef(MakersMarkSealDefOf.MakersMark_Seal).Where(s => FactionSeals.IsSealOf(s, 777001)).ToList() : new List<Thing>())
                s.Destroy();
        }

        {
            var c = ctx.Begin(Overwrite);
            var tags = CompMakerTags.Of(item);
            var f3 = Find.FactionManager.AllFactionsListForReading.First(f => !f.IsPlayer && f != specialists[0] && f != f2);
            var t3 = Variant(t1, f3.loadID, f3.Name, t1.percent + 4);
            colony.Learn(t3);
            var quality = item.TryGetComp<CompQuality>().Quality;
            var kept = tags.Tags[1];
            c.Step(!tags.HasFreeSlot, "the gear has no free slot");
            var cost = Reforging.Cost(item);
            var materials = ThingMaker.MakeThing(cost.thingDef);
            materials.stackCount = System.Math.Min(cost.count + 5, cost.thingDef.stackLimit);
            GenSpawn.Spawn(materials, Shop(shop, 5, 5), map);
            GenSpawn.Spawn(FactionSeals.Make(f3, 1), Shop(shop, 6, 5), map);
            c.Step(Reforging.CheckAll(item, t3, 0, map).Accepted, "overwriting slot 1 is allowed");
            ReforgeOrders.Current.Place(item, t3, 0);
            for (int t = 0; t < 40 && !tags.Has(t3); t++) yield return Wait.Ticks(300);
            c.Step(tags.Has(t3), "the new tag is on the gear");
            c.Step(!tags.Has(t1), "the tag in the overwritten slot is gone");
            c.Step(tags.Tags.Count == 2 && tags.Tags[1] == kept, "the other slot keeps its tag");
            c.Step(tags.Tags[0].SameAs(t3), "and the new tag took the chosen slot");
            c.Step(item.TryGetComp<CompQuality>().Quality == quality, "the quality did not change");
            c.Step(FactionSeals.Count(map, f3.loadID) == 0, "the seal was used up");
            c.Conclude();
        }
    }

    private static Thing Make(ThingDef def) => ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
}



