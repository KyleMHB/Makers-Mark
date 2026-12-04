using System.Collections.Generic;
using LudeonTK;
using Verse;

namespace MakersMark;

/// <summary>
/// Dev-mode action that teaches the colony one of the world's lost traditions, so it can be tried before fragments and their
/// study exist. Developer-only text, so its labels are not translated.
/// </summary>
public static class LostTraditionsDebug
{
    [DebugAction("Maker's Mark", "Teach lost tradition...", allowedGameStates = AllowedGameStates.Playing)] // not translated
    private static void TeachLostTradition()
    {
        var lost = LostTraditions.Current;
        var colony = ColonyTraditions.Current;
        if (lost == null || colony == null) return;
        var options = new List<DebugMenuOption>();
        foreach (var tradition in lost.Drawn)
        {
            var chosen = tradition;
            string label = chosen.lostDefName + " (" + chosen.category + ", " + chosen.Describe() + ")" + (colony.Knows(chosen) ? " - known" : ""); // not translated
            options.Add(new DebugMenuOption(label, DebugMenuOptionMode.Action, () =>
            {
                bool learned = colony.Learn(chosen);
                Log.Message("[Maker's Mark] " + (learned ? "Taught" : "Already known:") + " lost tradition " + chosen.lostDefName); // not translated
            }));
        }
        if (options.Count == 0) Log.Message("[Maker's Mark] This world drew no lost traditions."); // not translated
        else Find.WindowStack.Add(new Dialog_DebugOptionListLister(options));
    }
}
