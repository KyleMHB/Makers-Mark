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
    /// <summary>The item weighs less.</summary>
    LessMass,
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

    /// <summary>The item's mass with <see cref="LostEffect.LessMass"/>: 20% less.</summary>
    public const float MassFactor = 0.8f;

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
            case LostEffect.LessMass: share = 1f - MassFactor; break;
            default: return "";
        }
        return ("MakersMark_LostEffect_" + effect + "_Value").Translate(Math.Round(share * 100f).ToString("0")).Resolve();
    }

    /// <summary>
    /// Mends the item by the share of its hit points the elapsed ticks earn, rounded randomly so a short sweep still adds up over
    /// time. Does nothing for an undamaged item or one without the effect.
    /// </summary>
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

/// <summary>Puts the effects comp on every item that can take a tag, and the mass part on the Mass stat, at startup.</summary>
[StaticConstructorOnStartup]
public static class LostEffectComps
{
    static LostEffectComps()
    {
        var mass = StatDefOf.Mass;
        mass.parts ??= new List<StatPart>();
        if (!mass.parts.Any(p => p is StatPart_LostMass)) mass.parts.Add(new StatPart_LostMass { parentStat = mass });
        var deterioration = StatDefOf.DeteriorationRate;
        deterioration.parts ??= new List<StatPart>();
        if (!deterioration.parts.Any(p => p is StatPart_LostDeterioration)) deterioration.parts.Add(new StatPart_LostDeterioration { parentStat = deterioration });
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
/// Less mass for gear with <see cref="LostEffect.LessMass"/>. Added to the Mass stat at startup by <see cref="LostEffectComps"/>:
/// the stat already has parts, so it is not cached for good the way a partless stat is.
/// </summary>
public class StatPart_LostMass : StatPart
{
    public override void TransformValue(StatRequest req, ref float val)
    {
        if (req.HasThing && LostEffects.Has(req.Thing, LostEffect.LessMass)) val *= LostEffects.MassFactor;
    }

    public override string ExplanationPart(StatRequest req) =>
        req.HasThing && LostEffects.Has(req.Thing, LostEffect.LessMass)
            ? "MakersMark_LostEffect_MassPart".Translate(LostEffects.MassFactor.ToString("0.###")).Resolve() : null;
}

/// <summary>
/// Slower wear also slows deterioration: gear lying outside rots and weathers at <see cref="LostEffects.WearFactor"/> of the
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

/// <summary>Mechanoid damage: a hit from the wielder's own weapon does more when it has the effect and the target is a mechanoid.</summary>
[HarmonyPatch(typeof(Pawn), "PreApplyDamage")]
public static class Patch_Pawn_PreApplyDamage_MechanoidDamage
{
    public static void Prefix(Pawn __instance, ref DamageInfo dinfo)
    {
        if (!__instance.RaceProps.IsMechanoid) return;
        if (!(dinfo.Instigator is Pawn attacker) || dinfo.Weapon == null) return;
        var weapon = attacker.equipment?.Primary;
        if (weapon == null || weapon.def != dinfo.Weapon) return;
        if (LostEffects.Has(weapon, LostEffect.MechanoidDamage)) dinfo.SetAmount(dinfo.Amount * LostEffects.MechanoidDamageFactor);
    }
}
