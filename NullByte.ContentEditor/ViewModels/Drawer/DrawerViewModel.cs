using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.ContentEditor.Services.Content;
using NullByte.ContentEditor.ViewModels.Workspace;
using System.Collections.ObjectModel;

namespace NullByte.ContentEditor.ViewModels.Drawer;

/// <summary>Owns the collapsible diagnostics, JSON preview and output drawer state.</summary>
public partial class DrawerViewModel : ObservableObject
{
    private readonly IContentSessionService? contentSession;

    public WorkspaceViewModel Workspace { get; }
    public ObservableCollection<ContentProblem> Problems { get; } = [];
    public ObservableCollection<ContentOutputEntry> OutputEntries { get; } = [];
    public IReadOnlyList<ContentProblem> FilteredProblems => Problems
        .Where(problem => ProblemFilter == "All" || problem.Severity.ToString() == ProblemFilter)
        .ToArray();
    public bool IsFilteredProblemsEmpty => FilteredProblems.Count == 0;
    public IReadOnlyList<ProblemGroup> ProblemGroups => FilteredProblems
        .GroupBy(problem => problem.Severity)
        .OrderBy(group => group.Key)
        .Select(group => new ProblemGroup(group.Key, group.ToArray()))
        .ToArray();
    public string ErrorSummary => CountLabel(ContentProblemSeverity.Error, "error");
    public string WarningSummary => CountLabel(ContentProblemSeverity.Warning, "warning");
    public string InfoSummary => CountLabel(ContentProblemSeverity.Info, "info");
    public string ProblemSummary => $"{ErrorSummary} · {WarningSummary} · {InfoSummary}";

    private string CountLabel(ContentProblemSeverity severity, string label)
    {
        var count = Problems.Count(problem => problem.Severity == severity);
        return severity == ContentProblemSeverity.Info
            ? $"{count} {label}"
            : $"{count} {label}{(count == 1 ? string.Empty : "s")}";
    }

    public DrawerViewModel(WorkspaceViewModel workspace, IContentSessionService? contentSession = null)
    {
        Workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        this.contentSession = contentSession;
        if (contentSession is not null)
        {
            contentSession.ProblemsChanged += OnProblemsChanged;
            contentSession.SessionChanged += OnProblemsChanged;
            contentSession.OutputChanged += OnOutputChanged;
            RefreshProblems();
            RefreshOutput();
        }
    }

    [ObservableProperty]
    private bool isDrawerExpanded = true;

    [ObservableProperty]
    private string selectedDrawerTab = "Problems";

    [ObservableProperty]
    private string problemFilter = "All";

    public double DrawerHeight => IsDrawerExpanded ? 205 : 36;
    public bool IsDrawerContentVisible => IsDrawerExpanded;
    public string DrawerToggleGlyph => IsDrawerExpanded ? "⌄" : "›";
    public string DrawerToggleToolTip => IsDrawerExpanded ? "Collapse bottom panel" : "Expand bottom panel";
    public bool IsProblemsPanelVisible => SelectedDrawerTab == "Problems";
    public bool IsJsonPanelVisible => SelectedDrawerTab == "JSON";
    public bool IsOutputPanelVisible => SelectedDrawerTab == "Output";

    partial void OnIsDrawerExpandedChanged(bool value)
    {
        OnPropertyChanged(nameof(DrawerHeight));
        OnPropertyChanged(nameof(IsDrawerContentVisible));
        OnPropertyChanged(nameof(DrawerToggleGlyph));
        OnPropertyChanged(nameof(DrawerToggleToolTip));
    }

    partial void OnSelectedDrawerTabChanged(string value)
    {
        OnPropertyChanged(nameof(IsProblemsPanelVisible));
        OnPropertyChanged(nameof(IsJsonPanelVisible));
        OnPropertyChanged(nameof(IsOutputPanelVisible));
    }

    partial void OnProblemFilterChanged(string value)
    {
        OnPropertyChanged(nameof(FilteredProblems));
        OnPropertyChanged(nameof(ProblemGroups));
        OnPropertyChanged(nameof(IsFilteredProblemsEmpty));
    }

    private void OnProblemsChanged(object? sender, EventArgs e) => RefreshProblems();

    private void OnOutputChanged(object? sender, EventArgs e) => RefreshOutput();

    private void RefreshOutput()
    {
        OutputEntries.Clear();
        if (contentSession is not null)
            foreach (var entry in contentSession.OutputEntries.Reverse())
                OutputEntries.Add(entry);
        OnPropertyChanged(nameof(OutputEntries));
    }

    private void RefreshProblems()
    {
        Problems.Clear();
        if (contentSession is not null)
            foreach (var problem in contentSession.Problems)
                Problems.Add(problem);
        OnPropertyChanged(nameof(FilteredProblems));
        OnPropertyChanged(nameof(ProblemGroups));
        OnPropertyChanged(nameof(ErrorSummary));
        OnPropertyChanged(nameof(WarningSummary));
        OnPropertyChanged(nameof(InfoSummary));
        OnPropertyChanged(nameof(ProblemSummary));
        OnPropertyChanged(nameof(IsFilteredProblemsEmpty));
    }

    [RelayCommand]
    private void SelectProblem(ContentProblem problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        Workspace.NavigateToProblem(problem);
        SelectedDrawerTab = "Problems";
    }

    [RelayCommand]
    private void ToggleDrawer() => IsDrawerExpanded = !IsDrawerExpanded;

    [RelayCommand]
    private void SelectDrawerTab(string tab)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tab);
        if (tab is not ("Problems" or "JSON" or "Output"))
            throw new ArgumentOutOfRangeException(nameof(tab), tab, "Unknown drawer tab.");
        SelectedDrawerTab = tab;
    }
}

public sealed record ProblemGroup(ContentProblemSeverity Severity, IReadOnlyList<ContentProblem> Problems);
