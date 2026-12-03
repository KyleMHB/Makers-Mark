using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorldDevTests;
using Verse;
using Verse.AI;

namespace MakersMark.DevTests;

// Ticket 07: a specialist faction's trader can stock its license, a quest reward can include one, using it teaches the
// colony the tradition, and both routes are rare by default with their rates in XML.
public sealed class LicensesBatch : Batch
{
    private const string P = "makersmark.licenses.";
    private const string Canary = P + "canary", Stock = P + "specialist-trader-stocks-license", Reward = P + "quest-reward-can-include-license",
        Use = P + "using-a-license-teaches-the-tradition", Trade = P + "buying-does-not-destroy-the-license", Before = P + "before-save", After = P + "reload-keeps-license";

    public override string Id => "makersmark-licenses";
    public override int SegmentCount => 2;
    public override int MapSize => 50;

    public override IReadOnlyList<PlannedCase> Plan => new[]
    {
        new PlannedCase(Canary, Levels.Mechanical, "the license def, its comps and the stock generator on every trader kind are loaded, with rare default rates"),
        new PlannedCase(Stock, Levels.Mechanical, "a specialist's trader stocks its own license at the set chance, never for a non-specialist or a known tradition, and a full trader stock generation includes it"),
        new PlannedCase(Reward, Levels.Mechanical, "a quest reward from a specialist faction can include its license at the set chance, never for a known tradition"),
        new PlannedCase(Trade, Levels.Mechanical, "the license can be bought from a trader and the purchase hooks leave it alive"),
        new PlannedCase(Use, Levels.PlayerWorkflow, "a colonist told to use a license learns the tradition and the license is used up; a known tradition's license cannot be used"),
        new PlannedCase(Before, Levels.Mechanical, "a license is placed on the map and fingerprinted"),
        new PlannedCase(After, Levels.Mechanical, "after save and load the license still holds its tradition, and using it still works"),
    };

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        var world = MakersMarkWorld.Current;
        var def = MakersMarkLicenseDefOf.MakersMark_License;
        if (index == 1)
        {
            yield return Wait.Ticks(2);
            var c = ctx.Begin(After);
            var license = ctx.Map.listerThings.ThingsOfDef(def).FirstOrDefault();
            if (!Kit.Require(ctx, After, (license != null, "the license is still on the map"))) yield break;
            var comp = CompLicense.Of(license);
            c.Observe("before", ctx.Recall("license")).Observe("after", Fingerprint(comp?.tradition));
            c.Step(Fingerprint(comp?.tradition) == ctx.Recall("license"), "the license holds the same tradition");
            c.Step(comp?.tradition?.Bonus != null, "and its trait still resolves");
            c.Step(license.LabelNoCount.Contains(comp.tradition.factionName), "and its label names the faction");
            var worker = Kit.Worker(ctx, ctx.Map.Center + new IntVec3(0, 0, 3), WorkTypeDefOf.Crafting);
            var colony = ColonyTraditions.Current;
            c.Step(!colony.Knows(comp.tradition), "the colony does not know it yet");
            license.TryGetComp<CompUsable>().UsedBy(worker);
            c.Step(colony.Knows(comp.tradition), "using the reloaded license teaches the tradition");
            c.Step(license.Destroyed, "and uses it up");
            var unresolved = Log.Messages.Where(m => (m.text ?? "").Contains("Could not resolve reference")).ToList();
            int unresolvedBefore = int.Parse(ctx.Recall("unresolvedBefore") ?? "0");
            c.Step(unresolved.Count <= unresolvedBefore, "loading logged no unresolved reference");
            c.Conclude();
            yield break;
        }

        yield return Wait.Ticks(2);
        var colonyNow = ColonyTraditions.Current;
        var specialists = Find.FactionManager.AllFactionsListForReading.Where(f => !f.IsPlayer && world.SpecialtyOf(f) != null).ToList();
        var plainFaction = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => !f.IsPlayer && MakersMarkWorld.CanSpecialise(f) && world.SpecialtyOf(f) == null);
        var allGenerators = DefDatabase<TraderKindDef>.AllDefsListForReading.SelectMany(t => t.stockGenerators ?? new List<StockGenerator>()).OfType<StockGenerator_License>().ToList();

        {
            var c = ctx.Begin(Canary);
            c.Step(def != null && CompLicense.Of(ThingMaker.MakeThing(def)) != null, "the license def exists and carries its comp");
            c.Step(def?.tradeability == Tradeability.Buyable && def.stackLimit == 1, "it is buyable only, one to a stack");
            c.Step(def?.comps.OfType<CompProperties_Usable>().Any() == true && def.comps.OfType<CompProperties_UseEffect>().Any(p => p.compClass == typeof(CompUseEffect_LearnTradition))
                && def.comps.Any(p => p is CompProperties_UseEffectDestroySelf), "it is used, not consumed by the trade: use job, learn effect, destroy-self after");
            var kinds = DefDatabase<TraderKindDef>.AllDefsListForReading.Where(t => !t.stockGenerators.NullOrEmpty()).ToList();
            c.Observe("trader kinds", kinds.Count + " with stock, " + kinds.Count(t => t.stockGenerators.OfType<StockGenerator_License>().Count() == 1) + " with one license generator");
            c.Step(kinds.All(t => t.stockGenerators.OfType<StockGenerator_License>().Count() == 1), "every trader kind that has stock carries exactly one license generator");
            var traderChance = allGenerators.Select(g => g.chance).DefaultIfEmpty(1f).Max();
            var questChance = def?.GetCompProperties<CompProperties_License>()?.questRewardChance ?? 1f;
            c.Observe("trader chance", traderChance).Observe("quest chance", questChance);
            c.Step(traderChance > 0f && traderChance <= 0.1f, "the trader chance is rare (at most 10%) and on");
            c.Step(questChance > 0f && questChance <= 0.1f, "the quest reward chance is rare (at most 10%) and on");
            c.Step(colonyNow != null && colonyNow.Known.Count == 0, "a new colony knows no tradition");
            c.Observe("specialists", string.Join(", ", specialists.Select(f => f.Name)));
            c.Step(specialists.Count >= 2, "two specialist factions exist");
            if (specialists.Count < 2) yield break;
            c.Conclude();
        }

        var faction = specialists[0];
        var specialty = world.SpecialtyOf(faction);
        var generator = new StockGenerator_License { chance = 1f };
        {
            var c = ctx.Begin(Stock);
            var made = generator.GenerateThings(ctx.Map.Tile, faction).ToList();
            c.Step(made.Count == 1 && made[0].def == def, "a chance of 1 makes one license for a specialist's trader");
            c.Step(CompLicense.Of(made[0])?.tradition?.SameAs(specialty) == true && CompLicense.Of(made[0]).tradition.percent == specialty.percent, "and it holds that faction's own specialty");
            c.Step(!ReferenceEquals(CompLicense.Of(made[0]).tradition, specialty), "as a copy");
            c.Step(generator.HandlesThingDef(def) && !generator.HandlesThingDef(ThingDefOf.Silver) && generator.TradeabilityFor(def) == Tradeability.Buyable, "the generator handles only the license, as buyable");
            c.Step(new StockGenerator_License { chance = 0f }.GenerateThings(ctx.Map.Tile, faction).Count() == 0, "a chance of 0 makes none");
            c.Step(generator.GenerateThings(ctx.Map.Tile, null).Count() == 0 && generator.GenerateThings(ctx.Map.Tile, Faction.OfPlayer).Count() == 0, "a trader with no faction, or the player, offers none");
            if (plainFaction != null) c.Step(generator.GenerateThings(ctx.Map.Tile, plainFaction).Count() == 0, "a faction with no specialty offers none");
            else c.Note("every faction that can specialise did, so the non-specialist case is not exercised");

            // The real route: a full trader stock generation for one of the faction's trader kinds.
            var kind = faction.def.baseTraderKinds?.FirstOrDefault(t => !t.stockGenerators.NullOrEmpty()) ?? faction.def.caravanTraderKinds?.FirstOrDefault(t => !t.stockGenerators.NullOrEmpty());
            if (kind == null) c.Note("the faction has no trader kind with stock");
            else
            {
                var real = kind.stockGenerators.OfType<StockGenerator_License>().Single();
                var saved = real.chance;
                real.chance = 1f;
                List<Thing> stock;
                try { stock = ThingSetMakerDefOf.TraderStock.root.Generate(new ThingSetMakerParams { traderDef = kind, makingFaction = faction, tile = ctx.Map.Tile }); }
                finally { real.chance = saved; }
                c.Observe("trader kind", kind.defName).Observe("stock items", stock.Count);
                c.Step(stock.Count(t => t.def == def && CompLicense.Of(t)?.tradition?.SameAs(specialty) == true) == 1, "a full stock generation of the faction's trader includes its license");
                c.Step(kind.WillTrade(def), "and the trader kind will trade it");
                foreach (var t in stock) t.Destroy();
            }

            colonyNow.Learn(specialty);
            c.Step(generator.GenerateThings(ctx.Map.Tile, faction).Count() == 0, "a trader offers no license for a tradition the colony already knows");
            c.Conclude();
        }

        var second = specialists[1];
        var secondSpecialty = world.SpecialtyOf(second);
        {
            var c = ctx.Begin(Reward);
            var props = def.GetCompProperties<CompProperties_License>();
            var savedChance = props.questRewardChance;
            var parms = new RewardsGeneratorParams { rewardValue = 2000f, giverFaction = second };
            var reward = new Reward_Items();
            props.questRewardChance = 1f;
            try
            {
                reward.InitFromValue(2000f, parms, out var value);
                var license = reward.items.FirstOrDefault(t => t.def == def);
                c.Observe("reward", string.Join(", ", reward.items.Select(t => t.LabelCap)));
                c.Step(license != null && CompLicense.Of(license)?.tradition?.SameAs(secondSpecialty) == true, "a reward from a specialist at chance 1 includes its license");
                c.Step(value >= license?.MarketValue, "and the reward's value counts the license");

                reward = new Reward_Items();
                reward.InitFromValue(2000f, new RewardsGeneratorParams { rewardValue = 2000f, giverFaction = second, disallowedThingDefs = new List<ThingDef> { def } }, out _);
                c.Step(!reward.items.Any(t => t.def == def), "a quest that disallows the license gets none");

                reward = new Reward_Items();
                reward.InitFromValue(2000f, new RewardsGeneratorParams { rewardValue = 2000f }, out _);
                c.Step(!reward.items.Any(t => t.def == def), "a quest with no giver faction gets none");

                colonyNow.Learn(secondSpecialty);
                reward = new Reward_Items();
                reward.InitFromValue(2000f, parms, out _);
                c.Step(!reward.items.Any(t => t.def == def), "a reward for a tradition the colony already knows gets none");

                props.questRewardChance = 0f;
                reward = new Reward_Items();
                reward.InitFromValue(2000f, parms, out _);
                c.Step(!reward.items.Any(t => t.def == def), "a chance of 0 gives none");
            }
            finally { props.questRewardChance = savedChance; }
            c.Conclude();
        }

        // The colony forgets nothing in play; tests reset it so the use cases start clean.
        ForgetAll(colonyNow);
        var licenseA = CompLicense.Make(specialty);
        {
            var c = ctx.Begin(Trade);
            var negotiator = Kit.Worker(ctx, ctx.Map.Center + new IntVec3(3, 0, 3), WorkTypeDefOf.Crafting);
            GenSpawn.Spawn(licenseA, ctx.Map.Center + new IntVec3(3, 0, 5), ctx.Map);
            // Buying calls PreTraded and then moves the thing to the buyer; destroying it in PreTraded breaks the trade.
            licenseA.PreTraded(TradeAction.PlayerBuys, negotiator, null);
            c.Step(!licenseA.Destroyed, "the buy hooks leave the license alive");
            c.Step(licenseA.stackCount == 1 && licenseA.MarketValue > 0f, "it has one in its stack and a price");
            c.Step(def.tradeability.TraderCanSell() && !def.tradeability.PlayerCanSell(), "traders can sell it and the player cannot sell it back");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Use);
            var worker = Kit.Worker(ctx, ctx.Map.Center + new IntVec3(0, 0, 3), WorkTypeDefOf.Crafting);
            var usable = licenseA.TryGetComp<CompUsable>();
            c.Step(!colonyNow.Knows(specialty), "the colony does not know the tradition before using the license");
            c.Step(usable.CanBeUsedBy(worker, true).Accepted, "a colonist can use the license");
            usable.TryStartUseJob(worker, LocalTargetInfo.Invalid, true);
            c.Observe("job", worker.CurJob?.def?.defName);
            for (int t = 0; t < 12 && !licenseA.Destroyed; t++) yield return Wait.Ticks(100);
            c.Step(colonyNow.Knows(specialty), "after the colonist has used it the colony knows the tradition");
            c.Step(colonyNow.Known.Count == 1 && colonyNow.Known[0].percent == specialty.percent, "and only that tradition, at the license's size");
            c.Step(licenseA.Destroyed, "and the license is used up");

            var spare = CompLicense.Make(specialty);
            GenSpawn.Spawn(spare, ctx.Map.Center + new IntVec3(1, 0, 5), ctx.Map);
            c.Step(!spare.TryGetComp<CompUsable>().CanBeUsedBy(worker, true).Accepted, "a license for a tradition already known cannot be used");
            spare.Destroy();
            c.Conclude();
        }

        {
            var c = ctx.Begin(Before);
            ForgetAll(colonyNow);
            var keep = CompLicense.Make(secondSpecialty);
            GenSpawn.Spawn(keep, ctx.Map.Center + new IntVec3(-3, 0, 3), ctx.Map);
            var fingerprint = Fingerprint(CompLicense.Of(keep).tradition);
            c.Observe("license", fingerprint);
            c.Step(keep.Spawned, "the license is on the map");
            c.Conclude();
            ctx.Remember("license", fingerprint);
            // Earlier batches in the same session may have logged unresolved references of their own; only new ones count.
            ctx.Remember("unresolvedBefore", Log.Messages.Count(m => (m.text ?? "").Contains("Could not resolve reference")).ToString());
        }
        yield return Wait.Reload();
    }

    // Known is read-only to the mod; the test clears it by reflection on the private list, and restores nothing (a new colony per batch).
    private static void ForgetAll(ColonyTraditions colony)
    {
        var field = typeof(ColonyTraditions).GetField("known", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        ((List<Tradition>)field.GetValue(colony)).Clear();
    }

    private static string Fingerprint(Tradition t) => t == null ? "none" : t.factionLoadId + "/" + t.factionName + "/" + t.category + "/" + t.bonusDefName + "/" + t.percent + "/" + t.techLevel;
}
