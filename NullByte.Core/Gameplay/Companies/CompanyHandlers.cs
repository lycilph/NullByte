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
        if (context.Activities.Target is ActivityTarget.CompanyWork)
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
        if (ActivityOperations.ValidateStart<CompanyWorkStartResult>(context, command.Mode) is { } rejection)
            return rejection;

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

        ActivityOperations.Start(
            context,
            new ActivityTarget.CompanyWork(company.Id, rank.Id),
            command.Mode);
        return CommandResult<CompanyWorkStartResult>.Success(
            new CompanyWorkStartResult(company.Id, rank.Id, command.Mode));
    }
}
