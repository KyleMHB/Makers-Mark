using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace MakersMark;

[DefOf]
public static class LostChainDefOf
{
    public static QuestScriptDef MakersMark_LostChain;
    public static LostChainDef MakersMark_LostChainSettings;
    public static SitePartDef MakersMark_LostFragmentStash;

    static LostChainDefOf() { DefOfHelper.EnsureInitializedInCtor(typeof(LostChainDefOf)); }
}

/// <summary>
/// The numbers of the lost tradition chain, in XML (1.7/Defs/LostTraditions/LostChainDefs.xml): how long after a first fragment
/// drops the next may, how often a hacked terminal gives one, and what a chain site holds besides its fragment. How often an
/// ancient danger holds one is the chance on its loot option (1.7/Patches/LostFragmentLoot.xml).
/// </summary>
public class LostChainDef : Def
{
    /// <summary>Days after a first fragment drops before another may drop, for any tradition.</summary>
    public float cooldownDays = 30f;

    /// <summary>The chance a hacked ancient complex terminal gives a first fragment, when one may drop.</summary>
    public float terminalChance = 0.5f;

    /// <summary>The chance a chain site holds relic parts too, and how many.</summary>
    public float siteRelicPartChance = 0.5f;
    public IntRange siteRelicPartCount = new IntRange(1, 2);

    /// <summary>What the holder settlement's trader asks for the last fragment, in silver.</summary>
    public float lastFragmentPrice = 1500f;

    /// <summary>How far from the colony, in world tiles, a settlement may be to hold the last fragment. Farther ones only when none is this near.</summary>
    public float holderMaxDistance = 40f;

    /// <summary>How much likelier a settlement of a hostile faction is to be the holder than one of a faction that is not.</summary>
    public float holderHostileWeight = 3f;

    public int CooldownTicks => (int)(cooldownDays * GenDate.TicksPerDay);
}

/// <summary>How far one tradition's chain has got.</summary>
public enum ChainStep
{
    /// <summary>The first fragment is in the world (in an ancient danger's loot) but the colony has not got it yet.</summary>
    Placed = 1,
    /// <summary>
    /// The colony has the first fragment: its letter was sent and its quest started. The chain is after a fragment between the
    /// first and the last (<see cref="LostChain.next"/>), each in its own ancient site.
    /// </summary>
    Found = 2,
    /// <summary>The last fragment is out in the world: held by a settlement, or moved to its ruins or a new site.</summary>
    LastRevealed = 3,
    /// <summary>The colony has every fragment.</summary>
    AllFound = 4,
}

/// <summary>One lost tradition's chain: the step it is at, the first fragment while it waits to be found, and its quest.</summary>
public class LostChain : IExposable
{
    public string traditionDefName;
    public ChainStep step = ChainStep.Placed;
    public Thing firstFragment;
    public int questId = -1;

    /// <summary>The number of the fragment the chain is after while it is <see cref="ChainStep.Found"/>: 2 up to the last but one.</summary>
    public int next = 2;

    /// <summary>The settlement holding the last fragment, while one does.</summary>
    public Settlement holder;

    /// <summary>
    /// The fragment the colony is after, while it is out in the world: one between the first and the last in its site, or the
    /// last in the holder's stock or map, its ruins or a new site. Null when there is none (the holder has not made its copy yet).
    /// </summary>
    public LostFragment waiting;

    /// <summary>Where a moved fragment lies when no settlement holds it: a site, or a settlement's ruins.</summary>
    public WorldObject place;

    public LostTraditionDef TraditionDef => traditionDefName == null ? null : DefDatabase<LostTraditionDef>.GetNamedSilentFail(traditionDefName);

    /// <summary>How many fragments the tradition has, from its def.</summary>
    public int Count => TraditionDef?.fragments ?? 3;

    /// <summary>The chain's quest, or null before it starts or once it is gone from the quest manager.</summary>
    public Quest Quest => questId < 0 ? null : Find.QuestManager?.QuestsListForReading.Find(q => q.id == questId);

    /// <summary>True when a fragment is still somewhere the game saves it: not destroyed or discarded, and on a map or in a holder.</summary>
    private static bool Kept(Thing thing) => thing == null || !thing.Destroyed && !thing.Discarded && (thing.Spawned || thing.ParentHolder != null);

    /// <summary>True when a world object is still in the world (a null one is kept as null).</summary>
    private static bool Kept(WorldObject worldObject) => worldObject == null || !worldObject.Destroyed && Find.WorldObjects.Contains(worldObject);

    public void ExposeData()
    {
        Scribe_Values.Look(ref traditionDefName, "tradition");
        Scribe_Values.Look(ref step, "step", ChainStep.Placed);
        // A fragment discarded with its map, or lying nowhere any more, and a removed world object are not saved anywhere, so their
        // references would not load. Drop them: the poll puts a fragment that went missing back in a new site, and the old copy is
        // gone from the game, so there is never a second live one.
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            if (!Kept(firstFragment)) firstFragment = null;
            if (!Kept(waiting)) waiting = null;
            if (!Kept(holder)) holder = null;
            if (!Kept(place)) place = null;
        }
        Scribe_References.Look(ref firstFragment, "firstFragment");
        Scribe_Values.Look(ref questId, "questId", -1);
        Scribe_Values.Look(ref next, "next", 2);
        Scribe_References.Look(ref holder, "holder");
        Scribe_References.Look(ref waiting, "waiting");
        Scribe_References.Look(ref place, "place");
    }
}

/// <summary>
/// Which lost traditions' chains have started and how far each has got, and when a first fragment last dropped. Saved with the
/// world.
///
/// A first fragment is drawn when an ancient danger's loot is made (at map generation, before anyone sees it) or when an
/// ancient complex terminal is hacked. From the draw the chain counts as started, so no second first fragment of that tradition
/// drops, and the cooldown runs. A fragment in an ancient danger is only "found" later, when the colony gets it (see
/// <see cref="IsWithColony"/>): then the letter is sent and the quest starts. A terminal's is found at once. An ancient danger
/// that is never opened, or a fragment that is lost with its map before the colony gets it, frees the tradition to drop again.
/// </summary>
public sealed partial class LostChains : WorldComponent
{
    /// <summary>How often, in ticks, the world looks for fragments the colony has just got.</summary>
    public const int PollInterval = 250;

    private List<LostChain> chains = new List<LostChain>();
    private int lastDropTick = -1;

    public LostChains(World world) : base(world) { }

    public static LostChains Current => Find.World?.GetComponent<LostChains>();

    /// <summary>The XML numbers. Defaults when the def is missing.</summary>
    public static LostChainDef Settings => LostChainDefOf.MakersMark_LostChainSettings ?? fallback;
    private static readonly LostChainDef fallback = new LostChainDef();

    public IReadOnlyList<LostChain> Chains => chains;

    /// <summary>The tradition's chain, or null when it has not started.</summary>
    public LostChain Of(LostTraditionDef def) => def == null ? null : chains.Find(c => c.traditionDefName == def.defName);

    /// <summary>The tick a first fragment last dropped, or -1 when none has.</summary>
    public int LastDropTick { get => lastDropTick; set => lastDropTick = value; }

    /// <summary>Forgets every chain and the cooldown. For dev tools and tests; quests already started are left alone.</summary>
    public void Clear()
    {
        chains.Clear();
        lastDropTick = -1;
    }

    private static int Now => Find.TickManager?.TicksGame ?? 0;

    /// <summary>True when a first fragment has not dropped within the cooldown.</summary>
    public bool CooldownElapsed => lastDropTick < 0 || Now - lastDropTick >= Settings.CooldownTicks;

    /// <summary>The world's lost traditions whose chains have not started.</summary>
    public List<LostTraditionDef> Unstarted() =>
        LostTraditions.Current?.Drawn.Select(t => t.Lost).Where(d => d != null && Of(d) == null).ToList() ?? new List<LostTraditionDef>();

    /// <summary>True when a first fragment may drop now: the cooldown is over and some drawn tradition has not started.</summary>
    public bool CanDropFirst => CooldownElapsed && Unstarted().Count > 0;

    /// <summary>
    /// Makes a first fragment of a random unstarted tradition and starts its chain (placed) and the cooldown. The caller puts it
    /// into the world. Null when none may drop.
    /// </summary>
    public LostFragment DropFirst()
    {
        if (!CanDropFirst) return null;
        var def = Unstarted().RandomElement();
        var fragment = LostFragments.Make(def, 1);
        chains.Add(new LostChain { traditionDefName = def.defName, step = ChainStep.Placed, firstFragment = fragment });
        lastDropTick = Now;
        return fragment;
    }

    /// <summary>
    /// A hacked ancient complex terminal's chance at a first fragment: when one may drop and the terminal's roll succeeds, the
    /// fragment goes to the hacker's pack (so it leaves the site with them) or lies by the terminal, and is found at once.
    /// </summary>
    public bool TryDropAtTerminal(Thing terminal, Pawn hacker)
    {
        if (!CanDropFirst || !Rand.Chance(Settings.terminalChance)) return false;
        var fragment = DropFirst();
        if (fragment == null) return false;
        bool packed = hacker?.inventory != null && hacker.Faction == Faction.OfPlayer && hacker.inventory.innerContainer.TryAdd(fragment);
        if (!packed && terminal?.Map != null) GenPlace.TryPlaceThing(fragment, terminal.Position, terminal.Map, ThingPlaceMode.Near);
        MarkFound(Of(fragment.TraditionDef));
        return true;
    }

    /// <summary>The chain's first fragment has reached the colony: its letter goes out and its quest starts.</summary>
    public void MarkFound(LostChain chain)
    {
        if (chain == null || chain.step != ChainStep.Placed) return;
        var fragment = chain.firstFragment;
        chain.step = ChainStep.Found;
        chain.firstFragment = null;
        var def = chain.TraditionDef;
        if (def == null) return;
        var quest = StartQuest(def);
        chain.questId = quest?.id ?? -1;
        // With only two fragments there is no site between: the first names the holder of the last straight away.
        bool site = def.fragments > 2;
        var text = site ? "MakersMark_FragmentFoundText".Translate(def.LabelCap, def.LoreLine(), def.fragments)
            : "MakersMark_FragmentFoundTextHolder".Translate(def.LabelCap, def.LoreLine(), def.fragments);
        Find.LetterStack.ReceiveLetter("MakersMark_FragmentFoundLabel".Translate(def.LabelCap), text,
            LetterDefOf.PositiveEvent, fragment != null && !fragment.Destroyed ? new LookTargets(fragment) : LookTargets.Invalid, null, quest);
        if (!site) RevealHolder(chain);
    }

    /// <summary>
    /// The chain's quest: the guarded ancient site with the second fragment, when there is a fragment between the first and the
    /// last. Null when the quest could not be made.
    /// </summary>
    private static Quest StartQuest(LostTraditionDef def)
    {
        var slate = new RimWorld.QuestGen.Slate();
        slate.Set("lostTradition", def);
        slate.Set("points", StorytellerUtility.DefaultSiteThreatPointsNow());
        try
        {
            return QuestUtility.GenerateQuestAndMakeAvailable(LostChainDefOf.MakersMark_LostChain, slate);
        }
        catch (Exception e)
        {
            Log.Warning($"[Maker's Mark] The quest for {def.defName} could not be made: {e.Message}"); // not translated
            return null;
        }
    }

    /// <summary>
    /// A fragment between the first and the last is with the colony: the second from the quest's watch, the later ones from the
    /// poll. The next one lies in a new ancient site, or after the last but one, the settlement that holds the last is revealed.
    /// Does nothing unless it is the fragment the chain is after.
    /// </summary>
    public void NoteFound(LostTraditionDef def, int number)
    {
        var chain = Of(def);
        if (chain == null || chain.step != ChainStep.Found || number != chain.next) return;
        chain.waiting = null;
        chain.place = null;
        if (number + 1 >= chain.Count)
        {
            RevealHolder(chain);
            return;
        }
        chain.next = number + 1;
        MoveToNewSite(chain, chain.next, "MakersMark_NextFragmentLabel".Translate(def.LabelCap),
            "MakersMark_NextFragmentText".Translate(def.LabelCap, number, chain.next));
    }

    /// <summary>
    /// True when the colony has the fragment: in a player pawn's pack or hands, in a player caravan, or on a player home map where
    /// it is out of the fog and not inside a sealed casket or crate.
    /// </summary>
    public static bool IsWithColony(Thing thing)
    {
        if (thing == null || thing.Destroyed) return false;
        IThingHolder holder = thing.ParentHolder;
        while (holder != null)
        {
            switch (holder)
            {
                case Pawn pawn: return pawn.Faction == Faction.OfPlayer;
                case Caravan caravan: return caravan.IsPlayerControlled;
                case Building_Casket _: return false;
                case Map map: return map.IsPlayerHome && thing.Spawned && !thing.Position.Fogged(map);
            }
            holder = holder.ParentHolder;
        }
        return false;
    }

    public override void WorldComponentTick()
    {
        base.WorldComponentTick();
        if (Find.TickManager.TicksGame % PollInterval != 0 || chains.Count == 0) return;
        Poll();
    }

    /// <summary>
    /// Looks for first fragments the colony has just got, for lost ones, and for the second fragment of a running quest; then
    /// moves each chain on when the colony has its waiting fragment, and moves a fragment whose holder or place is gone.
    /// </summary>
    public void Poll()
    {
        foreach (var chain in chains.ToList())
        {
            if (chain.step != ChainStep.Placed) continue;
            var fragment = chain.firstFragment;
            // Gone with its map, or never put into the world (a loot table rolled for a debug listing): the tradition may drop again.
            if (fragment == null || fragment.Destroyed || (!fragment.Spawned && fragment.ParentHolder == null))
                chains.Remove(chain);
            else if (IsWithColony(fragment))
                MarkFound(chain);
        }
        QuestParts.ForEachOngoing<QuestPart_LostFragmentWatch>(watch => watch.Check());
        foreach (var chain in chains.ToList()) Keep(chain);
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Collections.Look(ref chains, "makersMarkLostChains", LookMode.Deep);
        Scribe_Values.Look(ref lastDropTick, "makersMarkLostChainLastDrop", -1);
        if (Scribe.mode == LoadSaveMode.PostLoadInit) chains ??= new List<LostChain>();
    }
}

/// <summary>
/// The loot option that puts a first fragment in an ancient danger (added to MapGen_AncientTempleContents by
/// 1.7/Patches/LostFragmentLoot.xml). It makes nothing when the cooldown is running or every drawn tradition has started, so the
/// option's chance only counts when a fragment could drop. Two temples made in one map generation cannot both drop one: the first
/// starts the cooldown.
/// </summary>
public class ThingSetMaker_LostFragment : ThingSetMaker
{
    protected override bool CanGenerateSub(ThingSetMakerParams parms) =>
        LostFragmentDefOf.MakersMark_LostFragment != null && LostChains.Current?.CanDropFirst == true;

    protected override void Generate(ThingSetMakerParams parms, List<Thing> outThings)
    {
        var fragment = LostChains.Current?.DropFirst();
        if (fragment != null) outThings.Add(fragment);
    }

    protected override IEnumerable<ThingDef> AllGeneratableThingsDebugSub(ThingSetMakerParams parms)
    {
        if (LostFragmentDefOf.MakersMark_LostFragment != null) yield return LostFragmentDefOf.MakersMark_LostFragment;
    }
}

/// <summary>
/// A hacked ancient complex terminal may give a first fragment. Patched on the base class (Ideology's terminals use it
/// unchanged), and a no-op without Ideology, where there is no such terminal def.
/// </summary>
[HarmonyPatch(typeof(CompHackable), "OnHacked")]
public static class Patch_CompHackable_OnHacked_Fragment
{
    public static void Postfix(CompHackable __instance, Pawn hacker)
    {
        var terminalDef = ThingDefOf.AncientTerminal;
        if (terminalDef == null || __instance.parent?.def != terminalDef) return;
        LostChains.Current?.TryDropAtTerminal(__instance.parent, hacker);
    }
}
