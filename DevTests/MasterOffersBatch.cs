using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorldDevTests;
using Verse;
using Verse.AI.Group;

namespace MakersMark.DevTests;

// A wandering master joiner quest and a caravan that offers a master for hire. Either way the master joins, teaches
// their tradition at once and leaves their faction's roster for the lifecycle rules.
public sealed class MasterOffersBatch : Batch
{
    private const string P = "makersmark.offers.";
    private const string Canary = P + "canary", Quest = P + "joiner-quest-brings-a-roster-master", Caravan = P + "caravan-offers-a-master-for-hire",
        Settlement = P + "settlement-stock-never-offers-a-master", Off = P + "chance-zero-offers-none";

    public override string Id => "makersmark-offers";
    public override int SegmentCount => 1;
    public override int MapSize => 60;

    public override IReadOnlyList<PlannedCase> Plan => new[]
    {
        new PlannedCase(Canary, Levels.Mechanical, "the incident, quest script and caravan stock generator are loaded with rare default rates, and a specialist faction has a free master"),
        new PlannedCase(Quest, Levels.Mechanical, "the incident fires, the letter offers a free master; refusing changes nothing; accepting makes them a colonist who taught their tradition and left the roster as Joined"),
        new PlannedCase(Caravan, Levels.Mechanical, "a trade caravan at a set chance brings a free master as a tradeable chattel; buying makes them a colonist who taught their tradition and left the roster as Joined"),
        new PlannedCase(Settlement, Levels.Mechanical, "a settlement trader kind's stock never includes a master"),
        new PlannedCase(Off, Levels.Mechanical, "with the caravan chance at zero no master is offered"),
    };

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        yield return Wait.Ticks(2);
        var world = MakersMarkWorld.Current;
        var colony = ColonyTraditions.Current;
        var incident = DefDatabase<IncidentDef>.GetNamedSilentFail("MakersMark_WanderingMaster");
        var generators = DefDatabase<TraderKindDef>.AllDefsListForReading.SelectMany(t => t.stockGenerators ?? new List<StockGenerator>())
            .OfType<StockGenerator_MasterForHire>().ToList();
        var left = new List<RosterLeaveReason>();
        System.Action<RosterMaster, RosterLeaveReason> listen = (m, r) => left.Add(r);
        var chances = generators.ToDictionary(g => g, g => g.chance);
        MakersMarkWorld.MasterLeftRoster += listen;
        try
        {
            {
                var c = ctx.Begin(Canary);
                var wanderer = DefDatabase<IncidentDef>.GetNamed("WandererJoin");
                c.Step(world != null && colony != null, "the world and colony components exist");
                c.Step(incident != null && incident.questScriptDef != null && incident.questScriptDef.defName == "MakersMark_WanderingMasterJoins", "the incident and its quest script are loaded");
                c.Step(incident != null && incident.baseChance > 0f && incident.baseChance <= wanderer.baseChance / 5f, "the joiner is much rarer than a vanilla wanderer");
                c.Observe("incident chance", incident?.baseChance).Observe("wanderer chance", wanderer.baseChance);
                c.Step(generators.Count > 0, "the caravan stock generator is on the trader kinds");
                c.Step(generators.All(g => g.chance > 0f && g.chance <= 0.06f), "its default chance is rare");
                c.Observe("generators", generators.Count).Observe("caravan chance", generators.FirstOrDefault()?.chance);
                c.Step(DefDatabase<TraderKindDef>.AllDefsListForReading.Where(t => !t.stockGenerators.NullOrEmpty())
                    .All(t => t.stockGenerators.Any(g => g is StockGenerator_MasterForHire)), "every trader kind with stock has one");
                c.Step(FreeMasters.All().Any(), "a specialist faction has a free master");
                if (incident == null || !FreeMasters.All().Any()) yield break;
                c.Conclude();
            }

            {
                var c = ctx.Begin(Quest);
                Kit.Worker(ctx, ctx.Map.Center, WorkTypeDefOf.Crafting, SkillDefOf.Crafting);
                var map = ctx.Map;
                var parms = StorytellerUtility.DefaultParmsNow(incident.category, map);
                c.Step(incident.Worker.CanFireNow(parms), "the incident can fire while a free master exists");

                // Refuse first: nothing changes for the master.
                var before = FreeMasters.All().ToList();
                c.Step(incident.Worker.TryExecute(parms), "the incident fired and generated a quest");
                var letter = Find.LetterStack.LettersListForReading.OfType<ChoiceLetter_AcceptJoiner>().LastOrDefault();
                c.Step(letter != null, "a joiner letter was sent");
                c.Observe("letter", letter?.Label.ToString());
                var offered = world.All.SelectMany(d => d.Masters).Select(m => m.pawn).FirstOrDefault(p => Find.WorldPawns.GetSituation(p) == WorldPawnSituation.ReservedByQuest);
                c.Step(offered != null && before.Contains(offered), "the quest offers a free roster master");
                if (offered == null || letter == null) yield break;
                var originalFaction = offered.Faction;
                var tradition = world.RosterEntryOf(offered).tradition;
                c.Observe("master", offered.Name.ToStringFull + " of " + originalFaction.Name).Observe("tradition", tradition.category + " " + tradition.Describe());
                c.Step(letter.Text.ToString().Contains(originalFaction.Name), "the letter names the master's faction");

                Find.SignalManager.SendSignal(new Signal(letter.signalReject));
                c.Step(offered.Faction == originalFaction && world.IsRosterMaster(offered) && !colony.Knows(tradition) && left.Count == 0,
                    "refusing leaves the master on their roster, the tradition unknown and nothing announced");

                // Accept a second offer.
                Find.LetterStack.RemoveLetter(letter);
                var parms2 = StorytellerUtility.DefaultParmsNow(incident.category, map);
                c.Step(incident.Worker.TryExecute(parms2), "a second joiner was offered");
                var letter2 = Find.LetterStack.LettersListForReading.OfType<ChoiceLetter_AcceptJoiner>().LastOrDefault();
                var joiner = world.All.SelectMany(d => d.Masters).Select(m => m.pawn).FirstOrDefault(p => Find.WorldPawns.GetSituation(p) == WorldPawnSituation.ReservedByQuest);
                if (letter2 == null || joiner == null) { c.Step(false, "the second offer has a letter and a master"); yield break; }
                var data = world.Get(joiner.Faction);
                var t2 = world.RosterEntryOf(joiner).tradition;
                int vacancies = data.Vacancies.Count;
                c.Step(!colony.Knows(t2), "their tradition is not known before they join");
                Find.SignalManager.SendSignal(new Signal(letter2.signalAccept));
                c.Observe("after accept", "faction " + joiner.Faction?.Name + " roster " + world.IsRosterMaster(joiner) + " left " + string.Join(",", left));
                c.Step(joiner.Faction == Faction.OfPlayer, "the master is now a colonist");
                c.Step(colony.Knows(t2), "and their tradition is known at once");
                c.Step(!world.IsRosterMaster(joiner) && left.SequenceEqual(new[] { RosterLeaveReason.Joined }), "and they left the roster once, as Joined, at once");
                c.Step(data.Vacancies.Count == vacancies + 1, "leaving started the replacement cooldown");
                c.Conclude();
            }

            {
                var c = ctx.Begin(Caravan);
                left.Clear();
                var faction = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => f.def.caravanTraderKinds.Count > 0 && !f.def.permanentEnemy && FreeMasters.Of(f).Any());
                if (!Kit.Require(ctx, Caravan, (faction != null, "a faction that sends caravans has a free master"))) yield break;
                // The joiner case may have taught this faction's tradition: on some seeds it is the only faction that sends caravans.
                ForgetAll(colony);
                if (faction.HostileTo(Faction.OfPlayer)) faction.TryAffectGoodwillWith(Faction.OfPlayer, 100 - faction.PlayerGoodwill, false, false);
                foreach (var g in generators) g.chance = 1f;
                var negotiator = Kit.Worker(ctx, ctx.Map.Center + new IntVec3(3, 0, 0), WorkTypeDefOf.Crafting, SkillDefOf.Crafting);
                var kind = faction.def.caravanTraderKinds.First();
                var parms = StorytellerUtility.DefaultParmsNow(IncidentDefOf.TraderCaravanArrival.category, ctx.Map);
                parms.faction = faction;
                parms.traderKind = kind;
                c.Observe("faction", faction.Name).Observe("trader kind", kind.defName);
                c.Step(IncidentDefOf.TraderCaravanArrival.Worker.TryExecute(parms), "a trade caravan of the faction arrived");
                var members = ctx.Map.mapPawns.AllPawnsSpawned.Where(p => p.Faction == faction).ToList();
                var trader = members.FirstOrDefault(p => p.trader != null && p.trader.traderKind != null);
                var master = members.FirstOrDefault(p => world.IsRosterMaster(p));
                c.Observe("caravan", string.Join(", ", members.Select(p => p.LabelShort)));
                c.Step(trader != null, "the caravan has a trader");
                c.Step(master != null, "and brings one of the faction's roster masters");
                if (trader == null || master == null) yield break;
                var tradition = world.RosterEntryOf(master).tradition;
                c.Step(MasterOffers.IsForHire(master) && master.GetTraderCaravanRole() == TraderCaravanRole.Chattel, "the master is offered for hire as the caravan's chattel");
                c.Step(trader.trader.Goods.Contains(master), "and is among the trader's goods");
                TradeSession.SetupWith(trader, negotiator, false);
                try
                {
                    var tradeable = TradeSession.deal.AllTradeables.FirstOrDefault(t => t.HasAnyThing && t.AnyThing == master);
                    c.Step(tradeable != null && tradeable.TraderWillTrade, "the trade window lists them as something the trader will deal in");
                    if (tradeable != null) c.Observe("price to buy", tradeable.GetPriceFor(TradeAction.PlayerBuys));
                }
                finally { TradeSession.Close(); }

                c.Step(!colony.Knows(tradition), "their tradition is not known before they are hired");
                trader.trader.GiveSoldThingToPlayer(master, 1, negotiator);
                c.Observe("after buying", "faction " + master.Faction?.Name + " roster " + world.IsRosterMaster(master) + " left " + string.Join(",", left));
                c.Step(master.Faction == Faction.OfPlayer && !master.IsPrisoner, "the hired master is a free colonist");
                c.Step(colony.Knows(tradition), "and their tradition is known at once");
                c.Step(!world.IsRosterMaster(master) && left.SequenceEqual(new[] { RosterLeaveReason.Joined }), "and they left the roster once, as Joined");
                c.Step(master.needs?.mood?.thoughts?.memories?.GetFirstMemoryOfDef(ThoughtDefOf.FreedFromSlavery) == null, "hiring did not give them a freed-from-slavery mood");
                c.Conclude();
            }

            {
                var c = ctx.Begin(Settlement);
                var faction = Find.FactionManager.AllFactionsListForReading.First(f => FreeMasters.Of(f).Any() && f.def.baseTraderKinds.Count > 0);
                var kind = faction.def.baseTraderKinds.FirstOrDefault(k => k.stockGenerators != null && k.stockGenerators.Any(g => g is StockGenerator_MasterForHire)
                    && !faction.def.caravanTraderKinds.Contains(k));
                foreach (var g in generators) g.chance = 1f;
                if (kind == null) { c.NotApplicable("every settlement trader kind of the faction is also a caravan kind"); }
                else
                {
                    var gen = kind.stockGenerators.OfType<StockGenerator_MasterForHire>().First();
                    var stock = gen.GenerateThings(ctx.Map.Tile, faction).ToList();
                    c.Observe("kind", kind.defName).Observe("stock", stock.Count);
                    c.Step(stock.Count == 0, "a settlement-only trader kind offers no master even at chance 1");
                    c.Conclude();
                }
            }

            {
                var c = ctx.Begin(Off);
                var faction = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => f.def.caravanTraderKinds.Count > 0 && FreeMasters.Of(f).Any());
                if (!Kit.Require(ctx, Off, (faction != null, "a faction that sends caravans still has a free master"))) yield break;
                var gen = faction.def.caravanTraderKinds.SelectMany(k => k.stockGenerators ?? new List<StockGenerator>()).OfType<StockGenerator_MasterForHire>().First();
                gen.chance = 0f;
                int offered = Enumerable.Range(0, 40).Sum(_ => gen.GenerateThings(ctx.Map.Tile, faction).Count());
                c.Observe("offered in 40 tries", offered);
                c.Step(offered == 0, "at chance 0 no master is ever offered");
                c.Conclude();
            }
        }
        finally
        {
            MakersMarkWorld.MasterLeftRoster -= listen;
            foreach (var kv in chances) kv.Key.chance = kv.Value;
        }
    }

    // Known is read-only to the mod; the test clears it by reflection on the private list, and restores nothing (a new colony per batch).
    private static void ForgetAll(ColonyTraditions colony)
    {
        var field = typeof(ColonyTraditions).GetField("known", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        ((List<Tradition>)field.GetValue(colony)).Clear();
    }
}
