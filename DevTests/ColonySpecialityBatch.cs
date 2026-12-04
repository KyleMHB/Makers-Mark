using System.Collections.Generic;
using System.IO;
using System.Linq;
using MakerRecord;
using RimWorld;
using RimWorldDevTests;
using Verse;

namespace MakersMark.DevTests;

// The colony's own speciality: a tradition of the player faction with a version. Colony masters craft and reforge with it, it
// needs no seal and has no tech cap, two versions in one category count as different traditions, and saves from before the
// version existed read as version 0.
public sealed class ColonySpecialityBatch : Batch
{
    private const string P = "makersmark.colonyspeciality.";
    private const string Canary = P + "canary", Found = P + "founding-sets-the-colony-speciality", Crafting = P + "only-colony-masters-craft-with-the-colony-tag",
        AnyTech = P + "colony-tag-has-no-tech-cap", NoSeal = P + "reforging-with-the-colony-tradition-spends-no-seal",
        Versions = P + "two-versions-sit-on-one-item-and-in-one-order", OldSave = P + "traditions-saved-without-a-version-read-as-version-0",
        Before = P + "before-save", After = P + "reload-keeps-the-colony-speciality";

    public override string Id => "makersmark-colonyspeciality";
    public override int SegmentCount => 2;
    public override int MapSize => 50;

    public override IReadOnlyList<PlannedCase> Plan => new[]
    {
        new PlannedCase(Canary, Levels.Mechanical, "a new colony has no speciality of its own, and a category has gear both at and above the colony's tech level"),
        new PlannedCase(Found, Levels.Mechanical, "founding a speciality adds a player-faction tradition at version 1 with its size in the trait's range, and the colony's faction info shows it"),
        new PlannedCase(Crafting, Levels.Mechanical, "gear a colony master crafts in the category carries the colony tag; the same gear from a non-master does not"),
        new PlannedCase(AnyTech, Levels.Mechanical, "the colony tag goes on gear in its category above the colony's tech level"),
        new PlannedCase(NoSeal, Levels.PlayerWorkflow, "a master reforges the colony tradition onto gear with no seal in the colony and none is spent; a faction tradition is still refused without its seal"),
        new PlannedCase(Versions, Levels.Mechanical, "a second founding in the same category is version 2; both versions go on one item and both can be picked in one reforge order"),
        new PlannedCase(OldSave, Levels.Mechanical, "a faction tradition saves without a version node, and a tradition and reforge pick written without one load as version 0 and match a fresh faction tradition"),
        new PlannedCase(Before, Levels.Mechanical, "the colony specialities and the two-version item are recorded"),
        new PlannedCase(After, Levels.Mechanical, "after save and load the colony speciality, its versions and the item's two tags are intact, and a master still crafts with it"),
    };

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        yield return Wait.Ticks(2);
        if (index == 1)
        {
            var c = ctx.Begin(After);
            var colony = ColonyTraditions.Current;
            if (!Kit.Require(ctx, After, (colony != null, "the colony traditions component is on the loaded world"))) yield break;
            c.Observe("before", ctx.Recall("colony")).Observe("after", Fingerprint(colony));
            c.Step(Fingerprint(colony) == ctx.Recall("colony"), "the colony's own traditions are as before the save, versions included");
            c.Step(colony.Speciality != null && colony.Speciality.version == 2, "the current speciality is still version 2");
            var item = Find.CurrentMap.listerThings.AllThings.FirstOrDefault(t => t.thingIDNumber.ToString() == ctx.Recall("item"));
            var tags = item == null ? null : CompMakerTags.Of(item);
            c.Observe("item tags", tags == null ? "item missing" : string.Join(", ", tags.Tags.Select(t => t.factionName + " v" + t.version)));
            c.Step(tags != null && tags.Tags.Count == 2 && tags.Tags.Select(t => t.version).OrderBy(v => v).SequenceEqual(new[] { 1, 2 }),
                "the item still carries both versions of the colony tag");
            var master = Find.CurrentMap.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => p.thingIDNumber.ToString() == ctx.Recall("master"));
            if (master == null) c.Note("the master is not on the loaded map");
            else
            {
                var def = GearClassifier.DefsIn(colony.Speciality.category).First(colony.Speciality.AppliesTo);
                var made = Make(def);
                MakerRecords.Stamp(made, Faction.OfPlayer, master, Faction.OfPlayer.Name, null, master.Name.ToStringFull);
                c.Step(CompMakerTags.Of(made)?.Has(colony.Speciality) == true, "the master crafts with the colony speciality after the reload");
            }
            c.Step(FactionText.SpecialtyBlock(Faction.OfPlayer)?.Contains(colony.Speciality.category.Label()) == true, "the colony's faction info still shows its speciality");
            c.Conclude();
            yield break;
        }

        var map = ctx.Map;
        var colonyNow = ColonyTraditions.Current;
        var playerTech = Faction.OfPlayer.def.techLevel;
        GearCategory category = GearCategory.None;
        ThingDef low = null, high = null;
        {
            var c = ctx.Begin(Canary);
            c.Step(colonyNow != null, "the colony traditions component exists");
            if (colonyNow == null) yield break;
            c.Step(colonyNow.Speciality == null && !colonyNow.Known.Any(), "a new colony has no speciality and knows no tradition");
            c.Step(FactionText.SpecialtyBlock(Faction.OfPlayer) == null, "the colony's faction info shows no speciality");
            foreach (var cat in GearCategories.All.Where(k => SpecialtyRoller.BonusesFor(k).Any()))
            {
                var defs = GearClassifier.DefsIn(cat).ToList();
                low = defs.FirstOrDefault(d => GearClassifier.AtOrBelow(d, playerTech) && Reforging.BenchesFor(d).Any(b => b.building != null && DefDatabase<RecipeDef>.AllDefs.Any(r => r.products != null && r.products.Any(p => p.thingDef == d))));
                high = defs.FirstOrDefault(d => GearClassifier.TechOf(d) != TechLevel.Undefined && GearClassifier.TechOf(d) > playerTech);
                if (low != null && high != null) { category = cat; break; }
            }
            c.Observe("colony tech", playerTech).Observe("category", category + ": " + low?.defName + " / " + high?.defName);
            c.Step(category != GearCategory.None, "a category has craftable gear at the colony's tech level and gear above it");
            if (category == GearCategory.None) yield break;
            c.Conclude();
        }

        var bonus = SpecialtyRoller.BonusesFor(category).First();
        Tradition v1;
        {
            var c = ctx.Begin(Found);
            v1 = colonyNow.Found(category, bonus);
            c.Observe("speciality", v1 == null ? "null" : v1.factionName + " " + v1.category + " " + v1.Describe() + " v" + v1.version);
            if (!Kit.Require(ctx, Found, (v1 != null, "founding returned the tradition"))) yield break;
            c.Step(v1.factionLoadId == Faction.OfPlayer.loadID && v1.factionName == Fixtures.ColonyFaction, "it is the player faction's tradition, under the colony's name");
            c.Step(v1.version == 1, "the first speciality is version 1");
            c.Step(v1.percent >= bonus.minPercent && v1.percent <= bonus.maxPercent, $"its size {v1.percent}% is within {bonus.minPercent}-{bonus.maxPercent}%");
            c.Step(colonyNow.Speciality == v1 && colonyNow.Knows(v1), "it is the colony's current speciality and a known tradition");
            var info = FactionText.SpecialtyBlock(Faction.OfPlayer);
            c.Observe("faction info", info);
            c.Step(info == "Speciality: " + category.Label() + "\nTrait: " + v1.Describe(), "the colony's faction info shows the speciality and its trait");
            c.Step(Faction.OfPlayer.GetReportText.Contains("Speciality: " + category.Label()), "and so does the info card's description");
            c.Conclude();
        }

        var shop = Kit.Area(ctx, 9, 8);
        var smith = Kit.Worker(ctx, new IntVec3(shop.minX + 3, 0, shop.minZ + 4), WorkTypeDefOf.Smithing, SkillDefOf.Crafting);
        smith.story.traits.GainTrait(new Trait(MakersMarkTraitDefOf.MakersMark_MasterCraftsman, 0, true));
        var plain = Kit.Worker(ctx, new IntVec3(shop.minX + 1, 0, shop.minZ + 1), WorkTypeDefOf.Hauling);
        {
            var c = ctx.Begin(Crafting);
            c.Step(ColonyTraditions.IsColonyMaster(smith) && !ColonyTraditions.IsColonyMaster(plain), "one colonist is a master and one is not");
            var byMaster = Make(low);
            MakerRecords.Stamp(byMaster, Faction.OfPlayer, smith, Faction.OfPlayer.Name, null, smith.Name.ToStringFull);
            var byPlain = Make(low);
            MakerRecords.Stamp(byPlain, Faction.OfPlayer, plain, Faction.OfPlayer.Name, null, plain.Name.ToStringFull);
            c.Observe("master's tags", string.Join(", ", CompMakerTags.Of(byMaster).Tags.Select(t => t.factionName)));
            c.Step(CompMakerTags.Of(byMaster).Has(v1), "the master's " + low.label + " carries the colony tag");
            c.Step(CompMakerTags.Of(byPlain).Tags.Count == 0, "the non-master's carries none");
            c.Conclude();
        }

        {
            var c = ctx.Begin(AnyTech);
            c.Observe("item", high.defName + " at " + GearClassifier.TechOf(high) + ", colony " + playerTech);
            c.Step(v1.AppliesTo(high), "the colony tradition applies to gear above the colony's tech level");
            var item = Make(high);
            MakerRecords.Stamp(item, Faction.OfPlayer, smith, Faction.OfPlayer.Name, null, smith.Name.ToStringFull);
            c.Step(CompMakerTags.Of(item)?.Has(v1) == true, "the master's " + high.label + " carries the colony tag");
            c.Conclude();
        }

        Thing bench;
        {
            var c = ctx.Begin(NoSeal);
            var item = Make(low);
            item.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Excellent, ArtGenerationContext.Colony);
            GenSpawn.Spawn(item, new IntVec3(shop.minX + 5, 0, shop.minZ + 4), map);
            var benchDef = Reforging.BenchesFor(low).First(b => b.building != null);
            bench = Kit.Place(ctx, benchDef, new IntVec3(shop.minX + 5, 0, shop.minZ + 6), Rot4.North, benchDef.MadeFromStuff ? GenStuff.DefaultStuffFor(benchDef) : null);
            if (bench.TryGetComp<CompPowerTrader>() != null) Kit.HoldPower(ctx, bench, true);
            bench.TryGetComp<CompRefuelable>()?.Refuel(1000f);
            var cost = Reforging.Cost(item);
            var materials = ThingMaker.MakeThing(cost.thingDef);
            materials.stackCount = System.Math.Min(cost.count * 6, cost.thingDef.stackLimit);
            GenSpawn.Spawn(materials, new IntVec3(shop.minX + 7, 0, shop.minZ + 2), map);
            ctx.Setup($"{smith.LabelShort} is a master; an Excellent {low.label} with no tags lies by a {benchDef.label}; the colony has no seal");
            c.Step(map.listerThings.ThingsOfDef(MakersMarkSealDefOf.MakersMark_Seal).Count == 0, "the colony has no seal");
            var report = Reforging.CheckAll(item, v1, -1, map);
            c.Step(report.Accepted, "reforging with the colony tradition is allowed" + (report.Accepted ? "" : " (" + report.Reason + ")"));
            var orderReport = Reforging.CheckOrder(item, new List<ReforgePick> { new ReforgePick(v1, -1) }, map);
            c.Step(orderReport.Accepted, "a one-pick order of it is allowed" + (orderReport.Accepted ? "" : " (" + orderReport.Reason + ")"));
            int stuffBefore = Reforging.MaterialsOn(map, cost.thingDef);
            var tags = CompMakerTags.Of(item);
            ReforgeOrders.Current.Place(item, v1, -1);
            for (int t = 0; t < 40 && !tags.Has(v1); t++) yield return Wait.Ticks(300);
            c.Observe("smith job", smith.CurJob?.def?.defName);
            c.Step(tags.Has(v1), "the master reforged the colony tag onto the gear");
            c.Step(Reforging.MaterialsOn(map, cost.thingDef) == stuffBefore - cost.count, "the materials were used up");
            c.Step(map.listerThings.ThingsOfDef(MakersMarkSealDefOf.MakersMark_Seal).Count == 0, "no seal was made or needed");
            c.Step(ReforgeOrders.Current.OrderFor(item) == null, "the order is cleared");
            // A faction tradition still needs its faction's seal.
            var foreign = v1.Copy();
            foreign.factionLoadId = 777002;
            foreign.factionName = "Test Folk";
            foreign.version = 0;
            foreign.techLevel = playerTech;
            colonyNow.Learn(foreign);
            var fresh = Make(low);
            fresh.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Excellent, ArtGenerationContext.Colony);
            var refused = Reforging.CheckAll(fresh, foreign, -1, map);
            c.Observe("faction tradition", refused.Accepted ? "accepted" : refused.Reason);
            c.Step(!refused.Accepted && refused.Reason == "MakersMark_ReforgeNoSeal".Translate("Test Folk").Resolve(), "a faction tradition is refused for want of its seal");
            // A learned faction tradition in the category does not go on at craft, while the colony's own still does.
            var madeAfter = Make(low);
            MakerRecords.Stamp(madeAfter, Faction.OfPlayer, smith, Faction.OfPlayer.Name, null, smith.Name.ToStringFull);
            c.Step(CompMakerTags.Of(madeAfter).Has(v1) && !CompMakerTags.Of(madeAfter).Has(foreign), "a master's craft carries the colony tag and not the learned faction tradition");
            c.Conclude();
        }

        Thing both = null;
        {
            var c = ctx.Begin(Versions);
            var v2 = colonyNow.Found(category, bonus);
            c.Step(v2 != null && v2.version == 2 && colonyNow.Speciality == v2, "a second founding in the category is version 2 and the current speciality");
            c.Step(colonyNow.Knows(v1) && colonyNow.Knows(v2) && !v1.SameAs(v2), "both versions are known, and they are not the same tradition");
            var crafted = Make(low);
            MakerRecords.Stamp(crafted, Faction.OfPlayer, smith, Faction.OfPlayer.Name, null, smith.Name.ToStringFull);
            c.Step(CompMakerTags.Of(crafted).Has(v1) && CompMakerTags.Of(crafted).Has(v2), "a master's craft still carries the former speciality as well as the current one");
            both = Make(low);
            both.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Excellent, ArtGenerationContext.Colony);
            var tags = CompMakerTags.Of(both);
            bool added1 = tags.Add(v1), added2 = tags.Add(v2);
            c.Step(added1 && added2 && tags.Has(v1) && tags.Has(v2), "both versions go on one item");
            var order = Make(low);
            order.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Excellent, ArtGenerationContext.Colony);
            GenSpawn.Spawn(order, new IntVec3(shop.minX + 3, 0, shop.minZ + 2), map);
            var picks = new List<ReforgePick> { new ReforgePick(v1, -1), new ReforgePick(v2, -1) };
            var report = Reforging.CheckOrder(order, picks, map);
            c.Step(report.Accepted, "one reforge order can pick both versions" + (report.Accepted ? "" : " (" + report.Reason + ")"));
            var foreign = colonyNow.Known.First(t => t.factionLoadId == 777002);
            var twice = Reforging.CheckOrder(order, new List<ReforgePick> { new ReforgePick(foreign, -1), new ReforgePick(foreign.Copy(), -1) }, map);
            c.Step(!twice.Accepted, "the same faction twice is still refused");
            GenSpawn.Spawn(both, new IntVec3(shop.minX + 1, 0, shop.minZ + 6), map);
            c.Conclude();
        }

        {
            var c = ctx.Begin(OldSave);
            var faction = Find.FactionManager.AllFactionsListForReading.First(f => !f.IsPlayer);
            var fresh = new Tradition(faction, category, bonus, bonus.minPercent);
            c.Step(fresh.version == 0, "a faction tradition is version 0");
            string folder = GenFilePaths.SaveDataFolderPath;
            string savedPath = Path.Combine(folder, "MakersMarkTest-tradition-saved.xml");
            Scribe.saver.InitSaving(savedPath, "savegame");
            var toSave = fresh;
            Scribe_Deep.Look(ref toSave, "tradition");
            Scribe.saver.FinalizeSaving();
            string saved = File.ReadAllText(savedPath);
            c.Observe("saved", saved);
            c.Step(saved.Contains("makersMarkBonus") && !saved.Contains("makersMarkVersion"), "a faction tradition is saved with no version node, as before");

            // As a save from before versions would hold them: a tradition (a tag or a known tradition) and a reforge pick.
            string body = "<makersMarkFactionId>" + faction.loadID + "</makersMarkFactionId><makersMarkFactionName>" + SecurityElementEscape(faction.Name)
                + "</makersMarkFactionName><makersMarkCategory>" + category + "</makersMarkCategory><makersMarkBonus>" + bonus.defName
                + "</makersMarkBonus><makersMarkPercent>" + bonus.minPercent + "</makersMarkPercent><makersMarkTechLevel>" + faction.def.techLevel + "</makersMarkTechLevel>";
            string oldPath = Path.Combine(folder, "MakersMarkTest-tradition-old.xml");
            File.WriteAllText(oldPath, "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<savegame><tradition>" + body + "</tradition><pick><makersMarkTradition>" + body
                + "</makersMarkTradition><makersMarkSlot>1</makersMarkSlot></pick></savegame>");
            Tradition loaded = null;
            ReforgePick pick = null;
            Scribe.loader.InitLoading(oldPath);
            Scribe_Deep.Look(ref loaded, "tradition");
            Scribe_Deep.Look(ref pick, "pick");
            Scribe.loader.FinalizeLoading();
            File.Delete(savedPath);
            File.Delete(oldPath);
            c.Step(loaded != null && loaded.version == 0 && loaded.SameAs(fresh), "the old tradition loads as version 0 and matches the faction's tradition");
            c.Step(pick?.tradition != null && pick.tradition.version == 0 && pick.slot == 1 && pick.tradition.SameAs(fresh), "the old reforge pick loads intact and matches");
            var item = Make(low);
            item.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Excellent, ArtGenerationContext.Colony);
            CompMakerTags.Of(item).Add(loaded);
            c.Step(CompMakerTags.Of(item).Has(fresh) && !CompMakerTags.Of(item).Add(fresh), "an old tag counts as the faction's tradition on an item");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Before);
            c.Observe("colony", Fingerprint(colonyNow));
            ctx.Remember("colony", Fingerprint(colonyNow));
            ctx.Remember("item", both.thingIDNumber.ToString());
            ctx.Remember("master", smith.thingIDNumber.ToString());
            c.Step(colonyNow.Speciality?.version == 2, "the current speciality is version 2");
            c.Conclude();
        }
        yield return Wait.Reload();
    }

    private static string SecurityElementEscape(string s) => System.Security.SecurityElement.Escape(s);

    private static Thing Make(ThingDef def) => ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);

    private static string Fingerprint(ColonyTraditions colony) =>
        string.Join(";", colony.Known.Where(t => t.IsColony).Select(t => t.factionLoadId + "/" + t.factionName + "/" + t.category + "/" + t.bonusDefName + "/" + t.percent + "/" + t.techLevel + "/v" + t.version));
}
