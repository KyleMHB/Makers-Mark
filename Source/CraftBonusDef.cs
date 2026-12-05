using System.Collections.Generic;
using RimWorld;
using Verse;

namespace MakersMark;

/// <summary>What a craft bonus changes.</summary>
public enum BonusKind
{
    /// <summary>A stat of the item, changed by <see cref="CraftBonusDef.stat"/>.</summary>
    Stat,
    /// <summary>Melee armour penetration, which has no stat of its own in the game.</summary>
    MeleeArmorPenetration,
}

/// <summary>
/// One kind of trait a specialist faction can roll within a category, such as +armour penetration for blades. A faction rolls
/// one def from the ones listing its category, and a whole-percent size between <see cref="minPercent"/> and
/// <see cref="maxPercent"/>. The size is a percentage of the stat and does not scale with quality.
/// </summary>
public class CraftBonusDef : Def
{
    /// <summary>The categories this bonus can be rolled in.</summary>
    public List<GearCategory> categories = new List<GearCategory>();

    public BonusKind kind = BonusKind.Stat;

    /// <summary>The stat changed, for <see cref="BonusKind.Stat"/>.</summary>
    public StatDef stat;

    /// <summary>True when the stat belongs to the pawn wearing the item (move speed, carrying capacity), not to the item.</summary>
    public bool wearer;

    public int minPercent = 10;
    public int maxPercent = 15;

    /// <summary>True when the bonus lowers the stat, such as a shorter cooldown or aim time.</summary>
    public bool reducesStat;

    /// <summary>True when the info card shows the bonus as a drop ("-12% aim time") rather than a gain ("+12% damage").</summary>
    public bool shownAsReduction;

    /// <summary>The factor the stat is multiplied by at <paramref name="percent"/>: 1.12 for +12%, 0.88 when it lowers the stat.</summary>
    public float FactorAt(int percent) => reducesStat ? 1f - percent / 100f : 1f + percent / 100f;

    // Per (bonus, item): asked from tagging, reforging and the specialty roll, and defs do not change in play.
    private static readonly Dictionary<(CraftBonusDef, ThingDef), bool> effects = new Dictionary<(CraftBonusDef, ThingDef), bool>();

    /// <summary>
    /// True when the bonus can change the item: a percentage of zero is nothing, so a ring takes no cold insulation trait and a
    /// cosmetic hat no armour trait. A wearer bonus changes the pawn, so it always counts.
    /// </summary>
    public bool HasEffectOn(ThingDef def)
    {
        if (def == null) return false;
        var key = (this, def);
        if (!effects.TryGetValue(key, out var result))
            effects[key] = result = HasEffectUncached(def);
        return result;
    }

    private bool HasEffectUncached(ThingDef def)
    {
        if (wearer) return true;
        if (kind == BonusKind.MeleeArmorPenetration) return def.tools != null && def.tools.Count > 0;
        if (stat == null) return false;
        // Stuffable apparel gets its armour and insulation from its material (StatPart_Stuff reads the request's stuff), so a
        // null stuff would read a stuffed parka as zero.
        var stuff = def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null;
        return def.GetStatValueAbstract(stat, stuff) != 0f;
    }

    /// <summary>The bonus as shown to the player, such as "+12% damage".</summary>
    public string Describe(int percent) =>
        "MakersMark_BonusLine".Translate((shownAsReduction ? "-" : "+") + percent + "%", label).Resolve();

    public override IEnumerable<string> ConfigErrors()
    {
        foreach (var error in base.ConfigErrors()) yield return error;
        if (categories.NullOrEmpty()) yield return "no categories"; // not translated
        if (kind == BonusKind.Stat && stat == null) yield return "a stat bonus without a stat"; // not translated
        if (minPercent <= 0 || maxPercent < minPercent) yield return "an invalid percent range"; // not translated
    }
}
