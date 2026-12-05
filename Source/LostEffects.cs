using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MakersMark;

/// <summary>
/// The bespoke effect a lost tradition gives its item, on top of its trait. No faction can roll one. They work on an equipped
/// weapon or worn apparel, and on gear lying on the map where it makes sense.
/// </summary>
public enum LostEffect
{
    None,
    /// <summary>The item takes less damage to its hit points.</summary>
    SlowerWear,
    /// <summary>The item mends itself over time, in use or lying on the map.</summary>
    SelfRepair,
    /// <summary>The weapon does more damage to mechanoids.</summary>
    MechanoidDamage,
    /// <summary>Whoever wears the item carries more: per hauling trip, in their inventory and on a caravan.</summary>
    MoreCarry,
    /// <summary>The weapon's hits stagger the target, whatever its size, for longer than a vanilla stagger.</summary>
    Stagger,
    /// <summary>The wounds the weapon makes bleed more.</summary>
    Bleed,
    /// <summary>The weapon does more damage to animals.</summary>
    AnimalDamage,
}

/// <summary>
/// Reads the effects an item carries from its lost traditions and applies them. An item with two lost traditions sharing an
/// effect has it once: effects are looked up as a set, never summed. Only the tags that fit the item's slots count.
/// </summary>
public static class LostEffects
{
    /// <summary>Damage the item takes while it has <see cref="LostEffect.SlowerWear"/>: 30% less.</summary>
    public const float WearFactor = 0.7f;

    /// <summary>Weapon damage to a mechanoid with <see cref="LostEffect.MechanoidDamage"/>: 25% more.</summary>
    public const float MechanoidDamageFactor = 1.25f;

    /// <summary>
    /// The wearer's carrying with <see cref="LostEffect.MoreCarry"/>: 50% more. It raises both of the game's separate numbers, the
    /// CarryingCapacity stat (how much one hauling trip moves) and MassUtility.Capacity (35 kg a body size, for inventory and caravans).
    /// </summary>
    public const float CarryFactor = 1.5f;

    /// <summary>
    /// How long a hit with <see cref="LostEffect.Stagger"/> slows the target: 3 seconds, against the 95 ticks of a vanilla melee
    /// hit or shotgun slug. Unlike a vanilla bullet stagger it lands on a target of any size, but see <see cref="StaggerTicksFor"/>.
    /// </summary>
    public const int StaggerTicks = 180;

    /// <summary>
    /// The stagger a hit gives this target: the full length up to body size 1, then shorter in proportion, so a thrumbo (size 4)
    /// gets 45 ticks. At full length, a few shooters could re-stagger a big animal before it recovered and it never reached
    /// them; the playtest batch makersmark-staggerplay showed it.
    /// </summary>
    public static int StaggerTicksFor(Pawn target) => UnityEngine.Mathf.RoundToInt(StaggerTicks / Math.Max(1f, target.BodySize));

    /// <summary>The bleed rate of a wound made by a weapon with <see cref="LostEffect.Bleed"/>: 50% more.</summary>
    public const float BleedFactor = 1.5f;

    /// <summary>Weapon damage to an animal with <see cref="LostEffect.AnimalDamage"/>: 25% more.</summary>
    public const float AnimalDamageFactor = 1.25f;

    /// <summary>
    /// The share of its hit points a self-repairing item mends each in-game hour. A field so a test can speed it up; it is
    /// never changed in play.
    /// </summary>
    public static float RepairPerHour = 0.01f;

    /// <summary>The item's lost tradition tags that fit its slots, in the order it holds them.</summary>
    private static IEnumerable<Tradition> LostTags(Thing thing)
    {
        var comp = CompMakerTags.Of(thing);
        if (comp == null) yield break;
        var tags = comp.Tags;
        int count = Math.Min(tags.Count, comp.SlotCapacity);
        for (int i = 0; i < count; i++)
            if (tags[i].lostDefName != null && tags[i].Lost != null) yield return tags[i];
    }

    public static bool Has(Thing thing, LostEffect effect)
    {
        foreach (var tag in LostTags(thing))
            if (tag.Lost.lostEffect == effect) return true;
        return false;
    }

    /// <summary>True when the pawn wears a piece of apparel with the effect.</summary>
    public static bool Worn(Pawn pawn, LostEffect effect)
    {
        var worn = pawn?.apparel?.WornApparel;
        if (worn == null) return false;
        for (int i = 0; i < worn.Count; i++)
            if (Has(worn[i], effect)) return true;
        return false;
    }

    /// <summary>The distinct effects the item carries, in the order its tags hold them.</summary>
    public static List<LostEffect> Of(Thing thing)
    {
        var result = new List<LostEffect>();
        foreach (var tag in LostTags(thing))
        {
            var effect = tag.Lost.lostEffect;
            if (effect != LostEffect.None && !result.Contains(effect)) result.Add(effect);
        }
        return result;
    }

    /// <summary>The names of the item's lost traditions that give the effect, for the info card.</summary>
    public static string Sources(Thing thing, LostEffect effect) =>
        string.Join(", ", LostTags(thing).Where(t => t.Lost.lostEffect == effect).Select(t => t.DisplayName));

    /// <summary>
    /// True when the effect does something during the normal use of the category's gear. Weapons barely lose hit points or
    /// are worn, so wear, repair and carrying effects are for apparel; the hit effects are for weapons. See
    /// docs/lost-traditions.md.
    /// </summary>
    public static bool Fits(LostEffect effect, GearCategory category)
    {
        switch (effect)
        {
            case LostEffect.SlowerWear:
            case LostEffect.SelfRepair:
            case LostEffect.MoreCarry:
                return category.IsApparel();
            case LostEffect.MechanoidDamage:
            case LostEffect.AnimalDamage:
            case LostEffect.Stagger:
            case LostEffect.Bleed:
                return category.IsWeapon();
            default:
                return false;
        }
    }

    public static string Label(LostEffect effect) => ("MakersMark_LostEffect_" + effect + "_Label").Translate();

    /// <summary>The effect's size as the info card shows it, such as "-30% damage taken".</summary>
    public static string Value(LostEffect effect)
    {
        float share;
        switch (effect)
        {
            case LostEffect.SlowerWear: share = 1f - WearFactor; break;
            case LostEffect.SelfRepair: share = RepairPerHour; break;
            case LostEffect.MechanoidDamage: share = MechanoidDamageFactor - 1f; break;
            case LostEffect.MoreCarry: share = CarryFactor - 1f; break;
            case LostEffect.Bleed: share = BleedFactor - 1f; break;
            case LostEffect.AnimalDamage: share = AnimalDamageFactor - 1f; break;
            case LostEffect.Stagger:
                return ("MakersMark_LostEffect_" + effect + "_Value").Translate(StaggerTicks.TicksToSeconds().ToString("0.#")).Resolve();
            default: return "";
        }
        return ("MakersMark_LostEffect_" + effect + "_Value").Translate(Math.Round(share * 100f).ToString("0")).Resolve();
    }

    /// <summary>
    /// Mends the item by the share of its hit points the elapsed ticks earn, rounded randomly so a short sweep still adds up over
    /// time. Does nothing for an undamaged item or one without the effect.
    /// </summary>
    /// <summary>
    /// The attacker's wielded weapon when the hit came from it and it has the effect, else null. Only the wielder's own weapon
    /// counts, so a thrown grenade or a turret's shot does not.
    /// </summary>
    public static Thing WeaponWith(DamageInfo dinfo, LostEffect effect)
    {
        if (!(dinfo.Instigator is Pawn attacker) || dinfo.Weapon == null) return null;
        var weapon = attacker.equipment?.Primary;
        if (weapon == null || weapon.def != dinfo.Weapon) return null;
        return Has(weapon, effect) ? weapon : null;
    }

    public static void Repair(Thing thing, int ticks)
    {
        if (thing == null || !thing.def.useHitPoints || thing.HitPoints >= thing.MaxHitPoints || thing.HitPoints <= 0) return;
        if (!Has(thing, LostEffect.SelfRepair)) return;
        float mend = thing.MaxHitPoints * RepairPerHour * ticks / GenDate.TicksPerHour;
        int whole = (int)mend;
        if (Rand.Value < mend - whole) whole++;
        if (whole > 0) thing.HitPoints = Math.Min(thing.MaxHitPoints, thing.HitPoints + whole);
    }
}

/// <summary>
/// Mends self-repairing gear. An equipped weapon ticks only its verbs and worn apparel ticks no comps, so the item's own tick
/// cannot do it: this sweeps the colonists' gear and, on the same rare tick, the weapons and apparel lying on the maps.
/// </summary>
public sealed class LostEffectsSweep : GameComponent
{
    /// <summary>Ticks between sweeps: the length of a rare tick.</summary>
    public const int Interval = 250;

    public LostEffectsSweep(Game game) { }

    public override void GameComponentTick()
    {
        if (Find.TickManager.TicksGame % Interval == 0) Sweep(Interval);
    }

    /// <summary>One sweep, crediting each item with <paramref name="ticks"/> of mending.</summary>
    public static void Sweep(int ticks)
    {
        foreach (var map in Find.Maps)
        {
            Mend(map.listerThings.ThingsInGroup(ThingRequestGroup.Weapon), ticks);
            Mend(map.listerThings.ThingsInGroup(ThingRequestGroup.Apparel), ticks);
        }
        foreach (var pawn in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists)
        {
            if (pawn.equipment != null) Mend(pawn.equipment.AllEquipmentListForReading, ticks);
            if (pawn.apparel != null) Mend(pawn.apparel.WornApparel, ticks);
        }
    }

    // A plain loop: the lists can be long, and mending never adds or removes an item.
    private static void Mend<T>(IList<T> things, int ticks) where T : Thing
    {
        for (int i = 0; i < things.Count; i++) LostEffects.Repair(things[i], ticks);
    }
}

public class CompProperties_LostEffects : CompProperties
{
    public CompProperties_LostEffects() { compClass = typeof(CompLostEffects); }
}

/// <summary>Shows each lost tradition effect on the item's info card, one line each, under the Traits line.</summary>
public class CompLostEffects : ThingComp
{
    public override IEnumerable<StatDrawEntry> SpecialDisplayStats()
    {
        int order = 4898;
        foreach (var effect in LostEffects.Of(parent))
        {
            string description = ("MakersMark_LostEffect_" + effect + "_Desc").Translate().Resolve()
                + "\n\n" + "MakersMark_LostEffect_From".Translate(LostEffects.Sources(parent, effect)).Resolve();
            yield return new StatDrawEntry(StatCategoryDefOf.Basics, LostEffects.Label(effect), LostEffects.Value(effect), description, order--);
        }
    }
}

/// <summary>
/// Puts the effects comp on every item that can take a tag, the bleed mark on every injury def, and the carrying and deterioration
/// parts on their stats, at startup.
/// </summary>
[StaticConstructorOnStartup]
public static class LostEffectComps
{
    static LostEffectComps()
    {
        var carry = StatDefOf.CarryingCapacity;
        carry.parts ??= new List<StatPart>();
        if (!carry.parts.Any(p => p is StatPart_LostCarry)) carry.parts.Add(new StatPart_LostCarry { parentStat = carry });
        var deterioration = StatDefOf.DeteriorationRate;
        deterioration.parts ??= new List<StatPart>();
        if (!deterioration.parts.Any(p => p is StatPart_LostDeterioration)) deterioration.parts.Add(new StatPart_LostDeterioration { parentStat = deterioration });
        foreach (var def in DefDatabase<HediffDef>.AllDefsListForReading)
        {
            if (def.hediffClass == null || !typeof(Hediff_Injury).IsAssignableFrom(def.hediffClass)) continue;
            def.comps ??= new List<HediffCompProperties>();
            if (!def.comps.Any(c => c is HediffCompProperties_LostBleed)) def.comps.Add(new HediffCompProperties_LostBleed());
        }
        foreach (var def in DefDatabase<ThingDef>.AllDefsListForReading)
        {
            if (!typeof(ThingWithComps).IsAssignableFrom(def.thingClass) || !GearClassifier.TakesTags(def)) continue;
            def.comps ??= new List<CompProperties>();
            if (def.comps.Any(c => c.compClass == typeof(CompLostEffects))) continue;
            def.comps.Add(new CompProperties_LostEffects());
        }
    }
}

/// <summary>
/// More carrying per hauling trip for a pawn wearing gear with <see cref="LostEffect.MoreCarry"/>. Added to the CarryingCapacity
/// stat at startup by <see cref="LostEffectComps"/>: the stat already has parts, so it is not cached for good the way a partless
/// stat is.
/// </summary>
public class StatPart_LostCarry : StatPart
{
    public override void TransformValue(StatRequest req, ref float val)
    {
        if (req.HasThing && LostEffects.Worn(req.Thing as Pawn, LostEffect.MoreCarry)) val *= LostEffects.CarryFactor;
    }

    public override string ExplanationPart(StatRequest req) =>
        req.HasThing && LostEffects.Worn(req.Thing as Pawn, LostEffect.MoreCarry)
            ? "MakersMark_LostEffect_CarryPart".Translate(LostEffects.CarryFactor.ToString("0.###")).Resolve() : null;
}

/// <summary>
/// More inventory and caravan capacity for a pawn wearing gear with <see cref="LostEffect.MoreCarry"/>. The game works that
/// capacity out from body size alone, not from the CarryingCapacity stat, so it needs its own patch.
/// </summary>
[HarmonyPatch(typeof(MassUtility), nameof(MassUtility.Capacity))]
public static class Patch_MassUtility_Capacity_MoreCarry
{
    public static void Postfix(Pawn p, System.Text.StringBuilder explanation, ref float __result)
    {
        if (__result <= 0f || !LostEffects.Worn(p, LostEffect.MoreCarry)) return;
        __result *= LostEffects.CarryFactor;
        explanation?.Append("\n  - " + "MakersMark_LostEffect_CarryPart".Translate(LostEffects.CarryFactor.ToString("0.###")).Resolve());
    }
}

/// <summary>
/// Slower wear also slows deterioration: gear left lying unroofed deteriorates at <see cref="LostEffects.WearFactor"/> of the
/// usual rate. Added to the DeteriorationRate stat at startup by <see cref="LostEffectComps"/>.
/// </summary>
public class StatPart_LostDeterioration : StatPart
{
    public override void TransformValue(StatRequest req, ref float val)
    {
        if (req.HasThing && LostEffects.Has(req.Thing, LostEffect.SlowerWear)) val *= LostEffects.WearFactor;
    }

    public override string ExplanationPart(StatRequest req) =>
        req.HasThing && LostEffects.Has(req.Thing, LostEffect.SlowerWear)
            ? "MakersMark_LostEffect_DeteriorationPart".Translate(LostEffects.WearFactor.ToString("0.###")).Resolve() : null;
}

/// <summary>Slower wear: the item takes less damage to its hit points, whether a weapon or apparel.</summary>
[HarmonyPatch(typeof(Thing), nameof(Thing.TakeDamage))]
public static class Patch_Thing_TakeDamage_SlowerWear
{
    public static void Prefix(Thing __instance, ref DamageInfo dinfo)
    {
        // Gear only, and the cheap type test first: this runs for every thing that takes damage.
        if (!(__instance is Apparel) && !__instance.def.IsWeapon) return;
        if (LostEffects.Has(__instance, LostEffect.SlowerWear)) dinfo.SetAmount(dinfo.Amount * LostEffects.WearFactor);
    }
}

/// <summary>
/// Mechanoid and animal damage: a hit from the wielder's own weapon does more when it has the effect and the target is a
/// mechanoid or an animal.
/// </summary>
[HarmonyPatch(typeof(Pawn), "PreApplyDamage")]
public static class Patch_Pawn_PreApplyDamage_MechanoidDamage
{
    public static void Prefix(Pawn __instance, ref DamageInfo dinfo)
    {
        var race = __instance.RaceProps;
        if (race.IsMechanoid)
        {
            if (LostEffects.WeaponWith(dinfo, LostEffect.MechanoidDamage) != null) dinfo.SetAmount(dinfo.Amount * LostEffects.MechanoidDamageFactor);
        }
        else if (race.Animal)
        {
            if (LostEffects.WeaponWith(dinfo, LostEffect.AnimalDamage) != null) dinfo.SetAmount(dinfo.Amount * LostEffects.AnimalDamageFactor);
        }
    }
}

/// <summary>Stagger: a hit that wounds the target, from the wielder's own weapon with the effect, staggers it.</summary>
[HarmonyPatch(typeof(Pawn), nameof(Pawn.PostApplyDamage))]
public static class Patch_Pawn_PostApplyDamage_Stagger
{
    public static void Postfix(Pawn __instance, DamageInfo dinfo, float totalDamageDealt)
    {
        if (totalDamageDealt <= 0f || __instance.Dead || !__instance.Spawned || __instance.stances?.stagger == null) return;
        if (LostEffects.WeaponWith(dinfo, LostEffect.Stagger) != null) __instance.stances.stagger.StaggerFor(LostEffects.StaggerTicksFor(__instance));
    }
}

/// <summary>
/// Bleed: a wound made by the wielder's own weapon with the effect is marked as it is added, and bleeds more for as long as
/// it bleeds. The mark is a comp every injury def carries, so it is saved with the wound.
/// </summary>
[HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.AddHediff), new[] { typeof(Hediff), typeof(BodyPartRecord), typeof(DamageInfo?), typeof(DamageWorker.DamageResult) })]
public static class Patch_Pawn_HealthTracker_AddHediff_Bleed
{
    public static void Prefix(Hediff hediff, DamageInfo? dinfo)
    {
        if (!dinfo.HasValue || !(hediff is Hediff_Injury injury)) return;
        if (LostEffects.WeaponWith(dinfo.Value, LostEffect.Bleed) == null) return;
        var mark = injury.TryGetComp<HediffComp_LostBleed>();
        if (mark != null) mark.boosted = true;
    }
}

[HarmonyPatch(typeof(Hediff_Injury), nameof(Hediff_Injury.BleedRate), MethodType.Getter)]
public static class Patch_Hediff_Injury_BleedRate
{
    public static void Postfix(Hediff_Injury __instance, ref float __result)
    {
        if (__result <= 0f) return;
        var mark = __instance.TryGetComp<HediffComp_LostBleed>();
        if (mark != null && mark.boosted) __result *= LostEffects.BleedFactor;
    }
}

public class HediffCompProperties_LostBleed : HediffCompProperties
{
    public HediffCompProperties_LostBleed() { compClass = typeof(HediffComp_LostBleed); }
}

/// <summary>Marks a wound made by a weapon with <see cref="LostEffect.Bleed"/>. Added to every injury def at startup.</summary>
public class HediffComp_LostBleed : HediffComp
{
    public bool boosted;

    public override void CompExposeData() => Scribe_Values.Look(ref boosted, "makersMarkLostBleed", false);
}
