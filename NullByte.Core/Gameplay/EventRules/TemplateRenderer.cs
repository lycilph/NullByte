using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Scripting;
using System.Globalization;
using System.Text.RegularExpressions;

namespace NullByte.Core.Gameplay.EventRules;

internal static partial class TemplateRenderer
{
    [GeneratedRegex(@"\{(?<field>[A-Za-z][A-Za-z0-9_]*)\}")]
    private static partial Regex PlaceholderPattern();

    public static string Render(string template, GameEvent triggeringEvent)
    {
        ArgumentNullException.ThrowIfNull(template);
        var values = BuildValues(triggeringEvent);
        if (values.Count == 0)
            return template;

        return PlaceholderPattern().Replace(template, match =>
        {
            var field = match.Groups["field"].Value;
            return values.TryGetValue(field, out var value) ? value : match.Value;
        });
    }

    private static Dictionary<string, string> BuildValues(GameEvent triggeringEvent)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        switch (triggeringEvent)
        {
            case HackCompleted hack:
                values["targetHostname"] = hack.TargetHostname;
                values["hostname"] = hack.TargetHostname;
                values["moneyTransferred"] = FormatDecimal(hack.MoneyStolen);
                break;
            case FileRead file:
                values["targetHostname"] = file.Hostname;
                values["hostname"] = file.Hostname;
                values["path"] = file.Path;
                break;
            case ServersDiscovered discovered:
                values["hostnames"] = string.Join(", ", discovered.Servers);
                break;
            case AnalyzeCompleted analyzed:
                values["hostname"] = analyzed.Result.Hostname;
                break;
            case ServerConnected connected:
                values["hostname"] = connected.Hostname;
                values["previousHostname"] = connected.PreviousHostname;
                break;
            case RootAccessGranted root:
                values["hostname"] = root.Hostname;
                break;
            case BackdoorCompleted backdoor:
                values["hostname"] = backdoor.TargetHostname;
                break;
            case CloudServerPurchased cloud:
                values["hostname"] = cloud.Hostname;
                values["ramGb"] = cloud.RamGb.ToString(CultureInfo.InvariantCulture);
                values["cost"] = FormatDecimal(cloud.Cost);
                break;
            case FileCreated created:
                values["hostname"] = created.Hostname;
                values["path"] = created.Path;
                values["filename"] = created.Path.Split('/').Last();
                break;
            case BotnetNodePurchased node:
                values["nodeIndex"] = node.NodeIndex.ToString(CultureInfo.InvariantCulture);
                values["node"] = node.NodeIndex.ToString(CultureInfo.InvariantCulture);
                values["cost"] = FormatDecimal(node.Cost);
                break;
            case ActivityStarted activity:
                ApplyActivityValues(values, activity.Target);
                break;
            case CrimeCompleted crime:
                values["crimeId"] = crime.CrimeId;
                values["reward"] = FormatDecimal(crime.MoneyAwarded);
                break;
            case ScriptStarted script:
                values["hostname"] = script.Hostname;
                values["filename"] = script.Filename;
                values["threads"] = script.Threads.ToString(CultureInfo.InvariantCulture);
                values["ramCost"] = script.RamCost.ToString(CultureInfo.InvariantCulture);
                break;
        }

        return values;
    }

    private static void ApplyActivityValues(Dictionary<string, string> values, ActivityTarget target)
    {
        switch (target)
        {
            case ActivityTarget.Study study:
                values["kindName"] = "Study";
                values["definitionId"] = study.CourseId;
                values["course"] = study.CourseId;
                break;
            case ActivityTarget.Training training:
                values["kindName"] = "Training";
                values["definitionId"] = training.CourseId;
                values["course"] = training.CourseId;
                break;
            case ActivityTarget.CompanyWork work:
                values["kindName"] = "Work";
                values["definitionId"] = work.CompanyId;
                values["company"] = work.CompanyId;
                values["career"] = work.CareerId;
                break;
        }
    }

    private static string FormatDecimal(decimal value) => value.ToString(CultureInfo.InvariantCulture);
}
