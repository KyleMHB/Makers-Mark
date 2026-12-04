using System.Collections.Generic;
using System.Linq;
using MakerRecord;
using RimWorld;
using RimWorldDevTests;
using Verse;

namespace MakersMark.DevTests;

// Lost traditions: the world draws a few at generation, a save from before them draws them on its first load, and the colony
// learns one (here as the dev action does). It goes on gear of any tech level in its category in a normal slot, by reforging
// only: no craft carries it. Drawn and known lost traditions survive a save, and existing tags, learned traditions and reforge
// orders keep matching.
public sealed class LostTraditionsBatch : Batch
{
    private const string P = "makersmark.losttraditions.";
    private const string Canary = P + "canary", Draw = P + "world-draws-two-to-four-without-repeats", NoCraft = P + "known-lost-tradition-is-never-crafted-on",
        AnyEra = P + "goes-on-any-tech-level-in-a-normal-slot", OneOff = P + "never-on-unique-or-persona-weapons", Card = P + "info-card-shows-name-and-bonus",
        Before = P + "before-save", Reload = P + "reload-keeps-drawn-and-known", OldSave = P + "save-from-before-draws-on-first-load";

    public override string Id => "makersmark-losttraditions";
    public override int SegmentCount => 3;
    public override int MapSize => 50;

    public override IReadOnlyList<PlannedCase> Plan => new[]
    {
        new PlannedCase(Canary, Levels.Mechanical, "the lost tradition defs and the world component are loaded"),
        new PlannedCase(Draw, Levels.Mechanical, "the new world drew two to four lost traditions (at most as many as there are defs), no def twice, each bonus inside its def's range, none known to the colony"),
        new PlannedCase(NoCraft, Levels.Mechanical, "after the colony learns a drawn lost tradition, neither a colony master's craft nor a non-master's in its category carries it"),
        new PlannedCase(AnyEra, Levels.Mechanical, "the tagging dev action puts the known lost tradition on the lowest and highest tech gear of its category in a normal slot, refuses another category or an unknown lost tradition, and the tag shrinks a faction tag on the same stat"),
        new PlannedCase(OneOff, Levels.Mechanical, "unique and persona weapons take no tag, and the tagging dev action refuses a known lost tradition of their category"),
        new PlannedCase(Card, Levels.Mechanical, "the info card shows the lost tradition's name and its bonus"),
        new PlannedCase(Before, Levels.Mechanical, "the drawn and known traditions are fingerprinted, with a faction tag, a learned faction tradition and a reforge order made as before"),
        new PlannedCase(Reload, Levels.Mechanical, "after save and load the world has the same lost traditions, the colony still knows its lost tradition, and the tagged item still carries it"),
        new PlannedCase(OldSave, Levels.Mechanical, "a save with no lost traditions draws them on load, and the faction tag, learned faction tradition and reforge order still match"),
    };

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        yield return Wait.Ticks(2);
        var colony = ColonyTraditions.Current;
        var lost = LostTraditions.Current;
        var defs = DefDatabase<LostTraditionDef>.AllDefsListForReading;

        if (index == 1)
        {
            var c = ctx.Begin(Reload);
            if (!Kit.Require(ctx, Reload, (lost != null && colony != null, "the components are on the loaded world"))) yield break;
            c.Observe("before", ctx.Recall("drawn")).Observe("after", Fingerprint(lost.Drawn));
            c.Step(Fingerprint(lost.Drawn) == ctx.Recall("drawn"), "the world has the same lost traditions as before the save");
            var taught = lost.Drawn.FirstOrDefault(t => t.lostDefName == ctx.Recall("taught"));
            c.Step(taught != null && colony.Knows(taught), "the colony still knows the lost tradition it was taught");
            c.Step(colony.Known.Any(k => k.IsLost && k.Lost != null && k.SameAs(taught)), "the known copy is still a lost tradition that resolves to its def");
            var item = ById(ctx.Recall("lostItem"));
            var tag = item == null ? null : CompMakerTags.Of(item)?.Tags.FirstOrDefault(t => t.IsLost);
            c.Step(tag != null && tag.SameAs(taught) && tag.Bonus != null && tag.percent == taught.percent, "the tagged item still carries the lost tradition at its size");
            c.Conclude();

            // A save from before lost traditions has no such component; the next load must add it and draw.
            Find.World.components.Remove(lost);
            yield return Wait.Reload();
            yield break;
        }

        if (index == 2)
        {
            var c = ctx.Begin(OldSave);
            c.Step(lost != null && lost.HasDrawn, "the world without lost traditions drew them on load");
            if (lost != null) CheckDraw(c, lost.Drawn, defs);
            c.Observe("first draw", ctx.Recall("drawn")).Observe("this draw", lost == null ? "" : Fingerprint(lost.Drawn));
            var faction = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => f.loadID.ToString() == ctx.Recall("faction"));
            var specialty = faction == null ? null : MakersMarkWorld.Current.SpecialtyOf(faction);
            if (!Kit.Require(ctx, OldSave, (specialty != null, "the faction and its specialty are still there"))) yield break;
            var factionMade = ById(ctx.Recall("factionItem"));
            var tags = factionMade == null ? null : CompMakerTags.Of(factionMade);
            c.Step(tags != null && tags.Has(specialty) && tags.Tags.All(t => !t.IsLost), "the faction-made item still carries its faction's tag, not a lost one");
            c.Step(colony.Knows(specialty) && colony.Known.Any(k => k.SameAs(specialty) && !k.IsLost), "the colony still knows the learned faction tradition");
            var ordered = ById(ctx.Recall("orderItem"));
            var order = ordered == null ? null : ReforgeOrders.Current.OrderFor(ordered);
            c.Step(order != null && order.picks.Count == 1 && order.picks[0].tradition.SameAs(specialty), "the reforge order is still there and still names the faction tradition");
            c.Conclude();
            yield break;
        }

        {
            var c = ctx.Begin(Canary);
            c.Step(defs.Count >= 2, "the two test lost traditions are loaded");
            c.Step(defs.All(d => !d.ConfigErrors().Any()), "no lost tradition def has a config error");
            c.Step(lost != null && colony != null, "the lost traditions and colony traditions components exist");
            if (lost == null || colony == null) yield break;
            c.Conclude();
        }

        {
            var c = ctx.Begin(Draw);
            c.Step(lost.HasDrawn, "the new world has drawn");
            CheckDraw(c, lost.Drawn, defs);
            c.Step(lost.Drawn.All(t => !colony.Knows(t)), "the colony knows none of them yet");
            c.Conclude();
        }

        var taughtLost = lost.Drawn[0];
        var category = taughtLost.category;
        var map = ctx.Map;
        var area = Kit.Area(ctx, 9, 7);
        {
            var c = ctx.Begin(NoCraft);
            c.Observe("lost tradition", taughtLost.lostDefName + " " + category + " " + taughtLost.Describe());
            // What the dev action does.
            c.Step(colony.Learn(taughtLost) && colony.Knows(taughtLost), "the colony learned the lost tradition");
            var master = Kit.Worker(ctx, area.CenterCell, WorkTypeDefOf.Crafting, SkillDefOf.Crafting);
            master.story.traits.GainTrait(new Trait(MakersMarkTraitDefOf.MakersMark_MasterCraftsman, 0, true));
            var plain = Kit.Worker(ctx, area.CenterCell + new IntVec3(2, 0, 0), WorkTypeDefOf.Crafting, SkillDefOf.Crafting);
            c.Step(ColonyTraditions.IsColonyMaster(master) && !ColonyTraditions.IsColonyMaster(plain), "one crafter is a colony master and one is not");
            var def = Gear(category).FirstOrDefault();
            if (!Kit.Require(ctx, NoCraft, (def != null, "the category has gear that takes tags"))) yield break;
            var byMaster = Make(def);
            MakerRecords.Stamp(byMaster, Faction.OfPlayer, master, Faction.OfPlayer.Name, null, master.Name.ToStringFull);
            c.Step(CompMakerTags.Of(byMaster)?.Tags.Any(t => t.IsLost) == false, "the master's craft carries no lost tradition: it goes on by reforging only");
            var byPlain = Make(def);
            MakerRecords.Stamp(byPlain, Faction.OfPlayer, plain, Faction.OfPlayer.Name, null, plain.Name.ToStringFull);
            c.Step(CompMakerTags.Of(byPlain)?.Tags.Count == 0, "the non-master's craft carries no tag");
            c.Conclude();
        }

        Thing tagged = null;
        {
            var c = ctx.Begin(AnyEra);
            var gear = Gear(category).OrderBy(d => d.techLevel).ToList();
            var lowest = gear.FirstOrDefault();
            var highest = gear.LastOrDefault();
            if (!Kit.Require(ctx, AnyEra, (lowest != null, "the category has gear that takes tags"))) yield break;
            c.Observe("lowest", lowest.defName + " " + lowest.techLevel).Observe("highest", highest.defName + " " + highest.techLevel);
            foreach (var def in new[] { lowest, highest })
            {
                c.Step(taughtLost.AppliesTo(def) && taughtLost.AppliesForColony(def), def.defName + " (" + def.techLevel + ") is within the lost tradition's reach");
                var item = Make(def);
                var tags = CompMakerTags.Of(item);
                var report = LostTraditionsDebug.Tag(item, taughtLost);
                c.Step(report.Accepted && tags.Tags.Count == 1 && tags.Tags[0].IsLost, def.defName + " takes the lost tradition from the tagging dev action (" + report.Reason + ")");
            }
            var otherCategory = DefDatabase<ThingDef>.AllDefsListForReading.First(d => GearClassifier.TakesTags(d) && GearClassifier.Classify(d) != category
                && typeof(ThingWithComps).IsAssignableFrom(d.thingClass));
            c.Step(!LostTraditionsDebug.Tag(Make(otherCategory), taughtLost).Accepted, "the dev action refuses " + otherCategory.defName + ", outside the lost tradition's category");
            var unknown = lost.Drawn.FirstOrDefault(t => !colony.Knows(t));
            if (unknown != null)
            {
                var fits = Gear(unknown.category).First();
                c.Step(!LostTraditionsDebug.Tag(Make(fits), unknown).Accepted, "the dev action refuses a lost tradition the colony does not know");
            }

            // A normal item has one slot, and the lost tag fills it.
            var normal = Make(lowest);
            normal.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Normal, ArtGenerationContext.Colony);
            var normalTags = CompMakerTags.Of(normal);
            var rival = Find.FactionManager.AllFactionsListForReading.First(f => !f.IsPlayer && MakersMarkWorld.CanSpecialise(f));
            var sameStat = new Tradition(rival, category, taughtLost.Bonus, 12) { techLevel = TechLevel.Archotech };
            c.Step(LostTraditionsDebug.Tag(normal, taughtLost).Accepted && !LostTraditionsDebug.Tag(normal, taughtLost).Accepted, "a Normal item takes the lost tag once");
            c.Step(!normalTags.Add(sameStat) && normalTags.Tags.Count == 1, "a Normal item holding the lost tag has no slot left for a faction tag");

            // An Excellent item has two; a faction tag on the same stat counts at half beside the stronger lost one.
            tagged = Make(lowest);
            tagged.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Excellent, ArtGenerationContext.Colony);
            var tags2 = CompMakerTags.Of(tagged);
            c.Step(tags2.Add(sameStat) && LostTraditionsDebug.Tag(tagged, taughtLost).Accepted, "an Excellent item takes a faction tag and then the lost tag from the dev action");
            c.Observe("shares", tags2.ShareOf(0) + " / " + tags2.ShareOf(1));
            c.Step(tags2.ShareOf(1) == 1f && tags2.ShareOf(0) == 0.5f, "the lost tag counts in full and the weaker faction tag on the same stat at half");
            c.Conclude();
        }

        {
            var c = ctx.Begin(OneOff);
            var oneOffs = DefDatabase<ThingDef>.AllDefsListForReading.Where(d => GearClassifier.Classify(d) != GearCategory.None && GearClassifier.IsOneOff(d)
                && typeof(ThingWithComps).IsAssignableFrom(d.thingClass)).ToList();
            c.Observe("oneOffDefs", string.Join(", ", oneOffs.Select(d => d.defName)));
            c.Step(oneOffs.Count > 0, "the game has unique or persona weapons to check");
            foreach (var def in oneOffs)
            {
                var weapon = ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def));
                c.Step(CompMakerTags.Of(weapon) == null, def.defName + " has no tag comp");
                // A known lost tradition of the weapon's own category, so only the exclusion can keep it off.
                var known = lost.Drawn.FirstOrDefault(t => t.category == GearClassifier.Classify(def));
                if (known == null) continue;
                colony.Learn(known);
                c.Step(!LostTraditionsDebug.Tag(weapon, known).Accepted, def.defName + " is refused by the tagging dev action for the known " + known.lostDefName);
            }
            c.Conclude();
        }

        {
            var c = ctx.Begin(Card);
            var entry = tagged.SpecialDisplayStats().FirstOrDefault(e => e.LabelCap.ToString() == "Traits");
            string value = entry?.ValueString ?? "";
            string explanation = entry?.GetExplanationText(StatRequest.ForEmpty()) ?? "";
            string name = DefDatabase<LostTraditionDef>.GetNamed(taughtLost.lostDefName).LabelCap;
            c.Observe("value", value).Observe("explanation", explanation);
            c.Step(value.Contains("+" + taughtLost.percent + "%"), "the Traits line shows the lost tradition's bonus");
            c.Step(explanation.Contains(name + " (") && explanation.Contains(taughtLost.Describe()), "the Traits explanation names the lost tradition with its bonus");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Before);
            GenSpawn.Spawn(tagged, area.CenterCell + new IntVec3(-2, 0, 0), map);
            // The old-format pieces: a faction-made item, a learned faction tradition and a reforge order for it.
            var faction = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => MakersMarkWorld.Current.SpecialtyOf(f) is { } s
                && GearClassifier.DefsIn(s.category).Any(d => s.AppliesTo(d) && !GearClassifier.IsOneOff(d)));
            if (!Kit.Require(ctx, Before, (faction != null, "a specialist faction has gear in its category"))) yield break;
            var specialty = MakersMarkWorld.Current.SpecialtyOf(faction);
            var def = GearClassifier.DefsIn(specialty.category).First(d => specialty.AppliesTo(d) && !GearClassifier.IsOneOff(d));
            var factionItem = Make(def);
            MakerRecords.Stamp(factionItem, faction, null, faction.Name, null, null);
            GenSpawn.Spawn(factionItem, area.CenterCell + new IntVec3(-3, 0, 1), map);
            c.Step(CompMakerTags.Of(factionItem)?.Has(specialty) == true, "the faction-made item carries its faction's tag");
            colony.Learn(specialty);
            var orderItem = Make(def);
            GenSpawn.Spawn(orderItem, area.CenterCell + new IntVec3(-1, 0, 1), map);
            ReforgeOrders.Current.Place(orderItem, specialty, -1);
            c.Step(colony.Knows(specialty) && ReforgeOrders.Current.OrderFor(orderItem) != null, "the colony knows the faction tradition and a reforge order names it");
            c.Observe("drawn", Fingerprint(lost.Drawn));
            c.Conclude();
            ctx.Remember("drawn", Fingerprint(lost.Drawn));
            ctx.Remember("taught", taughtLost.lostDefName);
            ctx.Remember("lostItem", tagged.thingIDNumber.ToString());
            ctx.Remember("faction", faction.loadID.ToString());
            ctx.Remember("factionItem", factionItem.thingIDNumber.ToString());
            ctx.Remember("orderItem", orderItem.thingIDNumber.ToString());
        }
        yield return Wait.Reload();
    }

    private static void CheckDraw(CaseScope c, IReadOnlyList<Tradition> drawn, List<LostTraditionDef> defs)
    {
        c.Observe("drawn", Fingerprint(drawn));
        int min = System.Math.Min(LostTraditions.MinDrawn, defs.Count), max = System.Math.Min(LostTraditions.MaxDrawn, defs.Count);
        c.Step(drawn.Count >= min && drawn.Count <= max, "drew " + drawn.Count + ", between " + min + " and " + max);
        c.Step(drawn.Select(t => t.lostDefName).Distinct().Count() == drawn.Count, "no lost tradition is drawn twice");
        c.Step(drawn.All(t => t.Lost is { } d && t.percent >= d.minPercent && t.percent <= d.maxPercent && t.category == d.category && t.bonusDefName == d.bonus.defName),
            "each has its def's category and trait, at a size inside its def's range");
        c.Step(drawn.All(t => t.IsLost && !t.IsColony && t.Faction == null), "each belongs to no faction and is not the colony's");
    }

    private static IEnumerable<ThingDef> Gear(GearCategory category) =>
        GearClassifier.DefsIn(category).Where(d => GearClassifier.TakesTags(d) && typeof(ThingWithComps).IsAssignableFrom(d.thingClass));

    private static Thing ById(string id) => id == null ? null : Find.CurrentMap.listerThings.AllThings.FirstOrDefault(t => t.thingIDNumber.ToString() == id);

    private static Thing Make(ThingDef def) => ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);

    private static string Fingerprint(IEnumerable<Tradition> traditions) =>
        string.Join(";", traditions.Select(t => t.lostDefName + "/" + t.category + "/" + t.bonusDefName + "/" + t.percent));
}
