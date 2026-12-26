using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Runtime;

namespace NullByte.Core.Gameplay.Companies;

internal static class CompanyHandlers
{
    public static CommandResult<CompanyEmploymentResult> Handle(
        ApplyForCompanyCommand command,
        Actor actor,
        IGameCommandContext context)
    {
        var company = context.Content.FindCompany(command.CompanyId);
        if (company is null)
            return CommandResult<CompanyEmploymentResult>.Rejected("company-not-found", "That company does not exist.");
        if (context.Companies.IsEmployedAt(company.Id))
        {
            return CommandResult<CompanyEmploymentResult>.Rejected(
                "company-already-employed",
                $"You already work for {company.Name}.");
        }
        if (context.Activities.IsActive && context.Activities.Kind == ActivityKind.CompanyWork)
        {
            return CommandResult<CompanyEmploymentResult>.Rejected(
                "activity-already-running",
                "Stop the current company work before changing employer.");
        }

        var entryRank = company.Ranks[0];
        context.Companies.Employ(company.Id, entryRank.Id);
        context.Emit(new CompanyHired(company.Id, entryRank.Id));
        return CommandResult<CompanyEmploymentResult>.Success(
            new CompanyEmploymentResult(company.Id, entryRank.Id));
    }

    public static CommandResult<CompanyWorkStartResult> Handle(
        StartCompanyWorkCommand command,
        Actor actor,
        IGameCommandContext context)
    {
        if (context.Activities.IsActive)
        {
            return CommandResult<CompanyWorkStartResult>.Rejected(
                "activity-already-running",
                $"Stop the current {context.Activities.Kind.ToString().ToLowerInvariant()} before starting another activity.");
        }
        if (!Enum.IsDefined(command.Mode))
            return CommandResult<CompanyWorkStartResult>.Rejected("activity-invalid", "That activity request is invalid.");

        var company = context.Content.FindCompany(command.CompanyId);
        if (company is null)
            return CommandResult<CompanyWorkStartResult>.Rejected("company-not-found", "That company does not exist.");
        if (!context.Companies.IsEmployedAt(company.Id))
        {
            return CommandResult<CompanyWorkStartResult>.Rejected(
                "company-employment-required",
                $"Apply to {company.Name} before working there.");
        }
        var rank = company.FindRank(context.Companies.EmployedRankId);
        if (rank is null)
        {
            return CommandResult<CompanyWorkStartResult>.Rejected(
                "company-rank-not-found",
                $"Your position at {company.Name} is unavailable.");
        }

        context.Activities.StartCompanyWork(company.Id, rank.Id, command.Mode);
        context.Emit(new ActivityStarted(
            ActivityKind.CompanyWork,
            string.Empty,
            string.Empty,
            command.Mode,
            CompanyId: company.Id,
            RankId: rank.Id));
        return CommandResult<CompanyWorkStartResult>.Success(
            new CompanyWorkStartResult(company.Id, rank.Id, command.Mode));
    }
}
