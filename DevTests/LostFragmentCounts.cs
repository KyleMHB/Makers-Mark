using System.Collections.Generic;
using Verse;

namespace MakersMark.DevTests;

// Sets how many fragments every lost tradition has, for cases that follow a chain of a known length whatever the world drew.
// Every lost tradition batch sets the length it needs at the start of each segment, so a batch run before it leaves no trace
// that matters. Restore puts the XML values back.
public static class LostFragmentCounts
{
    private static Dictionary<LostTraditionDef, int> fromXml;

    public static void SetAll(int count)
    {
        Capture();
        foreach (var def in DefDatabase<LostTraditionDef>.AllDefsListForReading) def.fragments = count;
    }

    public static void Restore()
    {
        if (fromXml == null) return;
        foreach (var pair in fromXml) pair.Key.fragments = pair.Value;
    }

    private static void Capture()
    {
        if (fromXml != null) return;
        fromXml = new Dictionary<LostTraditionDef, int>();
        foreach (var def in DefDatabase<LostTraditionDef>.AllDefsListForReading) fromXml[def] = def.fragments;
    }
}
