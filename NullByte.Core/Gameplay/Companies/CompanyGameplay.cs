using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;

namespace NullByte.Core.Gameplay.Companies;

public sealed record ApplyForCompanyCommand(string CompanyId) : ICommand<CompanyEmploymentResult>;

public sealed record CompanyEmploymentResult(string CompanyId, string RankId);

public sealed record StartCompanyWorkCommand(
    string CompanyId,
    ActivityMode Mode = ActivityMode.Focused) : ICommand<CompanyWorkStartResult>;

public sealed record CompanyWorkStartResult(
    string CompanyId,
    string RankId,
    ActivityMode Mode);

public sealed record CompanyHired(string CompanyId, string RankId) : GameEvent;

public sealed record CompanyPromoted(
    string CompanyId,
    string PreviousRankId,
    string NewRankId) : GameEvent;
