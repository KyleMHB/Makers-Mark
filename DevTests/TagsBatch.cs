using System;
using System.Collections.Generic;
using System.Linq;
using MakerRecord;
using RimWorld;
using RimWorld.Planet;
using RimWorldDevTests;
using Verse;

namespace MakersMark.DevTests;

// A specialist faction's gear carries its tradition tag, the tag's trait changes the stat, tags stop at the faction's
// tech level, unique and persona weapons take none, and tags survive a save.
public sealed class TagsBatch : Batch
{
    private const string P = "makersmark.tags.";
    private const string Canary = P + "canary", Raider = P + "raider-gear", Penetration = P + "melee-penetration-and-wearer",
        TechCap = P + "tech-level-cap", Visible = P + "tooltip-and-derived-notes", OneOff = P + "unique-and-persona", Before = P + "before-save", After = P + "reload-keeps-tags";

    public override string Id => "makersmark-tags";
    public override int SegmentCount => 2;
    public override int MapSize => 50;

    public override IReadOnlyList<PlannedCase> Plan => new[]
    {
        new PlannedCase(Canary, Levels.Mechanical, "gear that can take a tag has the tag comp, gear that cannot has none, and every stat a trait changes has the tag stat part"),
        new PlannedCase(Raider, Levels.PlayerWorkflow, "raiders generated for a specialist faction carry tagged gear in its specialty, with the maker's mark, the tag on the info card and the bonus in the stat"),
        new PlannedCase(Penetration, Levels.Mechanical, "a melee armour penetration tag raises the weapon's penetration, and a wearer tag changes the wearer's move speed"),
        new PlannedCase(Visible, Levels.Mechanical, "a tagged longsword's hover tooltip lists its tags, and the melee damage per second and armour penetration breakdowns note the tags their figures include"),
        new PlannedCase(TechCap, Levels.Mechanical, "for every faction and category, every item at or below the faction's tech level that the trait changes is tagged and none above it is"),
        new PlannedCase(OneOff, Levels.Mechanical, "unique (Odyssey) and persona (Royalty) weapons take no tag from a specialist but keep the maker's mark, where a normal weapon of the category is tagged"),
        new PlannedCase(Before, Levels.Mechanical, "a tagged item is spawned on the map and its tags are recorded"),
        new PlannedCase(After, Levels.Mechanical, "after save and load the item has the same tag, the stat still includes it and the info card still shows it"),
    };

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        if (index == 1)
        {
            yield return Wait.Ticks(2);
            AfterReload(ctx);
            yield break;
        }

        yield return Wait.Ticks(2);
        var world = MakersMarkWorld.Current;
        var able = Find.FactionManager.AllFactionsListForReading.Where(MakersMarkWorld.CanSpecialise).ToList();
        if (!Kit.Require(ctx, Canary, (world != null, "the world component exists"), (able.Count >= 3, "the world has factions that can specialise")))
            yield break;
        var original = able.ToDictionary(f => f, f => world.Get(f).specialty);

        {
            var c = ctx.Begin(Canary);
            var tagged = DefDatabase<ThingDef>.AllDefsListForReading.Where(d => d.comps != null && d.comps.Any(p => p.compClass == typeof(CompMakerTags))).ToList();
            var gear = DefDatabase<ThingDef>.AllDefsListForReading.Where(d => GearClassifier.Classify(d) != GearCategory.None).ToList();
            c.Observe("defsWithComp", tagged.Count).Observe("gearDefs", gear.Count);
            c.Step(tagged.Count > 0 && tagged.All(GearClassifier.TakesTags), "every def with the tag comp can take tags");
            c.Step(gear.Where(GearClassifier.TakesTags).All(d => !typeof(ThingWithComps).IsAssignableFrom(d.thingClass) || tagged.Contains(d)), "every gear def that can take tags has the comp");
            c.Step(gear.Where(d => !GearClassifier.TakesTags(d)).All(d => !tagged.Contains(d)), "no gear def that cannot take tags has the comp");
            var missing = DefDatabase<CraftBonusDef>.AllDefsListForReading.Where(b => b.kind == BonusKind.Stat && (b.stat.parts == null || !b.stat.parts.Any(p => p is StatPart_MakerTag))).Select(b => b.defName).ToList();
            c.Observe("traitsWithoutPart", string.Join(", ", missing));
            c.Step(missing.Count == 0, "every stat a trait changes has the tag stat part");
            c.Step(new[] { "MeleeWeapon_AverageDPS", "MeleeWeapon_AverageArmorPenetration" }.All(n => DefDatabase<StatDef>.GetNamed(n).parts?.Any(p => p is StatPart_MakerTagNote) == true),
                "melee damage per second and average armour penetration carry the tag note");
            c.Conclude();
        }

        // A specialist with a tradition we choose, so the gear it carries is known to fit. The most common taggable category among
        // a sample of its pawns' gear (not Utility, whose traits change the wearer).
        var faction = able.First(f => f.def.techLevel >= TechLevel.Industrial);
        Tradition tradition = null;
        var made = new List<Pawn>();
        {
            var counts = new Dictionary<GearCategory, int>();
            var sampled = new List<ThingDef>();
            foreach (var pawn in Generate(faction, 20, made))
                foreach (var item in Gear(pawn).Where(i => GearClassifier.TakesTags(i.def) && GearClassifier.AtOrBelow(i.def, faction.def.techLevel)))
                {
                    var category = GearClassifier.Classify(item.def);
                    sampled.Add(item.def);
                    if (category != GearCategory.Utility) counts[category] = counts.TryGetValue(category, out var n) ? n + 1 : 1;
                }
            if (counts.Count > 0)
            {
                var best = counts.OrderByDescending(kv => kv.Value).First().Key;
                // A trait only goes on gear it changes (a cowboy hat takes no armour trait), so take the one that changes most of the sample.
                var inBest = sampled.Where(d => GearClassifier.Classify(d) == best).ToList();
                var bonus = SpecialtyRoller.BonusesFor(best).Where(b => !b.wearer).OrderByDescending(b => inBest.Count(b.HasEffectOn)).First();
                tradition = new Tradition(faction, best, bonus, 12);
                world.Get(faction).specialty = tradition;
            }
        }

        {
            var c = ctx.Begin(Raider);
            if (!Kit.Require(ctx, Raider, (tradition != null, "sample pawns of " + faction.Name + " carried gear that can take a tag")))
                yield break;
            ctx.Setup($"Generated pawns of {faction.Name} ({faction.def.techLevel}) and gave it the specialty {tradition.category} / {tradition.bonusDefName} +{tradition.percent}%");
            c.Observe("faction", faction.Name).Observe("specialty", tradition.category + " " + tradition.Describe());
            var items = Generate(faction, 30, made).SelectMany(p => Gear(p)).Where(i => GearClassifier.TakesTags(i.def)).ToList();
            var carrying = items.Where(i => CompMakerTags.Of(i)?.Tags.Count > 0).ToList();
            var eligible = items.Where(i => tradition.AppliesTo(i.def)).ToList();
            c.Observe("items", items.Count).Observe("tagged", carrying.Count).Observe("eligible", eligible.Count);
            c.Step(carrying.Count > 0, "the faction's pawns carry tagged gear in its specialty");
            c.Step(carrying.All(i => tradition.AppliesTo(i.def)), "every tagged item is in the specialty and at or below the faction's tech level");
            c.Step(eligible.All(i => CompMakerTags.Of(i)?.Tags.Count == 1), "every item that fits the specialty carries exactly one tag");
            c.Step(items.Except(eligible).All(i => CompMakerTags.Of(i)?.Tags.Count == 0), "gear outside the specialty carries none");
            if (carrying.Count > 0)
            {
                var item = carrying[0];
                var tag = CompMakerTags.Of(item).Tags.Single();
                c.Step(MakerRecords.Get(item)?.FactionName == faction.Name, "the tagged item shows the faction as its maker");
                c.Step(tag.factionLoadId == faction.loadID && tag.bonusDefName == tradition.bonusDefName && tag.percent == tradition.percent, "the tag is the faction's tradition");
                var card = Fixtures.Card(item);
                var expected = $"{faction.Name} ({tradition.category.Label()}): {tradition.Describe()}";
                c.Observe("card", string.Join(" | ", card.Select(kv => kv.Key + "=" + kv.Value)));
                var entry = item.SpecialDisplayStats().Single(e => e.LabelCap.ToString() == "Traits");
                c.Step(Fixtures.Line(card, "Traits") == tradition.Describe(), "the info card's traits line names the effect: " + tradition.Describe());
                c.Step(entry.GetExplanationText(StatRequest.ForEmpty()).Contains("- " + expected), "clicking the line shows the tag and its bonus: " + expected);
                var stat = tradition.Bonus.stat ?? AveragePenetration;
                var twin = Twin(item);
                float with = item.GetStatValue(stat), without = twin.GetStatValue(stat), factor = tradition.Bonus.FactorAt(tradition.percent);
                c.Observe("stat", stat.defName).Observe("tagged", with).Observe("untagged", without);
                c.Step(Close(with, without * factor), $"the {stat.defName} of the tagged item is the untagged value x{factor}");
                if (tradition.Bonus.stat != null)
                {
                    string explanation = stat.Worker.GetExplanationFull(StatRequest.For(item), stat.toStringNumberSense, with);
                    c.Observe("explanation", explanation.Replace("\n", " | "));
                    c.Step(explanation.IndexOf("Traits: x" + factor.ToString("0.###"), StringComparison.OrdinalIgnoreCase) >= 0, "the stat's breakdown on the info card lists the tag");
                }
            }
            c.Conclude();
        }

        {
            var c = ctx.Begin(Penetration);
            var blade = SpecialtyRoller.BonusesFor(GearCategory.Blade).First(b => b.kind == BonusKind.MeleeArmorPenetration);
            var sword = DefDatabase<ThingDef>.GetNamed("MeleeWeapon_LongSword");
            var weapon = ThingMaker.MakeThing(sword, GenStuff.DefaultStuffFor(sword));
            var plain = ThingMaker.MakeThing(sword, weapon.Stuff);
            CompMakerTags.Of(weapon).Add(new Tradition(faction, GearCategory.Blade, blade, 15));
            float with = weapon.GetStatValue(AveragePenetration), without = plain.GetStatValue(AveragePenetration);
            c.Observe("penetrationWith", with).Observe("penetrationWithout", without);
            c.Step(without > 0f && Close(with, without * 1.15f), "a +15% armour penetration tag raises the weapon's average penetration by 15%");

            var move = SpecialtyRoller.BonusesFor(GearCategory.Utility).First(b => b.stat == StatDefOf.MoveSpeed);
            var belt = (Apparel)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("Apparel_ShieldBelt"));
            var wearer = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
            made.Add(wearer);
            wearer.apparel.Wear(belt, false);
            float speed = wearer.GetStatValue(StatDefOf.MoveSpeed);
            CompMakerTags.Of(belt).Add(new Tradition(faction, GearCategory.Utility, move, 10));
            float faster = wearer.GetStatValue(StatDefOf.MoveSpeed);
            c.Observe("speedWithout", speed).Observe("speedWith", faster);
            c.Step(speed > 0f && Close(faster, speed * 1.10f), "a +10% move speed tag on a worn belt raises the wearer's move speed by 10%");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Visible);
            var sword = DefDatabase<ThingDef>.GetNamed("MeleeWeapon_LongSword");
            var weapon = ThingMaker.MakeThing(sword, GenStuff.DefaultStuffFor(sword));
            weapon.TryGetComp<CompQuality>().SetQuality(QualityCategory.Good, ArtGenerationContext.Outsider);
            var comp = CompMakerTags.Of(weapon);
            var damage = DefDatabase<CraftBonusDef>.GetNamed("MakersMark_Blade_Damage");
            var speed = DefDatabase<CraftBonusDef>.GetNamed("MakersMark_Blade_AttackSpeed");
            // An item holds one tag per faction and category, so the second tag comes from another faction.
            var other = able.First(f => f != faction);
            c.Step(comp.Add(new Tradition(faction, GearCategory.Blade, damage, 14)) && comp.Add(new Tradition(other, GearCategory.Blade, speed, 12)), "a good longsword takes a damage and an attack speed tag");
            ctx.Setup($"Made a good {weapon.LabelCap} and gave it {faction.Name}'s +14% damage and {other.Name}'s +12% attack speed tags");

            string tip = weapon.GetTooltip().text;
            c.Observe("tooltip", tip.Replace("\n", " | "));
            string line = "Traits: " + string.Join(", ", comp.Tags.Select(t => t.Describe()));
            c.Step(tip.IndexOf(line, StringComparison.OrdinalIgnoreCase) >= 0 && tip.Split('\n').Count(l => l.StartsWith("Trait")) == 1,
                "the hover tooltip lists the traits on one line: " + line);

            var dps = DefDatabase<StatDef>.GetNamed("MeleeWeapon_AverageDPS");
            string dpsNote = $"Traits: damage x{damage.FactorAt(14).ToString("0.###")}, cooldown x{speed.FactorAt(12).ToString("0.###")}, included in the figures above";
            string dpsExplanation = dps.Worker.GetExplanationFull(StatRequest.For(weapon), dps.toStringNumberSense, weapon.GetStatValue(dps));
            c.Observe("dpsExplanation", dpsExplanation.Replace("\n", " | "));
            c.Step(dpsExplanation.IndexOf(dpsNote, StringComparison.OrdinalIgnoreCase) >= 0, "the melee damage per second breakdown says: " + dpsNote);

            var plain = Twin(weapon);
            string plainExplanation = dps.Worker.GetExplanationFull(StatRequest.For(plain), dps.toStringNumberSense, plain.GetStatValue(dps));
            c.Step(plainExplanation.IndexOf("Traits", StringComparison.OrdinalIgnoreCase) < 0 && plain.GetTooltip().text.IndexOf("Trait", StringComparison.OrdinalIgnoreCase) < 0,
                "an untagged longsword shows no tag line in its tooltip or damage per second breakdown");
            c.Step(Close(weapon.GetStatValue(dps), plain.GetStatValue(dps) * damage.FactorAt(14) / speed.FactorAt(12)), "the note changes nothing: the tagged sword's damage per second is the untagged value with both tags");

            var penetrating = ThingMaker.MakeThing(sword, weapon.Stuff);
            var blade = DefDatabase<CraftBonusDef>.GetNamed("MakersMark_Blade_Penetration");
            CompMakerTags.Of(penetrating).Add(new Tradition(faction, GearCategory.Blade, blade, 15));
            string apNote = $"Traits: armour penetration x{blade.FactorAt(15).ToString("0.###")}, included in the figures above";
            string apExplanation = AveragePenetration.Worker.GetExplanationFull(StatRequest.For(penetrating), AveragePenetration.toStringNumberSense, penetrating.GetStatValue(AveragePenetration));
            c.Observe("apExplanation", apExplanation.Replace("\n", " | "));
            c.Step(apExplanation.IndexOf(apNote, StringComparison.OrdinalIgnoreCase) >= 0, "the average armour penetration breakdown says: " + apNote);
            c.Conclude();
        }

        {
            var c = ctx.Begin(TechCap);
            int tested = 0, above = 0, wrong = 0;
            foreach (var f in able)
            {
                var tech = f.def.techLevel;
                foreach (var category in GearCategories.All)
                {
                    var bonus = SpecialtyRoller.BonusesFor(category).First();
                    world.Get(f).specialty = new Tradition(f, category, bonus, 12);
                    foreach (var def in GearClassifier.DefsIn(category).Where(d => typeof(ThingWithComps).IsAssignableFrom(d.thingClass)))
                    {
                        var thing = ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def));
                        MakerRecords.Stamp(thing, f, null, f.Name, null, null);
                        // Gear the trait cannot change (a top hat and sharp armour) takes no tag at any tech level.
                        bool inReach = GearClassifier.AtOrBelow(def, tech), tagged = CompMakerTags.Of(thing)?.Tags.Count > 0, fits = inReach && bonus.HasEffectOn(def);
                        tested++;
                        if (!inReach) above++;
                        if (tagged != fits) { wrong++; if (wrong <= 5) c.Note($"{def.defName} ({GearClassifier.TechOf(def)}) for {f.Name} ({tech}): tagged {tagged}"); }
                    }
                }
                world.Get(f).specialty = original[f];
            }
            c.Observe("items", tested).Observe("aboveTechLevel", above).Observe("wrong", wrong);
            c.Step(tested > 0 && above > 0, "the check covered items above a faction's tech level");
            c.Step(wrong == 0, "every item at or below the faction's tech level that the trait changes is tagged and none above it is");
            c.Conclude();
        }

        {
            var c = ctx.Begin(OneOff);
            var oneOffs = DefDatabase<ThingDef>.AllDefsListForReading.Where(d => GearClassifier.Classify(d) != GearCategory.None && GearClassifier.IsOneOff(d)
                && typeof(ThingWithComps).IsAssignableFrom(d.thingClass)).ToList();
            c.Observe("oneOffDefs", string.Join(", ", oneOffs.Select(d => d.defName)));
            c.Step(oneOffs.Count > 0, "the game has unique or persona weapons to check");
            c.Step(!ModsConfig.RoyaltyActive || oneOffs.Any(d => d.HasComp(typeof(CompBladelinkWeapon)) || d.comps.Any(p => p is CompProperties_BladelinkWeapon)), "with Royalty active the game has persona weapons to check");
            c.Step(!ModsConfig.OdysseyActive || oneOffs.Any(d => d.comps.Any(p => p is CompProperties_UniqueWeapon)), "with Odyssey active the game has unique weapons to check");
            var target = able[0];
            foreach (var def in oneOffs)
            {
                var category = GearClassifier.Classify(def);
                // A tradition of the weapon's own category with no tech limit, so only the exclusion can keep the tag off.
                world.Get(target).specialty = new Tradition(target, category, SpecialtyRoller.BonusesFor(category).First(), 12) { techLevel = TechLevel.Archotech };
                var weapon = ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def));
                MakerRecords.Stamp(weapon, target, null, target.Name, null, null);
                c.Step(CompMakerTags.Of(weapon) == null, def.defName + " has no tag comp");
                c.Step(MakerRecords.Get(weapon)?.FactionName == target.Name, def.defName + " still shows the maker's mark");
                var normal = GearClassifier.DefsIn(category).First(d => !GearClassifier.IsOneOff(d) && typeof(ThingWithComps).IsAssignableFrom(d.thingClass));
                var control = ThingMaker.MakeThing(normal, GenStuff.DefaultStuffFor(normal));
                MakerRecords.Stamp(control, target, null, target.Name, null, null);
                c.Step(CompMakerTags.Of(control)?.Tags.Count == 1, $"{normal.defName}, an ordinary {category}, is tagged by the same tradition");
            }
            world.Get(target).specialty = original[target];
            c.Conclude();
        }

        foreach (var pawn in made) if (!Find.WorldPawns.Contains(pawn)) Find.WorldPawns.PassToWorld(pawn, PawnDiscardDecideMode.Discard);

        // A tagged item on the map for the save.
        {
            var c = ctx.Begin(Before);
            var target = able.First(f => f.def.techLevel >= TechLevel.Medieval);
            var bonus = DefDatabase<CraftBonusDef>.GetNamed("MakersMark_Blade_Damage");
            world.Get(target).specialty = new Tradition(target, GearCategory.Blade, bonus, 14);
            var def = GearClassifier.DefsIn(GearCategory.Blade).First(d => GearClassifier.AtOrBelow(d, target.def.techLevel) && d.defName == "MeleeWeapon_LongSword");
            var sword = ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def));
            sword.TryGetComp<CompQuality>().SetQuality(QualityCategory.Good, ArtGenerationContext.Outsider);
            MakerRecords.Stamp(sword, target, null, target.Name, null, null);
            ctx.Setup($"Spawned a {sword.LabelCap} ({sword.ThingID}) stamped for {target.Name}, which has a Blade specialty of +14% damage");
            GenSpawn.Spawn(sword, ctx.Map.Center, ctx.Map);
            c.Step(CompMakerTags.Of(sword)?.Tags.Count == 1, "the spawned sword carries the tag");
            c.Conclude();
            ctx.Remember("thing", sword.thingIDNumber.ToString());
            ctx.Remember("faction", target.loadID.ToString());
            ctx.Remember("factionName", target.Name);
            ctx.Remember("stat", sword.GetStatValue(StatDefOf.MeleeWeapon_DamageMultiplier).ToString(System.Globalization.CultureInfo.InvariantCulture));
            ctx.Remember("untagged", Twin(sword).GetStatValue(StatDefOf.MeleeWeapon_DamageMultiplier).ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        yield return Wait.Reload();
    }

    private static void AfterReload(BatchContext ctx)
    {
        var c = ctx.Begin(After);
        var id = int.Parse(ctx.Recall("thing") ?? "-1");
        var sword = Find.Maps.SelectMany(m => m.listerThings.AllThings).FirstOrDefault(t => t.thingIDNumber == id);
        if (!Kit.Require(ctx, After, (sword != null, "the sword is on the loaded map")))
            return;
        var tags = CompMakerTags.Of(sword)?.Tags;
        c.Observe("tags", tags == null ? "no comp" : string.Join(", ", tags.Select(t => t.factionName + "/" + t.category + "/" + t.bonusDefName + "/" + t.percent)));
        c.Step(tags != null && tags.Count == 1, "the sword still carries one tag");
        var tag = tags[0];
        c.Step(tag.factionLoadId.ToString() == ctx.Recall("faction") && tag.factionName == ctx.Recall("factionName") && tag.category == GearCategory.Blade
            && tag.bonusDefName == "MakersMark_Blade_Damage" && tag.percent == 14, "the tag is the same tradition");
        float now = sword.GetStatValue(StatDefOf.MeleeWeapon_DamageMultiplier), was = float.Parse(ctx.Recall("stat"), System.Globalization.CultureInfo.InvariantCulture),
            plain = float.Parse(ctx.Recall("untagged"), System.Globalization.CultureInfo.InvariantCulture);
        c.Observe("damageNow", now).Observe("damageBefore", was).Observe("damageUntagged", plain);
        c.Step(Close(now, was) && Close(now, plain * 1.14f), "the damage stat still includes the tag's 14%");
        var entry = sword.SpecialDisplayStats().Single(e => e.LabelCap.ToString() == "Traits");
        c.Step(entry.ValueString == "+14% damage" && entry.GetExplanationText(StatRequest.ForEmpty()).Contains($"- {ctx.Recall("factionName")} (Blade): +14% damage"),
            "the info card still shows the tag");
        c.Conclude();
    }

    private static IEnumerable<Pawn> Generate(Faction faction, int count, List<Pawn> keep)
    {
        for (int i = 0; i < count; i++)
        {
            var pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(faction.RandomPawnKind(), faction, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true));
            keep.Add(pawn);
            yield return pawn;
        }
    }

    private static IEnumerable<ThingWithComps> Gear(Pawn pawn)
    {
        if (pawn.equipment != null) foreach (var e in pawn.equipment.AllEquipmentListForReading) yield return e;
        if (pawn.apparel != null) foreach (var a in pawn.apparel.WornApparel) yield return a;
    }

    // The same item as a fresh, untagged thing: same def, stuff and quality.
    private static Thing Twin(Thing item)
    {
        var twin = ThingMaker.MakeThing(item.def, item.Stuff);
        if (item.TryGetQuality(out var quality)) twin.TryGetComp<CompQuality>()?.SetQuality(quality, ArtGenerationContext.Outsider);
        return twin;
    }

    // No StatDefOf entry for it.
    private static StatDef AveragePenetration => DefDatabase<StatDef>.GetNamed("MeleeWeapon_AverageArmorPenetration");

    private static bool Close(float a, float b) => Math.Abs(a - b) <= 1e-3f * Math.Max(1f, Math.Abs(b));
}
