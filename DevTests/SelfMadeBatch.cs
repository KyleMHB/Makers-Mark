using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorldDevTests;
using Verse;

namespace MakersMark.DevTests;

// Makers and Takers' Self-made meme shortens the body of work from 12 items to 8, by the candidate's own ideoligion. Run it in
// the default set to prove nothing errors and the threshold stays 12 without the mods; the Self-made cases need the "takers" set.
public sealed class SelfMadeBatch : Batch
{
    private const string P = "makersmark.selfmade.";
    private const string Canary = P + "canary", Base = P + "a-candidate-without-self-made-needs-twelve",
        SelfMade = P + "a-self-made-candidate-needs-eight", Switch = P + "switching-candidate-updates-the-threshold",
        Colony = P + "the-colonys-ideoligion-does-not-count";

    public override string Id => "makersmark-selfmade";
    public override int SegmentCount => 1;
    public override int MapSize => 50;

    public override IReadOnlyList<PlannedCase> Plan => new[]
    {
        new PlannedCase(Canary, Levels.Mechanical, "there is a colonist to name and a category to found in"),
        new PlannedCase(Base, Levels.PlayerWorkflow, "a candidate without the Self-made meme needs twelve items and the quest shows twelve; with the mods absent this is the only threshold"),
        new PlannedCase(SelfMade, Levels.PlayerWorkflow, "a candidate whose ideoligion holds Self-made needs eight items, the quest shows eight and eight Excellent items meet the goal"),
        new PlannedCase(Switch, Levels.PlayerWorkflow, "naming a successor of the other ideoligion changes the threshold and the quest's display, and the count carries over"),
        new PlannedCase(Colony, Levels.Mechanical, "a Self-made colony ideoligion does not shorten the work for a candidate of another ideoligion"),
    };

    private static Thing Craft(ThingDef def, QualityCategory quality)
    {
        var thing = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
        thing.TryGetComp<CompQuality>()?.SetQuality(quality, ArtGenerationContext.Colony);
        return thing;
    }

    private static void Produce(Pawn worker, ThingDef def, QualityCategory quality, int count) =>
        Find.QuestManager.Notify_ThingsProduced(worker, Enumerable.Range(0, count).Select(_ => Craft(def, quality)).ToList());

    private static Ideo MakeIdeo(MemeDef selfMade, bool withSelfMade)
    {
        var forced = withSelfMade ? new List<MemeDef> { selfMade } : null;
        var disallowed = withSelfMade ? null : new List<MemeDef> { selfMade };
        var ideo = IdeoGenerator.GenerateIdeo(new IdeoGenerationParms(Faction.OfPlayer.def, false, null, disallowed, forced));
        Find.IdeoManager.Add(ideo);
        return ideo;
    }

    private static QuestPart_CraftingGoals GoalsOf(Quest quest) => quest.PartsListForReading.OfType<QuestPart_CraftingGoals>().First();

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        yield return Wait.Ticks(2);
        var offer = ColonyQuestOffer.Current;
        var categories = MasteryRules.Categories();
        var category = categories.First(k => GearClassifier.DefsIn(k).Any(d => d.HasComp(typeof(CompQuality))));
        var item = GearClassifier.DefsIn(category).First(d => d.HasComp(typeof(CompQuality)));
        var shop = Kit.Area(ctx, 9, 8);
        var plain = Kit.Worker(ctx, new IntVec3(shop.minX + 2, 0, shop.minZ + 2), WorkTypeDefOf.Smithing, SkillDefOf.Crafting);
        var maker = Kit.Worker(ctx, new IntVec3(shop.minX + 5, 0, shop.minZ + 2), WorkTypeDefOf.Smithing, SkillDefOf.Crafting);
        var meme = DefDatabase<MemeDef>.GetNamedSilentFail("GearOrigin_SelfMade");
        bool available = meme != null && ModsConfig.IdeologyActive;

        {
            var c = ctx.Begin(Canary);
            c.Observe("Ideology active", ModsConfig.IdeologyActive).Observe("Self-made meme def", meme?.defName);
            c.Step(offer != null && MasteryRules.IsEligibleCandidate(plain) && MasteryRules.IsEligibleCandidate(maker), "the offer component exists and two colonists can be named");
            c.Conclude();
        }

        if (available)
        {
            plain.ideo.SetIdeo(MakeIdeo(meme, false));
            maker.ideo.SetIdeo(MakeIdeo(meme, true));
        }

        {
            var c = ctx.Begin(Base);
            var quest = offer.StartFounding(plain, category);
            var goals = GoalsOf(quest);
            c.Step(MasteryRules.ItemsNeeded(plain) == 12 && goals.ItemsNeeded == 12, "the candidate needs 12 items, not " + MasteryRules.ItemsNeeded(plain));
            Produce(plain, item, QualityCategory.Excellent, 7);
            c.Step(goals.DescriptionPart.Contains(category.Label() + ": 7/12"), "the quest shows '" + category.Label() + ": 7/12'");
            c.Step(MasteryRules.ItemsNeeded(null) == 12, "no candidate needs 12");
            quest.End(QuestEndOutcome.Fail, sendLetter: false);
            c.Conclude();
        }

        if (!available)
        {
            ctx.Begin(SelfMade).NotApplicable("Makers and Takers or Ideology is not loaded");
            ctx.Begin(Switch).NotApplicable("Makers and Takers or Ideology is not loaded");
            ctx.Begin(Colony).NotApplicable("Makers and Takers or Ideology is not loaded");
            yield break;
        }

        {
            var c = ctx.Begin(SelfMade);
            c.Step(maker.Ideo.HasMeme(meme) && !plain.Ideo.HasMeme(meme), "the setup ideoligions differ in Self-made");
            var quest = offer.StartFounding(maker, category);
            var goals = GoalsOf(quest);
            c.Step(MasteryRules.ItemsNeeded(maker) == 8 && goals.ItemsNeeded == 8, "the Self-made candidate needs 8 items, not " + MasteryRules.ItemsNeeded(maker));
            Produce(maker, item, QualityCategory.Excellent, 7);
            c.Step(goals.DescriptionPart.Contains(category.Label() + ": 7/8") && !goals.ItemsMet, "seven items show '" + category.Label() + ": 7/8' and are not enough");
            Produce(maker, item, QualityCategory.Excellent, 1);
            c.Step(goals.ItemsMet && goals.DescriptionPart.Contains(category.Label() + ": 8/8"), "the eighth item meets the goal");
            c.Conclude(); // The quest stays running for the next case.
        }

        {
            var c = ctx.Begin(Switch);
            var quest = Find.QuestManager.QuestsListForReading.First(q => q.root == MakersMarkQuestDefOf.MakersMark_Founding && q.State == QuestState.Ongoing);
            var goals = GoalsOf(quest);
            goals.SetCandidate(plain);
            c.Step(goals.ItemsNeeded == 12 && !goals.ItemsMet, "a successor without Self-made makes the same 8 items fall short of 12");
            c.Step(goals.DescriptionPart.Contains(category.Label() + ": 8/12"), "the quest shows '" + category.Label() + ": 8/12'");
            goals.SetCandidate(maker);
            c.Step(goals.ItemsNeeded == 8 && goals.ItemsMet && goals.DescriptionPart.Contains(category.Label() + ": 8/8"), "naming the Self-made colonist again shows 8/8");
            quest.End(QuestEndOutcome.Fail, sendLetter: false);
            c.Conclude();
        }

        {
            var c = ctx.Begin(Colony);
            Faction.OfPlayer.ideos.SetPrimary(maker.Ideo);
            c.Step(Faction.OfPlayer.ideos.PrimaryIdeo.HasMeme(meme) && MasteryRules.ItemsNeeded(plain) == 12, "with a Self-made primary ideoligion, a candidate of another ideoligion still needs 12");
            c.Conclude();
        }
    }
}
