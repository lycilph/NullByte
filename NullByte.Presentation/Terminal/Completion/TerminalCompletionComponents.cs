namespace NullByte.Presentation.Terminal;

public sealed class TerminalCompletionComponents
{
    public TerminalCompletionComponents()
    {
        RmOptionsOrPaths = new CompositeCompletionProvider(RmOptions, FilesAndDirectoriesPaths);
    }

    public ITerminalCompletionProvider DirectoriesOnlyPaths { get; } =
        new PathCompletionProvider(PathCompletionMode.DirectoriesOnly);

    public ITerminalCompletionProvider FilesAndDirectoriesPaths { get; } =
        new PathCompletionProvider(PathCompletionMode.FilesAndDirectories);

    public ITerminalCompletionProvider ServerAdjacency { get; } =
        new ServerAdjacencyCompletionProvider();

    public ITerminalCompletionProvider DiscoveredServers { get; } =
        new DiscoveredServerCompletionProvider();

    public ITerminalCompletionProvider TerminalOperationIds { get; } =
        new TerminalOperationCompletionProvider();

    public ITerminalCompletionProvider SaveSlots { get; } =
        new SaveSlotCompletionProvider();

    public ITerminalCompletionProvider ManualSaveSlots { get; } =
        new SaveSlotCompletionProvider(includeAutosave: false);

    public ITerminalCompletionProvider StudyCourses { get; } =
        new StudyCourseCompletionProvider(NullByte.Core.Content.FacilityKind.University);

    public ITerminalCompletionProvider StudyFacilities { get; } =
        new StudyFacilityCompletionProvider(NullByte.Core.Content.FacilityKind.University);

    public ITerminalCompletionProvider TrainingCourses { get; } =
        new StudyCourseCompletionProvider(NullByte.Core.Content.FacilityKind.Gym);

    public ITerminalCompletionProvider TrainingFacilities { get; } =
        new StudyFacilityCompletionProvider(NullByte.Core.Content.FacilityKind.Gym);

    public ITerminalCompletionProvider CompanySubcommands { get; } =
        new StaticCompletionProvider(["apply", "work"]);

    public ITerminalCompletionProvider CompanyIds { get; } =
        new CompanyIdCompletionProvider();

    public ITerminalCompletionProvider CompanyCareers { get; } =
        new CompanyCareerCompletionProvider();

    public ITerminalCompletionProvider CrimeIds { get; } =
        new CrimeIdCompletionProvider();

    public ITerminalCompletionProvider FactionIds { get; } =
        new FactionIdCompletionProvider();

    public ITerminalCompletionProvider FactionSubcommands { get; } =
        new StaticCompletionProvider(["info", "join", "work"]);

    public ITerminalCompletionProvider FactionWorkKinds { get; } =
        new FactionWorkKindCompletionProvider();

    public ITerminalCompletionProvider AugmentationIds { get; } =
        new AugmentationIdCompletionProvider();

    public ITerminalCompletionProvider AugmentationSubcommands { get; } =
        new StaticCompletionProvider(["buy"]);

    public ITerminalCompletionProvider HardwareIds { get; } =
        new HardwareIdCompletionProvider();

    public ITerminalCompletionProvider HardwareSubcommands { get; } =
        new StaticCompletionProvider(["buy"]);

    public ITerminalCompletionProvider QueuedDialogueEntries { get; } =
        new QueuedDialogueEntryCompletionProvider();

    public ITerminalCompletionProvider DialogueActions { get; } =
        new DialogueActionCompletionProvider();

    public ITerminalCompletionProvider InterfaceOptions { get; } =
        new StaticCompletionProvider(["classic", "enhanced"]);

    public ITerminalCompletionProvider ProgramIds { get; } =
        new ProgramIdCompletionProvider();

    public ITerminalCompletionProvider ProgramSubcommands { get; } =
        new StaticCompletionProvider(["buy"]);

    public ITerminalCompletionProvider ServerPorts { get; } =
        new ServerPortCompletionProvider();

    public ITerminalCompletionProvider CloudServerHostnames { get; } =
        new CloudServerHostnameCompletionProvider();

    public ITerminalCompletionProvider CloudRamTiers { get; } =
        new CloudRamTierCompletionProvider();

    public ITerminalCompletionProvider CloudSubcommands { get; } =
        new StaticCompletionProvider(["buy", "upgrade", "rename"]);

    public ITerminalCompletionProvider RmOptions { get; } =
        new StaticCompletionProvider(["-r", "--recursive"]);

    public ITerminalCompletionProvider RmOptionsOrPaths { get; }
}
