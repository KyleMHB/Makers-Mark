using RimWorld;
using Verse;

namespace MakersMark;

/// <summary>
/// A faction's craft tradition: a faction, a gear category and the trait it rolled within it. This is what a gear tag refers to,
/// and what a colony learns. It holds plain values rather than the faction, so it stays valid after the faction is destroyed.
/// </summary>
public sealed class Tradition : IExposable
{
    /// <summary><see cref="Faction.loadID"/> of the faction the tradition belongs to.</summary>
    public int factionLoadId;

    /// <summary>The faction's name when the tradition was created, for display once the faction is gone.</summary>
    public string factionName;

    public GearCategory category;

    /// <summary>The trait's def name, kept as text so a save outlives the def.</summary>
    public string bonusDefName;

    /// <summary>The whole-percent size of the trait, within the def's range.</summary>
    public int percent;

    /// <summary>The faction's tech level when the tradition was created. Tags only go on items at or below it.</summary>
    public TechLevel techLevel;

    public Tradition() { }

    public Tradition(Faction faction, GearCategory category, CraftBonusDef bonus, int percent)
    {
        factionLoadId = faction.loadID;
        factionName = faction.Name;
        techLevel = faction.def.techLevel;
        this.category = category;
        bonusDefName = bonus.defName;
        this.percent = percent;
    }

    /// <summary>An independent copy, so a tag, a roster entry or a license can keep a tradition after the original changes or goes.</summary>
    public Tradition Copy() => new Tradition
    {
        factionLoadId = factionLoadId, factionName = factionName, category = category,
        bonusDefName = bonusDefName, percent = percent, techLevel = techLevel,
    };

    /// <summary>The trait's def, or null when the def is gone (the mod that added it was removed).</summary>
    public CraftBonusDef Bonus => DefDatabase<CraftBonusDef>.GetNamedSilentFail(bonusDefName);

    /// <summary>The faction the tradition belongs to, or null when it no longer exists.</summary>
    public Faction Faction => Find.FactionManager?.AllFactionsListForReading.Find(f => f.loadID == factionLoadId);

    /// <summary>True when the tradition is the same faction's craft in the same category. The trait is not compared.</summary>
    public bool SameAs(Tradition other) => other != null && other.factionLoadId == factionLoadId && other.category == category;

    /// <summary>
    /// True when a tag from this tradition may go on the item: it takes tags, is in the tradition's category and sits at or
    /// below the faction's tech level. A medieval blade tradition never lands on a plasmasword.
    /// </summary>
    public bool AppliesTo(ThingDef def) =>
        GearClassifier.TakesTags(def) && GearClassifier.Classify(def) == category && GearClassifier.AtOrBelow(def, techLevel);

    /// <summary>The trait as shown to the player, such as "+12% damage". Empty when its def is gone.</summary>
    public string Describe() => Bonus?.Describe(percent) ?? string.Empty;

    public void ExposeData()
    {
        Scribe_Values.Look(ref factionLoadId, "makersMarkFactionId");
        Scribe_Values.Look(ref factionName, "makersMarkFactionName");
        Scribe_Values.Look(ref category, "makersMarkCategory");
        Scribe_Values.Look(ref bonusDefName, "makersMarkBonus");
        Scribe_Values.Look(ref percent, "makersMarkPercent");
        Scribe_Values.Look(ref techLevel, "makersMarkTechLevel");
    }
}
