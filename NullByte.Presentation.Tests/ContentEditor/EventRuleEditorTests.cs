using NullByte.Core.Content;
using NullByte.Presentation.ContentEditor;
using NullByte.Presentation.ContentEditor.Documents;
using NullByte.Presentation.ContentEditor.EventRules;
using NullByte.Presentation.ContentEditor.Framework;
using NullByte.Presentation.Tests.Infrastructure;

namespace NullByte.Presentation.Tests.ContentEditor;

public sealed class EventRuleEditorTests
{
    [Fact]
    public void SelectEventRule_UsesSpecializedCatalogueDrivenEditorAndWritesBackingDocument()
    {
        using var content = new TemporaryContent();
        var viewModel = CreateViewModel(content.Path);
        SelectRule(viewModel, "tutorial.network.first-hack");

        Assert.True(viewModel.HasSpecializedEditor);
        Assert.Null(viewModel.DefinitionEditor);
        var editor = Assert.IsType<EventRuleEditorViewModel>(viewModel.EventRuleEditor);
        Assert.Equal("tutorial.network.first-hack", editor.Id);
        Assert.True(editor.Milestone);
        Assert.False(editor.Repeatable);
        Assert.True(editor.TutorialOnly);
        Assert.Equal("run", editor.SelectedLifetime!.Id);
        var trigger = Assert.Single(editor.Triggers);
        Assert.Equal("HackCompleted", trigger.SelectedEvent!.Id);
        Assert.Equal("HackCompleted", Assert.Single(trigger.EventOptions, option => option.Id == "HackCompleted").Id);
        var filter = Assert.Single(trigger.Filters);
        Assert.Equal("succeeded", filter.SelectedProperty!.Id);
        Assert.Equal("equals", filter.SelectedOperator!.Id);
        Assert.Equal("true", filter.ValueText);
        Assert.False(filter.IsMembership);

        editor.Id = "tutorial.network.first-hack-edited";
        editor.Repeatable = true;
        editor.SelectedLifetime = editor.LifetimeOptions.Single(option => option.Id == "permanent");

        Assert.True(viewModel.HasUnsavedChanges);
        Assert.Contains("event-rules.json", viewModel.DirtyDocumentPaths);
        var rule = FindRule(viewModel, "tutorial.network.first-hack-edited");
        Assert.Equal("tutorial.network.first-hack-edited", ReadString(rule, "id"));
        Assert.True(rule.Get("repeatable") is ContentJsonScalar { BooleanValue: true });
        Assert.Equal("permanent", ReadString(rule, "lifetime"));
        Assert.Empty(viewModel.Diagnostics);
        Assert.NotNull(viewModel.Workspace.ValidatedSetup);
    }

    [Fact]
    public void FilterEditor_UsesEventPropertyCatalogueAndValidatesValuesBeforeMutating()
    {
        using var content = new TemporaryContent();
        var viewModel = CreateViewModel(content.Path);
        SelectRule(viewModel, "rules.evaluate-faction-invitations");
        var editor = viewModel.EventRuleEditor!;
        var trigger = editor.Triggers.Single(item => item.SelectedEvent!.Id == "HackCompleted");
        var filter = Assert.Single(trigger.Filters);

        trigger.SelectedEvent = trigger.EventOptions.Single(option => option.Id == "ActivityStarted");
        Assert.Empty(trigger.Filters);
        Assert.True(trigger.CanAddFilter);
        trigger.AddFilterCommand.Execute(null);
        filter = Assert.Single(trigger.Filters);
        Assert.Equal("target", filter.SelectedProperty!.Id);
        Assert.Contains(filter.OperatorOptions, option => option.Id == "in");
        Assert.Contains(filter.ValueOptions, value => value == "study");

        filter.SelectedOperator = filter.OperatorOptions.Single(option => option.Id == "in");
        Assert.True(filter.IsMembership);
        filter.ValuesText = "study, companyWork";
        Assert.Null(filter.Error);
        Assert.Contains("\"companyWork\"", viewModel.Workspace.FindDocumentBySection("eventRules")!.Serialize());

        filter.ValuesText = "sleep";
        Assert.NotNull(filter.Error);
        Assert.Contains("Expected one of", filter.Error!, StringComparison.Ordinal);
        Assert.DoesNotContain("sleep", FindRule(viewModel, "rules.evaluate-faction-invitations")
            .Get("trigger") is ContentJsonObject triggerObject &&
            triggerObject.Get("events") is ContentJsonArray events &&
            events.Items[0].Value is ContentJsonObject eventObject
                ? eventObject.Get("filters")?.ToString() ?? string.Empty
                : string.Empty);

        filter.SelectedOperator = filter.OperatorOptions.Single(option => option.Id == "equals");
        Assert.False(filter.IsMembership);
        Assert.Equal("study", filter.ValueText);
        filter.ValueText = "training";
        Assert.Null(filter.Error);
        Assert.True(viewModel.Workspace.ValidatedSetup is not null);
    }

    [Fact]
    public void EffectReorderAndTriggerEditing_UpdateOrderedArrays()
    {
        using var content = new TemporaryContent();
        var viewModel = CreateViewModel(content.Path);
        SelectRule(viewModel, "tutorial.status.used");
        var editor = viewModel.EventRuleEditor!;
        Assert.Equal(
            ["host.controls", "network.scan", "player.profile"],
            editor.Effects.Select(effect => Assert.IsType<RuleFieldEditorViewModel>(Assert.Single(effect.Fields)).Value));

        editor.Effects[2].MoveUpCommand.Execute(null);

        Assert.Equal(
            ["host.controls", "player.profile", "network.scan"],
            editor.Effects.Select(effect => Assert.IsType<RuleFieldEditorViewModel>(Assert.Single(effect.Fields)).Value));
        var rule = FindRule(viewModel, "tutorial.status.used");
        var effects = Assert.IsType<ContentJsonArray>(rule.Get("effects"));
        Assert.Equal(
            ["player.profile", "network.scan"],
            new[]
            {
                ReadString((ContentJsonObject)effects.Items[1].Value, "unlockId")!,
                ReadString((ContentJsonObject)effects.Items[2].Value, "unlockId")!
            });

        editor.Effects[0].RemoveCommand.Execute(null);
        Assert.Equal(2, editor.Effects.Count);
        Assert.Equal(2, effects.Items.Count);
        editor.AddEffectCommand.Execute(null);
        Assert.Equal(3, editor.Effects.Count);
        var addedEffect = editor.Effects[^1];
        Assert.Equal("grantUnlock", addedEffect.SelectedType!.Id);
        Assert.Equal("player.inspect", Assert.Single(addedEffect.Fields).Value);

        editor.AddTriggerCommand.Execute(null);
        Assert.Equal(2, editor.Triggers.Count);
        Assert.Equal("StatusInspected", editor.Triggers[^1].SelectedEvent!.Id);
        Assert.True(editor.Triggers[0].RemoveCommand.CanExecute(null));
        editor.Triggers[0].RemoveCommand.Execute(null);
        Assert.Single(editor.Triggers);
        Assert.False(editor.Triggers[0].RemoveCommand.CanExecute(null));
        Assert.NotNull(viewModel.Workspace.ValidatedSetup);
    }

    [Fact]
    public void RequirementsEditor_IsRecursiveCatalogueDrivenAndUpdatesBackingConditionTree()
    {
        using var content = new TemporaryContent();
        var viewModel = CreateViewModel(content.Path);
        SelectRule(viewModel, "rules.evaluate-faction-invitations");
        var editor = viewModel.EventRuleEditor!;

        Assert.True(editor.HasRequirements);
        var requirements = Assert.IsType<RuleConditionEditorViewModel>(editor.Requirements);
        Assert.Equal("factionInvitationEligible", requirements.SelectedType!.Id);
        Assert.Contains(requirements.TypeOptions, option => option.Id == "capabilityAvailable");

        requirements.SelectedType = requirements.TypeOptions.Single(option => option.Id == "allOf");
        Assert.True(requirements.HasConditionList);
        var child = Assert.Single(requirements.Children);
        Assert.Equal("factionInvitationEligible", child.SelectedType!.Id);
        requirements.AddChildCommand.Execute(null);
        Assert.Equal(2, requirements.Children.Count);

        child.SelectedType = child.TypeOptions.Single(option => option.Id == "capabilityAvailable");
        Assert.True(child.HasFields);
        var capabilityField = Assert.Single(child.Fields);
        Assert.Equal("capabilityId", capabilityField.Name);
        Assert.Contains(capabilityField.Options, option => option.Id == "network.scan");
        capabilityField.Value = "network.scan";
        Assert.NotNull(viewModel.Workspace.ValidatedSetup);
        Assert.Empty(viewModel.Diagnostics);

        var rule = FindRule(viewModel, "rules.evaluate-faction-invitations");
        var condition = Assert.IsType<ContentJsonObject>(rule.Get("requirements"));
        Assert.Equal("allOf", ReadString(condition, "type"));
        var conditions = Assert.IsType<ContentJsonArray>(condition.Get("conditions"));
        Assert.Equal("capabilityAvailable", ReadString((ContentJsonObject)conditions.Items[0].Value, "type"));
        Assert.Equal("network.scan", ReadString((ContentJsonObject)conditions.Items[0].Value, "capabilityId"));

        requirements.Children[1].RemoveCommand.Execute(null);
        Assert.Single(requirements.Children);
        Assert.False(requirements.Children[0].RemoveCommand.CanExecute(null));

        editor.HasRequirements = false;
        Assert.Null(rule.Get("requirements"));
        Assert.Null(editor.Requirements);
        editor.HasRequirements = true;
        Assert.Equal("factionInvitationEligible", editor.Requirements!.SelectedType!.Id);
        Assert.NotNull(viewModel.Workspace.ValidatedSetup);
    }

    [Fact]
    public void RuleOrdering_AndNewRuleSkeleton_KeepDocumentValidAndSelectionStable()
    {
        using var content = new TemporaryContent();
        var viewModel = CreateViewModel(content.Path);
        SelectRule(viewModel, "rules.evaluate-faction-invitations");
        var editor = viewModel.EventRuleEditor!;
        var selectedNode = editor.RuleNode;
        Assert.True(editor.MoveRuleUpCommand.CanExecute(null));
        Assert.False(editor.MoveRuleDownCommand.CanExecute(null));

        editor.MoveRuleUpCommand.Execute(null);

        Assert.Same(selectedNode, viewModel.EventRuleEditor!.RuleNode);
        var document = viewModel.Workspace.FindDocumentBySection("eventRules")!;
        var rules = Assert.IsType<ContentJsonArray>(Assert.IsType<ContentJsonObject>(document.Root).Get("rules"));
        Assert.Equal("rules.evaluate-faction-invitations", ReadString((ContentJsonObject)rules.Items[29].Value, "id"));
        Assert.Equal("rules.hardware-purchased", ReadString((ContentJsonObject)rules.Items[30].Value, "id"));
        Assert.Equal("rules.evaluate-faction-invitations", viewModel.SelectedDefinition!.Identity);
        Assert.Equal(29, viewModel.SelectedDefinition.Index);

        viewModel.CreateDefinitionCommand.Execute(null);
        Assert.Equal(32, viewModel.OverviewItems.Count);
        Assert.Equal("new", viewModel.SelectedDefinition!.Identity);
        var created = Assert.IsType<EventRuleEditorViewModel>(viewModel.EventRuleEditor);
        Assert.Equal("new", created.Id);
        Assert.NotNull(created.SelectedLifetime);
        Assert.Single(created.Triggers);
        Assert.Empty(created.Effects);
        Assert.Empty(viewModel.Diagnostics);
        Assert.NotNull(viewModel.Workspace.ValidatedSetup);
    }

    private static ContentEditorWorkspaceViewModel CreateViewModel(string contentDirectory) =>
        new(ContentPackWorkspace.Load(contentDirectory), ContentTypeCatalog.CreateDefault());

    private static void SelectRule(ContentEditorWorkspaceViewModel viewModel, string ruleId)
    {
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "eventRules.rules");
        viewModel.SelectedDefinition = viewModel.OverviewItems.Single(item => item.Identity == ruleId);
    }

    private static ContentJsonObject FindRule(ContentEditorWorkspaceViewModel viewModel, string ruleId)
    {
        var root = Assert.IsType<ContentJsonObject>(
            viewModel.Workspace.FindDocumentBySection("eventRules")!.Root);
        var rules = Assert.IsType<ContentJsonArray>(root.Get("rules"));
        return rules.Items
            .Select(item => Assert.IsType<ContentJsonObject>(item.Value))
            .Single(rule => ReadString(rule, "id") == ruleId);
    }

    private static string? ReadString(ContentJsonObject obj, string name) =>
        obj.Get(name) is ContentJsonScalar { Kind: ContentJsonNodeKind.String } scalar
            ? scalar.StringValue
            : null;
}
