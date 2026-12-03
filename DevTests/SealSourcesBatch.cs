using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorldDevTests;
using Verse;

namespace MakersMark.DevTests;

// Ticket 09: seals also come from quest rewards, goodwill gifts of friendly and allied specialists, hostile masters and raid
// leaders, and attacked settlements; a permanently hostile specialist is reached through the carried and dropped ones.
public sealed class SealSourcesBatch : Batch
{
    private const string P = "makersmark.sealsources.";
    private const string Canary = P + "canary", Reward = P + "quest-reward-can-include-seals", Gift = P + "friendly-and-allied-gifts-can-include-seals",
        Carry = P + "hostile-master-and-leader-carry-seals", Settlement = P + "attacked-settlement-holds-seals", Hostile = P + "permanently-hostile-faction-seals-obtainable";

    public override string Id => "makersmark-sealsources";
    public override int SegmentCount => 1;
    public override int MapSize => 60;

    public override IReadOnlyList<PlannedCase> Plan => new[]
    {
        new PlannedCase(Canary, Levels.Mechanical, "the four hooks are patched in and the rates are in XML, rare by default"),
        new PlannedCase(Reward, Levels.Mechanical, "a quest reward from a specialist faction holds its seals at the set chance, never for another giver, a disallowed quest or chance 0"),
        new PlannedCase(Gift, Levels.Mechanical, "a friendly or allied specialist's gifts hold its seals at the set chance, allies more often; a hostile faction's and a plain faction's do not"),
        new PlannedCase(Carry, Levels.Mechanical, "a hostile specialist's raid has its master and its strongest raider carrying its seal, which drops when they die; a friendly raid carries none"),
        new PlannedCase(Settlement, Levels.Mechanical, "an attacked specialist settlement gets seals of its faction inside its rect at the set chance, none at chance 0"),
        new PlannedCase(Hostile, Levels.Mechanical, "a permanently hostile specialist cannot trade, yet its carried and dropped seals exist"),
    };

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        yield return Wait.Ticks(2);
        var world = MakersMarkWorld.Current;
        var map = ctx.Map;
        var props = SealSources.Props;
        var sealDef = MakersMarkSealDefOf.MakersMark_Seal;
        var saved = props == null ? null : new CompProperties_Seal
        {
            questRewardChance = props.questRewardChance, giftChanceAlly = props.giftChanceAlly, giftChanceFriendly = props.giftChanceFriendly,
            hostileMasterCarryChance = props.hostileMasterCarryChance, hostileLeaderCarryChance = props.hostileLeaderCarryChance,
            settlementDropChance = props.settlementDropChance,
        };
        float groupChance = MasterRoster.GroupChance;
        try
        {
            var all = Find.FactionManager.AllFactionsListForReading.Where(f => !f.IsPlayer && !f.Hidden).ToList();
            var specialists = all.Where(f => world?.SpecialtyOf(f) != null && world.MastersOf(f).Any(m => m.pawn != null)).ToList();
            var plain = all.FirstOrDefault(f => world?.SpecialtyOf(f) == null);
            var friendly = specialists.FirstOrDefault(f => !f.def.permanentEnemy);
            var hostile = specialists.FirstOrDefault(f => f.def.permanentEnemy) ?? specialists.FirstOrDefault(f => f != friendly);

            {
                var c = ctx.Begin(Canary);
                c.Step(props != null && sealDef != null, "the seal def and its source rates are loaded");
                if (props == null) yield break;
                c.Observe("rates", $"quest {props.questRewardChance}, gift ally {props.giftChanceAlly} / friendly {props.giftChanceFriendly}, master {props.hostileMasterCarryChance}, leader {props.hostileLeaderCarryChance}, settlement {props.settlementDropChance}");
                foreach (var rate in new[] { props.questRewardChance, props.giftChanceAlly, props.giftChanceFriendly, props.hostileMasterCarryChance, props.hostileLeaderCarryChance, props.settlementDropChance })
                    c.Step(rate > 0f && rate <= 1f, "a rate is on and a chance: " + rate);
                c.Step(props.giftChanceAlly > props.giftChanceFriendly, "allies give more often than other friendly factions");
                c.Step(props.questRewardChance <= 0.2f && props.giftChanceFriendly <= 0.2f, "quest and plain-friendly gift routes are rare");
                foreach (var (type, name) in new[] { (typeof(Reward_Items), "InitFromValue"), (typeof(VisitorGiftForPlayerUtility), "GenerateGifts"),
                    (typeof(PawnGroupKindWorker), "GeneratePawns"), (typeof(GenStep_Settlement), "ScatterAt") })
                {
                    var method = type.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static)
                        .First(m => m.Name == name && (name != "GeneratePawns" || m.IsPublic));
                    var patches = Harmony.GetPatchInfo(method);
                    c.Step(patches != null && patches.Postfixes.Any(p => p.owner.Contains("makersmark") || p.PatchMethod.DeclaringType.Namespace == "MakersMark"), name + " carries a Maker's Mark postfix");
                }
                c.Step(friendly != null && hostile != null, "the world has a friendly and a hostile-capable specialist faction");
                if (friendly == null || hostile == null) yield break;
                c.Conclude();
            }

            {
                var c = ctx.Begin(Reward);
                var giver = friendly;
                props.questRewardChance = 1f;
                Reward_Items Make(RewardsGeneratorParams parms, out float value)
                {
                    var r = new Reward_Items();
                    r.InitFromValue(2000f, parms, out value);
                    return r;
                }
                var withGiver = new RewardsGeneratorParams { rewardValue = 2000f, giverFaction = giver };
                var reward = Make(withGiver, out var used);
                var seal = reward.items.FirstOrDefault(t => t.def == sealDef);
                c.Observe("reward", string.Join(", ", reward.items.Select(t => t.LabelCap)));
                c.Step(seal != null && FactionSeals.IsSealOf(seal, giver.loadID), "a reward from a specialist at chance 1 holds that faction's seal");
                c.Step(used >= (seal?.MarketValue ?? float.MaxValue), "and the reward's value counts it");
                reward = Make(new RewardsGeneratorParams { rewardValue = 2000f, giverFaction = giver, disallowedThingDefs = new List<ThingDef> { sealDef } }, out _);
                c.Step(!reward.items.Any(t => t.def == sealDef), "a quest that disallows seals gets none");
                reward = Make(new RewardsGeneratorParams { rewardValue = 2000f }, out _);
                c.Step(!reward.items.Any(t => t.def == sealDef), "a quest with no giver gets none");
                if (plain != null)
                {
                    reward = Make(new RewardsGeneratorParams { rewardValue = 2000f, giverFaction = plain }, out _);
                    c.Step(!reward.items.Any(t => t.def == sealDef), "a giver without a specialty gives none");
                }
                props.questRewardChance = 0f;
                reward = Make(withGiver, out _);
                c.Step(!reward.items.Any(t => t.def == sealDef), "a chance of 0 gives none");
                c.Conclude();
            }

            {
                var c = ctx.Begin(Gift);
                friendly.TryAffectGoodwillWith(Faction.OfPlayer, 200, false, false, null, null);
                c.Step(friendly.PlayerRelationKind == FactionRelationKind.Ally, "the friendly specialist is now an ally");
                props.giftChanceAlly = 1f; props.giftChanceFriendly = 0f;
                var gifts = VisitorGiftForPlayerUtility.GenerateGifts(friendly, map);
                c.Observe("ally gifts", string.Join(", ", gifts.Select(t => t.LabelCap)));
                c.Step(gifts.Any(t => FactionSeals.IsSealOf(t, friendly.loadID)), "an ally's gifts hold its seal at chance 1");
                c.Step(SealSources.GiftChance(friendly, props) == 1f, "the ally chance is the one used");
                friendly.TryAffectGoodwillWith(Faction.OfPlayer, -200, false, false, null, null);
                friendly.TryAffectGoodwillWith(Faction.OfPlayer, 30 - friendly.PlayerGoodwill, false, false, null, null);
                c.Observe("relation", friendly.PlayerRelationKind + " goodwill " + friendly.PlayerGoodwill);
                if (!friendly.HostileTo(Faction.OfPlayer) && friendly.PlayerRelationKind != FactionRelationKind.Ally)
                {
                    c.Step(SealSources.GiftChance(friendly, props) == 0f, "a friendly non-ally uses its own chance (0 here)");
                    props.giftChanceFriendly = 1f;
                    c.Step(VisitorGiftForPlayerUtility.GenerateGifts(friendly, map).Any(t => FactionSeals.IsSealOf(t, friendly.loadID)), "at chance 1 a friendly non-ally's gifts hold its seal");
                }
                else c.Note("could not settle the faction at a non-ally friendly level");
                friendly.TryAffectGoodwillWith(Faction.OfPlayer, -300, false, false, null, null);
                props.giftChanceAlly = 1f; props.giftChanceFriendly = 1f;
                c.Step(friendly.HostileTo(Faction.OfPlayer), "the faction is hostile now");
                c.Step(!VisitorGiftForPlayerUtility.GenerateGifts(friendly, map).Any(t => t.def == sealDef), "a hostile faction's gifts hold none");
                if (plain != null) c.Step(!VisitorGiftForPlayerUtility.GenerateGifts(plain, map).Any(t => t.def == sealDef), "a plain faction's gifts hold none");
                c.Conclude();
            }

            {
                var c = ctx.Begin(Carry);
                props.hostileMasterCarryChance = 1f; props.hostileLeaderCarryChance = 1f; MasterRoster.GroupChance = 1f;
                if (!hostile.HostileTo(Faction.OfPlayer)) hostile.TryAffectGoodwillWith(Faction.OfPlayer, -300, false, false, null, null);
                Pawn Strongest(List<Pawn> g) => g.Where(p => !world.IsRosterMaster(p)).OrderByDescending(p => p.kindDef.combatPower).First();
                List<Pawn> Raid(Faction f) => PawnGroupMakerUtility.GeneratePawns(new PawnGroupMakerParms
                {
                    groupKind = PawnGroupKindDefOf.Combat, faction = f, points = 1500f, tile = map.Tile,
                }).ToList();
                bool Carries(Pawn p, Faction f) => p.inventory.innerContainer.Any(t => FactionSeals.IsSealOf(t, f.loadID));

                var raid = Raid(hostile);
                var master = raid.FirstOrDefault(world.IsRosterMaster);
                c.Observe("raid", raid.Count + " pawns");
                c.Step(master != null && Carries(master, hostile), "a hostile specialist's master in the raid carries its seal");
                var leader = Strongest(raid);
                c.Step(Carries(leader, hostile), "and so does its strongest raider");
                c.Step(raid.Count(p => Carries(p, hostile)) <= raid.Count(world.IsRosterMaster) + 1, "and nobody else (the masters, and the leader)");
                // A fallen carrier drops the seal.
                var dying = master ?? leader;
                int before = Seals(map, hostile);
                GenSpawn.Spawn(dying, map.Center, map);
                dying.Kill(null);
                int dropped = Seals(map, hostile) - before;
                var corpse = dying.Corpse;
                int inCorpse = corpse?.InnerPawn?.inventory?.innerContainer.Count(t => FactionSeals.IsSealOf(t, hostile.loadID)) ?? 0;
                c.Observe("after death", dropped + " on the map, " + inCorpse + " still on the body");
                c.Step(dropped > 0 || inCorpse > 0, "the fallen carrier's seal is on the map or the body for the colony to take");
                foreach (var p in raid) if (!p.Discarded && !p.IsWorldPawn() && !p.Spawned && !p.Dead) Find.WorldPawns.PassToWorld(p);

                props.hostileMasterCarryChance = 0f; props.hostileLeaderCarryChance = 0f;
                var quiet = Raid(hostile);
                c.Step(!quiet.Any(p => Carries(p, hostile)), "chances of 0 carry none");
                props.hostileMasterCarryChance = 1f; props.hostileLeaderCarryChance = 1f;
                var friendRaid = specialists.FirstOrDefault(f => f != hostile && !f.HostileTo(Faction.OfPlayer));
                if (friendRaid != null)
                {
                    var friends = Raid(friendRaid);
                    c.Step(!friends.Any(p => Carries(p, friendRaid)), "a friendly faction's group carries none");
                }
                else c.Note("no friendly specialist other than the hostile one to compare");
                foreach (var p in quiet) if (!p.Discarded && !p.IsWorldPawn()) Find.WorldPawns.PassToWorld(p);
                c.Conclude();
            }

            {
                var c = ctx.Begin(Settlement);
                props.settlementDropChance = 1f;
                var rect = CellRect.CenteredOn(map.Center, 12);
                int before = Seals(map, hostile);
                SealSources.DropInSettlement(map, hostile, rect);
                var found = map.listerThings.ThingsOfDef(sealDef).Where(t => FactionSeals.IsSealOf(t, hostile.loadID)).ToList();
                c.Observe("dropped", string.Join(", ", found.Select(t => t.stackCount + " at " + t.Position)));
                c.Step(Seals(map, hostile) > before, "the settlement holds seals of its faction at chance 1");
                c.Step(found.All(t => rect.Contains(t.Position) || t.Position.DistanceTo(rect.CenterCell) < 20), "and they lie in or beside the settlement");
                int count = Seals(map, hostile);
                props.settlementDropChance = 0f;
                SealSources.DropInSettlement(map, hostile, rect);
                c.Step(Seals(map, hostile) == count, "a chance of 0 drops none");
                props.settlementDropChance = 1f;
                if (plain != null)
                {
                    SealSources.DropInSettlement(map, plain, rect);
                    c.Step(!map.listerThings.ThingsOfDef(sealDef).Any(t => FactionSeals.IsSealOf(t, plain.loadID)), "a faction without a specialty drops none");
                }
                SealSources.DropInSettlement(map, Faction.OfPlayer, rect);
                c.Step(!map.listerThings.ThingsOfDef(sealDef).Any(t => FactionSeals.IsSealOf(t, Faction.OfPlayer.loadID)), "the player's own settlement drops none");
                c.Conclude();
            }

            {
                var c = ctx.Begin(Hostile);
                var enemy = specialists.FirstOrDefault(f => f.def.permanentEnemy);
                if (enemy == null)
                {
                    c.NotApplicable("no permanently hostile specialist faction in this world");
                    yield break;
                }
                c.Observe("faction", enemy.Name + " (" + world.SpecialtyOf(enemy).category + ")");
                c.Step(enemy.HostileTo(Faction.OfPlayer), "it is hostile to the colony");
                c.Step(!new StockGenerator_Seal { chance = 1f }.GenerateThings(map.Tile, enemy).Any(), "so no trader of it sells a seal");
                c.Step(!enemy.def.permanentEnemy || VisitorGiftForPlayerUtility.GenerateGifts(enemy, map).All(t => t.def != sealDef), "and it leaves no gift");
                int before = Seals(map, enemy);
                props.settlementDropChance = 1f;
                SealSources.DropInSettlement(map, enemy, CellRect.CenteredOn(map.Center, 12));
                c.Step(Seals(map, enemy) > before, "yet an attacked settlement of it holds its seals");
                props.hostileMasterCarryChance = 1f; props.hostileLeaderCarryChance = 1f; MasterRoster.GroupChance = 1f;
                var raid = PawnGroupMakerUtility.GeneratePawns(new PawnGroupMakerParms
                {
                    groupKind = PawnGroupKindDefOf.Combat, faction = enemy, points = 1500f, tile = map.Tile,
                }).ToList();
                c.Step(raid.Any(p => p.inventory.innerContainer.Any(t => FactionSeals.IsSealOf(t, enemy.loadID))), "and its raiders carry its seals");
                foreach (var p in raid) if (!p.Discarded && !p.IsWorldPawn()) Find.WorldPawns.PassToWorld(p);
                c.Conclude();
            }
        }
        finally
        {
            if (saved != null)
            {
                props.questRewardChance = saved.questRewardChance; props.giftChanceAlly = saved.giftChanceAlly; props.giftChanceFriendly = saved.giftChanceFriendly;
                props.hostileMasterCarryChance = saved.hostileMasterCarryChance; props.hostileLeaderCarryChance = saved.hostileLeaderCarryChance;
                props.settlementDropChance = saved.settlementDropChance;
            }
            MasterRoster.GroupChance = groupChance;
        }
    }

    private static int Seals(Map map, Faction faction) =>
        map.listerThings.ThingsOfDef(MakersMarkSealDefOf.MakersMark_Seal).Where(t => FactionSeals.IsSealOf(t, faction.loadID)).Sum(t => t.stackCount);
}
