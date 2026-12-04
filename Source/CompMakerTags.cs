using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MakersMark;

public class CompProperties_MakerTags : CompProperties
{
    public CompProperties_MakerTags() { compClass = typeof(CompMakerTags); }
}

/// <summary>
/// The faction tradition tags an item carries. A tag is a copy of the tradition the item was made under, so it keeps working
/// after the faction is gone. The item's quality sets how many tags it holds (<see cref="SlotCapacity"/>). Tags on different
/// stats apply in full; repeats on one stat shrink (100%, 50%, 25%). The tags change the item's stats through
/// <see cref="StatPart_MakerTag"/> and, for melee armour penetration, <see cref="Patch_VerbProperties_AdjustedArmorPenetration"/>.
/// </summary>
public class CompMakerTags : ThingComp
{
    private List<Tradition> tags = new List<Tradition>();

    // The tags' traits resolved once: stats are asked for far more often than tags change.
    private struct Resolved
    {
        public Tradition Source;
        public CraftBonusDef Bonus;
        /// <summary>The factor the tag puts on its stat after diminishing returns.</summary>
        public float Factor;
        /// <summary>How much of the tag's strength counts: 1 for the first tag on a stat, then 0.5, 0.25.</summary>
        public float Share;
    }
    private List<Resolved> resolved;

    public IReadOnlyList<Tradition> Tags => tags;

    /// <summary>How many tags an item of this quality can hold. The colony's own origin mark is separate and takes no slot.</summary>
    public static int SlotsFor(QualityCategory quality)
    {
        switch (quality)
        {
            case QualityCategory.Legendary: return 4;
            case QualityCategory.Masterwork: return 3;
            case QualityCategory.Good:
            case QualityCategory.Excellent: return 2;
            default: return 1;
        }
    }

    /// <summary>The strength of a tag at <paramref name="rank"/> among the item's tags on one stat (0 is the strongest): 100%, 50%, 25%.</summary>
    public static float ShareAt(int rank) => 1f / (1 << Math.Min(rank, 30));

    /// <summary>How many tags this item can hold, set by its quality.</summary>
    public int SlotCapacity => parent.TryGetQuality(out var quality) ? SlotsFor(quality) : 1;

    public int FreeSlots => Math.Max(0, SlotCapacity - tags.Count);

    public bool HasFreeSlot => tags.Count < SlotCapacity;

    /// <summary>True when the item already carries a tag of this faction and category.</summary>
    public bool Has(Tradition tradition) => tradition != null && tags.Any(t => t.SameAs(tradition));

    /// <summary>The item's tag comp, or null when the item cannot take tags (no quality, a unique or persona weapon, not gear).</summary>
    public static CompMakerTags Of(Thing thing) => (thing as ThingWithComps)?.GetComp<CompMakerTags>();

    /// <summary>
    /// Fills a free slot with a copy of the tradition. Does nothing, and returns false, when the item has no free slot or
    /// already carries a tag of the same faction and category (a second copy would only be a weaker repeat).
    /// </summary>
    public bool Add(Tradition tradition)
    {
        if (tradition == null || !HasFreeSlot || Has(tradition)) return false;
        tags.Add(tradition.Copy());
        resolved = null;
        return true;
    }

    /// <summary>
    /// Replaces the tag in the filled slot <paramref name="slot"/> (0-based, in the order the tags were added) with a copy of
    /// the tradition. Returns false when the slot is not filled, or when another slot already holds a tag of the same faction
    /// and category.
    /// </summary>
    public bool Overwrite(int slot, Tradition tradition)
    {
        if (tradition == null || slot < 0 || slot >= tags.Count) return false;
        for (int i = 0; i < tags.Count; i++)
            if (i != slot && tags[i].SameAs(tradition)) return false;
        tags[slot] = tradition.Copy();
        resolved = null;
        return true;
    }

    /// <summary>
    /// Adds a tradition at stamping time, before the item's quality is set, so it ignores the slot count: that cannot be known yet.
    /// Add the traditions strongest first. <see cref="QualityChanged"/> trims the item to its slots once the quality is set, keeping
    /// the earliest. Returns true when a tag was added.
    /// </summary>
    public bool AddBeforeQuality(Tradition tradition)
    {
        if (tradition == null || Has(tradition)) return false;
        tags.Add(tradition.Copy());
        resolved = null;
        return true;
    }

    /// <summary>Called when the item's quality is set: drops the tags beyond its slots, latest first, and refreshes the cached stats.</summary>
    public void QualityChanged()
    {
        int capacity = SlotCapacity;
        if (tags.Count > capacity) tags.RemoveRange(capacity, tags.Count - capacity);
        resolved = null;
    }

    /// <summary>The share of the tag in <paramref name="slot"/> that counts (1, 0.5, 0.25): below 1 when the item has a stronger tag on the same stat.</summary>
    public float ShareOf(int slot)
    {
        if (slot < 0 || slot >= tags.Count) return 1f;
        foreach (var r in Resolve())
            if (r.Source == tags[slot]) return r.Share;
        return 1f;
    }

    /// <summary>
    /// The factor the item's tags put on <paramref name="stat"/>: 1 when none apply. <paramref name="wearer"/> selects the
    /// traits that change the pawn wearing the item (move speed, carrying capacity) rather than the item's own stats.
    /// </summary>
    public float FactorFor(StatDef stat, bool wearer)
    {
        float factor = 1f;
        foreach (var r in Resolve())
            if (r.Bonus.kind == BonusKind.Stat && r.Bonus.stat == stat && r.Bonus.wearer == wearer) factor *= r.Factor;
        return factor;
    }

    /// <summary>The factor the item's tags put on melee armour penetration: 1 when none apply.</summary>
    public float MeleePenetrationFactor()
    {
        float factor = 1f;
        foreach (var r in Resolve())
            if (r.Bonus.kind == BonusKind.MeleeArmorPenetration) factor *= r.Factor;
        return factor;
    }

    // Only the tags that fit the item's slots count, whatever a crafting step has added so far.
    private List<Resolved> Resolve() => resolved ??= ResolveAll(tags.Take(SlotCapacity));

    /// <summary>
    /// The total factor a set of tags puts on the stat that <paramref name="bonus"/> changes, after repeats shrink: 1 when none
    /// of them touches it. For previewing tags an item does not carry yet, such as a reforge.
    /// </summary>
    public static float CombinedFactor(IEnumerable<Tradition> set, CraftBonusDef bonus)
    {
        float factor = 1f;
        foreach (var r in ResolveAll(set))
            if (SameStat(r.Bonus, bonus)) factor *= r.Factor;
        return factor;
    }

    /// <summary>The share (1, 0.5, 0.25) of <paramref name="tag"/> that counts within a set of tags.</summary>
    public static float ShareIn(IEnumerable<Tradition> set, Tradition tag)
    {
        foreach (var r in ResolveAll(set))
            if (r.Source == tag) return r.Share;
        return 1f;
    }

    private static List<Resolved> ResolveAll(IEnumerable<Tradition> set)
    {
        var list = new List<Resolved>();
        foreach (var tag in set)
        {
            var bonus = tag.Bonus;
            if (bonus != null) list.Add(new Resolved { Source = tag, Bonus = bonus, Share = 1f, Factor = bonus.FactorAt(tag.percent) });
        }
        // Tags on different stats stack in full. Repeats on one stat shrink: the strongest counts in full, the next at half,
        // then a quarter, so the order the tags were added in does not change the result.
        for (int i = 0; i < list.Count; i++)
        {
            int rank = 0;
            float mine = Math.Abs(list[i].Factor - 1f);
            for (int j = 0; j < list.Count; j++)
            {
                if (j == i || !SameStat(list[i].Bonus, list[j].Bonus)) continue;
                float other = Math.Abs(list[j].Factor - 1f);
                if (other > mine || (other == mine && j < i)) rank++;
            }
            if (rank == 0) continue;
            var r = list[i];
            r.Share = ShareAt(rank);
            r.Factor = 1f + (r.Factor - 1f) * r.Share;
            list[i] = r;
        }
        return list;
    }

    /// <summary>True when both traits change the same thing (same kind, stat and wearer flag), so they shrink each other.</summary>
    public static bool SameStat(CraftBonusDef a, CraftBonusDef b) => a.kind == b.kind && a.stat == b.stat && a.wearer == b.wearer;

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_Collections.Look(ref tags, "makersMarkTags", LookMode.Deep);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            tags ??= new List<Tradition>();
            resolved = null;
        }
    }

    public override IEnumerable<Gizmo> CompGetGizmosExtra() => Reforging.Gizmos(parent);

    public override void PostSpawnSetup(bool respawningAfterLoad)
    {
        base.PostSpawnSetup(respawningAfterLoad);
        // Gear put down again after a master carried it keeps its reforge order; put the marker back.
        if (!respawningAfterLoad) ReforgeOrders.Current?.Notify_Spawned(parent);
    }

    public override IEnumerable<StatDrawEntry> SpecialDisplayStats()
    {
        // One line under Maker Record's maker lines (4900 and up), in the same category: each trait's effect, with the faction
        // and category of each in the text shown when the line is clicked.
        int count = Math.Min(tags.Count, SlotCapacity);
        if (count == 0) yield break;
        var lines = new List<string>(count);
        bool reduced = false;
        for (int i = 0; i < count; i++)
        {
            lines.Add("MakersMark_TagsDescLine".Translate(TagValue(i)).Resolve());
            reduced |= ShareOf(i) < 1f;
        }
        string description = "MakersMark_TagsDesc".Translate().Resolve() + "\n\n" + string.Join("\n", lines);
        if (reduced) description += "\n\n" + "MakersMark_TagsShareDesc".Translate().Resolve();
        description += "\n\n" + "MakersMark_TagSlotsDesc".Translate(tags.Count, SlotCapacity).Resolve();
        yield return new StatDrawEntry(StatCategoryDefOf.Basics, "MakersMark_TagsLabel".Translate(), Effects(count), description, 4899);
    }

    // Hover tooltip, shown in a pawn's Gear tab among other places: the same one line as the info card. Some tag effects are
    // folded into derived info card rows (melee damage per second), so this is where a player sees an item's traits without
    // opening its card.
    public override string CompTipStringExtra()
    {
        int count = Math.Min(tags.Count, SlotCapacity);
        return count == 0 ? null : "MakersMark_TagTip".Translate("MakersMark_TagsLabel".Translate(), Effects(count)).Resolve();
    }

    /// <summary>The first <paramref name="count"/> traits' effects, joined by commas, such as "+12% damage, +10% attack speed".</summary>
    private string Effects(int count) => string.Join(", ", tags.Take(count).Select(t => t.Describe()));

    /// <summary>A tag as the info card and tooltip show it, such as "Free Town (Blade): +12% damage (counts 50%)".</summary>
    private string TagValue(int slot)
    {
        var tag = tags[slot];
        string value = "MakersMark_TagValue".Translate(tag.DisplayName, tag.category.Label(), tag.Describe()).Resolve();
        float share = ShareOf(slot);
        if (share < 1f) value += " " + "MakersMark_TagShare".Translate(SharePercent(share)).Resolve();
        return value;
    }

    private static string SharePercent(float share) => (share * 100f).ToString("0.#") + "%";
}

/// <summary>An item's quality sets its slots, so a change of quality trims the tags a crafting step added before it was known.</summary>
[HarmonyPatch(typeof(CompQuality), nameof(CompQuality.SetQuality))]
public static class Patch_CompQuality_SetQuality
{
    public static void Postfix(CompQuality __instance) => __instance.parent.GetComp<CompMakerTags>()?.QualityChanged();
}

/// <summary>Puts the tag comp on every weapon and piece of apparel that can take a tag, at startup.</summary>
[StaticConstructorOnStartup]
public static class MakerTagComps
{
    static MakerTagComps()
    {
        // In code, like Maker Record's own comp, so modded gear is covered. Unique and persona weapons and gear without a
        // quality are left out: they never take a tag.
        foreach (var def in DefDatabase<ThingDef>.AllDefsListForReading)
        {
            if (!typeof(ThingWithComps).IsAssignableFrom(def.thingClass) || !GearClassifier.TakesTags(def)) continue;
            def.comps ??= new List<CompProperties>();
            if (def.comps.Any(c => c.compClass == typeof(CompMakerTags))) continue;
            def.comps.Add(new CompProperties_MakerTags());
        }
    }
}
