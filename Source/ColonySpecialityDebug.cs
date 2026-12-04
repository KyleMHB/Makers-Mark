using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using Verse;

namespace MakersMark;

/// <summary>
/// Dev-mode action that founds the colony's own speciality directly, for a chosen category and trait, so it can be tried before
/// the founding quest exists. Developer-only text, so its labels are not translated.
/// </summary>
public static class ColonySpecialityDebug
{
    [DebugAction("Maker's Mark", "Found colony speciality...", allowedGameStates = AllowedGameStates.Playing)] // not translated
    private static void FoundSpeciality()
    {
        var categories = new List<DebugMenuOption>();
        foreach (var category in GearCategories.All.Where(c => SpecialtyRoller.BonusesFor(c).Any()))
        {
            var chosen = category;
            categories.Add(new DebugMenuOption(category.ToString(), DebugMenuOptionMode.Action, () => PickTrait(chosen)));
        }
        Find.WindowStack.Add(new Dialog_DebugOptionListLister(categories));
    }

    private static void PickTrait(GearCategory category)
    {
        var traits = new List<DebugMenuOption>();
        foreach (var bonus in SpecialtyRoller.BonusesFor(category))
        {
            var chosen = bonus;
            traits.Add(new DebugMenuOption(bonus.defName + " (" + bonus.minPercent + "-" + bonus.maxPercent + "%)", DebugMenuOptionMode.Action, () => // not translated
            {
                var tradition = ColonyTraditions.Current?.Found(category, chosen);
                Log.Message("[Maker's Mark] Founded colony speciality: " + category + " " + tradition?.Describe() + ", version " + tradition?.version); // not translated
            }));
        }
        Find.WindowStack.Add(new Dialog_DebugOptionListLister(traits));
    }
}
