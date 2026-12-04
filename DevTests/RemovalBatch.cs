using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using MakerRecord;
using RimWorld;
using RimWorldDevTests;
using Verse;

namespace MakersMark.DevTests;

// Removing the mod from a save. The runner ships inside this mod, so the harness cannot load a save without it.
// This batch builds the save that is most likely to break (gear and a seal in a master's pack mid-reforge, a prisoner set to
// learn a tradition, tagged gear on the ground and in hand, a license, roster masters) and writes what the removal check
// should find to removal-expect.txt. tools/removal-check/removal_check.py then loads that save with the mod switched off.
public sealed class RemovalBatch : Batch
{
    private const string BuildSave = "makersmark.removal.build-save", Reloaded = "makersmark.removal.reload-with-mod";

    public override string Id => "makersmark-removal";
    public override int SegmentCount => 2;
    public override int MapSize => 50;

    public override IReadOnlyList<PlannedCase> Plan => new[]
    {
        new PlannedCase(BuildSave, Levels.PlayerWorkflow, "a save holds tagged gear on the ground, in hand and in a master's pack mid-reforge, seals, a license, a prisoner set to teach a tradition and roster masters; the expectations file is written for the removal check"),
        new PlannedCase(Reloaded, Levels.Mechanical, "with the mod present the save loads and the tagged gear still carries its tags; tools/removal-check/removal_check.py then loads it without the mod"),
    };

    private static IntVec3 Shop(CellRect shop, int dx, int dz) => new IntVec3(shop.minX + dx - 3, 0, shop.minZ + dz - 2);

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        var map = ctx.Map;
        if (index == 1)
        {
            yield return Wait.Ticks(2);
            var c = ctx.Begin(Reloaded);
            var tagged = new List<Thing>();
            foreach (var line in File.ReadAllLines(Path.Combine(GenFilePaths.SaveDataFolderPath, "MakersMarkTests", "removal-expect.txt")).Where(l => l.StartsWith("tagged=")))
            {
                int id = int.Parse(line.Substring(7).Split(',')[0]);
                var found = Find.Maps.SelectMany(m => Fixtures.AllOf(m, DefDatabase<ThingDef>.GetNamed("MeleeWeapon_LongSword"))).FirstOrDefault(t => t.thingIDNumber == id);
                if (found != null) tagged.Add(found);
            }
            c.Observe("taggedSwordsFound", tagged.Count);
            c.Step(tagged.Count == 3 && tagged.All(t => CompMakerTags.Of(t)?.Tags.Count == 1), "with the mod present the three tagged swords load with their tags");
            c.Conclude();
            yield break;
        }

        yield return Wait.Ticks(2);
        var world = MakersMarkWorld.Current;
        var colony = ColonyTraditions.Current;
        var c0 = ctx.Begin(BuildSave);
        var specialists = Find.FactionManager.AllFactionsListForReading.Where(f => world.MastersOf(f).Any(m => m.pawn != null && !m.pawn.Dead)).ToList();
        if (!Kit.Require(ctx, BuildSave, (specialists.Count >= 1, "a specialist faction has a master")))
            yield break;
        var faction = specialists[0];
        // The gear's traditions come from two other factions, so the captive master's own tradition stays unknown to the colony.
        var gearFaction = Find.FactionManager.AllFactionsListForReading.First(f => !f.IsPlayer && f != faction);
        var other = Find.FactionManager.AllFactionsListForReading.First(f => !f.IsPlayer && f != faction && f != gearFaction);
        var blade = DefDatabase<CraftBonusDef>.GetNamed("MakersMark_Blade_Damage");
        var swordDef = DefDatabase<ThingDef>.GetNamed("MeleeWeapon_LongSword");
        var expect = new List<string>();

        Thing MakeSword(Tradition tradition)
        {
            var sword = ThingMaker.MakeThing(swordDef, GenStuff.DefaultStuffFor(swordDef));
            sword.TryGetComp<CompQuality>().SetQuality(QualityCategory.Excellent, ArtGenerationContext.Outsider);
            MakerRecords.Stamp(sword, gearFaction, null, gearFaction.Name, null, null);
            CompMakerTags.Of(sword).Add(tradition);
            // The stat the same sword has without the tag: what removal must leave.
            var twin = ThingMaker.MakeThing(swordDef, sword.Stuff);
            twin.TryGetComp<CompQuality>().SetQuality(QualityCategory.Excellent, ArtGenerationContext.Outsider);
            expect.Add($"tagged={sword.thingIDNumber},{twin.GetStatValue(StatDefOf.MeleeWeapon_DamageMultiplier).ToString(CultureInfo.InvariantCulture)},{sword.GetStatValue(StatDefOf.MeleeWeapon_DamageMultiplier).ToString(CultureInfo.InvariantCulture)}");
            return sword;
        }

        var t1 = new Tradition(gearFaction, GearCategory.Blade, blade, 14);
        var t2 = new Tradition { factionLoadId = other.loadID, factionName = other.Name, category = GearCategory.Blade, bonusDefName = blade.defName, percent = 9, techLevel = TechLevel.Ultra };
        colony.Learn(t1);
        colony.Learn(t2);

        // The shop: a master smith, a bench, the gear to reforge, a seal and the materials.
        var shop = Kit.Area(ctx, 7, 6);
        var smith = Kit.Worker(ctx, Shop(shop, 6, 6), WorkTypeDefOf.Smithing, SkillDefOf.Crafting);
        smith.story.traits.GainTrait(new Trait(MakersMarkTraitDefOf.MakersMark_MasterCraftsman, 0, true));
        var forged = MakeSword(t1);
        // Only a bench that crafts the gear can reforge it: for a sword, a smithy.
        var benchDef = Reforging.BenchesFor(forged.def).First();
        var bench = Kit.Place(ctx, benchDef, Shop(shop, 8, 6), Rot4.North, benchDef.MadeFromStuff ? GenStuff.DefaultStuffFor(benchDef) : null);
        if (bench.TryGetComp<CompPowerTrader>() != null) Kit.HoldPower(ctx, bench, true);
        bench.TryGetComp<CompRefuelable>()?.Refuel(1000f);
        GenSpawn.Spawn(forged, Shop(shop, 4, 6), map);
        var cost = Reforging.Cost(forged);
        var materials = ThingMaker.MakeThing(cost.thingDef);
        materials.stackCount = System.Math.Min(cost.count + 5, cost.thingDef.stackLimit);
        GenSpawn.Spawn(materials, Shop(shop, 5, 4), map);
        GenSpawn.Spawn(FactionSeals.Make(other, 2), Shop(shop, 6, 4), map);
        ReforgeOrders.Current.Place(forged, t2, -1);
        // A seal and a license left lying about.
        GenSpawn.Spawn(FactionSeals.Make(gearFaction, 3), Shop(shop, 2, 2), map);
        GenSpawn.Spawn(CompLicense.Make(t2), Shop(shop, 3, 2), map);

        // Gear lying on the ground, and a sword in a colonist's hand.
        var ground = MakeSword(t1);
        GenSpawn.Spawn(ground, Shop(shop, 1, 1), map);
        var holder = Kit.Worker(ctx, Shop(shop, 1, 5), WorkTypeDefOf.Hauling);
        var held = MakeSword(t2);
        holder.equipment.AddEquipment((ThingWithComps)held);

        // A prisoner master set to teach a tradition, and the warden.
        var captiveEntry = world.MastersOf(faction)[0];
        var captive = captiveEntry.pawn;
        var cell = Kit.Area(ctx, 9, 9);
        Kit.Room(ctx, cell, new IntVec3(cell.CenterCell.x, 0, cell.minZ));
        GenSpawn.Spawn(captive, cell.CenterCell + new IntVec3(2, 0, 0), map);
        captive.guest.SetGuestStatus(Faction.OfPlayer, GuestStatus.Prisoner);
        captive.guest.ToggleNonExclusiveInteraction(MakersMarkLearnDefOf.MakersMark_LearnTradition, true);
        int needed = ColonyTraditions.SessionsNeeded;
        ColonyTraditions.SessionsNeeded = 1000;
        c0.Step(!colony.Knows(captiveEntry.tradition), "the colony does not know the captive master's tradition yet");
        var warden = Kit.Worker(ctx, cell.CenterCell + new IntVec3(-2, 0, 0), WorkTypeDefOf.Warden, SkillDefOf.Social);

        // Run until the master is working the reforge, with the gear and seal already in the pack.
        bool inJob = false;
        for (int t = 0; t < 60 && !inJob; t++)
        {
            yield return Wait.Ticks(100);
            inJob = smith.CurJob?.def == MakersMarkSealDefOf.MakersMark_Reforge_Job && smith.inventory.innerContainer.Contains(forged);
        }
        // A short extra wait so the warden is in a session as well.
        yield return Wait.Ticks(300);
        c0.Observe("smith job", smith.CurJob?.def?.defName ?? "none").Observe("warden job", warden.CurJob?.def?.defName ?? "none");
        if (!inJob) c0.Observe("ready bench", Reforging.HasReadyBench(map, forged)).Observe("reforge check", Reforging.CheckAll(forged, t2, -1, map).Reason ?? "accepted");
        c0.Step(inJob, "the master is mid-reforge with the gear in their pack");
        ColonyTraditions.SessionsNeeded = needed;

        var seals = Fixtures.AllOf(map, MakersMarkSealDefOf.MakersMark_Seal);
        var licenses = Fixtures.AllOf(map, MakersMarkLicenseDefOf.MakersMark_License);
        foreach (var gone in seals.Concat(licenses)) expect.Add("gone=" + gone.thingIDNumber);
        expect.Add("pawn=" + smith.thingIDNumber + ",colonist,master");
        expect.Add("pawn=" + holder.thingIDNumber + ",colonist");
        expect.Add("pawn=" + warden.thingIDNumber + ",colonist");
        expect.Add("pawn=" + captive.thingIDNumber + ",prisoner,master");
        foreach (var f in specialists)
            foreach (var m in world.MastersOf(f).Where(m => m.pawn != null && m.pawn != captive).Take(2))
                expect.Add("pawn=" + m.pawn.thingIDNumber + ",world,master");
        c0.Observe("seals", seals.Count).Observe("licenses", licenses.Count).Observe("expectations", expect.Count);
        c0.Step(seals.Count >= 2 && licenses.Count == 1, "seals and a license are in the save");
        string path = Path.Combine(GenFilePaths.SaveDataFolderPath, "MakersMarkTests", "removal-expect.txt");
        File.WriteAllLines(path, expect);
        c0.Note("wrote " + path);
        c0.Conclude();
        yield return Wait.Reload();
    }
}
