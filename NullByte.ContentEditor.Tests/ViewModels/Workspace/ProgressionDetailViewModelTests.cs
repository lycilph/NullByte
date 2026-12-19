using NullByte.Content.Conditions;
using NullByte.Content.Network;
using NullByte.Content.Progression;
using NullByte.ContentEditor.Services.Content;
using NullByte.ContentEditor.ViewModels.Workspace;
using NullByte.Infrastructure.ContentEditing;

namespace NullByte.ContentEditor.Tests.ViewModels.Workspace;

public sealed class ProgressionDetailViewModelTests
{
    [Fact]
    public void CapabilityEdit_UpdatesWorkingCopyAndKeepsTypedRecursiveCondition()
    {
        var session = CreateSession();
        var detail = new ProgressionDetailViewModel(session, () => { }, (_, _) => { });
        detail.Select(CapabilityRow());

        detail.Name = "Advanced inspection";
        detail.AddConditionCommand.Execute(null);
        detail.Conditions[0].Type = "allOf";
        detail.Conditions[0].AddChildCommand.Execute(null);
        detail.Conditions[0].Children[0].Type = "programOwned";
        detail.Conditions[0].Children[0].Operand = "tool.scan";
        Assert.Contains("tool.scan", detail.Conditions[0].Children[0].OperandOptions);
        Assert.DoesNotContain("capabilityAvailable", detail.Conditions[0].Types);

        var capability = Assert.Single(Current(session).Capabilities!, item => item?.Id == "cap.inspect");
        Assert.Equal("Advanced inspection", capability!.Name);
        var all = Assert.IsType<AllOfConditionDefinition>(capability.UnlockCondition);
        Assert.IsType<ProgramOwnedConditionDefinition>(Assert.Single(all.Conditions!));
        Assert.True(session.WorkingCopy.GetFile("progression").IsDirty);
    }

    [Fact]
    public void ProgramEdit_UpdatesPriceAndCapabilityGrants()
    {
        var session = CreateSession();
        var detail = new ProgressionDetailViewModel(session, () => { }, (_, _) => { });
        detail.Select(ProgramRow());

        detail.Price = "2500";
        detail.CapabilityGrants.Single(option => option.Id == "cap.inspect").IsSelected = false;
        detail.CapabilityGrants.Single(option => option.Id == "cap.scan").IsSelected = true;

        var program = Assert.Single(Current(session).Programs!);
        Assert.Equal(2500m, program!.Price);
        Assert.Equal(new[] { "cap.scan" }, program.GrantedCapabilityIds);
    }

    [Fact]
    public void CloneAsNew_CreatesUniqueCapabilityId()
    {
        var session = CreateSession();
        var detail = new ProgressionDetailViewModel(session, () => { }, (_, _) => { });
        detail.Select(CapabilityRow());

        detail.CloneAsNewCommand.Execute(null);

        Assert.Contains(Current(session).Capabilities!, item => item?.Id == "cap.inspect-copy");
        Assert.Contains("cap.inspect-copy", session.WorkingCopy.GetFile("progression").DirtyItemIds);
    }

    private static CatalogRow CapabilityRow() => new("cap.inspect", "", "", "", "Capability", "", "", "", "", "", "", "", "", "{}");
    private static CatalogRow ProgramRow() => new("tool.scan", "", "", "", "Program", "", "", "", "", "", "", "", "", "{}");
    private static ProgressionContentDefinition Current(TestSession session) =>
        (ProgressionContentDefinition)session.WorkingCopy.GetFile("progression").CurrentDefinition!;

    private static TestSession CreateSession()
    {
        var progression = new ProgressionContentDefinition
        {
            Capabilities =
            [
                new CapabilityDefinition { Id = "cap.inspect", Name = "Inspect" },
                new CapabilityDefinition { Id = "cap.scan", Name = "Scan" }
            ],
            Programs =
            [
                new ProgramDefinition
                {
                    Id = "tool.scan", Name = "Scanner", Price = 1000,
                    GrantedCapabilityIds = ["cap.inspect"],
                    PurchaseCondition = new CapabilityAvailableConditionDefinition { CapabilityId = "cap.inspect" }
                }
            ]
        };
        var load = new ContentEditorLoadResult(
            new ContentEditorRoot("C:/Content", "sample.progression", "1.0.0"),
            [
                new ContentFileSnapshot("network", "C:/Content/network.json", new NetworkContentDefinition(), null),
                new ContentFileSnapshot("progression", "C:/Content/progression.json", progression, null)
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
        public void OpenPackage(string manifestPath) => throw new NotSupportedException();
        public void NotifySessionChanged() => SessionChanged?.Invoke(this, EventArgs.Empty);
    }
}
