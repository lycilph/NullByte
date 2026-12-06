using NullByte.Domain.Gameplay;
using NullByte.Domain.Tests.Infrastructure;

namespace NullByte.Domain.Tests.Gameplay;

public sealed class HackMechanicsTests
{
    [Fact]
    public void Complete_SuccessfulAttempt_TransfersConfiguredShareAndRaisesSecurity()
    {
        var player = DomainFactory.CreatePlayer(money: 10);
        var server = DomainFactory.CreateServer(money: 100);
        var configuration = new HackConfiguration(
            TimeSpan.FromSeconds(3), 0.8, 0.25m, 0.2);

        var outcome = HackMechanics.Complete(player, server, configuration, 0.5);

        Assert.True(outcome.Succeeded);
        Assert.Equal(25m, outcome.MoneyTransferred);
        Assert.Equal(35m, player.Money);
        Assert.Equal(75m, server.Money);
        Assert.Equal(1.2, server.Security, 10);
        Assert.Equal(1.2, outcome.SecurityAfter, 10);
    }

    [Fact]
    public void Complete_UnsuccessfulAttempt_DoesNotTransferMoneyButRaisesSecurity()
    {
        var player = DomainFactory.CreatePlayer(money: 10);
        var server = DomainFactory.CreateServer(money: 100);
        var configuration = new HackConfiguration(
            TimeSpan.FromSeconds(3), 0.5, 0.25m, 0.2);

        var outcome = HackMechanics.Complete(player, server, configuration, 0.9);

        Assert.False(outcome.Succeeded);
        Assert.Equal(0m, outcome.MoneyTransferred);
        Assert.Equal(10m, player.Money);
        Assert.Equal(100m, server.Money);
        Assert.Equal(1.2, server.Security, 10);
    }

    [Fact]
    public void Complete_EmptyServer_SuccessDoesNotCreateMoney()
    {
        var player = DomainFactory.CreatePlayer(money: 10);
        var server = DomainFactory.CreateServer(money: 0);
        var configuration = new HackConfiguration(
            TimeSpan.FromSeconds(3), 1, 0.25m, 0.1);

        var outcome = HackMechanics.Complete(player, server, configuration, 0);

        Assert.True(outcome.Succeeded);
        Assert.Equal(0m, outcome.MoneyTransferred);
        Assert.Equal(10m, player.Money);
        Assert.Equal(0m, server.Money);
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Complete_InvalidRandomRoll_ThrowsArgumentOutOfRangeException(double roll)
    {
        var player = DomainFactory.CreatePlayer();
        var server = DomainFactory.CreateServer();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            HackMechanics.Complete(player, server, HackConfiguration.Default, roll));
    }

    [Fact]
    public void HackConfiguration_InvalidValues_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new HackConfiguration(TimeSpan.Zero, 0.5, 0.1m, 0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new HackConfiguration(TimeSpan.FromSeconds(1), 1.1, 0.1m, 0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new HackConfiguration(TimeSpan.FromSeconds(1), 0.5, -0.1m, 0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new HackConfiguration(TimeSpan.FromSeconds(1), 0.5, 0.1m, double.NaN));
    }
}
