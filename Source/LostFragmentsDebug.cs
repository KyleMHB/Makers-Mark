using System.Collections.Generic;
using LudeonTK;
using Verse;

namespace MakersMark;

/// <summary>
/// Dev-mode action that spawns a fragment of one of the world's lost traditions, so fragments and their study can be tried before
/// any quest hands them out. Developer-only text, so its labels are not translated.
/// </summary>
public static class LostFragmentsDebug
{
    [DebugAction("Maker's Mark", "Spawn lost fragment...", allowedGameStates = AllowedGameStates.PlayingOnMap)] // not translated
    private static void SpawnLostFragment()
    {
        var lost = LostTraditions.Current;
        if (lost == null || lost.Drawn.Count == 0)
        {
            Log.Message("[Maker's Mark] This world drew no lost traditions."); // not translated
            return;
        }
        var traditions = new List<DebugMenuOption>();
        foreach (var tradition in lost.Drawn)
        {
            var def = tradition.Lost;
            if (def == null) continue;
            traditions.Add(new DebugMenuOption(def.defName + " (" + def.category + ")", DebugMenuOptionMode.Action, () =>
            {
                var numbers = new List<DebugMenuOption>();
                for (int n = 1; n <= LostFragments.PerTradition; n++)
                {
                    int number = n;
                    numbers.Add(new DebugMenuOption("Fragment " + number + " of " + LostFragments.PerTradition, DebugMenuOptionMode.Action, () => // not translated
                    {
                        var fragment = LostFragments.Make(def, number);
                        GenPlace.TryPlaceThing(fragment, UI.MouseCell(), Find.CurrentMap, ThingPlaceMode.Near);
                    }));
                }
                Find.WindowStack.Add(new Dialog_DebugOptionListLister(numbers));
            }));
        }
        Find.WindowStack.Add(new Dialog_DebugOptionListLister(traditions));
    }
}
