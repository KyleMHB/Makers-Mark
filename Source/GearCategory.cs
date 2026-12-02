using Verse;

namespace MakersMark;

/// <summary>The kinds of gear a faction can specialise in. <see cref="None"/> is anything that takes no tradition.</summary>
public enum GearCategory
{
    None,
    // Weapons.
    Blade, Blunt, Bow, Pistol, Rifle, Shotgun, Heavy,
    // Apparel.
    Armour, Clothing, Headgear, Utility,
}

public static class GearCategories
{
    /// <summary>Every real category, in display order.</summary>
    public static readonly GearCategory[] All =
    {
        GearCategory.Blade, GearCategory.Blunt, GearCategory.Bow, GearCategory.Pistol, GearCategory.Rifle, GearCategory.Shotgun,
        GearCategory.Heavy, GearCategory.Armour, GearCategory.Clothing, GearCategory.Headgear, GearCategory.Utility,
    };

    public static bool IsWeapon(this GearCategory category) => category >= GearCategory.Blade && category <= GearCategory.Heavy;

    public static bool IsApparel(this GearCategory category) => category >= GearCategory.Armour;

    /// <summary>The translated name, such as "Blade".</summary>
    public static string Label(this GearCategory category) => ("MakersMark_Category_" + category).Translate();
}
