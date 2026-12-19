using NullByte.Content.Conditions;
using NullByte.Content.Narrative;
using NullByte.Content.Network;
using NullByte.Content.Progression;
using NullByte.ContentEditor.Services.Content;
using NullByte.ContentEditor.ViewModels.Workspace;
using NullByte.Infrastructure.ContentEditing;
using System.Text.Json;

namespace NullByte.ContentEditor.Tests.ViewModels.Workspace;

public sealed class ProgressionCatalogDetailViewModelTests
{
    [Fact]
    public void SystemEdit_UpdatesCapabilityMembershipInWorkingCopy()
    {
        var session = CreateSession();
        var detail = new ProgressionCatalogDetailViewModel(session, () => { }, (_, _) => { });
        detail.Select(SystemRow());

        detail.Name = "Network operations";
        detail.CapabilityOptions.Single(option => option.Id == "cap.inspect").IsSelected = true;

        var system = Assert.Single(Current(session).Systems!);
        Assert.Equal("Network operations", system.Name);
        Assert.Equal(new[] { "cap.inspect" }, system.CapabilityIds);
        Assert.True(session.WorkingCopy.GetFile("progression").IsDirty);
    }

    [Fact]
    public void MilestoneEdit_UpdatesFactFiltersGrantsAndNarrativeReference()
    {
        var session = CreateSession();
        var detail = new ProgressionCatalogDetailViewModel(session, () => { }, (_, _) => { });
        detail.Select(MilestoneRow());

        Assert.Contains("server.hack-completed", detail.AvailableFacts);
        Assert.Contains("succeeded", detail.AvailableFactFields);

        detail.Name = "Successful first hack";
        detail.FactId = "server.hack-completed";
        detail.AddFilterCommand.Execute(null);
        detail.Filters[0].Field = "succeeded";
        Assert.Equal(new[] { "equals", "notEquals" }, detail.Filters[0].Operators);
        detail.Filters[0].Field = "moneyTransferred";
        Assert.Contains("greaterThan", detail.Filters[0].Operators);
        detail.Filters[0].Field = "succeeded";
        detail.Filters[0].FilterOperator = "equals";
        detail.Filters[0].ValueText = "true";
        detail.CapabilityOptions.Single(option => option.Id == "cap.inspect").IsSelected = true;
        detail.NarrativeEventId = "event.first-hack";

        var milestone = Assert.Single(Current(session).Milestones!);
        Assert.Equal("Successful first hack", milestone!.Name);
        Assert.Equal("server.hack-completed", milestone.FactId);
        Assert.Equal(JsonValueKind.True, Assert.Single(milestone.Filters!).Value.ValueKind);
        Assert.Equal(new[] { "cap.inspect" }, milestone.GrantedCapabilityIds);
        Assert.Equal("event.first-hack", milestone.NarrativeEventId);
        Assert.True(session.WorkingCopy.GetFile("progression").IsDirty);
    }

    [Fact]
    public void CloneAsNew_CreatesUniqueSystemId()
    {
        var session = CreateSession();
        var detail = new ProgressionCatalogDetailViewModel(session, () => { }, (_, _) => { });
        detail.Select(SystemRow());

        detail.CloneAsNewCommand.Execute(null);

        Assert.Contains(Current(session).Systems!, item => item?.Id == "system.network-copy");
        Assert.Contains("system.network-copy", session.WorkingCopy.GetFile("progression").DirtyItemIds);
    }

    [Fact]
    public void ValidateProgression_ReportsFactPayloadFieldsOutsideCodeOwnedSchema()
    {
        var progression = new ProgressionContentDefinition
        {
            Capabilities = [new CapabilityDefinition { Id = "cap.inspect", Name = "Inspect" }],
            Milestones =
            [
                new MilestoneDefinition
                {
                    Id = "milestone.first-hack",
                    Name = "First hack",
                    FactId = "server.hack-completed",
                    Filters =
                    [
                        new FactPayloadFilterDefinition
                        {
                            Field = "not-a-real-field",
                            Operator = "equals",
                            Value = JsonSerializer.SerializeToElement("value")
                        }
                    ],
                    GrantedCapabilityIds = []
                }
            ]
        };

        var error = Assert.Single(ContentEditorStore.ValidateProgression(progression),
            item => item.Code == "progression.fact.filter.field.unknown");
        Assert.Equal("milestones[0].filters[0].field", error.Path);
    }

    [Fact]
    public void ConditionNode_RoundTripsNestedAllAnyAndNotDefinitions()
    {
        var definition = new AllOfConditionDefinition
        {
            Conditions =
            [
                new AnyOfConditionDefinition
                {
                    Conditions =
                    [
                        new MilestoneCompletedConditionDefinition { MilestoneId = "milestone.first-hack" },
                        new ProgramOwnedConditionDefinition { ProgramId = "tool.scan" }
                    ]
                },
                new NotConditionDefinition
                {
                    Condition = new ProgramOwnedConditionDefinition { ProgramId = "tool.backdoor" }
                }
            ]
        };

        var node = new ConditionNodeViewModel(definition, () => { });

        var rebuilt = Assert.IsType<AllOfConditionDefinition>(node.Build());
        var any = Assert.IsType<AnyOfConditionDefinition>(rebuilt.Conditions![0]);
        Assert.IsType<MilestoneCompletedConditionDefinition>(any.Conditions![0]);
        Assert.IsType<ProgramOwnedConditionDefinition>(any.Conditions[1]);
        var not = Assert.IsType<NotConditionDefinition>(rebuilt.Conditions[1]);
        Assert.IsType<ProgramOwnedConditionDefinition>(not.Condition);
    }

    [Fact]
    public void ValidateProgression_ReportsDanglingMilestoneNarrativeEventReference()
    {
        var progression = new ProgressionContentDefinition
        {
            Milestones =
            [
                new MilestoneDefinition
                {
                    Id = "milestone.first-hack",
                    Name = "First hack",
                    FactId = "server.hack-completed",
                    Filters = [],
                    GrantedCapabilityIds = [],
                    NarrativeEventId = "event.missing"
                }
            ]
        };

        var errors = ContentEditorStore.ValidateProgression(progression, new NarrativeEventContentDefinition
        {
            Events = []
        });

        var error = Assert.Single(errors, item => item.Code == "progression.milestone.narrativeEvent.unknown");
        Assert.Equal("milestones[0].narrativeEventId", error.Path);
    }

    [Fact]
    public void ConditionNode_AddChild_IsAvailableOnlyForCompositeNodes()
    {
        var leaf = new ConditionNodeViewModel(
            new CapabilityAvailableConditionDefinition { CapabilityId = "cap.inspect" }, () => { });
        var emptyNot = new ConditionNodeViewModel(new NotConditionDefinition(), () => { });

        Assert.False(leaf.CanAddChild);
        Assert.False(leaf.AddChildCommand.CanExecute(null));
        Assert.True(emptyNot.CanAddChild);
        emptyNot.AddChildCommand.Execute(null);
        Assert.False(emptyNot.CanAddChild);
        Assert.False(emptyNot.AddChildCommand.CanExecute(null));
        var composite = new ConditionNodeViewModel(new AllOfConditionDefinition(), () => { });
        composite.AddChildCommand.Execute(null);
        composite.Type = "programOwned";
        Assert.Empty(composite.Children);
    }

    private static CatalogRow SystemRow() =>
        new("system.network", "", "", "", "System", "", "", "", "", "", "", "", "", "{}");

    private static CatalogRow MilestoneRow() =>
        new("milestone.first-hack", "", "", "", "Milestone", "", "", "", "", "", "", "", "", "{}");

    private static ProgressionContentDefinition Current(TestSession session) =>
        (ProgressionContentDefinition)session.WorkingCopy.GetFile("progression").CurrentDefinition!;

    private static TestSession CreateSession()
    {
        var progression = new ProgressionContentDefinition
        {
            Capabilities = [new CapabilityDefinition { Id = "cap.inspect", Name = "Inspect" }],
            Systems = [new SystemDefinition { Id = "system.network", Name = "Network", CapabilityIds = [] }],
            Milestones =
            [
                new MilestoneDefinition
                {
                    Id = "milestone.first-hack",
                    Name = "First hack",
                    FactId = "server.hack-completed",
                    Filters = [],
                    GrantedCapabilityIds = []
                }
            ]
        };
        var narrative = new NarrativeEventContentDefinition
        {
            Events = [new NarrativeEventDefinition { Id = "event.first-hack", FactId = "server.hack-completed" }]
        };
        var load = new ContentEditorLoadResult(
            new ContentEditorRoot("C:/Content", "sample.progression", "1.0.0"),
            [
                new ContentFileSnapshot("network", "C:/Content/network.json", new NetworkContentDefinition(), null),
                new ContentFileSnapshot("progression", "C:/Content/progression.json", progression, null),
                new ContentFileSnapshot("narrativeEvents", "C:/Content/narrative/events.json", narrative, null)
            ]);
        return new TestSession(load);
    }

    private sealed class TestSession(ContentEditorLoadResult load) : IContentSessionService
    {
        public event EventHandler? SessionChanged;
        public event EventHandler? ProblemsChanged { add { } remove { } }
        public ContentEditorLoadResult LoadResult { get; } = load;
        public ContentWorkingCopy WorkingCopy { get; } = new(load);
        public bool HasChanges => WorkingCopy.HasChanges;
        public IReadOnlyList<NetworkContentValidationError> NetworkValidationErrors => [];
        public IReadOnlyList<ContentFactVocabularyEntry> FactVocabulary => ContentEditorStore.GetFactVocabulary();
        public void OpenPackage(string manifestPath) => throw new NotSupportedException();
        public void NotifySessionChanged() => SessionChanged?.Invoke(this, EventArgs.Empty);
    }
}
