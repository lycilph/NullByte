using NullByte.Core.Runtime;

namespace NullByte.Core.Gameplay.Companies;

internal static class CompanyFeatureRegistration
{
    public static void Register(GameHandlerRegistry registry)
    {
        registry.RegisterCommand<ApplyForCompanyCommand, CompanyEmploymentResult>(
            new DelegateCommandHandler<ApplyForCompanyCommand, CompanyEmploymentResult>(CompanyHandlers.Handle));
        registry.RegisterCommand<StartCompanyWorkCommand, CompanyWorkStartResult>(
            new DelegateCommandHandler<StartCompanyWorkCommand, CompanyWorkStartResult>(CompanyHandlers.Handle));
    }
}
