using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI.Group;
using RimWorldDevTests;

namespace MakersMark.DevTests;

// A balance playtest, not a regression check: is the lost stagger (3 s on any wounding hit, whatever the target's size) too
// strong against the fights it is best at, melee chargers and big animals? Drafted colonists hold a line at one end of a
// lane and a charging enemy starts at the other. Each fight runs with the tradition's real effect and again with the effect
// swapped for one that does nothing to that enemy, so the trait and the weapon stay the same and only the stagger differs.
// Outside run-all: run it by name when the stagger's length changes.
public sealed class StaggerPlaytestBatch : Batch
{
    private const string P = "makersmark.staggerplay.";
    private const int Trials = 6, MaxTicks = 3600, Lane = 44;

    private sealed record Scenario(string Id, string What, string Weapon, string Tradition, int Shooters, string Enemy, int Enemies,
        bool Manhunter, LostEffect Inert);

    private static readonly Scenario[] Scenarios =
    {
        new(P + "revolver-vs-scyther", "one colonist with a Quiet Sidearm revolver against a charging scyther",
            "Gun_Revolver", "MakersMark_Lost_QuietSidearmPattern", 1, "Mech_Scyther", 1, false, LostEffect.AnimalDamage),
        new(P + "revolvers-vs-scythers", "three colonists with Quiet Sidearm revolvers against three charging scythers",
            "Gun_Revolver", "MakersMark_Lost_QuietSidearmPattern", 3, "Mech_Scyther", 3, false, LostEffect.AnimalDamage),
        new(P + "shotgun-vs-thrumbo", "one colonist with a Breacher's Spread shotgun against a manhunting thrumbo",
            "Gun_PumpShotgun", "MakersMark_Lost_BreachersSpread", 1, "Thrumbo", 1, true, LostEffect.MechanoidDamage),
        new(P + "revolvers-vs-thrumbo", "three colonists with Quiet Sidearm revolvers against a manhunting thrumbo",
            "Gun_Revolver", "MakersMark_Lost_QuietSidearmPattern", 3, "Thrumbo", 1, true, LostEffect.MechanoidDamage),
    };

    public override string Id => "makersmark-staggerplay";
    public override int SegmentCount => 1;
    public override int MapSize => 120;

    public override IReadOnlyList<PlannedCase> Plan =>
        Scenarios.Select(s => new PlannedCase(s.Id, Levels.Diagnostic, $"{Trials} fights each with and without the stagger: {s.What}")).ToList();

    private sealed class Fight
    {
        public int Ticks, ContactTick = -1, StaggeredBeforeContact, EnemyDowned, ColonistsDowned;
        public float ColonistInjury;
    }

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        yield return Wait.Ticks(2);
        Kit.RemoveStartingColonists(ctx);
        var area = Kit.Area(ctx, Lane, 9);

        foreach (var s in Scenarios)
        {
            var c = ctx.Begin(s.Id);
            var def = DefDatabase<LostTraditionDef>.GetNamedSilentFail(s.Tradition);
            var gun = DefDatabase<ThingDef>.GetNamedSilentFail(s.Weapon);
            var kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(s.Enemy);
            if (!Kit.Require(ctx, s.Id, (def != null, "the tradition exists"), (gun != null, "the weapon exists"), (kind != null, "the enemy kind exists"),
                    (s.Manhunter || Faction.OfMechanoids != null, "the mechanoid faction exists")))
                continue;

            var real = def.lostEffect;
            var results = new Dictionary<bool, List<Fight>> { [true] = new(), [false] = new() };
            for (int t = 0; t < Trials; t++)
                foreach (var stagger in new[] { true, false })
                {
                    def.lostEffect = stagger ? real : s.Inert;
                    var fight = new Fight();
                    try
                    {
                        foreach (var w in Run(ctx, s, area, gun, def, kind, fight)) yield return w;
                    }
                    finally { def.lostEffect = real; }
                    results[stagger].Add(fight);
                }
            def.lostEffect = real;

            foreach (var stagger in new[] { true, false })
            {
                var r = results[stagger];
                string tag = stagger ? "with stagger" : "without";
                var reached = r.Where(f => f.ContactTick >= 0).ToList();
                c.Observe($"{tag}: fights the enemy reached melee", $"{reached.Count} of {r.Count}");
                c.Observe($"{tag}: seconds to melee contact (mean, fights that reached it)",
                    reached.Count == 0 ? "never" : (reached.Average(f => f.ContactTick) / 60f).ToString("0.0"));
                c.Observe($"{tag}: share of the approach spent staggered", r.Average(f => f.StaggeredBeforeContact / (float)System.Math.Max(1, f.ContactTick >= 0 ? f.ContactTick : f.Ticks)).ToString("P0"));
                c.Observe($"{tag}: enemies downed or killed (total)", $"{r.Sum(f => f.EnemyDowned)} of {r.Count * s.Enemies}");
                c.Observe($"{tag}: colonists downed or killed (total)", $"{r.Sum(f => f.ColonistsDowned)} of {r.Count * s.Shooters}");
                c.Observe($"{tag}: colonist injury severity (mean per fight)", r.Average(f => f.ColonistInjury).ToString("0.0"));
                c.Observe($"{tag}: fight length in seconds (mean)", (r.Average(f => f.Ticks) / 60f).ToString("0.0"));
            }
            c.Step(results[true].Count == Trials && results[false].Count == Trials, $"{Trials} fights ran each way");
            c.Conclude();
        }
    }

    private static IEnumerable<Wait> Run(BatchContext ctx, Scenario s, CellRect area, ThingDef gun, LostTraditionDef def, PawnKindDef kind, Fight fight)
    {
        var map = ctx.Map;
        var colonists = new List<Pawn>();
        for (int i = 0; i < s.Shooters; i++)
        {
            var cell = new IntVec3(area.minX + 1, 0, area.CenterCell.z + (i - s.Shooters / 2) * 2);
            colonists.Add(Shooter(ctx, cell, gun, def));
        }
        var enemies = new List<Pawn>();
        for (int i = 0; i < s.Enemies; i++)
        {
            var cell = new IntVec3(area.maxX - 1, 0, area.CenterCell.z + (i - s.Enemies / 2) * 2);
            var faction = s.Manhunter ? null : Faction.OfMechanoids;
            var enemy = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, faction, forceGenerateNewPawn: true));
            GenSpawn.Spawn(enemy, cell, map);
            enemies.Add(enemy);
        }
        if (s.Manhunter)
            foreach (var e in enemies) e.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, forced: true);
        else
            LordMaker.MakeNewLord(Faction.OfMechanoids, new LordJob_AssaultColony(Faction.OfMechanoids, false, false, false, false, false), map, enemies);
        foreach (var p in colonists) p.drafter.Drafted = true;

        bool Out(Pawn p) => p.Dead || p.Downed || !p.Spawned;
        var fought = Wait.Until(() => enemies.All(Out) || colonists.All(Out), MaxTicks, () =>
        {
            fight.Ticks++;
            if (fight.ContactTick >= 0) return;
            if (enemies.Any(e => !Out(e) && colonists.Any(p => !Out(p) && e.Position.DistanceTo(p.Position) <= 1.5f)))
                fight.ContactTick = fight.Ticks;
            else if (enemies.Any(e => !Out(e) && e.stances?.stagger?.Staggered == true))
                fight.StaggeredBeforeContact++;
        });
        yield return fought;

        fight.EnemyDowned = enemies.Count(Out);
        fight.ColonistsDowned = colonists.Count(Out);
        fight.ColonistInjury = colonists.Sum(p => p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h => h.Severity));
        foreach (var p in colonists.Concat(enemies))
        {
            if (p.Corpse is { Destroyed: false } corpse) corpse.Destroy();
            else if (!p.Destroyed) p.Destroy();
        }
        foreach (var thing in area.Cells.SelectMany(c => c.GetThingList(map)).Where(t => t.def.category is ThingCategory.Item or ThingCategory.Filth).ToList())
            thing.Destroy();
        yield return Wait.Ticks(30);
    }

    // A drafted colonist with average shooting and the tradition's weapon at normal quality, and no apparel, so every fight
    // starts the same.
    private static Pawn Shooter(BatchContext ctx, IntVec3 cell, ThingDef gun, LostTraditionDef def)
    {
        var pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer, forceGenerateNewPawn: true,
            canGeneratePawnRelations: false, mustBeCapableOfViolence: true, allowAddictions: false));
        foreach (var old in pawn.health.hediffSet.hediffs.Where(h => h is Hediff_Injury || h.TendableNow(true)).ToList()) pawn.health.RemoveHediff(old);
        pawn.apparel.DestroyAll();
        pawn.equipment.DestroyAllEquipment();
        pawn.skills.GetSkill(SkillDefOf.Shooting).Level = 8;
        pawn.skills.GetSkill(SkillDefOf.Melee).Level = 6;
        GenSpawn.Spawn(pawn, cell, ctx.Map);
        var weapon = (ThingWithComps)ThingMaker.MakeThing(gun);
        weapon.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Normal, ArtGenerationContext.Colony);
        CompMakerTags.Of(weapon).Add(Tradition.ForLost(def, 22));
        pawn.equipment.AddEquipment(weapon);
        return pawn;
    }
}
