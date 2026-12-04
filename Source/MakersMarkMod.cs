using HarmonyLib;
using RimWorld;
using Verse;

namespace MakersMark;

/// <summary>Applies the Harmony patches at startup.</summary>
[StaticConstructorOnStartup]
public static class MakersMarkMod
{
    public const string HarmonyId = "kylemhb.makersmark";

    public static readonly Harmony Harmony = new Harmony(HarmonyId);

    static MakersMarkMod()
    {
        Harmony.PatchAll(typeof(MakersMarkMod).Assembly);
        Log.Message("[Maker's Mark] Loaded."); // not translated
    }
}

/// <summary>Adds the faction's specialty and trait to its info card, under the description.</summary>
[HarmonyPatch(typeof(Faction), nameof(Faction.GetReportText), MethodType.Getter)]
public static class Patch_Faction_GetReportText
{
    public static void Postfix(Faction __instance, ref string __result)
    {
        var line = FactionText.SpecialtyBlock(__instance);
        if (line != null) __result += "\n\n" + line;
    }
}

public static class FactionText
{
    /// <summary>
    /// The info card text for a specialist faction ("Specialty: Blade" and its trait), or for the player's colony once it has
    /// founded a speciality of its own; null for any other.
    /// </summary>
    public static string SpecialtyBlock(Faction faction)
    {
        var tradition = faction != null && faction.IsPlayer ? ColonyTraditions.Current?.Speciality : MakersMarkWorld.Current?.SpecialtyOf(faction);
        var bonus = tradition?.Bonus;
        if (bonus == null) return null;
        return "MakersMark_FactionSpecialty".Translate(tradition.category.Label()).Resolve() + "\n"
            + "MakersMark_FactionTrait".Translate(tradition.Describe()).Resolve();
    }
}
