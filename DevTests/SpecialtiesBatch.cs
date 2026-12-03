using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorldDevTests;
using Verse;

namespace MakersMark.DevTests;

// Gear categories, specialties rolled under the era rule, traits, the faction info card, and saves.
public sealed class SpecialtiesBatch : Batch
{
    private const string P = "makersmark.specialties.";
    private const string Canary = P + "canary", Classes = P + "classification-vanilla", Override = P + "classification-override",
        Bonuses = P + "bonus-defs", EraRolls = P + "era-rule-rolls", EraWorld = P + "era-rule-world", EraItems = P + "era-rule-items",
        Card = P + "info-card", Before = P + "before-save", After = P + "reload-keeps-rolls";

    // The categories each tech level may never roll: a faction cannot specialise in gear its era has no examples of.
    private static readonly Dictionary<TechLevel, GearCategory[]> Forbidden = new Dictionary<TechLevel, GearCategory[]>
    {
        { TechLevel.Neolithic, new[] { GearCategory.Pistol, GearCategory.Rifle, GearCategory.Shotgun, GearCategory.Heavy } },
    };

    // Spot checks of the automatic sort: what the stats should give for well-known vanilla items.
    private static readonly (string def, GearCategory category)[] Expected =
    {
        ("MeleeWeapon_Knife", GearCategory.Blade), ("MeleeWeapon_Gladius", GearCategory.Blade), ("MeleeWeapon_LongSword", GearCategory.Blade),
        ("MeleeWeapon_Spear", GearCategory.Blade), ("MeleeWeapon_Club", GearCategory.Blunt), ("MeleeWeapon_Mace", GearCategory.Blunt),
        ("Bow_Short", GearCategory.Bow), ("Bow_Great", GearCategory.Bow), ("Bow_Recurve", GearCategory.Bow),
        ("Gun_Revolver", GearCategory.Pistol), ("Gun_Autopistol", GearCategory.Pistol), ("Gun_MachinePistol", GearCategory.Pistol),
        ("Gun_BoltActionRifle", GearCategory.Rifle), ("Gun_AssaultRifle", GearCategory.Rifle), ("Gun_SniperRifle", GearCategory.Rifle),
        ("Gun_PumpShotgun", GearCategory.Shotgun), ("Gun_ChainShotgun", GearCategory.Shotgun),
        ("Gun_Minigun", GearCategory.Heavy), ("Gun_LMG", GearCategory.Heavy), ("Gun_TripleRocket", GearCategory.Heavy), ("Weapon_GrenadeFrag", GearCategory.Heavy),
        ("Apparel_FlakVest", GearCategory.Armour), ("Apparel_PlateArmor", GearCategory.Armour), ("Apparel_Pants", GearCategory.Clothing),
        ("Apparel_TribalA", GearCategory.Clothing), ("Apparel_Parka", GearCategory.Clothing), ("Apparel_Duster", GearCategory.Clothing),
        ("Apparel_SimpleHelmet", GearCategory.Headgear), ("Apparel_AdvancedHelmet", GearCategory.Headgear), ("Apparel_CowboyHat", GearCategory.Headgear),
        ("Apparel_ShieldBelt", GearCategory.Utility), ("Apparel_SmokepopBelt", GearCategory.Utility),
        ("Beer", GearCategory.None), ("WoodLog", GearCategory.None),
    };

    // Gear that has a category but cannot take a tag: no quality, or a unique or persona weapon.
    private static readonly string[] NoTags = { "OrbitalTargeterBombardment", "Apparel_PsychicShockLance", "MeleeWeapon_PlasmaSwordBladelink", "Gun_Revolver_Unique" };

    // A vanilla item the shipped Patches/ file moves. The stats put a breach axe with the clubs; it is an axe.
    private const string OverrideDef = "MeleeWeapon_BreachAxe";
    private const GearCategory OverrideFrom = GearCategory.Blunt, OverrideTo = GearCategory.Blade;

    public override string Id => "makersmark-specialties";
    public override int SegmentCount => 2;
    public override int MapSize => 50;

    public override IReadOnlyList<PlannedCase> Plan => new[]
    {
        new PlannedCase(Canary, Levels.Mechanical, "the world component exists and the world has factions that can specialise"),
        new PlannedCase(Classes, Levels.Mechanical, "every weapon and apparel def a player can obtain is categorised, and the spot-checked vanilla items land where expected"),
        new PlannedCase(Override, Levels.Mechanical, "the XML override in Patches/ moves a vanilla item away from its automatic category"),
        new PlannedCase(Bonuses, Levels.Mechanical, "every category has a trait def, each trait names a real stat or kind, and every size is within 10-15%"),
        new PlannedCase(EraRolls, Levels.Mechanical, "rolling 300 seeds for every tech level of every faction def, plus a synthetic modded one, never gives a category above the faction's era, and tribes never roll Rifle"),
        new PlannedCase(EraWorld, Levels.Mechanical, "in the generated world every specialist faction holds a category at or below its era, with a trait of its category and a size of 10-15%"),
        new PlannedCase(EraItems, Levels.Mechanical, "a medieval blade tradition applies to a longsword and a knife but not a plasmasword, nor to a gun"),
        new PlannedCase(Card, Levels.Mechanical, "a specialist faction's info card text names its specialty and trait; a faction without one, and the player's, say nothing"),
        new PlannedCase(Before, Levels.Mechanical, "one faction's record is overwritten with a value its seed cannot roll, and every faction's record is fingerprinted"),
        new PlannedCase(After, Levels.Mechanical, "after save and load every faction's record is as before, including the overwritten one"),
    };

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        if (index == 0)
        {
            yield return Wait.Ticks(2);
            {
                var c = ctx.Begin(Canary);
                var world = MakersMarkWorld.Current;
                var able = Find.FactionManager.AllFactionsListForReading.Where(MakersMarkWorld.CanSpecialise).ToList();
                c.Observe("factions", string.Join(", ", able.Select(f => f.Name + " (" + f.def.techLevel + ")")));
                c.Step(world != null, "the Maker's Mark world component exists");
                c.Step(able.Count >= 3, "the world has at least three factions that can specialise");
                if (world == null) yield break;
                c.Conclude();
            }
            var all = DefDatabase<ThingDef>.AllDefsListForReading;
            var gear = all.Where(d => GearClassifier.Classify(d) != GearCategory.None).ToList();

            {
                var c = ctx.Begin(Classes);
                // What the player can obtain: made at a bench, traded, or found as gear on a pawn.
                bool Under(ThingDef d, ThingCategoryDef root) => d.thingCategories != null && d.thingCategories.Any(c => c == root || c.Parents.Contains(root));
                var obtainable = all.Where(d => d.PlayerAcquirable && !d.destroyOnDrop && d.thingClass != null && typeof(ThingWithComps).IsAssignableFrom(d.thingClass)
                    && ((d.IsWeapon && d.equipmentType == EquipmentType.Primary && Under(d, ThingCategoryDefOf.Weapons)) || (d.IsApparel && Under(d, ThingCategoryDefOf.Apparel)))).ToList();
                var none = obtainable.Where(d => GearClassifier.Classify(d) == GearCategory.None).Select(d => d.defName).ToList();
                foreach (var category in GearCategories.All)
                    c.Observe(category.ToString(), string.Join(", ", gear.Where(d => GearClassifier.Classify(d) == category).Select(d => d.defName + "/" + GearClassifier.TechOf(d))));
                c.Observe("uncategorised", string.Join(", ", none));
                c.Observe("tech-undefined", string.Join(", ", gear.Where(d => GearClassifier.TechOf(d) == TechLevel.Undefined).Select(d => d.defName)));
                c.Step(obtainable.Count > 0 && none.Count == 0, "every obtainable weapon and apparel def has a category");
                foreach (var (name, category) in Expected)
                {
                    var def = DefDatabase<ThingDef>.GetNamedSilentFail(name);
                    if (def == null) { c.Note(name + " is not in this game"); continue; }
                    c.Step(GearClassifier.Classify(def) == category, $"{name} is {category} (it is {GearClassifier.Classify(def)})");
                }
                foreach (var name in NoTags)
                {
                    var def = DefDatabase<ThingDef>.GetNamedSilentFail(name);
                    if (def == null) { c.Note(name + " is not in this game"); continue; }
                    c.Step(GearClassifier.Classify(def) != GearCategory.None && !GearClassifier.TakesTags(def), $"{name} has a category but takes no tag");
                }
                c.Step(gear.Where(GearClassifier.TakesTags).All(d => d.HasComp(typeof(CompQuality))), "every item that takes a tag has a quality");
                c.Conclude();
            }

            {
                var c = ctx.Begin(Override);
                var def = DefDatabase<ThingDef>.GetNamedSilentFail(OverrideDef);
                if (def == null) c.NotApplicable(OverrideDef + " is not in this game");
                else
                {
                    var automatic = GearClassifier.Automatic(def);
                    c.Observe("automatic", automatic).Observe("classified", GearClassifier.Classify(def));
                    c.Step(def.HasModExtension<GearCategoryExtension>(), $"{OverrideDef} carries the extension the patch adds");
                    c.Step(automatic == OverrideFrom, $"the stats alone put {OverrideDef} in {OverrideFrom}");
                    c.Step(GearClassifier.Classify(def) == OverrideTo, $"{OverrideDef} is classified as {OverrideTo}");
                    c.Conclude();
                }
            }

            {
                var c = ctx.Begin(Bonuses);
                var defs = DefDatabase<CraftBonusDef>.AllDefsListForReading;
                foreach (var category in GearCategories.All)
                    c.Step(SpecialtyRoller.BonusesFor(category).Any(), $"{category} has a trait");
                c.Step(defs.All(b => b.kind != BonusKind.Stat || b.stat != null), "every stat trait names a stat");
                c.Step(defs.All(b => b.minPercent >= 10 && b.maxPercent <= 15 && b.minPercent <= b.maxPercent), "every trait is sized within 10-15%");
                c.Step(defs.All(b => b.FactorAt(b.maxPercent) > 0f), "no trait zeroes a stat");
                var line = defs.First(b => b.defName == "MakersMark_Blade_Damage").Describe(12);
                c.Observe("line", line);
                c.Step(line == "+12% damage", "a damage trait of 12 reads +12% damage");
                var aim = defs.First(b => b.defName == "MakersMark_Ranged_AimTime");
                c.Step(aim.Describe(12) == "-12% aim time" && System.Math.Abs(aim.FactorAt(12) - 0.88f) < 1e-4f, "an aim time trait of 12 reads -12% aim time and multiplies by 0.88");
                c.Conclude();
            }

            // A faction the game does not know, as a mod would add one.
            var modded = new FactionDef { defName = "MakersMarkTestMod", label = "test faction", humanlikeFaction = true, techLevel = TechLevel.Medieval };
            {
                var c = ctx.Begin(EraRolls);
                var levels = DefDatabase<FactionDef>.AllDefsListForReading.Where(f => f.humanlikeFaction).Select(f => f.techLevel).Append(modded.techLevel)
                    .Where(t => t != TechLevel.Undefined && t != TechLevel.Animal).Distinct().OrderBy(t => t).ToList();
                var seen = new Dictionary<TechLevel, HashSet<GearCategory>>();
                int specialists = 0, breaches = 0;
                foreach (var tech in levels)
                {
                    seen[tech] = new HashSet<GearCategory>();
                    var min = GearCategories.All.ToDictionary(cat => cat, cat => GearClassifier.MinTech(cat));
                    for (int seed = 1; seed <= 300; seed++)
                    {
                        var roll = SpecialtyRoller.Roll(tech, seed);
                        if (roll is not SpecialtyRoll r) continue;
                        specialists++;
                        seen[tech].Add(r.Category);
                        if (min[r.Category] is not TechLevel low || low > tech) breaches++;
                        if (Forbidden.TryGetValue(tech, out var banned) && banned.Contains(r.Category)) breaches++;
                        if (!r.Bonus.categories.Contains(r.Category) || r.Percent < 10 || r.Percent > 15) breaches++;
                    }
                    c.Observe(tech.ToString(), string.Join(", ", seen[tech]));
                }
                c.Observe("levels", string.Join(", ", levels)).Observe("specialists", specialists);
                c.Step(levels.Contains(TechLevel.Neolithic) && levels.Contains(modded.techLevel), "the tribal level and the modded faction's level were rolled");
                c.Step(specialists > 0 && breaches == 0, "no roll broke the era rule, the trait's category or its size");
                c.Step(!seen[TechLevel.Neolithic].Contains(GearCategory.Rifle), "tribes never roll Rifle");
                c.Step(SpecialtyRoller.Roll(TechLevel.Neolithic, 7)?.Category == SpecialtyRoller.Roll(TechLevel.Neolithic, 7)?.Category, "the same seed gives the same roll");
                c.Step(SpecialtyRoller.Roll(TechLevel.Undefined, 1) == null && SpecialtyRoller.Roll(TechLevel.Animal, 1) == null, "a faction with no tech level never rolls");

                // The faction's type tilts the roll: a def that favours a category rolls it more often, and never beyond its era.
                var tribe = DefDatabase<FactionDef>.GetNamedSilentFail("TribeCivil");
                var pirate = DefDatabase<FactionDef>.GetNamedSilentFail("Pirate");
                c.Step(tribe?.HasModExtension<SpecialtyAffinityExtension>() != false && pirate?.HasModExtension<SpecialtyAffinityExtension>() != false, "the vanilla tribal and pirate factions carry the affinity the patch adds");
                var affinity = new SpecialtyAffinityExtension { favoured = new List<GearCategory> { GearCategory.Bow, GearCategory.Blade, GearCategory.Blunt, GearCategory.Clothing } };
                var tilted = new FactionDef { defName = "MakersMarkTestTilt", techLevel = TechLevel.Neolithic, modExtensions = new List<DefModExtension> { affinity } };
                int plainFavoured = 0, tiltedFavoured = 0, tiltedRolls = 0, tiltedBreach = 0;
                for (int seed = 1; seed <= 2000; seed++)
                {
                    if (SpecialtyRoller.Roll(TechLevel.Neolithic, seed) is SpecialtyRoll p && affinity.favoured.Contains(p.Category)) plainFavoured++;
                    if (SpecialtyRoller.Roll(TechLevel.Neolithic, seed, tilted) is not SpecialtyRoll q) continue;
                    tiltedRolls++;
                    if (affinity.favoured.Contains(q.Category)) tiltedFavoured++;
                    if (GearClassifier.MinTech(q.Category) is not TechLevel low || low > TechLevel.Neolithic) tiltedBreach++;
                }
                c.Observe("favoured share", $"plain {plainFavoured}, tilted {tiltedFavoured} of {tiltedRolls}");
                c.Step(tiltedFavoured > plainFavoured && tiltedFavoured > tiltedRolls / 2, "a tribal affinity makes bow, blade, blunt and clothing the likelier specialties");
                c.Step(tiltedBreach == 0, "and still never beyond the era");
                c.Conclude();
            }

            {
                var c = ctx.Begin(EraWorld);
                var world = MakersMarkWorld.Current;
                int specialists = 0, problems = 0;
                foreach (var faction in Find.FactionManager.AllFactionsListForReading)
                {
                    var data = world.Get(faction);
                    if (!MakersMarkWorld.CanSpecialise(faction)) { c.Step(data == null, $"{faction.Name} cannot specialise, so it has no record"); continue; }
                    var t = data.specialty;
                    c.Observe(faction.Name, faction.def.techLevel + ": " + (t == null ? "none" : t.category + " " + t.Describe()));
                    if (t == null) continue;
                    specialists++;
                    var bonus = t.Bonus;
                    if (bonus == null || !bonus.categories.Contains(t.category) || t.percent < bonus.minPercent || t.percent > bonus.maxPercent) problems++;
                    if (GearClassifier.MinTech(t.category) is not TechLevel low || low > faction.def.techLevel) problems++;
                    if (t.techLevel != faction.def.techLevel || t.factionLoadId != faction.loadID) problems++;
                }
                c.Observe("specialists", specialists);
                c.Step(problems == 0, "every specialist's category, trait and size are valid for its faction");
                c.Step(Find.FactionManager.AllFactionsListForReading.Where(MakersMarkWorld.CanSpecialise).All(f => world.Get(f).rolled), "every faction that can specialise has rolled");
                c.Conclude();
            }

            {
                var c = ctx.Begin(EraItems);
                var medieval = new Faction { def = modded, loadID = -1 };
                medieval.Name = "Test Medievals";
                var bonus = DefDatabase<CraftBonusDef>.GetNamed("MakersMark_Blade_Damage");
                var tradition = new Tradition(medieval, GearCategory.Blade, bonus, 12);
                ThingDef Named(string n) => DefDatabase<ThingDef>.GetNamedSilentFail(n);
                bool? Applies(string n) => Named(n) == null ? (bool?)null : tradition.AppliesTo(Named(n));
                c.Step(Applies("MeleeWeapon_LongSword") != false, "a medieval blade tradition applies to a longsword");
                c.Step(Applies("MeleeWeapon_Knife") != false, "and to a knife");
                c.Step(Applies("MeleeWeapon_PlasmaSword") != true, "but not to a plasmasword");
                c.Step(Applies("Gun_Revolver") != true && Applies("Apparel_FlakVest") != true, "nor to a gun or armour");
                c.Conclude();
            }

            // The faction we overwrite, a faction told it has no specialty, and the rest as rolled.
            var world2 = MakersMarkWorld.Current;
            var able2 = Find.FactionManager.AllFactionsListForReading.Where(MakersMarkWorld.CanSpecialise).ToList();
            var marked = able2[0];
            var plain = able2[1];
            var utility = DefDatabase<CraftBonusDef>.GetNamed("MakersMark_Utility_MoveSpeed");
            world2.Get(marked).specialty = new Tradition(marked, GearCategory.Utility, utility, 13) { factionName = "Persisted Test Marker" };
            world2.Get(plain).specialty = null;

            {
                var c = ctx.Begin(Card);
                string text = marked.GetReportText;
                c.Observe("report", text.Replace("\n", " | "));
                c.Step(text.Contains("Speciality: Utility"), "the specialist's info card names its specialty");
                c.Step(text.Contains("Trait: +13% move speed"), "and its trait");
                c.Step(text.StartsWith(marked.def.description), "the faction's own description is still first");
                c.Step(!plain.GetReportText.Contains("Speciality:") && !plain.GetReportText.Contains("Trait:"), "a faction without a specialty adds nothing");
                c.Step(!Faction.OfPlayer.GetReportText.Contains("Speciality:"), "nor does the player's faction");
                c.Conclude();
            }

            {
                var c = ctx.Begin(Before);
                var fingerprint = Fingerprint();
                c.Observe("fingerprint", fingerprint);
                c.Step(world2.Get(marked).specialty.factionName == "Persisted Test Marker", "the marked faction holds a value no seed can roll");
                c.Conclude();
                ctx.Remember("fingerprint", fingerprint);
                ctx.Remember("marked", marked.loadID.ToString());
                ctx.Remember("plain", plain.loadID.ToString());
            }
            yield return Wait.Reload();
            yield break;
        }

        yield return Wait.Ticks(2);
        {
            var c = ctx.Begin(After);
            var world = MakersMarkWorld.Current;
            if (!Kit.Require(ctx, After, (world != null, "the world component is on the loaded world")))
                yield break;
            string before = ctx.Recall("fingerprint"), after = Fingerprint();
            c.Observe("before", before).Observe("after", after);
            c.Step(before == after, "every faction's record matches what was saved");
            var marked = Find.FactionManager.AllFactionsListForReading.First(f => f.loadID.ToString() == ctx.Recall("marked"));
            var plain = Find.FactionManager.AllFactionsListForReading.First(f => f.loadID.ToString() == ctx.Recall("plain"));
            c.Step(world.SpecialtyOf(marked)?.factionName == "Persisted Test Marker" && world.SpecialtyOf(marked).category == GearCategory.Utility && world.SpecialtyOf(marked).percent == 13,
                "the overwritten value survived instead of being re-rolled");
            c.Step(world.SpecialtyOf(plain) == null, "the faction told it has no specialty still has none");
            c.Conclude();
        }
    }

    // Every faction's record as text, so a reload can be compared with what was saved.
    private static string Fingerprint() => string.Join(";", MakersMarkWorld.Current.All.OrderBy(d => d.factionLoadId).Select(d =>
        d.factionLoadId + (d.rolled ? ":rolled:" : ":open:") + (d.specialty == null ? "none"
            : d.specialty.category + "/" + d.specialty.bonusDefName + "/" + d.specialty.percent + "/" + d.specialty.techLevel + "/" + d.specialty.factionName)));
}
