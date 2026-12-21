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

    public ITerminalCompletionProvider TerminalOperationIds { get; } =
        new TerminalOperationCompletionProvider();

    public ITerminalCompletionProvider SaveSlots { get; } =
        new SaveSlotCompletionProvider();

    public ITerminalCompletionProvider StudyCourses { get; } =
        new StudyCourseCompletionProvider();

    public ITerminalCompletionProvider StudyFacilities { get; } =
        new StudyFacilityCompletionProvider();

    public ITerminalCompletionProvider RmOptions { get; } =
        new StaticCompletionProvider(["-r", "--recursive"]);

    public ITerminalCompletionProvider RmOptionsOrPaths { get; }
}
