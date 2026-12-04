using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Domain.ValueObjects;

namespace NullByte.Domain.Tests.Infrastructure;

internal static class DomainFactory
{
    public static Server CreateServer(
        string hostname = "home",
        Guid? id = null,
        decimal money = 50,
        decimal maximumMoney = 100) =>
        new(
            new ServerId(id ?? Guid.NewGuid()),
            hostname,
            new Money(money),
            new Money(maximumMoney),
            minimumSecurity: 1,
            security: 1,
            ramGb: 8);

    public static Player CreatePlayer(decimal money = 1_000) => new(new Money(money));
}
