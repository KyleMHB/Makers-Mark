using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace MakersMark;

/// <summary>
/// Sorts weapons and apparel into <see cref="GearCategory"/> from their stats, and answers what tech level an item belongs to.
/// An item can override the result with <see cref="GearCategoryExtension"/>. Results are cached: defs do not change in play.
/// </summary>
public static class GearClassifier
{
    private static readonly Dictionary<ThingDef, GearCategory> categories = new Dictionary<ThingDef, GearCategory>();
    private static Dictionary<GearCategory, TechLevel> minTech;

    // A shotgun is short ranged and stops what it hits; a pistol is a light gun; a heavy weapon is a big or explosive one. A
    // long burst alone is not heavy (tommy guns, assault rifles); it takes a long burst from a gun of real weight.
    private const float ShotgunRange = 20f, ShotgunStoppingPower = 2f, PistolMass = 2.6f, HeavyMass = 8f, HeavyBurstMass = 5f;
    private const int HeavyBurst = 6;
    // Apparel at or above this armour rating is armour, however its def is filed.
    private const float ArmourRating = 0.15f;

    /// <summary>The item's category, or None when it is not a real weapon or piece of apparel.</summary>
    public static GearCategory Classify(ThingDef def)
    {
        if (def == null) return GearCategory.None;
        if (!categories.TryGetValue(def, out var category))
            categories[def] = category = ClassifyUncached(def);
        return category;
    }

    /// <summary>
    /// True when the item can carry a faction tag: it has a category and a quality (quality sets the slots, so single-use
    /// utility items and other gear without one take none), and is not a unique (Odyssey) or persona (Royalty) weapon, which
    /// keep their own trait systems.
    /// </summary>
    public static bool TakesTags(ThingDef def) => Classify(def) != GearCategory.None && def.HasComp(typeof(CompQuality)) && !IsOneOff(def);

    /// <summary>Unique and persona weapons. Their comps exist in the game assembly even without the DLC that uses them.</summary>
    public static bool IsOneOff(ThingDef def) =>
        def?.comps != null && def.comps.Any(c => c is CompProperties_UniqueWeapon || c is CompProperties_BladelinkWeapon);

    /// <summary>
    /// The tech level the item belongs to: its own, otherwise the highest of its research prerequisites. Undefined when the def
    /// gives neither, in which case era rules treat the item as belonging to no level.
    /// </summary>
    public static TechLevel TechOf(ThingDef def)
    {
        if (def == null) return TechLevel.Undefined;
        if (def.techLevel != TechLevel.Undefined) return def.techLevel;
        var tech = TechLevel.Undefined;
        var maker = def.recipeMaker;
        if (maker?.researchPrerequisite != null) tech = Max(tech, maker.researchPrerequisite.techLevel);
        if (maker?.researchPrerequisites != null)
            foreach (var project in maker.researchPrerequisites) tech = Max(tech, project.techLevel);
        return tech;
    }

    /// <summary>True when the item sits at or below <paramref name="tech"/>. Items with no tech level never qualify.</summary>
    public static bool AtOrBelow(ThingDef def, TechLevel tech)
    {
        var own = TechOf(def);
        return own != TechLevel.Undefined && own <= tech;
    }

    /// <summary>The lowest tech level at which the category has a tagged item, or null when it has none.</summary>
    public static TechLevel? MinTech(GearCategory category)
    {
        EnsureMinTech();
        return minTech.TryGetValue(category, out var tech) ? tech : (TechLevel?)null;
    }

    /// <summary>Every def in the category that can carry a tag.</summary>
    public static IEnumerable<ThingDef> DefsIn(GearCategory category) =>
        DefDatabase<ThingDef>.AllDefsListForReading.Where(d => Classify(d) == category && TakesTags(d));

    private static void EnsureMinTech()
    {
        if (minTech != null) return;
        var found = new Dictionary<GearCategory, TechLevel>();
        foreach (var def in DefDatabase<ThingDef>.AllDefsListForReading)
        {
            if (!TakesTags(def)) continue;
            var tech = TechOf(def);
            // An item with no tech level would otherwise sort below every faction and open its category to all of them.
            if (tech == TechLevel.Undefined || tech == TechLevel.Animal) continue;
            var category = Classify(def);
            if (!found.TryGetValue(category, out var best) || tech < best) found[category] = tech;
        }
        minTech = found;
    }

    private static TechLevel Max(TechLevel a, TechLevel b) => a > b ? a : b;

    private static GearCategory ClassifyUncached(ThingDef def) =>
        def.GetModExtension<GearCategoryExtension>()?.category ?? Automatic(def);

    /// <summary>The category the stats alone give, ignoring any <see cref="GearCategoryExtension"/> override.</summary>
    public static GearCategory Automatic(ThingDef def)
    {
        // Turret guns and the like cannot be carried off, so they are never gear.
        if (def.destroyOnDrop) return GearCategory.None;
        // Logs and beer have tools too, so a weapon must also be filed under Weapons or carry weapon tags.
        if (def.IsWeapon && def.equipmentType == EquipmentType.Primary && (IsFiledAsWeapon(def) || !def.weaponTags.NullOrEmpty()))
            return ClassifyWeapon(def);
        if (def.IsApparel) return ClassifyApparel(def);
        return GearCategory.None;
    }

    private static bool IsFiledAsWeapon(ThingDef def) =>
        def.thingCategories != null && def.thingCategories.Any(c => c == ThingCategoryDefOf.Weapons || c.Parents.Contains(ThingCategoryDefOf.Weapons));

    private static GearCategory ClassifyWeapon(ThingDef def)
    {
        var shot = def.Verbs?.FirstOrDefault(v => v.verbClass != null && !typeof(Verb_MeleeAttack).IsAssignableFrom(v.verbClass) && v.range > 0f);
        if (shot == null) return ClassifyMelee(def);

        var projectile = shot.defaultProjectile?.projectile;
        float mass = def.GetStatValueAbstract(StatDefOf.Mass);
        string name = def.defName.ToLowerInvariant();
        if (name.Contains("shotgun")) return GearCategory.Shotgun;
        bool explosive = projectile != null && projectile.explosionRadius > 0f;
        if (explosive || IsOneUse(shot.verbClass) || !FiresLikeAGun(shot)
            || (shot.burstShotCount >= HeavyBurst && mass >= HeavyBurstMass) || mass >= HeavyMass) return GearCategory.Heavy;
        bool arrow = projectile?.damageDef != null && projectile.damageDef.defName.StartsWith("Arrow");
        var tech = TechOf(def);
        // Before gunpowder anything shot or thrown is a bow's craft: shuriken and throwing axes, not pistols and shotguns.
        // Muskets and handgonnes fire bullets and stay with the guns.
        bool thrown = projectile?.damageDef != null && tech != TechLevel.Undefined && tech <= TechLevel.Medieval && !IsBullet(projectile.damageDef);
        if (arrow || thrown || name.Contains("bow") || (tech != TechLevel.Undefined && tech <= TechLevel.Neolithic)) return GearCategory.Bow;
        if (shot.range <= ShotgunRange && projectile != null && projectile.stoppingPower >= ShotgunStoppingPower) return GearCategory.Shotgun;
        return mass < PistolMass ? GearCategory.Pistol : GearCategory.Rifle;
    }

    // Rocket launchers and similar spend themselves. Combat Extended and other mods name their own one-use verbs the same way.
    private static bool IsOneUse(System.Type verb) =>
        typeof(Verb_ShootOneUse).IsAssignableFrom(verb) || typeof(Verb_LaunchProjectileStaticOneUse).IsAssignableFrom(verb) || verb.Name.Contains("OneUse");

    /// <summary>
    /// True for a verb that fires a projectile or a single beam, like any gun, so range and mass decide its category. Sprays
    /// (flamers, the incinerator, which is a beam that sweeps neighbouring cells) and other special verbs are heavy weapons.
    /// </summary>
    private static bool FiresLikeAGun(VerbProperties shot)
    {
        var verb = shot.verbClass;
        if (typeof(Verb_LaunchProjectile).IsAssignableFrom(verb)) return true;
        return typeof(Verb_ShootBeam).IsAssignableFrom(verb) && !shot.beamHitsNeighborCells && !verb.Name.Contains("Spray");
    }

    // Bullet damage under its own name or a modded variant of it (BulletToxic and the like), or anything that leaves a gunshot wound.
    private static bool IsBullet(DamageDef damage) =>
        damage == DamageDefOf.Bullet || damage.hediff?.defName == "Gunshot" || damage.defName.IndexOf("Bullet", System.StringComparison.OrdinalIgnoreCase) >= 0;

    // Melee weapons are sorted by what their tools do, never a gun's butt-stroke: sharp tools make a blade, blunt ones a club.
    private static GearCategory ClassifyMelee(ThingDef def)
    {
        if (def.tools.NullOrEmpty()) return GearCategory.None;
        float sharp = 0f, blunt = 0f;
        foreach (var tool in def.tools)
        {
            // A tool with two capacities, like a spear's shaft (blunt and poke), counts once, split between them.
            float weight = tool.power * tool.chanceFactor / tool.capacities.Count;
            foreach (var capacity in tool.capacities)
            {
                var damage = DefDatabase<ManeuverDef>.AllDefsListForReading.FirstOrDefault(m => m.requiredCapacity == capacity)?.verb?.meleeDamageDef;
                if (damage == null) continue;
                if (damage.armorCategory == DamageArmorCategoryDefOf.Sharp) sharp += weight;
                else blunt += weight;
            }
        }
        if (sharp <= 0f && blunt <= 0f) return GearCategory.None;
        return sharp >= blunt ? GearCategory.Blade : GearCategory.Blunt;
    }

    private static GearCategory ClassifyApparel(ThingDef def)
    {
        var layers = def.apparel.layers;
        var groups = def.apparel.bodyPartGroups;
        if (layers != null && (layers.Contains(ApparelLayerDefOf.Overhead) || layers.Contains(ApparelLayerDefOf.EyeCover))) return GearCategory.Headgear;
        if (groups != null && groups.Any(g => g == BodyPartGroupDefOf.FullHead || g == BodyPartGroupDefOf.UpperHead || g == BodyPartGroupDefOf.Eyes))
            return GearCategory.Headgear;
        if (layers != null && layers.Contains(ApparelLayerDefOf.Belt)) return GearCategory.Utility;
        if (def.thingCategories != null && def.thingCategories.Any(c => c.defName == "ApparelUtility")) return GearCategory.Utility;
        if (def.thingCategories != null && def.thingCategories.Any(c => c.defName == "ApparelArmor")) return GearCategory.Armour;
        if (def.GetStatValueAbstract(StatDefOf.ArmorRating_Sharp) >= ArmourRating || def.GetStatValueAbstract(StatDefOf.ArmorRating_Blunt) >= ArmourRating)
            return GearCategory.Armour;
        return GearCategory.Clothing;
    }
}
