using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class DarkWebViewModelTests
{
    [Fact]
    public void SortByPrice_ProgramsHaveDifferentPricesAndEqualPrices_OrdersByPriceThenName()
    {
        var programs = new[]
        {
            CreateProgram("expensive", "Expensive", 500m),
            CreateProgram("beta", "Beta", 100m),
            CreateProgram("cheap", "Cheap", 50m),
            CreateProgram("alpha", "Alpha", 100m)
        };

        var sorted = ProgramOfferViewModel.SortByPrice(programs).ToArray();

        Assert.Equal(["cheap", "alpha", "beta", "expensive"], sorted.Select(program => program.Id));
    }

    private static ProgramOfferViewModel CreateProgram(string id, string name, decimal price) =>
        new(id, name, string.Empty, price, false, _ => Task.CompletedTask);
}
