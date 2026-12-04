using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using Verse;

namespace MakersMark;

/// <summary>
/// Dev-mode actions for lost traditions, so they can be tried before fragments, their study and reforging with relic parts exist:
/// one teaches the colony a drawn lost tradition, one puts a known lost tradition on an item. Developer-only text, so their
/// labels are not translated.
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

    [DebugAction("Maker's Mark", "Tag with lost tradition...", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)] // not translated
    private static void TagWithLostTradition()
    {
        var colony = ColonyTraditions.Current;
        if (colony == null) return;
        var items = UI.MouseCell().GetThingList(Find.CurrentMap).Where(t => t.def.IsWeapon || t.def.IsApparel).ToList();
        var options = new List<DebugMenuOption>();
        foreach (var item in items)
            foreach (var tradition in colony.Known.Where(t => t.IsLost))
            {
                var target = item;
                var chosen = tradition;
                options.Add(new DebugMenuOption(target.LabelShort + ": " + chosen.lostDefName, DebugMenuOptionMode.Action, () => // not translated
                {
                    var report = Tag(target, chosen);
                    Log.Message("[Maker's Mark] " + (report.Accepted ? "Tagged " + target.LabelShort + " with " + chosen.lostDefName : "Not tagged: " + report.Reason)); // not translated
                }));
            }
        if (options.Count == 0) Log.Message("[Maker's Mark] No weapon or apparel here, or the colony knows no lost tradition."); // not translated
        else Find.WindowStack.Add(new Dialog_DebugOptionListLister(options));
    }

    /// <summary>
    /// Puts a known lost tradition on the item in a free slot, as a reforge would but without a master, bench or cost. It is
    /// refused where a reforge would be: an unknown tradition, the wrong category, an item that takes no tags (unique and persona
    /// weapons), a tag it already carries, or no free slot.
    /// </summary>
    public static AcceptanceReport Tag(Thing item, Tradition tradition)
    {
        if (tradition == null || !tradition.IsLost) return "not a lost tradition"; // not translated
        var report = Reforging.Check(item, tradition, -1);
        if (!report.Accepted) return report;
        return CompMakerTags.Of(item).Add(tradition) ? AcceptanceReport.WasAccepted : "the tag did not go on"; // not translated
    }
}
