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

    /// <summary>
    /// The faction's tech level when the tradition was created. The faction's own gear only takes the tag at or below it; the
    /// colony's masters reach up to the colony's era as well (<see cref="AppliesForColony"/>).
    /// </summary>
    public TechLevel techLevel;

    /// <summary>
    /// Tells the colony's own traditions apart when it changes speciality within one category: each founding is the next version.
    /// Faction traditions, and every tradition in a save from before versions, are version 0.
    /// </summary>
    public int version;

    /// <summary>
    /// True once a colony speciality has been cut to two thirds because a newer one replaced it. Saved so a later change never
    /// cuts it again.
    /// </summary>
    public bool reduced;

    /// <summary>
    /// The def name of the lost tradition this is, or null for a faction's or the colony's tradition. Kept as text, like the trait,
    /// so a save outlives the def. It is part of a tradition's identity (<see cref="SameAs"/>); every tradition in a save from
    /// before lost traditions reads it as null, so its tags, known traditions and reforge orders match as they did.
    /// </summary>
    public string lostDefName;

    /// <summary>The <see cref="factionLoadId"/> of a lost tradition, which belongs to no faction: no faction has this load ID.</summary>
    public const int NoFaction = -1;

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
        bonusDefName = bonusDefName, percent = percent, techLevel = techLevel, version = version, reduced = reduced,
        lostDefName = lostDefName,
    };

    /// <summary>
    /// The colony's own speciality: the player faction's tradition at the given version. It has no tech cap, since the colony
    /// only makes what it has researched.
    /// </summary>
    public static Tradition ForColony(GearCategory category, CraftBonusDef bonus, int percent, int version) => new Tradition
    {
        factionLoadId = Faction.OfPlayer.loadID, factionName = Faction.OfPlayer.Name, category = category,
        bonusDefName = bonus.defName, percent = percent, techLevel = TechLevel.Archotech, version = version,
    };

    /// <summary>
    /// A lost tradition with its trait size rolled: no faction, and no era rule, so it goes on gear of any tech level in its
    /// category. Its name is kept as the owner's name, for display after the def is gone.
    /// </summary>
    public static Tradition ForLost(LostTraditionDef def, int percent) => new Tradition
    {
        factionLoadId = NoFaction, factionName = def.LabelCap, category = def.category,
        bonusDefName = def.bonus.defName, percent = percent, techLevel = TechLevel.Archotech, lostDefName = def.defName,
    };

    /// <summary>True for the colony's own tradition, which its masters work in without a seal.</summary>
    public bool IsColony => lostDefName == null && Faction.OfPlayerSilentFail?.loadID == factionLoadId;

    /// <summary>True for a lost tradition, one no living faction practises.</summary>
    public bool IsLost => lostDefName != null;

    /// <summary>The lost tradition's def, or null for any other tradition or when the def is gone.</summary>
    public LostTraditionDef Lost => lostDefName == null ? null : DefDatabase<LostTraditionDef>.GetNamedSilentFail(lostDefName);

    /// <summary>
    /// The name to show for the tradition's owner. The colony's own tradition has one version per founding, all under the
    /// colony's name, so every version but the current one is marked as former; faction traditions show their faction's name.
    /// </summary>
    public string DisplayName
    {
        get
        {
            if (IsLost) return Lost?.LabelCap.Resolve() ?? factionName;
            if (!IsColony) return factionName;
            var current = ColonyTraditions.Current?.Speciality;
            return current != null && version < current.version ? "MakersMark_FormerSpeciality".Translate(factionName).Resolve() : factionName;
        }
    }

    /// <summary>True when reforging with the tradition spends one of its faction's seals: a faction's, not the colony's own and not a lost one.</summary>
    public bool NeedsSeal => !IsColony && !IsLost;

    /// <summary>True when reforging with the tradition spends one ancient relic part in place of a seal: a lost tradition.</summary>
    public bool NeedsRelicPart => IsLost;

    /// <summary>True when a reforge with the tradition spends a seal or a relic part; the colony's own spends neither.</summary>
    public bool NeedsSupply => NeedsSeal || NeedsRelicPart;

    /// <summary>What one reforge with the tradition spends one of: a lost tradition's relic part, a faction's seal, or null for the colony's own.</summary>
    public ThingDef SupplyDef => NeedsRelicPart ? MakersMarkRelicDefOf.MakersMark_RelicPart : NeedsSeal ? MakersMarkSealDefOf.MakersMark_Seal : null;

    /// <summary>True when the thing is the supply this tradition spends: a relic part, or a seal of its faction.</summary>
    public bool IsSupply(Thing thing) => NeedsRelicPart ? RelicParts.IsRelicPart(thing) : NeedsSeal && FactionSeals.IsSealOf(thing, factionLoadId);

    /// <summary>How many of the supply lie in the colony's reach on the map, not forbidden; 0 for a tradition that needs none.</summary>
    public int SupplyCount(Map map) => NeedsRelicPart ? RelicParts.Count(map) : NeedsSeal ? FactionSeals.Count(map, factionLoadId) : 0;

    /// <summary>True when both traditions spend the same supply: relic parts, or seals of one faction.</summary>
    public bool SharesSupplyWith(Tradition other) =>
        other != null && NeedsSupply && other.NeedsSupply && NeedsRelicPart == other.NeedsRelicPart && (NeedsRelicPart || factionLoadId == other.factionLoadId);

    /// <summary>The trait's def, or null when the def is gone (the mod that added it was removed).</summary>
    public CraftBonusDef Bonus => DefDatabase<CraftBonusDef>.GetNamedSilentFail(bonusDefName);

    /// <summary>The faction the tradition belongs to, or null when it no longer exists.</summary>
    public Faction Faction => Find.FactionManager?.AllFactionsListForReading.Find(f => f.loadID == factionLoadId);

    /// <summary>
    /// True when the tradition is the same faction's craft in the same category and version, or the same lost tradition. The trait
    /// is not compared.
    /// </summary>
    public bool SameAs(Tradition other) => other != null && other.factionLoadId == factionLoadId && other.category == category && other.version == version
        && other.lostDefName == lostDefName;

    /// <summary>
    /// True when a tag from this tradition may go on the item: it takes tags, is in the tradition's category, sits at or
    /// below the faction's tech level and its trait changes the item. A medieval blade tradition never lands on a plasmasword,
    /// and a cold insulation trait never on a ring.
    /// </summary>
    public bool AppliesTo(ThingDef def) =>
        GearClassifier.TakesTags(def) && GearClassifier.Classify(def) == category && GearClassifier.AtOrBelow(def, techLevel) && Affects(def);

    /// <summary>
    /// True when the colony's masters may put this tradition on the item, by crafting or reforging. As <see cref="AppliesTo"/>,
    /// but the era reaches the colony's own as well as the faction's: a medieval faction's armour trait learned by a spacer
    /// colony goes on marine armour.
    /// </summary>
    public bool AppliesForColony(ThingDef def) =>
        GearClassifier.TakesTags(def) && GearClassifier.Classify(def) == category && WithinColonyReach(def) && Affects(def);

    /// <summary>True when the item sits at or below the colony's era or the faction's tech level, whichever is higher.</summary>
    public bool WithinColonyReach(ThingDef def)
    {
        var era = ColonyTraditions.ColonyEra;
        return GearClassifier.AtOrBelow(def, era > techLevel ? era : techLevel);
    }

    /// <summary>
    /// True when the trait can change the item (<see cref="CraftBonusDef.HasEffectOn"/>). A lost tradition, and one whose
    /// trait def is gone, are not checked, so they go where they always did.
    /// </summary>
    public bool Affects(ThingDef def)
    {
        if (IsLost) return true;
        var bonus = Bonus;
        return bonus == null || bonus.HasEffectOn(def);
    }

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
        // Defaults to 0, so faction traditions save as before and older saves load as version 0.
        Scribe_Values.Look(ref version, "makersMarkVersion", 0);
        Scribe_Values.Look(ref reduced, "makersMarkReduced", false);
        // Null for every faction and colony tradition, so they save as before and older saves load as not lost.
        Scribe_Values.Look(ref lostDefName, "makersMarkLostTradition", null);
    }
}
