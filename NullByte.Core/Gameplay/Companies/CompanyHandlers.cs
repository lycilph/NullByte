using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Requirements;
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

        var career = ResolveCareerForApply(company, command.CareerId, out var careerError);
        if (career is null)
            return CommandResult<CompanyEmploymentResult>.Rejected(careerError!.Value.Code, careerError.Value.Message);

        var state = RequirementRules.From(context);
        var rankIndex = FindHighestQualifiedRank(state, company, career);
        if (rankIndex < 0)
        {
            return CommandResult<CompanyEmploymentResult>.Rejected(
                "activity-requirements-not-met",
                $"You do not meet the entry requirements for {career.Name} at {company.Name}.");
        }

        var rank = career.Ranks[rankIndex];
        context.Companies.SetJob(company.Id, career.Id, rank.Id);
        context.Emit(new CompanyHired(company.Id, career.Id, rank.Id));
        return CommandResult<CompanyEmploymentResult>.Success(
            new CompanyEmploymentResult(company.Id, career.Id, rank.Id));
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

        var heldJob = context.Companies.GetJob(company.Id);
        var career = ResolveCareerForWork(company, command.CareerId, heldJob, out var careerError);
        if (career is null)
            return CommandResult<CompanyWorkStartResult>.Rejected(careerError!.Value.Code, careerError.Value.Message);

        var state = RequirementRules.From(context);
        var rankIndex = FindHighestQualifiedRank(state, company, career);
        if (rankIndex < 0)
        {
            return CommandResult<CompanyWorkStartResult>.Rejected(
                "activity-requirements-not-met",
                $"You do not meet the entry requirements for {career.Name} at {company.Name}.");
        }

        if (heldJob is not null &&
            string.Equals(heldJob.CareerId, career.Id, StringComparison.OrdinalIgnoreCase))
        {
            var heldIndex = career.FindRankIndex(heldJob.RankId);
            if (heldIndex > rankIndex)
                rankIndex = heldIndex;
        }

        var rank = career.Ranks[rankIndex];
        var isNewHire = !context.Companies.IsEmployedAt(company.Id);
        context.Companies.SetJob(company.Id, career.Id, rank.Id);
        if (isNewHire)
            context.Emit(new CompanyHired(company.Id, career.Id, rank.Id));

        ActivityOperations.Start(
            context,
            new ActivityTarget.CompanyWork(company.Id, career.Id, rank.Id),
            command.Mode);
        return CommandResult<CompanyWorkStartResult>.Success(
            new CompanyWorkStartResult(company.Id, career.Id, rank.Id, command.Mode));
    }

    internal static int FindHighestQualifiedRank(
        RequirementState state,
        CompanyDefinition company,
        CompanyCareerDefinition career)
    {
        var highest = -1;
        for (var index = 0; index < career.Ranks.Length; index++)
        {
            var rank = career.Ranks[index];
            if (!RequirementRules.MeetsRank(state, rank, company.Id))
                break;
            highest = index;
        }
        return highest;
    }

    private static CompanyCareerDefinition? ResolveCareerForApply(
        CompanyDefinition company,
        string? requestedCareerId,
        out (string Code, string Message)? error)
    {
        if (!string.IsNullOrWhiteSpace(requestedCareerId))
        {
            var requested = company.FindCareer(requestedCareerId);
            if (requested is null)
            {
                error = ("company-career-not-found", $"{company.Name} does not offer career '{requestedCareerId.Trim()}'.");
                return null;
            }
            error = null;
            return requested;
        }

        if (company.Careers.Length == 1)
        {
            error = null;
            return company.Careers[0];
        }

        error = ("company-career-required", $"Choose a career at {company.Name}.");
        return null;
    }

    private static CompanyCareerDefinition? ResolveCareerForWork(
        CompanyDefinition company,
        string? requestedCareerId,
        CompanyJob? heldJob,
        out (string Code, string Message)? error)
    {
        if (!string.IsNullOrWhiteSpace(requestedCareerId))
        {
            var requested = company.FindCareer(requestedCareerId);
            if (requested is null)
            {
                error = ("company-career-not-found", $"{company.Name} does not offer career '{requestedCareerId.Trim()}'.");
                return null;
            }
            error = null;
            return requested;
        }

        if (heldJob is not null)
        {
            var held = company.FindCareer(heldJob.CareerId);
            if (held is not null)
            {
                error = null;
                return held;
            }
        }

        if (company.Careers.Length == 1)
        {
            error = null;
            return company.Careers[0];
        }

        error = ("company-career-required", $"Choose a career at {company.Name}.");
        return null;
    }
}
