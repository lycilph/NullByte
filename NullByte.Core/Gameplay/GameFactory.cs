using NullByte.Core.Files;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Simulation;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.Gameplay.Networking;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Gameplay.Randomness;
using NullByte.Core.Gameplay.ServerActions;
using NullByte.Core.Narrative;
using NullByte.Core.Scripting;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Domain.Progression;
using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;

namespace NullByte.Core.Gameplay;

/// <summary>Creates a game session from validated network, balance and authored activity content supplied by Infrastructure.</summary>
public sealed class GameFactory : IGameFactory
{
    private readonly IInitialNetworkProvider networkProvider;
    private readonly BalanceConfig balance;
    private readonly IRandomSource? randomSource;
    private readonly GameRuntimeOptions runtimeOptions;
    private readonly IActivityCatalogProvider activityCatalogProvider;
    private readonly IProgramCatalogProvider? programCatalogProvider;
    private readonly IProgressionCatalogProvider? progressionCatalogProvider;
    private readonly INarrativeCatalogProvider? narrativeCatalogProvider;
    private readonly ProgressionMode newGameMode;

    /// <summary>
    /// Creates a factory that loads the required authored balance and activity content once
    /// and shares the resulting immutable configuration across every game session.
    /// </summary>
    public GameFactory(
        IInitialNetworkProvider networkProvider,
        IBalanceConfigProvider balanceConfigProvider,
        IActivityCatalogProvider activityCatalogProvider)
        : this(networkProvider, balanceConfigProvider, activityCatalogProvider, runtimeOptions: null)
    {
    }

    public GameFactory(
        IInitialNetworkProvider networkProvider,
        IBalanceConfigProvider balanceConfigProvider,
        IActivityCatalogProvider activityCatalogProvider,
        GameRuntimeOptions? runtimeOptions,
        IProgramCatalogProvider? programCatalogProvider = null,
        IProgressionCatalogProvider? progressionCatalogProvider = null,
        INarrativeCatalogProvider? narrativeCatalogProvider = null,
        ProgressionMode newGameMode = ProgressionMode.Tutorial)
        : this(
            networkProvider,
            MapBalanceConfig((balanceConfigProvider ?? throw new ArgumentNullException(nameof(balanceConfigProvider))).Load()),
            activityCatalogProvider,
            runtimeOptions: runtimeOptions,
            programCatalogProvider: programCatalogProvider,
            progressionCatalogProvider: progressionCatalogProvider,
            narrativeCatalogProvider: narrativeCatalogProvider,
            newGameMode: newGameMode)
    {
    }

    /// <param name="randomSource">
    /// A source shared by every game this factory creates, for deterministic tests. When omitted,
    /// each game gets its own seeded sequence that is saved and restored with the game. A supplied
    /// source is saved only if it implements <see cref="IPersistentRandomSource"/>.
    /// </param>
    /// <param name="runtimeOptions">
    /// Runtime settings shared by every game this factory creates, including the
    /// <see cref="TimeProvider"/> that also stamps new games with their creation time.
    /// </param>
    public GameFactory(
        IInitialNetworkProvider networkProvider,
        BalanceConfig balance,
        IActivityCatalogProvider activityCatalogProvider,
        IRandomSource? randomSource = null,
        GameRuntimeOptions? runtimeOptions = null,
        IProgramCatalogProvider? programCatalogProvider = null,
        IProgressionCatalogProvider? progressionCatalogProvider = null,
        INarrativeCatalogProvider? narrativeCatalogProvider = null,
        ProgressionMode newGameMode = ProgressionMode.Tutorial)
    {
        ArgumentNullException.ThrowIfNull(networkProvider);
        ArgumentNullException.ThrowIfNull(balance);
        ArgumentNullException.ThrowIfNull(activityCatalogProvider);

        this.networkProvider = networkProvider;
        this.balance = balance;
        this.randomSource = randomSource;
        this.runtimeOptions = runtimeOptions ?? new GameRuntimeOptions();
        this.activityCatalogProvider = activityCatalogProvider;
        this.programCatalogProvider = programCatalogProvider;
        this.progressionCatalogProvider = progressionCatalogProvider;
        this.narrativeCatalogProvider = narrativeCatalogProvider;
        if (!Enum.IsDefined(newGameMode))
            throw new ArgumentOutOfRangeException(nameof(newGameMode));
        this.newGameMode = newGameMode;
    }

    public IGame CreateNewGame() => CreateNewGame(newGameMode);

    public IGame CreateNewGame(ProgressionMode mode)
    {
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode));

        var definition = networkProvider.Load();
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(definition.Servers);
        ArgumentNullException.ThrowIfNull(definition.Connections);
        if (definition.Servers.Count(server => server.IsHomeServer) != 1)
            throw new InvalidOperationException("The initial network must define exactly one home server.");

        var network = new Network();
        foreach (var serverDefinition in definition.Servers)
        {
            network.AddServer(new Server(
                new ServerId(CreateStableServerId(serverDefinition.Hostname)),
                serverDefinition.Hostname,
                serverDefinition.StartingMoney,
                serverDefinition.MaximumMoney,
                serverDefinition.MinimumSecurity,
                serverDefinition.StartingSecurity,
                serverDefinition.RamGb,
                serverDefinition.HasRootAccess,
                serverDefinition.BaseDifficulty,
                serverDefinition.RequiredHackingLevel,
                serverDefinition.GrowthParameter,
                ports: serverDefinition.Ports.Select(port => Enum.Parse<ServerPort>(port, ignoreCase: true)),
                requiredPorts: serverDefinition.RequiredPorts));
        }

        foreach (var connection in definition.Connections)
        {
            var first = network.FindByHostname(connection.From)
                ?? throw new InvalidOperationException($"Connection source '{connection.From}' does not exist.");
            var second = network.FindByHostname(connection.To)
                ?? throw new InvalidOperationException($"Connection target '{connection.To}' does not exist.");
            network.Connect(first.Id, second.Id);
        }

        var homeDefinition = definition.Servers.Single(server => server.IsHomeServer);
        var homeServer = network.FindByHostname(homeDefinition.Hostname)
            ?? throw new InvalidOperationException("The configured home server does not exist in the network.");
        var state = new GameState(
            new Player(1000, homeServer.Id),
            network,
            runtimeOptions.TimeProvider.GetUtcNow(),
            progression: new GameProgressionState(mode));
        return CreateGame(state, seedDiscoveryFiles: true);
    }

    public IGame CreateRestoredGame(RestoredGameState restoredGame)
    {
        ArgumentNullException.ThrowIfNull(restoredGame);
        return CreateGame(restoredGame.State, restoredGame.Clock, restoredGame.RandomState, restoredGame.NarrativeDeliveries);
    }

    private IGame CreateGame(
        GameState state,
        GameClockRestoreState? clockRestoreState = null,
        ulong? randomState = null,
        NarrativeDeliveryQueueSnapshot? narrativeDeliverySnapshot = null,
        bool seedDiscoveryFiles = false)
    {
        var random = randomSource ?? (randomState is { } saved
            ? new SeededRandomSource(saved)
            : SeededRandomSource.CreateUnseeded());

        var activityCatalog = MapActivityCatalog(activityCatalogProvider.Load());
        var programCatalog = programCatalogProvider?.Load() ?? ProgramCatalog.Empty;
        var progressionCatalog = progressionCatalogProvider?.Load() ?? new ProgressionCatalog([], []);
        var narrativeCatalog = narrativeCatalogProvider?.Load() ?? NarrativeCatalog.Empty;
        if (seedDiscoveryFiles)
            SeedDiscoveryFiles(state, narrativeCatalog);
        var capabilityAvailability = new CapabilityAvailability(programCatalog);
        var dialogueRuntime = new DialogueRuntime(narrativeCatalog, capabilityAvailability);
        var narrativeDeliveryQueue = new NarrativeDeliveryQueue(state.Progression.RunId, narrativeDeliverySnapshot);
        var factionCatalog = FactionCatalogMapper.Map(progressionCatalog);
        var augmentationCatalog = AugmentationCatalogMapper.Map(progressionCatalog);
        var augmentationModifiers = AugmentationModifiers.Calculate(augmentationCatalog, state.Augmentations);
        var botnetFormulas = new BotnetFormulas(balance, augmentationModifiers);
        var cloudServerFormulas = new CloudServerFormulas(balance);
        var skills = new SkillFormulas(balance, augmentationModifiers);
        var activityFormulas = new ActivityFormulas(balance, skills, augmentationModifiers);
        var queryHandlers = new GameQueryHandlerRegistry();
        queryHandlers.Register(new GetPlayerProfileQueryHandler());
        queryHandlers.Register(new GetFactionStateQueryHandler(factionCatalog));
        queryHandlers.Register(new GetAugmentationStateQueryHandler(augmentationCatalog, balance));
        queryHandlers.Register(new GetNetworkOverviewQueryHandler());
        queryHandlers.Register(new GetProgramCatalogQueryHandler(programCatalog));
        queryHandlers.Register(new GetServerDetailsQueryHandler());
        queryHandlers.Register(new GetServerDetailsByHostnameQueryHandler());
        queryHandlers.Register(new GetDirectoryListingQueryHandler());
        queryHandlers.Register(new GetFileContentQueryHandler());
        queryHandlers.Register(new GetBotnetConfigurationQueryHandler(balance));
        queryHandlers.Register(new GetBotnetStateQueryHandler(botnetFormulas));
        queryHandlers.Register(new GetCloudServersQueryHandler(cloudServerFormulas));
        queryHandlers.Register(new GetActivityConfigurationQueryHandler(activityCatalog, activityFormulas, skills));
        queryHandlers.Register(new GetActivityStateQueryHandler(activityCatalog));
        queryHandlers.Register(new GetSkillProgressQueryHandler(skills));
        queryHandlers.Register(new GetDialogueEntriesQueryHandler(dialogueRuntime));
        queryHandlers.Register(new GetDialogueConversationQueryHandler(dialogueRuntime));
        queryHandlers.Register(new GetJournalGuideQueryHandler(capabilityAvailability));

        var handlers = new CommandHandlerRegistry();
        var formulas = new ServerOperationFormulas(balance, skills, augmentationModifiers);
        var mechanics = new ServerActionMechanics(formulas, random.NextDouble);
        handlers.Register(new HackCommandHandler(formulas, mechanics));
        handlers.Register(new GrowCommandHandler(formulas, mechanics));
        handlers.Register(new WeakenCommandHandler(formulas, mechanics));
        handlers.Register(new BackdoorCommandHandler(formulas, mechanics));
        handlers.Register(new SleepCommandHandler());
        handlers.Register(new PurchaseProgramCommandHandler(programCatalog));
        handlers.Register(new OpenServerPortCommandHandler(programCatalog));
        handlers.Register(new NukeCommandHandler(skills, programCatalog));
        handlers.Register(new ScanCommandHandler());
        handlers.Register(new AnalyzeCommandHandler());
        handlers.Register(new ConnectCommandHandler());
        handlers.Register(new HomeCommandHandler());
        handlers.Register(new CancelOperationCommandHandler());
        handlers.Register(new CancelOwnedOperationsCommandHandler());
        handlers.Register(new ScriptStartedCommandHandler());
        handlers.Register(new StatusInspectedCommandHandler());
        handlers.Register(new FileOperationCommandHandler());
        handlers.Register(new ServerFileCommandHandler());
        handlers.Register(new EditorFileCommandHandler());
        handlers.Register(new EditorFileSystemCommandHandler());
        handlers.Register(new EditorDirectoryCommandHandler());
        handlers.Register(new AddPlayerMoneyCommandHandler());
        handlers.Register(new PurchaseBotnetNodeCommandHandler(botnetFormulas));
        handlers.Register(new UpgradeBotnetNodeCommandHandler(botnetFormulas));
        handlers.Register(new PurchaseCloudServerCommandHandler(cloudServerFormulas));
        handlers.Register(new UpgradeCloudServerCommandHandler(cloudServerFormulas));
        handlers.Register(new RenameCloudServerCommandHandler());
        handlers.Register(new StartActivityCommandHandler(activityCatalog, skills, activityFormulas));
        handlers.Register(new StopActivityCommandHandler());
        handlers.Register(new SetActivityModeCommandHandler());
        handlers.Register(new StartFactionWorkCommandHandler(factionCatalog));
        handlers.Register(new EvaluateFactionInvitationsCommandHandler(factionCatalog, skills));
        handlers.Register(new JoinFactionCommandHandler(factionCatalog));
        handlers.Register(new PurchaseAugmentationCommandHandler(augmentationCatalog, balance));
        handlers.Register(new AcknowledgeNarrativeDeliveryCommandHandler(narrativeDeliveryQueue));
        handlers.Register(new CompleteDialogueEntryCommandHandler(dialogueRuntime));
        handlers.Register(new IntegrationScriptRunCommandHandler());

        return new Game(
            state,
            handlers,
            new CapabilityActorPolicy(
                new IntegrationRestrictedActorPolicy(ScriptRestrictedActorPolicy.Instance),
                capabilityAvailability),
            options: runtimeOptions,
            clockRestoreState: clockRestoreState,
            simulation: new NullByte.Domain.Simulation.GameSimulation(botnetFormulas, balance, random.NextDouble, activityCatalog, augmentationModifiers),
            skillFormulas: skills,
            persistentRandom: random as IPersistentRandomSource,
            botnetFormulas: botnetFormulas,
            activityFormulas: activityFormulas,
            queryHandlers: queryHandlers,
            activityCatalog: activityCatalog,
            narrativeCatalog: narrativeCatalog,
            progressionCatalog: programCatalog.Progression,
            factsProcessor: new CompositeFactsProcessor(
                new ProgressionFactsProcessor(programCatalog.Progression),
                new DialogueSceneEligibilityFactsProcessor(narrativeCatalog, capabilityAvailability),
                new NarrativeFactsProcessor(narrativeCatalog, narrativeDeliveryQueue, capabilityAvailability),
                new NarrativeDiscoveryFactsProcessor(narrativeCatalog, narrativeDeliveryQueue)),
            capabilityAvailability: capabilityAvailability,
            narrativeDeliveryQueue: narrativeDeliveryQueue);
    }

    private static void SeedDiscoveryFiles(GameState state, NarrativeCatalog catalog)
    {
        foreach (var discovery in catalog.Discoveries)
        {
            var server = state.Network.FindByHostname(discovery.Hostname)
                ?? throw new InvalidDataException(
                    $"Discovery '{discovery.Id}' references unknown server '{discovery.Hostname}'.");

            if (!state.FileSystem.TryReadFile(server.Id, discovery.Path, out _))
                state.FileSystem.WriteFile(server.Id, discovery.Path, discovery.FileContent);
        }
    }

    private static BalanceConfig MapBalanceConfig(BalanceConfigDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var balance = new BalanceConfig
        {
            HackChanceSkillFactor = GetDouble(definition.Values, nameof(BalanceConfig.HackChanceSkillFactor)),
            HackingChanceMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.HackingChanceMultiplier)),
            HackingIntelligenceBonus = GetDouble(definition.Values, nameof(BalanceConfig.HackingIntelligenceBonus)),
            HackBalanceFactor = GetDouble(definition.Values, nameof(BalanceConfig.HackBalanceFactor)),
            HackingMoneyMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.HackingMoneyMultiplier)),
            HackSecurityIncrease = GetDouble(definition.Values, nameof(BalanceConfig.HackSecurityIncrease)),
            GrowSecurityIncrease = GetDouble(definition.Values, nameof(BalanceConfig.GrowSecurityIncrease)),
            WeakenSecurityDecrease = GetDouble(definition.Values, nameof(BalanceConfig.WeakenSecurityDecrease)),
            HackTimeMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.HackTimeMultiplier)),
            HackDifficultyFactor = GetDouble(definition.Values, nameof(BalanceConfig.HackDifficultyFactor)),
            HackDifficultyBase = GetDouble(definition.Values, nameof(BalanceConfig.HackDifficultyBase)),
            HackSkillBase = GetDouble(definition.Values, nameof(BalanceConfig.HackSkillBase)),
            HackingSpeedMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.HackingSpeedMultiplier)),
            GrowDurationMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.GrowDurationMultiplier)),
            WeakenDurationMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.WeakenDurationMultiplier)),
            BackdoorDurationMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.BackdoorDurationMultiplier)),
            HackingSkillMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.HackingSkillMultiplier)),
            StrengthSkillMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.StrengthSkillMultiplier)),
            DefenseSkillMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.DefenseSkillMultiplier)),
            DexteritySkillMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.DexteritySkillMultiplier)),
            AgilitySkillMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.AgilitySkillMultiplier)),
            CharismaSkillMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.CharismaSkillMultiplier)),
            SkillLogarithmMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.SkillLogarithmMultiplier)),
            SkillExperienceOffset = GetDouble(definition.Values, nameof(BalanceConfig.SkillExperienceOffset)),
            SkillLevelOffset = GetDouble(definition.Values, nameof(BalanceConfig.SkillLevelOffset)),
            BaseHackingExperience = GetDouble(definition.Values, nameof(BalanceConfig.BaseHackingExperience)),
            FailedHackExperienceFactor = GetDouble(definition.Values, nameof(BalanceConfig.FailedHackExperienceFactor)),
            HackingExperienceDifficultyFactor = GetDouble(definition.Values, nameof(BalanceConfig.HackingExperienceDifficultyFactor)),
            HackingExperienceMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.HackingExperienceMultiplier)),
            ServerBaseGrowthIncrement = GetDouble(definition.Values, nameof(BalanceConfig.ServerBaseGrowthIncrement)),
            ServerMaximumGrowthRate = GetDouble(definition.Values, nameof(BalanceConfig.ServerMaximumGrowthRate)),
            ServerGrowthMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.ServerGrowthMultiplier)),
            BotnetProductionMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.BotnetProductionMultiplier)),
            BotnetPurchaseCostMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.BotnetPurchaseCostMultiplier)),
            BotnetProductionPerLevel = GetDouble(definition.Values, nameof(BalanceConfig.BotnetProductionPerLevel)),
            BotnetRamProductionBase = GetDouble(definition.Values, nameof(BalanceConfig.BotnetRamProductionBase)),
            BotnetNodeBaseCost = GetDouble(definition.Values, nameof(BalanceConfig.BotnetNodeBaseCost)),
            BotnetNodeCostGrowth = GetDouble(definition.Values, nameof(BalanceConfig.BotnetNodeCostGrowth)),
            BotnetLevelBaseCost = GetDouble(definition.Values, nameof(BalanceConfig.BotnetLevelBaseCost)),
            BotnetLevelCostGrowth = GetDouble(definition.Values, nameof(BalanceConfig.BotnetLevelCostGrowth)),
            BotnetRamBaseCost = GetDouble(definition.Values, nameof(BalanceConfig.BotnetRamBaseCost)),
            BotnetRamCostGrowth = GetDouble(definition.Values, nameof(BalanceConfig.BotnetRamCostGrowth)),
            BotnetCoreBaseCost = GetDouble(definition.Values, nameof(BalanceConfig.BotnetCoreBaseCost)),
            BotnetCoreCostGrowth = GetDouble(definition.Values, nameof(BalanceConfig.BotnetCoreCostGrowth)),
            BotnetMaxLevel = GetInt(definition.Values, nameof(BalanceConfig.BotnetMaxLevel)),
            BotnetMaxRam = GetInt(definition.Values, nameof(BalanceConfig.BotnetMaxRam)),
            BotnetMaxCores = GetInt(definition.Values, nameof(BalanceConfig.BotnetMaxCores)),
            CloudServerMaxCount = GetNonNegativeInt(definition.Values, nameof(BalanceConfig.CloudServerMaxCount)),
            CloudServerBaseCost = GetDouble(definition.Values, nameof(BalanceConfig.CloudServerBaseCost)),
            CloudServerCostGrowth = GetDouble(definition.Values, nameof(BalanceConfig.CloudServerCostGrowth)),
            CloudServerRamUpgradeBaseCost = GetDouble(definition.Values, nameof(BalanceConfig.CloudServerRamUpgradeBaseCost)),
            CloudServerRamUpgradeCostGrowth = GetDouble(definition.Values, nameof(BalanceConfig.CloudServerRamUpgradeCostGrowth)),
            UnfocusedRewardFactor = GetDouble(definition.Values, nameof(BalanceConfig.UnfocusedRewardFactor)),
            CrimeFailureExperienceFactor = GetDouble(definition.Values, nameof(BalanceConfig.CrimeFailureExperienceFactor)),
            CrimeSkillDivisor = GetDouble(definition.Values, nameof(BalanceConfig.CrimeSkillDivisor)),
            ClassCostMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.ClassCostMultiplier)),
            ClassExperienceMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.ClassExperienceMultiplier)),
            JobSalaryMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.JobSalaryMultiplier)),
            JobExperienceMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.JobExperienceMultiplier)),
            JobReputationMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.JobReputationMultiplier)),
            JobReputationSkillDivisor = GetDouble(definition.Values, nameof(BalanceConfig.JobReputationSkillDivisor)),
            CrimeMoneyMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.CrimeMoneyMultiplier)),
            CrimeExperienceMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.CrimeExperienceMultiplier)),
            FactionWorkReputationPerSecond = GetDouble(definition.Values, nameof(BalanceConfig.FactionWorkReputationPerSecond)),
            FactionReputationSkillDivisor = GetDouble(definition.Values, nameof(BalanceConfig.FactionReputationSkillDivisor)),
            FactionFieldWorkFactor = GetDouble(definition.Values, nameof(BalanceConfig.FactionFieldWorkFactor)),
            FactionSecurityWorkFactor = GetDouble(definition.Values, nameof(BalanceConfig.FactionSecurityWorkFactor)),
            FactionWorkExperiencePerSecond = GetDouble(definition.Values, nameof(BalanceConfig.FactionWorkExperiencePerSecond)),
            FactionReputationMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.FactionReputationMultiplier)),
            FavorReputationBonusPerPoint = GetDouble(definition.Values, nameof(BalanceConfig.FavorReputationBonusPerPoint)),
            FavorReputationBase = GetDouble(definition.Values, nameof(BalanceConfig.FavorReputationBase)),
            FavorReputationGrowth = GetDouble(definition.Values, nameof(BalanceConfig.FavorReputationGrowth)),
            AugmentationPriceMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.AugmentationPriceMultiplier)),
            AugmentationReputationMultiplier = GetDouble(definition.Values, nameof(BalanceConfig.AugmentationReputationMultiplier)),
            AugmentationQueuePriceGrowth = GetDouble(definition.Values, nameof(BalanceConfig.AugmentationQueuePriceGrowth)),
            RepeatableAugmentationCostGrowth = GetDouble(definition.Values, nameof(BalanceConfig.RepeatableAugmentationCostGrowth)),
        };

        var positiveValues = new[]
        {
            balance.HackBalanceFactor,
            balance.HackDifficultyFactor,
            balance.HackDifficultyBase,
            balance.HackSkillBase,
            balance.SkillLogarithmMultiplier,
            balance.SkillExperienceOffset,
            balance.SkillLevelOffset,
            balance.BotnetProductionPerLevel,
            balance.BotnetRamProductionBase,
            balance.BotnetNodeCostGrowth,
            balance.CloudServerCostGrowth,
            balance.CloudServerRamUpgradeCostGrowth,
            balance.BotnetLevelCostGrowth,
            balance.BotnetRamCostGrowth,
            balance.BotnetCoreCostGrowth,
            balance.CrimeSkillDivisor,
            balance.JobReputationSkillDivisor,
            balance.FactionReputationSkillDivisor,
            balance.FavorReputationBase,
            balance.FavorReputationGrowth,
            balance.AugmentationQueuePriceGrowth,
            balance.RepeatableAugmentationCostGrowth
        };
        if (positiveValues.Any(value => value <= 0) || balance.FavorReputationGrowth <= 1)
            throw new InvalidDataException("Balance divisors, growth bases and formula denominators must be positive; favor growth must exceed one.");

        return balance;
    }

    private static double GetDouble(ImmutableDictionary<string, double> values, string name) =>
        values.TryGetValue(name, out var value) && double.IsFinite(value) && value >= 0
            ? value
            : throw new InvalidDataException($"Balance value '{name}' is missing or invalid.");

    private static int GetNonNegativeInt(ImmutableDictionary<string, double> values, string name)
    {
        var value = GetDouble(values, name);
        if (value > int.MaxValue || value != Math.Truncate(value))
            throw new InvalidDataException($"Balance value '{name}' must be a non-negative integer.");
        return (int)value;
    }

    private static int GetInt(ImmutableDictionary<string, double> values, string name)
    {
        var value = GetDouble(values, name);
        if (value <= 0 || value > int.MaxValue || value != Math.Truncate(value))
            throw new InvalidDataException($"Balance value '{name}' must be a positive integer.");
        return (int)value;
    }

    internal static ActivityCatalog MapActivityCatalog(ActivityCatalogDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var courses = definition.Courses.Select(x => new Course(x.Id, MapActivityKind(x.Kind), x.CostPerSecond, MapActivitySkills(x.ExperiencePerSecond), x.AllowedFacilityIds)).ToImmutableArray();
        var facilities = definition.Facilities.Select(x => new Facility(x.Id, MapActivityKind(x.Kind), x.ExperienceMultiplier, x.CostMultiplier)).ToImmutableArray();
        var companies = definition.Companies.Select(c => new Company(c.Id, c.Careers.Select(career => new Career(career.Id, career.Ranks.Select(r => new JobRank(r.Title, r.SalaryPerSecond, r.ReputationPerSecond, r.RequiredReputation, MapActivityRequirements(r.RequiredLevels), MapActivitySkills(r.ExperiencePerSecond), MapActivitySkills(r.ReputationWeights)) { ReputationSkillFloor = r.ReputationSkillFloor }).ToImmutableArray())).ToImmutableArray())).ToImmutableArray();
        var crimes = definition.Crimes.Select(x => new Crime(x.Id, x.DurationSeconds, x.Reward, x.Difficulty, MapActivitySkills(x.Experience), MapActivitySkills(x.SuccessWeights))).ToImmutableArray();
        return new ActivityCatalog(courses, facilities, companies, crimes);
    }

    private static SkillKind ParseSkill(string value) => Enum.TryParse<SkillKind>(value, true, out var skill) && Enum.IsDefined(skill) ? skill : throw new InvalidOperationException($"Unknown activity skill '{value}'.");
    private static ActivityKind MapActivityKind(string value) => value switch { "Study" => ActivityKind.Study, "Training" => ActivityKind.Training, "Work" => ActivityKind.Work, "Crime" => ActivityKind.Crime, _ => throw new InvalidOperationException($"Unknown activity kind '{value}'.") };
    private static ImmutableDictionary<SkillKind, double> MapActivitySkills(ImmutableDictionary<string, double> map) => map.ToImmutableDictionary(x => ParseSkill(x.Key), x => x.Value);
    private static ImmutableDictionary<SkillKind, int> MapActivityRequirements(ImmutableDictionary<string, int> map) => map.ToImmutableDictionary(x => ParseSkill(x.Key), x => x.Value);

    private static Guid CreateStableServerId(string hostname)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostname);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(hostname.Trim().ToLowerInvariant()));
        return new Guid(hash.AsSpan(0, 16));
    }
}
