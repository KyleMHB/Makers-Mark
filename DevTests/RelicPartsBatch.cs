using System.Collections.Generic;
using System.Linq;
using MakerRecord;
using RimWorld;
using RimWorldDevTests;
using Verse;

namespace MakersMark.DevTests;

// Ancient relic parts: ancient dangers can drop them at a rate set in XML, and a lost tradition is reforged with one relic part
// in place of a faction seal. Without a part the order cannot be placed; a faction tradition still spends a seal.
public sealed class RelicPartsBatch : Batch
{
    private const string P = "makersmark.relicparts.";
    private const string Loot = P + "ancient-dangers-can-drop-relic-parts-at-an-xml-rate",
        Refused = P + "lost-tradition-order-refused-without-a-relic-part",
        Reforge = P + "lost-tradition-reforge-spends-one-part-and-no-seal",
        FactionSeal = P + "faction-tradition-still-spends-a-seal-not-a-part";

    public override string Id => "makersmark-relicparts";
    public override int SegmentCount => 1;
    public override int MapSize => 50;

    public override IReadOnlyList<PlannedCase> Plan => new[]
    {
        new PlannedCase(Loot, Levels.Mechanical, "the ancient temple loot table has an option with a positive XML chance that makes relic parts"),
        new PlannedCase(Refused, Levels.Mechanical, "with a master, materials and a seal of every faction but no relic part, a lost tradition order is refused"),
        new PlannedCase(Reforge, Levels.PlayerWorkflow, "a master reforges a lost tradition onto gear, using up one relic part and touching no seal"),
        new PlannedCase(FactionSeal, Levels.Mechanical, "a faction tradition is allowed with a seal and no relic part, and a relic part alone does not allow it"),
    };

    private static IntVec3 Shop(CellRect shop, int dx, int dz) => new IntVec3(shop.minX + dx - 3, 0, shop.minZ + dz - 2);

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        yield return Wait.Ticks(2);
        var map = ctx.Map;
        var colony = ColonyTraditions.Current;
        var lost = LostTraditions.Current;
        var partDef = DefDatabase<ThingDef>.GetNamedSilentFail("MakersMark_RelicPart");

        {
            var c = ctx.Begin(Loot);
            c.Step(partDef != null, "the relic part def is loaded");
            var temple = DefDatabase<ThingSetMakerDef>.GetNamedSilentFail("MapGen_AncientTempleContents");
            var sum = temple?.root as ThingSetMaker_Sum;
            var option = sum?.options.FirstOrDefault(o => o.thingSetMaker?.fixedParams.filter?.Allows(partDef) == true);
            c.Step(option != null && option.chance > 0f && option.chance < 1f, "the loot table has a relic part option with a chance between 0 and 1 (" + option?.chance + ")");
            if (option == null || partDef == null) yield break;
            var things = option.thingSetMaker.Generate(new ThingSetMakerParams());
            c.Observe("made", string.Join(", ", things.Select(t => t.def.defName + " x" + t.stackCount)));
            c.Step(things.Count > 0 && things.All(t => t.def == partDef), "the option makes only relic parts");
            c.Conclude();
        }

        if (colony == null || lost == null || lost.Drawn.Count == 0) { Kit.Require(ctx, Refused, (false, "the world drew a lost tradition")); yield break; }
        var tradition = lost.Drawn[0];
        colony.Learn(tradition);
        var area = Kit.Area(ctx, 9, 7);
        var shop = area;
        var smith = Kit.Worker(ctx, Shop(shop, 6, 6), WorkTypeDefOf.Smithing, SkillDefOf.Crafting);
        smith.story.traits.GainTrait(new Trait(MakersMarkTraitDefOf.MakersMark_MasterCraftsman, 0, true));
        var def = GearClassifier.DefsIn(tradition.category).FirstOrDefault(d => GearClassifier.TakesTags(d) && typeof(ThingWithComps).IsAssignableFrom(d.thingClass) && tradition.AppliesForColony(d));
        if (!Kit.Require(ctx, Refused, (def != null, "the category has gear the colony can reforge"))) yield break;
        var item = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
        MakerRecords.Stamp(item, Faction.OfPlayer, smith, Faction.OfPlayer.Name, null, smith.Name.ToStringFull);
        GenSpawn.Spawn(item, Shop(shop, 4, 6), map);
        var cost = Reforging.Cost(item);
        var materials = ThingMaker.MakeThing(cost.thingDef);
        materials.stackCount = System.Math.Min(cost.count + 5, cost.thingDef.stackLimit);
        GenSpawn.Spawn(materials, Shop(shop, 5, 4), map);
        // A seal of the lost tradition's "faction id" and of every real faction: none of them may stand in for a relic part.
        foreach (var f in Find.FactionManager.AllFactionsListForReading.Where(f => !f.IsPlayer))
            GenSpawn.Spawn(FactionSeals.Make(f, 1), Shop(shop, 6, 3), map);
        GenSpawn.Spawn(FactionSeals.Make(Tradition.NoFaction, "Nobody", 1), Shop(shop, 6, 3), map);

        {
            var c = ctx.Begin(Refused);
            var report = Reforging.CheckAll(item, tradition, -1, map);
            c.Observe("report", report.Accepted ? "accepted" : report.Reason);
            c.Step(!report.Accepted && report.Reason == "MakersMark_ReforgeNoRelicPart".Translate().Resolve(), "refused for want of a relic part");
            var order = Reforging.CheckOrder(item, new List<ReforgePick> { new ReforgePick(tradition, -1) }, map);
            c.Step(!order.Accepted, "a whole order for it cannot be placed either");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Reforge);
            var benchDef = Reforging.BenchesFor(item.def).First();
            var bench = Kit.Place(ctx, benchDef, Shop(shop, 8, 6), Rot4.North, benchDef.MadeFromStuff ? GenStuff.DefaultStuffFor(benchDef) : null);
            if (bench.TryGetComp<CompPowerTrader>() != null) Kit.HoldPower(ctx, bench, true);
            bench.TryGetComp<CompRefuelable>()?.Refuel(1000f);
            var part = ThingMaker.MakeThing(partDef);
            part.stackCount = 2;
            GenSpawn.Spawn(part, Shop(shop, 6, 4), map);
            c.Step(Reforging.CheckAll(item, tradition, -1, map).Accepted, "allowed once the colony holds a relic part");
            int seals = map.listerThings.ThingsOfDef(MakersMarkSealDefOf.MakersMark_Seal).Sum(t => t.stackCount);
            ReforgeOrders.Current.Place(item, tradition, -1);
            var tags = CompMakerTags.Of(item);
            for (int t = 0; t < 40 && !tags.Has(tradition); t++) yield return Wait.Ticks(300);
            c.Step(tags.Has(tradition), "the master reforged the lost tradition onto the gear");
            c.Step(map.listerThings.ThingsOfDef(partDef).Sum(t => t.stackCount) == 1, "one relic part was used up");
            c.Step(map.listerThings.ThingsOfDef(MakersMarkSealDefOf.MakersMark_Seal).Sum(t => t.stackCount) == seals, "no seal was used");
            c.Conclude();
        }

        {
            var c = ctx.Begin(FactionSeal);
            var rival = Find.FactionManager.AllFactionsListForReading.First(f => !f.IsPlayer && MakersMarkWorld.CanSpecialise(f));
            var faction = tradition.Copy();
            faction.lostDefName = null;
            faction.factionLoadId = rival.loadID;
            faction.factionName = rival.Name;
            faction.techLevel = TechLevel.Archotech;
            colony.Learn(faction);
            var fresh = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
            MakerRecords.Stamp(fresh, Faction.OfPlayer, smith, Faction.OfPlayer.Name, null, smith.Name.ToStringFull);
            // Only a relic part is on hand for the faction's tradition: its seals are taken away first.
            foreach (var s in map.listerThings.ThingsOfDef(MakersMarkSealDefOf.MakersMark_Seal).Where(s => FactionSeals.IsSealOf(s, rival.loadID)).ToList()) s.Destroy();
            c.Step(!Reforging.CheckSupplies(fresh, faction, map).Accepted, "a relic part does not stand in for the faction's seal");
            GenSpawn.Spawn(FactionSeals.Make(rival, 1), Shop(shop, 6, 3), map);
            // The first reforge used materials up: top them up so only the seal is in question.
            var more = ThingMaker.MakeThing(cost.thingDef);
            more.stackCount = System.Math.Min(cost.count * 2, cost.thingDef.stackLimit);
            GenSpawn.Spawn(more, Shop(shop, 5, 5), map);
            var part = map.listerThings.ThingsOfDef(partDef).FirstOrDefault();
            part?.Destroy();
            c.Step(Reforging.CheckSupplies(fresh, faction, map).Accepted, "its seal alone is enough, with no relic part");
            c.Conclude();
        }
    }
}
