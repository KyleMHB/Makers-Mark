using Verse;

namespace MakersMark;

/// <summary>
/// Moves a weapon or piece of apparel to another category, overriding the automatic sort. Add it to the def, or to a def from
/// another mod with a patch:
/// <code>
/// &lt;modExtensions&gt;&lt;li Class="MakersMark.GearCategoryExtension"&gt;&lt;category&gt;Rifle&lt;/category&gt;&lt;/li&gt;&lt;/modExtensions&gt;
/// </code>
/// A category of None takes the item out of every tradition.
/// </summary>
public class GearCategoryExtension : DefModExtension
{
    public GearCategory category = GearCategory.None;
}
