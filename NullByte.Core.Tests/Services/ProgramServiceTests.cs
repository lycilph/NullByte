using NullByte.Core.Domain;
using NullByte.Core.Programs;
using NullByte.Core.Services;

namespace NullByte.Core.Tests.Services;

public sealed class ProgramServiceTests
{
    private static (Player Player, ProgramService Service) Create(double money = 1_000)
    {
        var player = new Player(ServerId.New(), money);
        return (player, new ProgramService(player));
    }

    [Fact]
    public void New_player_owns_no_programs()
    {
        var (_, service) = Create();
        Assert.Empty(service.GetOwnedPrograms());
        Assert.Equal(ProgramCatalog.All.Count, service.GetAvailablePrograms().Count);
        Assert.False(service.HasProgram(ProgramCatalog.NetworkMapId));
    }

    [Fact]
    public void Purchase_deducts_price_and_grants_ownership()
    {
        var (player, service) = Create();
        var result = service.Purchase(ProgramCatalog.NetworkMapId);
        Assert.True(result.Succeeded);
        Assert.Equal(ProgramCatalog.All[0].Price, result.Cost);
        Assert.Equal(500, player.Money);
        Assert.True(service.HasProgram(ProgramCatalog.NetworkMapId));
        Assert.Single(service.GetOwnedPrograms());
    }

    [Fact]
    public void Purchasing_an_owned_program_does_not_charge_again()
    {
        var (player, service) = Create();
        Assert.True(service.Purchase(ProgramCatalog.NetworkMapId).Succeeded);
        var money = player.Money;
        var result = service.Purchase(ProgramCatalog.NetworkMapId);
        Assert.False(result.Succeeded);
        Assert.Contains("already own", result.FailureMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(money, player.Money);
    }

    [Fact]
    public void Insufficient_funds_do_not_grant_ownership()
    {
        var (player, service) = Create(499);
        var result = service.Purchase(ProgramCatalog.NetworkMapId);
        Assert.False(result.Succeeded);
        Assert.False(service.HasProgram(ProgramCatalog.NetworkMapId));
        Assert.Equal(499, player.Money);
    }

    [Fact]
    public void Unknown_program_is_rejected_without_charging()
    {
        var (player, service) = Create();
        var result = service.Purchase("not-a-program");
        Assert.False(result.Succeeded);
        Assert.Equal(1_000, player.Money);
        Assert.Empty(service.GetOwnedPrograms());
    }
}
