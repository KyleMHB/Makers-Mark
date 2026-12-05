using System;
using System.Collections.Generic;
using RimWorldDevTests;

namespace MakersMark.DevTests;

public sealed class ModHarness : HarnessSettings
{
    public override string DisplayName => "Maker's Mark";
    public override string ArgPrefix => "makersmark";
    public override string PackageId => "kylemhb.makersmark";
    public override Type ProductionType => typeof(MakersMarkWorld);
    public override string IdentityPrefix => "MakersMarkTest-";
    public override string EvidenceFolder => "MakersMarkTests";
    public override string ColonyName => "Maker's Mark Test Colony";
    // Every mod log line starts with this; the display name alone would also match the runner's own "[Maker's Mark tests]".
    public override string ErrorMarker => "[Maker's Mark]";
    public override bool FailOnModErrors => true;
    // The 50x50 test map is too small for two of vanilla's ancient-ruin scatterers; the game logs a warning for each. Not ours.
    public override IEnumerable<LogAllowance> AllowedWarnings => new[]
    {
        new LogAllowance("could not find cell to generate at", "Verse.GenStep_Scatterer.TryFindScatterCell"),
    };
    // Keep equal to deploy.ps1's folders and devtests.json's runtimeFolders.
    public override string[] RuntimeFolders => new[] { "About", "1.6", "1.7", "Languages", "Defs", "Patches", "Textures" };
    public override string[] RuntimeFiles => new[] { "LoadFolders.xml", "LICENSE" };

    public override IEnumerable<Batch> CreateBatches() => new Batch[] { new StartupBatch(), new SpecialtiesBatch(), new TagsBatch(), new RostersBatch(), new TraditionsBatch(), new StackingBatch(), new LicensesBatch(), new LifecycleBatch(), new ReforgingBatch(), new ColonySpecialityBatch(), new ColonyQuestBatch(), new ColonySuccessorBatch(), new ColonyChangeBatch(), new JourneymanBatch(), new SelfMadeBatch(), new JudgeVisitBatch(), new ProvingRitualBatch(), new SealSourcesBatch(), new MasterOffersBatch(), new RemovalBatch(), new LostTraditionsBatch(), new LostFragmentsBatch(), new RelicPartsBatch(), new LostChainBatch(false), new LostChainBatch(true), new LostHolderBatch(), new LostChainLengthBatch(), new LostTraditionEffectsBatch(), new StaggerPlaytestBatch(), new PerfBatch() };

    // startup first: it reads startup from the game's log, which keeps only the newest 1000 messages.
    public override IEnumerable<string> RunAll => new[] { "makersmark-startup", "makersmark-specialties", "makersmark-tags", "makersmark-rosters", "makersmark-traditions", "makersmark-stacking", "makersmark-licenses", "makersmark-lifecycle", "makersmark-reforging", "makersmark-colonyspeciality", "makersmark-colonyquest", "makersmark-colonysuccessor", "makersmark-colonychange", "makersmark-journeyman", "makersmark-selfmade", "makersmark-judgevisit", "makersmark-proving", "makersmark-sealsources", "makersmark-offers", "makersmark-removal", "makersmark-losttraditions", "makersmark-lostfragments", "makersmark-relicparts", "makersmark-lostchain", "makersmark-lostchain-core", "makersmark-lostholder", "makersmark-lostchainlength", "makersmark-losttraditioneffects", "makersmark-perf" };
}




