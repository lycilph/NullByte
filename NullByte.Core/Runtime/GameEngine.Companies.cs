using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Companies;

namespace NullByte.Core.Runtime;

internal sealed partial class GameEngine
{
    private CommandResult<CompanyEmploymentResult> Handle(ApplyForCompanyCommand command, Actor actor)
    {
        var company = state.Content.FindCompany(command.CompanyId);
        if (company is null)
            return CommandResult<CompanyEmploymentResult>.Rejected("company-not-found", "That company does not exist.");
        if (state.Companies.IsEmployedAt(company.Id))
        {
            return CommandResult<CompanyEmploymentResult>.Rejected(
                "company-already-employed",
                $"You already work for {company.Name}.");
        }
        if (state.Activities.IsActive && state.Activities.Kind == ActivityKind.CompanyWork)
        {
            return CommandResult<CompanyEmploymentResult>.Rejected(
                "activity-already-running",
                "Stop the current company work before changing employer.");
        }

        var entryRank = company.Ranks[0];
        state.Companies.Employ(company.Id, entryRank.Id);
        Emit(new CompanyHired(company.Id, entryRank.Id));
        return CommandResult<CompanyEmploymentResult>.Success(
            new CompanyEmploymentResult(company.Id, entryRank.Id));
    }

    private CommandResult<CompanyWorkStartResult> Handle(StartCompanyWorkCommand command, Actor actor)
    {
        if (state.Activities.IsActive)
        {
            return CommandResult<CompanyWorkStartResult>.Rejected(
                "activity-already-running",
                $"Stop the current {state.Activities.Kind.ToString().ToLowerInvariant()} before starting another activity.");
        }
        if (!Enum.IsDefined(command.Mode))
            return CommandResult<CompanyWorkStartResult>.Rejected("activity-invalid", "That activity request is invalid.");

        var company = state.Content.FindCompany(command.CompanyId);
        if (company is null)
            return CommandResult<CompanyWorkStartResult>.Rejected("company-not-found", "That company does not exist.");
        if (!state.Companies.IsEmployedAt(company.Id))
        {
            return CommandResult<CompanyWorkStartResult>.Rejected(
                "company-employment-required",
                $"Apply to {company.Name} before working there.");
        }
        var rank = CompanyRules.FindRank(company, state.Companies.EmployedRankId);
        if (rank is null)
        {
            return CommandResult<CompanyWorkStartResult>.Rejected(
                "company-rank-not-found",
                $"Your position at {company.Name} is unavailable.");
        }

        state.Activities.StartCompanyWork(company.Id, rank.Id, command.Mode);
        Emit(new ActivityStarted(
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
