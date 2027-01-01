namespace NullByte.Presentation.ContentEditor.EventRules;

public sealed record RuleChoice(string Id, string Label)
{
    public override string ToString() => Label;
}
