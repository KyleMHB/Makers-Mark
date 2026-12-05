using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorldDevTests;
using Verse;

namespace MakersMark.DevTests;

// Lost tradition effects: slower wear, self-repair, mechanoid damage, more carrying, stagger, bleeding and animal damage work on gear that is worn or wielded, and the
// info card shows each one. Two lost traditions sharing an effect on one item give it once. The Ancient flavour's defs load
// clean and every effect is used. Tags are put on gear directly: how a lost tradition gets onto gear is the reforging tickets'.
public sealed class LostTraditionEffectsBatch : Batch
{
    private const string P = "makersmark.losteffects.";
    private const string Canary = P + "canary", Wear = P + "slower-wear", Mech = P + "mechanoid-damage", Carry = P + "more-carry",
        Repair = P + "self-repair", Once = P + "shared-effect-counts-once", Card = P + "info-card-lines", Animal = P + "animal-damage",
        Stagger = P + "stagger", Bleed = P + "bleed";
    public const string Perf = "perf.lost-effects";

    // Budget for perf.lost-effects. One sweep runs every 250 ticks: it visits every weapon and apparel on the maps and the colonists'
    // gear. 2500 damaged items is a large colony's worth. The hit patches add a lookup to every hit on gear.
    private const int ItemsAtScale = 2500;
    private const double SweepBudgetMs = 2;
    private const int HitsAtScale = 500;
    private const double HitBudgetMs = 1;

    public override string Id => "makersmark-losttraditioneffects";
    public override int SegmentCount => 1;
    public override int MapSize => 50;

    public override IReadOnlyList<PlannedCase> Plan => new[]
    {
        new PlannedCase(Canary, Levels.Mechanical, "8 to 12 lost tradition defs load without config errors, each names an effect, and every effect is used by at least one"),
        new PlannedCase(Wear, Levels.Mechanical, "a weapon and a piece of apparel with slower wear lose about 30% less hit points to the same hit than an untagged twin"),
        new PlannedCase(Mech, Levels.Mechanical, "a wielded weapon with mechanoid damage does 25% more to a mechanoid, and no more to a person"),
        new PlannedCase(Animal, Levels.Mechanical, "a wielded weapon with animal damage does 25% more to an animal, and no more to a person"),
        new PlannedCase(Stagger, Levels.Mechanical, "a wounding hit from a wielded weapon with stagger staggers a person for 3 seconds and a thrumbo for a quarter of that, and the same hit from an untagged one does not"),
        new PlannedCase(Bleed, Levels.Mechanical, "a wound from a wielded weapon with bleeding is marked and bleeds 1.5 times as fast as unmarked; a wound from an untagged one is not marked"),
        new PlannedCase(Carry, Levels.Mechanical, "a colonist wearing apparel with more carrying has half again the carrying capacity stat and caravan capacity, an untagged twin changes neither, and both explanations say so"),
        new PlannedCase(Repair, Levels.Mechanical, "self-repairing gear mends while worn, while wielded and while it lies on the map, and the same gear without the effect does not"),
        new PlannedCase(Once, Levels.Mechanical, "two lost traditions with the same effect on one item give the effect once: one effect, one info card line, and the factor applied once"),
        new PlannedCase(Card, Levels.PlayerWorkflow, "the info card has one line per effect, naming it with its size, on a weapon and on apparel"),
        new PlannedCase(Perf, Levels.Diagnostic, $"the self-repair sweep over {ItemsAtScale} damaged items and a colony's gear takes under {SweepBudgetMs} ms, and the wear and mechanoid hit patches add under {HitBudgetMs} ms to {HitsAtScale} hits"),
    };

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        yield return Wait.Ticks(2);
        var defs = DefDatabase<LostTraditionDef>.AllDefsListForReading;
        var map = ctx.Map;
        var area = Kit.Area(ctx, 9, 7);
        var sword = DefDatabase<ThingDef>.GetNamed("MeleeWeapon_LongSword");
        var vest = DefDatabase<ThingDef>.GetNamed("Apparel_FlakVest");

        {
            var c = ctx.Begin(Canary);
            c.Observe("defs", defs.Count);
            c.Step(defs.Count >= 8 && defs.Count <= 12, "there are 8 to 12 lost tradition defs");
            c.Step(defs.All(d => !d.ConfigErrors().Any()), "no lost tradition def has a config error");
            var unused = new[] { LostEffect.SlowerWear, LostEffect.SelfRepair, LostEffect.MechanoidDamage, LostEffect.MoreCarry, LostEffect.Stagger, LostEffect.Bleed, LostEffect.AnimalDamage }.Where(e => defs.All(d => d.lostEffect != e)).ToList();
            c.Step(unused.Count == 0, "every effect is used by at least one def" + (unused.Count == 0 ? "" : ": none uses " + string.Join(", ", unused)));
            c.Step(defs.Select(d => d.category).Distinct().Count() >= 6, "the defs spread across at least six categories");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Wear);
            foreach (var def in new[] { sword, vest })
            {
                var plain = Make(def);
                var worn = Make(def, "MakersMark_Lost_IroncladProtocol");
                int plainLoss = Hit(plain), wornLoss = Hit(worn);
                c.Observe(def.defName, "untagged lost " + plainLoss + ", with slower wear lost " + wornLoss);
                c.Step(plainLoss > 0 && wornLoss > 0 && wornLoss < plainLoss && wornLoss >= plainLoss * 0.6f && wornLoss <= plainLoss * 0.8f,
                    def.defName + " with slower wear loses about 70% of the hit points of an untagged one");
            }
            c.Conclude();
        }

        var colonist = Kit.Worker(ctx, area.CenterCell, WorkTypeDefOf.Crafting, SkillDefOf.Crafting);
        colonist.apparel.DestroyAll();
        colonist.equipment.DestroyAllEquipment();

        {
            var c = ctx.Begin(Mech);
            var kind = DefDatabase<PawnKindDef>.AllDefsListForReading.FirstOrDefault(k => k.RaceProps.IsMechanoid && k.defName == "Mech_Lancer")
                ?? DefDatabase<PawnKindDef>.AllDefsListForReading.FirstOrDefault(k => k.RaceProps.IsMechanoid);
            if (!Kit.Require(ctx, Mech, (kind != null, "the game has a mechanoid kind"), (Faction.OfMechanoids != null, "the mechanoid faction exists"))) yield break;
            var mech = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, Faction.OfMechanoids));
            GenSpawn.Spawn(mech, area.CenterCell + new IntVec3(3, 0, 0), map);
            var hunter = Make(sword, "MakersMark_Lost_HullBreakerCadence");
            var plain = Make(sword);
            colonist.equipment.AddEquipment((ThingWithComps)hunter);
            float withEffect = HitAmount(mech, colonist, hunter), onPerson = HitAmount(colonist, colonist, hunter);
            colonist.equipment.DestroyAllEquipment();
            colonist.equipment.AddEquipment((ThingWithComps)plain);
            float without = HitAmount(mech, colonist, plain);
            c.Observe("mechanoid", kind.defName).Observe("amount with effect", withEffect).Observe("amount without", without).Observe("amount on a person", onPerson);
            c.Step(without > 0f && System.Math.Abs(withEffect / without - 1.25f) < 0.01f, "a hit from the weapon with mechanoid damage does 1.25 times the damage of the untagged one");
            c.Step(System.Math.Abs(onPerson - without) < 0.01f, "a hit on a person is not boosted");
            colonist.equipment.DestroyAllEquipment();
            mech.Destroy();
            c.Conclude();
        }

        {
            var c = ctx.Begin(Animal);
            var kind = DefDatabase<PawnKindDef>.GetNamedSilentFail("Muffalo") ?? DefDatabase<PawnKindDef>.AllDefsListForReading.FirstOrDefault(k => k.RaceProps.Animal);
            var animal = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, null));
            GenSpawn.Spawn(animal, area.CenterCell + new IntVec3(3, 0, 0), map);
            var hunter = Make(sword, "MakersMark_Lost_WindwrightDraw");
            var plain = Make(sword);
            colonist.equipment.AddEquipment((ThingWithComps)hunter);
            float withEffect = HitAmount(animal, colonist, hunter), onPerson = HitAmount(colonist, colonist, hunter);
            colonist.equipment.DestroyAllEquipment();
            colonist.equipment.AddEquipment((ThingWithComps)plain);
            float without = HitAmount(animal, colonist, plain);
            c.Observe("animal", kind.defName).Observe("amount with effect", withEffect).Observe("amount without", without).Observe("amount on a person", onPerson);
            c.Step(without > 0f && System.Math.Abs(withEffect / without - 1.25f) < 0.01f, "a hit from the weapon with animal damage does 1.25 times the damage of the untagged one");
            c.Step(System.Math.Abs(onPerson - without) < 0.01f, "a hit on a person is not boosted");
            colonist.equipment.DestroyAllEquipment();
            animal.Destroy();
            c.Conclude();
        }

        {
            var c = ctx.Begin(Stagger);
            var target = Target(ctx, area.CenterCell + new IntVec3(2, 0, 2));
            var staggering = Make(sword, "MakersMark_Lost_BreachersSpread");
            var plain = Make(sword);
            colonist.equipment.AddEquipment((ThingWithComps)plain);
            target.TakeDamage(new DamageInfo(DamageDefOf.Cut, 3f, 0f, -1f, colonist, null, plain.def));
            int plainTicks = target.stances.stagger.StaggerTicksLeft;
            colonist.equipment.DestroyAllEquipment();
            colonist.equipment.AddEquipment((ThingWithComps)staggering);
            target.TakeDamage(new DamageInfo(DamageDefOf.Cut, 3f, 0f, -1f, colonist, null, staggering.def));
            int ticks = target.stances.stagger.StaggerTicksLeft;
            int expected = UnityEngine.Mathf.RoundToInt(LostEffects.StaggerTicksFor(target) * target.GetStatValue(StatDefOf.StaggerDurationFactor));
            c.Observe("stagger ticks after an untagged hit", plainTicks).Observe("stagger ticks after a hit with stagger", ticks).Observe("expected", expected);
            c.Step(plainTicks == 0, "an untagged cut does not stagger");
            c.Step(expected > 0 && ticks == expected, "a cut from the weapon with stagger staggers for 3 seconds");
            target.Destroy();

            // A bigger target recovers sooner: a thrumbo (size 4) gets a quarter of the stagger.
            var thrumbo = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDef.Named("Thrumbo"), null));
            GenSpawn.Spawn(thrumbo, area.CenterCell + new IntVec3(-2, 0, 2), map);
            // Full penetration on the torso, so the thrumbo's hide cannot deflect the hit and leave nothing to stagger on.
            thrumbo.TakeDamage(new DamageInfo(DamageDefOf.Cut, 6f, 999f, -1f, colonist, thrumbo.RaceProps.body.corePart, staggering.def));
            int bigTicks = thrumbo.stances.stagger.StaggerTicksLeft;
            int bigExpected = UnityEngine.Mathf.RoundToInt(LostEffects.StaggerTicks / thrumbo.BodySize * thrumbo.GetStatValue(StatDefOf.StaggerDurationFactor));
            c.Observe("thrumbo body size", thrumbo.BodySize).Observe("stagger ticks on a thrumbo", bigTicks).Observe("expected on a thrumbo", bigExpected);
            c.Step(bigExpected > 0 && bigTicks == bigExpected && bigTicks < ticks, "a cut on a thrumbo staggers it for 3 seconds divided by its body size");
            colonist.equipment.DestroyAllEquipment();
            thrumbo.Destroy();
            c.Conclude();
        }

        {
            var c = ctx.Begin(Bleed);
            var plainWound = Wound(ctx, colonist, Make(sword), area.CenterCell + new IntVec3(-2, 0, 2));
            var wound = Wound(ctx, colonist, Make(sword, "MakersMark_Lost_LastFoundryEdge"), area.CenterCell + new IntVec3(-3, 0, 2));
            var plainMark = plainWound?.TryGetComp<HediffComp_LostBleed>();
            var mark = wound?.TryGetComp<HediffComp_LostBleed>();
            c.Step(plainMark != null && !plainMark.boosted, "a wound from the untagged weapon carries an unset mark");
            c.Step(mark != null && mark.boosted, "a wound from the weapon with bleeding carries the mark");
            if (mark != null)
            {
                float rate = wound.BleedRate;
                mark.boosted = false;
                float unmarked = wound.BleedRate;
                mark.boosted = true;
                c.Observe("bleed rate", rate).Observe("same wound unmarked", unmarked)
                 .Observe("wound", $"{wound.def.defName} on {wound.Part?.def.defName}, severity {wound.Severity}, dead {wound.pawn.Dead}, can bleed {wound.pawn.health.CanBleed}, tended {wound.IsTended()}, permanent {wound.IsPermanent()}, pawn {wound.pawn.kindDef.defName} {wound.pawn.genes?.Xenotype?.defName}, injuries {wound.pawn.health.hediffSet.hediffs.Count}");
                c.Step(unmarked > 0f && System.Math.Abs(rate / unmarked - LostEffects.BleedFactor) < 0.01f, "the marked wound bleeds 1.5 times as fast as unmarked");
            }
            wound?.pawn.Destroy();
            plainWound?.pawn.Destroy();
            c.Conclude();
        }

        {
            var c = ctx.Begin(Carry);
            float stat = CarryOf(colonist), caravan = MassUtility.Capacity(colonist);
            var plainVest = (Apparel)Make(vest);
            colonist.apparel.Wear(plainVest, false);
            float plainStat = CarryOf(colonist), plainCaravan = MassUtility.Capacity(colonist);
            colonist.apparel.Remove(plainVest);
            var frame = (Apparel)Make(vest, "MakersMark_Lost_PortersFrame");
            colonist.apparel.Wear(frame, false);
            float frameStat = CarryOf(colonist), frameCaravan = MassUtility.Capacity(colonist);
            var sb = new System.Text.StringBuilder();
            MassUtility.Capacity(colonist, sb);
            string breakdown = StatDefOf.CarryingCapacity.Worker.GetExplanationFull(StatRequest.For(colonist), StatDefOf.CarryingCapacity.toStringNumberSense, frameStat);
            colonist.apparel.Remove(frame);
            c.Observe("carrying capacity bare / plain vest / with the effect", $"{stat} / {plainStat} / {frameStat}")
             .Observe("caravan capacity bare / plain vest / with the effect", $"{caravan} / {plainCaravan} / {frameCaravan}");
            c.Step(plainStat > 0f && System.Math.Abs(plainStat - stat) < 0.01f && System.Math.Abs(plainCaravan - caravan) < 0.01f, "an untagged vest changes neither number");
            c.Step(System.Math.Abs(frameStat / plainStat - 1.5f) < 0.01f, "wearing the effect raises the carrying capacity stat by half");
            c.Step(plainCaravan > 0f && System.Math.Abs(frameCaravan / plainCaravan - 1.5f) < 0.01f, "wearing the effect raises the caravan and inventory capacity by half");
            c.Step(breakdown.Contains("Lost tradition: X1.5") && sb.ToString().Contains("Lost tradition: X1.5"), "both explanations list the lost tradition's factor");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Repair);
            float rate = LostEffects.RepairPerHour;
            var worn = (Apparel)Make(vest, "MakersMark_Lost_CrownOfTheWatch");
            var wielded = Make(sword, "MakersMark_Lost_CrownOfTheWatch");
            var onMap = Make(sword, "MakersMark_Lost_CrownOfTheWatch");
            var plainMap = Make(sword);
            try
            {
                // Fast enough that a few hundred ticks mend visibly; the real rate is 1% of hit points an hour.
                LostEffects.RepairPerHour = 2f;
                colonist.apparel.Wear(worn, false);
                colonist.equipment.AddEquipment((ThingWithComps)wielded);
                GenSpawn.Spawn(onMap, area.CenterCell + new IntVec3(-2, 0, 0), map);
                GenSpawn.Spawn(plainMap, area.CenterCell + new IntVec3(-3, 0, 0), map);
                var everything = new List<Thing> { worn, wielded, onMap, plainMap };
                foreach (var t in everything) t.HitPoints = 10;
                c.Step(worn.Wearer == colonist && colonist.equipment.Primary == wielded && onMap.Spawned, "one piece is worn, one wielded and one lies on the map");
                yield return Wait.Ticks(LostEffectsSweep.Interval * 2 + 10);
                c.Observe("worn", worn.HitPoints).Observe("wielded", wielded.HitPoints).Observe("onMap", onMap.HitPoints)
                    .Observe("plain on map", plainMap.HitPoints);
                c.Step(worn.HitPoints > 10, "the worn piece mended");
                c.Step(wielded.HitPoints > 10, "the wielded weapon mended");
                c.Step(onMap.HitPoints > 10, "the weapon on the map mended");
                c.Step(plainMap.HitPoints == 10, "the same weapon without the effect did not mend");
                c.Conclude();
            }
            finally
            {
                LostEffects.RepairPerHour = rate;
            }
        }

        {
            var c = ctx.Begin(Once);
            var both = Make(vest, "MakersMark_Lost_IroncladProtocol", "MakersMark_Lost_SunplateCeramic", "MakersMark_Lost_CrownOfTheWatch", "MakersMark_Lost_LongNightWeave");
            var tags = CompMakerTags.Of(both);
            c.Step(tags.Tags.Count == 4 && tags.Tags.All(t => t.IsLost), "the item holds four lost traditions, two sharing slower wear and two sharing self-repair");
            var effects = LostEffects.Of(both);
            c.Observe("effects", string.Join(", ", effects));
            c.Step(effects.Count == 2 && effects.Contains(LostEffect.SlowerWear) && effects.Contains(LostEffect.SelfRepair), "the item has each effect once");
            // Ten hours of mending: 10% of hit points once, 20% if the two traditions summed. Random rounding adds at most one point.
            both.HitPoints = both.MaxHitPoints / 2;
            int before = both.HitPoints;
            LostEffects.Repair(both, GenDate.TicksPerHour * 10);
            int mended = both.HitPoints - before, once = (int)(both.MaxHitPoints * LostEffects.RepairPerHour * 10);
            c.Step(mended >= once && mended <= once + 1, "the repair rate is applied once (" + once + " points, not " + once * 2 + "): mended " + mended);
            var plain = Make(vest);
            int plainLoss = Hit(plain), loss = Hit(both);
            c.Step(loss >= plainLoss * 0.6f && loss <= plainLoss * 0.8f, "the wear factor is applied once (about 70%, not 49%): lost " + loss + " of " + plainLoss);
            var lines = both.SpecialDisplayStats().Where(e => e.LabelCap.ToString() == "Slower wear" || e.LabelCap.ToString() == "Self-repair").ToList();
            c.Step(lines.Count == 2, "the info card has one line for each effect, not one per tradition");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Card);
            var expected = new (string tradition, ThingDef def, string label, string value)[]
            {
                ("MakersMark_Lost_IroncladProtocol", vest, "Slower wear", "-30% damage taken and deterioration"),
                ("MakersMark_Lost_CrownOfTheWatch", vest, "Self-repair", "1% of hit points an hour"),
                ("MakersMark_Lost_BreachersSpread", sword, "Stagger", "3 s stagger on hit"),
                ("MakersMark_Lost_LastFoundryEdge", sword, "Bleeding wounds", "+50% bleeding"),
                ("MakersMark_Lost_WindwrightDraw", sword, "Animal damage", "+25% damage to animals"),
                ("MakersMark_Lost_HullBreakerCadence", sword, "Mechanoid damage", "+25% damage to mechanoids"),
                ("MakersMark_Lost_PortersFrame", vest, "More carrying", "+50% carrying"),
            };
            foreach (var (tradition, def, label, value) in expected)
            {
                var item = Make(def, tradition);
                var card = Fixtures.Card(item);
                c.Observe(label, Fixtures.Line(card, label));
                c.Step(Fixtures.Line(card, label) == value, def.defName + " with " + tradition + " shows \"" + label + "\": " + value);
            }
            c.Conclude();
        }

        foreach (var wait in TimePerf(ctx, sword, vest)) yield return wait;
    }

    private static IEnumerable<Wait> TimePerf(BatchContext ctx, ThingDef sword, ThingDef vest)
    {
        var c = ctx.Begin(Perf);
        var map = ctx.Map;
        var pawns = new List<Pawn>();
        var damaged = new List<Thing>();
        try
        {
            // A large colony's gear: 30 colonists each wearing a vest and wielding a sword, and the rest of the items on the ground,
            // all damaged, one in ten self-repairing. The items are not spawned: Repair is the whole per-item cost of the sweep.
            for (int i = 0; i < 30; i++)
            {
                var pawn = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
                pawns.Add(pawn);
                pawn.apparel.DestroyAll();
                pawn.equipment.DestroyAllEquipment();
                var armour = (Apparel)Make(vest, i % 10 == 0 ? "MakersMark_Lost_CrownOfTheWatch" : null);
                pawn.apparel.Wear(armour, false);
                armour.HitPoints = armour.MaxHitPoints / 2;
                var weapon = (ThingWithComps)Make(sword, i % 10 == 0 ? "MakersMark_Lost_CrownOfTheWatch" : null);
                pawn.equipment.AddEquipment(weapon);
                weapon.HitPoints = weapon.MaxHitPoints / 2;
            }
            for (int i = 0; i < ItemsAtScale; i++)
            {
                var item = Make(i % 2 == 0 ? sword : vest, i % 10 == 0 ? "MakersMark_Lost_CrownOfTheWatch" : null);
                item.HitPoints = item.MaxHitPoints / 2;
                damaged.Add(item);
            }
            c.Observe("colonists", pawns.Count).Observe("items", damaged.Count);

            // The loop over the maps' lists is the real Sweep; the unspawned items stand for what they hold.
            void OneSweep()
            {
                LostEffectsSweep.Sweep(LostEffectsSweep.Interval);
                foreach (var item in damaged) LostEffects.Repair(item, LostEffectsSweep.Interval);
                foreach (var item in damaged) item.HitPoints = item.MaxHitPoints / 2;
            }
            double sweep = PerfTiming.MsPerCall(OneSweep, 5);
            c.Observe("sweepMs", sweep).Observe("situation", $"one sweep: {ItemsAtScale} damaged items and 30 colonists' gear, every 250 ticks");
            c.Expect("sweepMs", $"< {SweepBudgetMs}");

            // The hit patches, on their common path: gear with no effect, and a hit on a person.
            var target = (Apparel)Make(vest);
            var hit = new DamageInfo(DamageDefOf.Cut, 1f);
            void OneGearHit() { target.HitPoints = target.MaxHitPoints; target.TakeDamage(hit); }
            var wear = PerfTiming.PatchCost(HarmonyLib.AccessTools.Method(typeof(Thing), nameof(Thing.TakeDamage)), OneGearHit, calls: 2000);
            var person = pawns[0];
            GenSpawn.Spawn(person, map.Center, map);
            void OnePersonHit() { var d = new DamageInfo(DamageDefOf.Cut, 1f, 0f, -1f, person); person.PreApplyDamage(ref d, out _); }
            var mech = PerfTiming.PatchCost(HarmonyLib.AccessTools.Method(typeof(Pawn), nameof(Pawn.PreApplyDamage)), OnePersonHit, calls: 2000);
            double hits = (wear.AddedMsPerCall + mech.AddedMsPerCall) * HitsAtScale;
            c.Observe("gearHitAddedMs", wear.AddedMsPerCall).Observe("personHitAddedMs", mech.AddedMsPerCall).Observe("hitsAddedMsAtScale", hits)
                .Observe("hitsAtScale", HitsAtScale);
            c.Expect("hitsAddedMsAtScale", $"< {HitBudgetMs}");
            c.Check(sweep < SweepBudgetMs && hits < HitBudgetMs,
                $"a self-repair sweep takes {sweep:F3} ms (budget {SweepBudgetMs}) and the hit patches add {hits:F3} ms to {HitsAtScale} hits (budget {HitBudgetMs})");
        }
        finally
        {
            foreach (var pawn in pawns) if (pawn.Spawned) pawn.DeSpawn();
            foreach (var pawn in pawns) if (!Find.WorldPawns.Contains(pawn)) Find.WorldPawns.PassToWorld(pawn, PawnDiscardDecideMode.Discard);
        }
        yield break;
    }

    // A Legendary item (four slots) carrying the lost traditions, at full hit points.
    private static Thing Make(ThingDef def, params string[] traditions)
    {
        var item = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
        item.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Legendary, ArtGenerationContext.Colony);
        var comp = CompMakerTags.Of(item);
        foreach (var name in traditions)
        {
            if (name == null) continue;
            comp.Add(Tradition.ForLost(DefDatabase<LostTraditionDef>.GetNamed(name), 20));
        }
        item.HitPoints = item.MaxHitPoints;
        return item;
    }

    // The hit points one hit takes off a full item.
    private static int Hit(Thing item)
    {
        item.HitPoints = item.MaxHitPoints;
        item.TakeDamage(new DamageInfo(DamageDefOf.Cut, 20f));
        return item.MaxHitPoints - item.HitPoints;
    }

    // The damage a hit reaches the target with, after the target's PreApplyDamage.
    private static float HitAmount(Pawn target, Pawn attacker, Thing weapon)
    {
        var d = new DamageInfo(DamageDefOf.Cut, 20f, 0f, -1f, attacker, null, weapon.def);
        target.PreApplyDamage(ref d, out _);
        return d.Amount;
    }

    // A spawned stranger to hit, with no apparel to soak the hit.
    private static Pawn Target(BatchContext ctx, IntVec3 cell)
    {
        var pawn = PawnGenerator.GeneratePawn(PawnKindDefOf.Villager, null);
        pawn.apparel?.DestroyAll();
        GenSpawn.Spawn(pawn, cell, ctx.Map);
        return pawn;
    }

    // A fresh stranger's wound from one cut by the weapon, wielded by the attacker. The stranger stays spawned for the caller.
    private static Hediff_Injury Wound(BatchContext ctx, Pawn attacker, Thing weapon, IntVec3 cell)
    {
        var target = Target(ctx, cell);
        // A generated pawn can carry old scars; clear them so the only injury is the one this hit makes.
        foreach (var old in target.health.hediffSet.hediffs.OfType<Hediff_Injury>().ToList()) target.health.RemoveHediff(old);
        attacker.equipment.DestroyAllEquipment();
        attacker.equipment.AddEquipment((ThingWithComps)weapon);
        target.TakeDamage(new DamageInfo(DamageDefOf.Cut, 6f, 999f, -1f, attacker, target.RaceProps.body.corePart, weapon.def));
        attacker.equipment.DestroyAllEquipment();
        // The cut can spread into a bone under it, such as a crack on the ribcage, which never bleeds; take the torso wound itself.
        var injuries = target.health.hediffSet.hediffs.OfType<Hediff_Injury>().ToList();
        return injuries.FirstOrDefault(h => h.Part == target.RaceProps.body.corePart) ?? injuries.FirstOrDefault();
    }

    // Uncached, so a change of apparel shows at once.
    private static float CarryOf(Pawn pawn) => StatDefOf.CarryingCapacity.Worker.GetValue(StatRequest.For(pawn));
}
