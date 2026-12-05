using System.Collections.Generic;
using Verse;

namespace MakersMark;

/// <summary>
/// A lost tradition: a named craft from before the collapse that no living faction practises. Hand-written, with a fixed
/// category and trait and its lore as the description; only the trait's size is rolled, once per world, when the world draws its
/// lost traditions (<see cref="LostTraditions"/>). Larger than a faction's trait, and on gear of any tech level. Not sealed, and
/// its fields are open, so later features (effects, reforging costs, fragments) and other mods can add to it.
/// </summary>
public class LostTraditionDef : Def
{
    /// <summary>The gear category it goes on.</summary>
    public GearCategory category = GearCategory.None;

    /// <summary>
    /// The trait, one of the faction traits for its category. Reusing it means the tag changes the same stat in the same way and
    /// shrinks against a faction tag on that stat; only the size differs.
    /// </summary>
    public CraftBonusDef bonus;

    /// <summary>The whole-percent range the trait's size is rolled in, larger than any faction's.</summary>
    public int minPercent = 20;
    public int maxPercent = 25;

    /// <summary>
    /// How many fragments it is split into, at least 2. The first lies in an ancient danger and the last is held by a settlement;
    /// each one between lies in its own ancient archive site, found one after another.
    /// </summary>
    public int fragments = 3;

    /// <summary>The bespoke effect it gives its item, which no faction can roll. Required.</summary>
    public LostEffect lostEffect = LostEffect.None;

    /// <summary>The lost tradition with its trait size rolled within the def's range.</summary>
    public Tradition Roll() => Tradition.ForLost(this, Rand.RangeInclusive(minPercent, maxPercent));

    /// <summary>The first sentence of the lore, for a letter.</summary>
    public string LoreLine()
    {
        var text = description ?? "";
        int end = text.IndexOf(". ", System.StringComparison.Ordinal);
        return end < 0 ? text : text.Substring(0, end + 1);
    }

    public override IEnumerable<string> ConfigErrors()
    {
        foreach (var error in base.ConfigErrors()) yield return error;
        if (category == GearCategory.None) yield return "no category"; // not translated
        if (bonus == null) yield return "no bonus"; // not translated
        else if (!bonus.categories.Contains(category)) yield return "a bonus that is not rolled in its category"; // not translated
        if (lostEffect == LostEffect.None) yield return "no effect"; // not translated
        else if (category != GearCategory.None && !LostEffects.Fits(lostEffect, category))
            yield return $"the effect {lostEffect} does nothing useful on {category} gear; see docs/lost-traditions.md"; // not translated
        if (fragments < 2) yield return "fewer than 2 fragments"; // not translated
        if (minPercent <= 0 || maxPercent < minPercent) yield return "an invalid percent range"; // not translated
    }
}
