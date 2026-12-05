using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorldDevTests;
using Verse;

namespace MakersMark.DevTests;

// The first fragment of a lost tradition and the ancient site with the second. Ancient dangers (their loot) and, with Ideology,
// hacked ancient complex terminals give a first fragment for a tradition whose chain has not started, never within the cooldown.
// Getting it sends a letter and starts the quest, whose site holds the second fragment. Two variants share the cases: one with
// the DLCs (the terminal path) and one with Core only (nothing errors, ancient dangers still drop).
public sealed class LostChainBatch : Batch
{
    private const string P = "makersmark.lostchain.";
    private const string Canary = P + "canary", Temple = P + "ancient-danger-loot-can-drop-a-first-fragment",
        Gate = P + "no-drop-for-a-started-chain-or-within-the-cooldown", Sealed = P + "a-fragment-is-found-when-the-colony-has-it",
        Found = P + "finding-it-sends-the-letter-and-starts-the-quest-with-the-site", Second = P + "the-second-fragment-is-in-the-site-and-its-pickup-signals",
        SiteMap = P + "the-sites-map-holds-the-second-fragment", Terminal = P + "a-hacked-ancient-terminal-can-drop-one", NoIdeology = P + "without-ideology-the-terminal-hook-is-inert",
        Reload = P + "reload-keeps-the-chain-and-the-cooldown";

    private readonly bool coreOnly;

    public LostChainBatch(bool coreOnly) { this.coreOnly = coreOnly; }

    public override string Id => coreOnly ? "makersmark-lostchain-core" : "makersmark-lostchain";
    public override int SegmentCount => 2;
    public override int MapSize => 50;

    public override IReadOnlyList<PlannedCase> Plan
    {
        get
        {
            var plan = new List<PlannedCase>
            {
                new PlannedCase(Canary, Levels.Mechanical, "the chain's numbers, quest, site part and ancient danger loot option are loaded, with the terminal def present only with Ideology"),
                new PlannedCase(Temple, Levels.Mechanical, "the loot option makes a first fragment of a drawn tradition and the chain counts as placed"),
                new PlannedCase(Gate, Levels.Mechanical, "while the cooldown runs, or every drawn tradition's chain has started, the option makes nothing; after it, only an unstarted tradition's"),
                new PlannedCase(Sealed, Levels.Mechanical, "a fragment in a sealed casket, another faction's pack or no hands is not the colony's; in a colonist's pack or in the open on the home map it is"),
                new PlannedCase(Found, Levels.PlayerWorkflow, "the colony getting a placed first fragment sends the letter naming the tradition, starts its quest and reveals a site on the world map"),
                new PlannedCase(SiteMap, Levels.PlayerWorkflow, "the site's own map, once generated, has the second fragment lying on it, not yet the colony's"),
                new PlannedCase(Second, Levels.PlayerWorkflow, "the site holds the second fragment of the same tradition, and a colonist taking it signals the quest and moves the chain on"),
            };
            if (coreOnly) plan.Add(new PlannedCase(NoIdeology, Levels.Mechanical, "with no Ideology there is no terminal def, the hook is applied and a hack drops nothing and logs nothing"));
            else plan.Add(new PlannedCase(Terminal, Levels.PlayerWorkflow, "hacking an ancient complex terminal gives its hacker a first fragment, finds it at once and starts the quest; a second hack within the cooldown gives none"));
            plan.Add(new PlannedCase(Reload, Levels.Mechanical, "after save and load the chain's step, its quest, a placed fragment in its casket and the cooldown are as before"));
            return plan;
        }
    }

    private static ThingSetMaker_Sum.Option TempleOption()
    {
        var temple = DefDatabase<ThingSetMakerDef>.GetNamedSilentFail("MapGen_AncientTempleContents");
        return (temple?.root as ThingSetMaker_Sum)?.options.FirstOrDefault(o => o.thingSetMaker is ThingSetMaker_LostFragment);
    }

    private static LostFragment Drop(ThingSetMaker_Sum.Option option) => option.thingSetMaker.Generate().OfType<LostFragment>().SingleOrDefault();

    private static Site LostSite(LostTraditionDef def) =>
        Find.WorldObjects.Sites.FirstOrDefault(s => s.parts.Any(p => p.def.defName == "MakersMark_LostFragmentStash" && p.things != null
            && p.things.OfType<LostFragment>().Any(f => f.TraditionDefName == def.defName)));

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        yield return Wait.Ticks(2);
        // These cases follow a three-fragment chain, whatever the XML gives each tradition; chain lengths have their own batch.
        LostFragmentCounts.SetAll(3);
        var map = ctx.Map;
        var lost = LostTraditions.Current;
        var chains = LostChains.Current;

        if (index == 1)
        {
            var c = ctx.Begin(Reload);
            if (!Kit.Require(ctx, Reload, (chains != null && lost != null, "the components are on the loaded world"))) yield break;
            var found = DefDatabase<LostTraditionDef>.GetNamed(ctx.Recall("found"));
            var placed = DefDatabase<LostTraditionDef>.GetNamed(ctx.Recall("placed"));
            var foundChain = chains.Of(found);
            c.Step(foundChain != null && foundChain.step >= ChainStep.Found, "the found chain is still found");
            var savedQuest = foundChain?.Quest;
            c.Step(savedQuest != null && savedQuest.State == QuestState.Ongoing && savedQuest.root == LostChainDefOf.MakersMark_LostChain, "its quest is still ongoing");
            c.Step(Find.WorldObjects.Sites.Any(site => site.parts.Any(p => p.def.defName == "MakersMark_LostFragmentStash")), "its site is still on the world map");
            var placedChain = chains.Of(placed);
            c.Step(placedChain != null && placedChain.step == ChainStep.Placed && placedChain.firstFragment is LostFragment f && f.Number == 1, "the other chain is still placed, with its fragment");
            c.Observe("cooldown", chains.LastDropTick + " saved as " + ctx.Recall("lastDrop"));
            c.Step(chains.LastDropTick.ToString() == ctx.Recall("lastDrop") && !chains.CooldownElapsed, "the cooldown is still running from the same tick");
            chains.Poll();
            c.Step(chains.Of(placed)?.step == ChainStep.Placed, "the sealed fragment is not found by a poll after the load");
            chains.Clear();
            c.Conclude();
            yield break;
        }

        var option = TempleOption();
        var settings = LostChains.Settings;
        var area = Kit.Area(ctx, 14, 9);
        var near = area.CenterCell;
        {
            var c = ctx.Begin(Canary);
            c.Step(LostChainDefOf.MakersMark_LostChainSettings != null && settings.cooldownDays > 0f && settings.terminalChance > 0f && settings.terminalChance <= 1f, "the chain's numbers are in XML");
            c.Observe("cooldownDays", settings.cooldownDays);
            c.Step(LostChainDefOf.MakersMark_LostChain != null && DefDatabase<SitePartDef>.GetNamedSilentFail("MakersMark_LostFragmentStash") != null, "the quest and the site part are loaded");
            c.Step(option != null && option.chance > 0f && option.chance < 1f, "the ancient danger loot has a first fragment option with an XML chance between 0 and 1");
            c.Step((ThingDefOf.AncientTerminal != null) == ModsConfig.IdeologyActive, "the ancient terminal def exists exactly when Ideology is active");
            c.Step(lost != null && lost.Drawn.Count >= 2 && chains != null, "the world drew at least two lost traditions");
            c.Step(!near.Fogged(map), "the test area is out of the fog");
            if (option == null || lost == null || lost.Drawn.Count < 2 || chains == null) yield break;
            c.Conclude();
        }

        chains.Clear();
        LostTraditionDef firstDef;
        {
            var c = ctx.Begin(Temple);
            var fragment = Drop(option);
            c.Step(fragment != null && fragment.Number == 1, "the option made one first fragment");
            firstDef = fragment?.TraditionDef;
            c.Step(firstDef != null && lost.Of(firstDef) != null, "of a tradition this world drew");
            c.Step(chains.Of(firstDef)?.step == ChainStep.Placed, "the chain counts as started, placed");
            c.Step(chains.LastDropTick >= 0, "the cooldown has begun");
            if (fragment == null) yield break;
            fragment.Destroy();
            c.Conclude();
        }

        {
            var c = ctx.Begin(Gate);
            chains.Clear();
            var first = Drop(option);
            c.Step(first != null && !option.thingSetMaker.CanGenerate(default), "right after one drop the option cannot make another");
            c.Step(Drop(option) == null, "and makes nothing");
            chains.LastDropTick = -1;
            var second = Drop(option);
            c.Step(second != null && second.TraditionDefName != first.TraditionDefName, "after the cooldown it drops another tradition's, not the started one's");
            // Every drawn tradition started, the cooldown over: nothing drops.
            var stand = new List<LostFragment>();
            foreach (var d in chains.Unstarted()) { var f = LostFragments.Make(d, 1); stand.Add(f); AddChain(chains, new LostChain { traditionDefName = d.defName, step = ChainStep.Placed, firstFragment = f }); }
            chains.LastDropTick = -1;
            c.Step(chains.Unstarted().Count == 0 && chains.CooldownElapsed && !option.thingSetMaker.CanGenerate(default) && Drop(option) == null, "with every drawn tradition started and no cooldown, nothing drops");
            foreach (var f in stand) f.Destroy();
            first.Destroy();
            second.Destroy();
            chains.Clear();
            c.Conclude();
        }

        var colonist = Kit.Worker(ctx, near + new IntVec3(0, 0, -3), WorkTypeDefOf.Research, SkillDefOf.Intellectual);
        colonist.workSettings.SetPriority(WorkTypeDefOf.Research, 0);
        {
            var c = ctx.Begin(Sealed);
            var fragment = LostFragments.Make(lost.Drawn[0].Lost, 1);
            c.Step(!LostChains.IsWithColony(fragment), "a fragment held by nothing is not the colony's");
            var raider = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => !f.IsPlayer && f.HostileTo(Faction.OfPlayer) && f.def.humanlikeFaction && !f.def.hidden);
            if (raider != null)
            {
                var pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(raider.RandomPawnKind(), raider, forceGenerateNewPawn: true));
                pawn.inventory.innerContainer.TryAdd(fragment);
                c.Step(!LostChains.IsWithColony(fragment), "in another faction's pack it is not");
                pawn.inventory.innerContainer.Remove(fragment);
                pawn.Destroy();
            }
            var casket = (Building_Casket)ThingMaker.MakeThing(ThingDefOf.AncientCryptosleepCasket);
            GenSpawn.Spawn(casket, near + new IntVec3(3, 0, 0), map);
            c.Step(casket.TryAcceptThing(fragment) && fragment.ParentHolder == casket, "(setup) the fragment is in the casket");
            c.Step(!LostChains.IsWithColony(fragment), "inside a sealed casket on the home map it is not");
            casket.GetDirectlyHeldThings().Remove(fragment);
            casket.Destroy();
            colonist.inventory.innerContainer.TryAdd(fragment);
            c.Step(LostChains.IsWithColony(fragment), "in a colonist's pack it is");
            colonist.inventory.innerContainer.Remove(fragment);
            GenSpawn.Spawn(fragment, near, map);
            c.Step(LostChains.IsWithColony(fragment), "lying unfogged on the home map it is");
            fragment.Destroy();
            c.Conclude();
        }

        LostTraditionDef foundDef = null;
        Quest quest = null;
        {
            var c = ctx.Begin(Found);
            chains.Clear();
            var fragment = Drop(option);
            foundDef = fragment?.TraditionDef;
            if (!Kit.Require(ctx, Found, (fragment != null, "the option made a fragment"))) yield break;
            int letters = Find.LetterStack.LettersListForReading.Count;
            chains.Poll();
            c.Step(chains.Of(foundDef) == null, "a fragment that never reached the world frees its tradition to drop again");
            chains.Clear();
            fragment.Destroy();
            fragment = Drop(option);
            foundDef = fragment.TraditionDef;
            var holding = (Building_Casket)ThingMaker.MakeThing(ThingDefOf.AncientCryptosleepCasket);
            GenSpawn.Spawn(holding, near + new IntVec3(-4, 0, 0), map);
            c.Step(holding.TryAcceptThing(fragment), "(setup) the fragment is sealed in a casket");
            chains.Poll();
            c.Step(chains.Of(foundDef)?.step == ChainStep.Placed && Find.LetterStack.LettersListForReading.Count == letters, "while it is sealed in a casket a poll changes nothing");
            holding.GetDirectlyHeldThings().Remove(fragment);
            holding.Destroy();
            GenSpawn.Spawn(fragment, near, map);
            chains.Poll();
            var chain = chains.Of(foundDef);
            c.Step(chain.step == ChainStep.Found, "once it lies in the open the chain is found");
            c.Step(Find.LetterStack.LettersListForReading.Skip(letters).Any(l => l.Label.ToString().Contains(foundDef.LabelCap)), "a letter names the lost tradition");
            quest = chain.Quest;
            c.Step(quest != null && quest.State == QuestState.Ongoing && quest.root == LostChainDefOf.MakersMark_LostChain, "its quest is ongoing");
            c.Observe("quest", quest?.name);
            c.Step(quest != null && quest.name.Contains(foundDef.LabelCap), "named for the tradition");
            var site = LostSite(foundDef);
            c.Step(site != null && site.Spawned, "a site is on the world map");
            c.Observe("site", site?.Label);
            c.Step(quest?.PartsListForReading.OfType<QuestPart_LostFragmentWatch>().Any() == true, "the quest watches for the second fragment");
            int before = Find.LetterStack.LettersListForReading.Count;
            chains.Poll();
            c.Step(Find.LetterStack.LettersListForReading.Count == before && Find.QuestManager.QuestsListForReading.Count(q => q.root == LostChainDefOf.MakersMark_LostChain) == 1, "a later poll starts no second quest or letter");
            fragment.Destroy();
            c.Conclude();
        }

        {
            var c = ctx.Begin(Second);
            var site = quest == null ? null : LostSite(foundDef);
            if (!Kit.Require(ctx, Second, (site != null, "the quest's site is on the world map"))) yield break;
            var part = site.parts.First(p => p.def.defName == "MakersMark_LostFragmentStash");
            var second = part.things.OfType<LostFragment>().First();
            c.Step(second.Number == 2 && second.TraditionDefName == foundDef.defName, "the site holds fragment 2 of the same tradition");
            c.Observe("site contents", string.Join(", ", part.things.Select(t => t.LabelCap)));
            var watch = quest.PartsListForReading.OfType<QuestPart_LostFragmentWatch>().First();
            chains.Poll();
            c.Step(!watch.Fired && chains.Of(foundDef).step == ChainStep.Found, "while the fragment is in the site the chain stays at the first step");
            // The colony takes it out of the site (the site's map is not generated here).
            part.things.Remove(second);
            colonist.inventory.innerContainer.TryAdd(second);
            chains.Poll();
            c.Step(watch.Fired, "a colonist carrying it fires the watch");
            c.Step(chains.Of(foundDef).step >= ChainStep.LastRevealed, "the chain is past its second step");
            c.Step(quest.State == QuestState.Ongoing, "the quest goes on, for the steps that follow");
            c.Conclude();
            // Back in the site for the reload case, which looks the site up by its fragment.
            colonist.inventory.innerContainer.Remove(second);
            part.things.TryAdd(second);
            ctx.Remember("found", foundDef.defName);

            // The site's own map: the stash gen step puts the second fragment on it, where the colony does not have it yet.
            var c2 = ctx.Begin(SiteMap);
            var siteMap = GetOrGenerateMapUtility.GetOrGenerateMap(site.Tile, new IntVec3(50, 1, 50), null);
            var onSite = siteMap == null ? null : LostFragments.Of(foundDef).FirstOrDefault(f => f.Number == 2 && f.MapHeld == siteMap);
            c2.Step(siteMap != null, "the site's map generated");
            c2.Step(onSite != null && onSite.Spawned, "fragment 2 lies on it");
            c2.Step(onSite != null && !LostChains.IsWithColony(onSite), "and is not the colony's until a colonist carries it off");
            if (siteMap != null)
            {
                onSite?.DeSpawn();
                onSite?.Destroy();
                Current.Game.DeinitAndRemoveMap(siteMap, false);
            }
            c2.Conclude();
        }

        if (coreOnly)
        {
            var c = ctx.Begin(NoIdeology);
            var hack = AccessTools.Method(typeof(CompHackable), "OnHacked");
            var owners = Harmony.GetPatchInfo(hack)?.Postfixes.Select(p => p.owner) ?? Enumerable.Empty<string>();
            c.Step(ThingDefOf.AncientTerminal == null, "there is no ancient terminal def");
            c.Step(owners.Contains(MakersMarkMod.HarmonyId), "the hack hook is applied all the same");
            chains.Clear();
            var comp = new CompHackable { parent = (ThingWithComps)ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.WoodLog) };
            Patch_CompHackable_OnHacked_Fragment.Postfix(comp, colonist);
            c.Step(chains.Chains.Count == 0 && chains.CanDropFirst, "a hack through the hook starts no chain, though one could drop");
            c.Conclude();
        }
        else
        {
            var c = ctx.Begin(Terminal);
            var def = ThingDefOf.AncientTerminal;
            if (!Kit.Require(ctx, Terminal, (def != null, "Ideology's ancient terminal exists"))) yield break;
            float chance = settings.terminalChance;
            chains.Clear();
            Thing terminal = null, other = null;
            try
            {
                settings.terminalChance = 1f;
                terminal = GenSpawn.Spawn(ThingMaker.MakeThing(def), near + new IntVec3(4, 0, 0), map);
                other = GenSpawn.Spawn(ThingMaker.MakeThing(def), near + new IntVec3(4, 0, 2), map);
                int quests = Find.QuestManager.QuestsListForReading.Count(q => q.root == LostChainDefOf.MakersMark_LostChain);
                terminal.TryGetComp<CompHackable>().Hack(1000000f, colonist);
                var chain = chains.Chains.SingleOrDefault();
                c.Step(chain != null && chain.step == ChainStep.Found, "hacking the terminal started a chain, found at once");
                var held = colonist.inventory.innerContainer.OfType<LostFragment>().FirstOrDefault(f => f.TraditionDefName == chain?.traditionDefName);
                c.Step(held != null && held.Number == 1, "the hacker carries a first fragment");
                c.Step(Find.QuestManager.QuestsListForReading.Count(q => q.root == LostChainDefOf.MakersMark_LostChain) == quests + 1, "the quest started");
                other.TryGetComp<CompHackable>().Hack(1000000f, colonist);
                c.Step(chains.Chains.Count == 1, "a second terminal hacked within the cooldown gave nothing");
                chains.LastDropTick = -1;
                var third = GenSpawn.Spawn(ThingMaker.MakeThing(def), near + new IntVec3(4, 0, 4), map);
                third.TryGetComp<CompHackable>().Hack(1000000f, colonist);
                c.Step(chains.Chains.Count == 2 && chains.Chains.Select(x => x.traditionDefName).Distinct().Count() == 2, "after the cooldown another terminal drops another tradition's");
                settings.terminalChance = 0f;
                chains.LastDropTick = -1;
                c.Step(chains.Unstarted().Count > 0, "(setup) a tradition is left for the zero chance to hold back");
                var fourth = GenSpawn.Spawn(ThingMaker.MakeThing(def), near + new IntVec3(6, 0, 4), map);
                int before = chains.Chains.Count;
                fourth.TryGetComp<CompHackable>().Hack(1000000f, colonist);
                c.Step(chains.Chains.Count == before, "the terminal's chance is the XML one: at 0 nothing drops");
                c.Conclude();
            }
            finally
            {
                settings.terminalChance = chance;
            }
        }

        // The reload case: one chain found (its quest and site already exist), one placed in a sealed casket, and a running cooldown.
        {
            chains.Clear();
            var foundDefName = ctx.Recall("found");
            var def = DefDatabase<LostTraditionDef>.GetNamed(foundDefName);
            chains.LastDropTick = -1;
            // A chain for the found tradition, as the quest left it, with the quest of the earlier case.
            var found = new LostChain { traditionDefName = def.defName, step = ChainStep.Found, questId = quest?.id ?? -1 };
            AddChain(chains, found);
            var other = lost.Drawn.Select(t => t.Lost).First(d => d != def);
            var sealedFragment = LostFragments.Make(other, 1);
            var casket = (Building_Casket)ThingMaker.MakeThing(ThingDefOf.AncientCryptosleepCasket);
            GenSpawn.Spawn(casket, near + new IntVec3(-4, 0, 0), map);
            if (!casket.TryAcceptThing(sealedFragment)) Kit.Require(ctx, Reload, (false, "the casket takes the fragment"));
            AddChain(chains, new LostChain { traditionDefName = other.defName, step = ChainStep.Placed, firstFragment = sealedFragment });
            chains.LastDropTick = Find.TickManager.TicksGame;
            ctx.Remember("placed", other.defName);
            ctx.Remember("lastDrop", chains.LastDropTick.ToString());
        }
        yield return Wait.Reload();
    }

    // Adds a chain the way a drop does, for the reload case's fixed setup.
    private static void AddChain(LostChains chains, LostChain chain) =>
        ((List<LostChain>)AccessTools.Field(typeof(LostChains), "chains").GetValue(chains)).Add(chain);
}
