using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;

namespace NullByte.Core.Gameplay.Companies;

public sealed record ApplyForCompanyCommand(
    string CompanyId,
    string? CareerId = null) : ICommand<CompanyEmploymentResult>;

public sealed record CompanyEmploymentResult(
    string CompanyId,
    string CareerId,
    string RankId);

public sealed record StartCompanyWorkCommand(
    string CompanyId,
    string? CareerId = null,
    ActivityMode Mode = ActivityMode.Focused) : ICommand<CompanyWorkStartResult>;

public sealed record CompanyWorkStartResult(
    string CompanyId,
    string CareerId,
    string RankId,
    ActivityMode Mode);

public sealed record CompanyHired(
    string CompanyId,
    string CareerId,
    string RankId) : GameEvent;

public sealed record CompanyPromoted(
    string CompanyId,
    string CareerId,
    string PreviousRankId,
    string NewRankId) : GameEvent;
