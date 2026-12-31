using TheUniversim.Archipelago.Core.Progression;
using Xunit;

namespace TheUniversim.Archipelago.Core.Tests;

public class EnergyBudgetTests
{
    [Theory]
    [InlineData(0,0,0)]
    [InlineData(1001,1000,0)]
    [InlineData(200,1000,0)]
    [InlineData(800,1000,0)]
    [InlineData(500,1000,0)]
    [InlineData(801,1000,1)]
    [InlineData(199,1000,-1)]
    [InlineData(1000,1000,100)]
    [InlineData(0,1000,-100)]
    [InlineData(0,103,-20)]
    [InlineData(103,103,20)]
    public void ReservesAreTownWide(int stored,int capacity,int expected)
        => Assert.Equal(expected,EnergyBudget.Plan(stored,capacity));

    [Fact]
    public void OneTransferEveryTenRealSeconds()
    {
        var budget = new EnergyBudget();
        Assert.True(budget.Begin(3));
        Assert.False(budget.Begin(12.99));
        Assert.True(budget.Begin(13));
    }

    [Fact]
    public void PartialWithdrawalCarriesFractionAndUnusedCharge()
    {
        var budget = new EnergyBudget();
        Assert.Equal(100_000_000,budget.Request(1000));
        budget.Received(budget.Request(10),7_750_000);
        Assert.Equal(7,budget.Available(10));
        Assert.Equal(2,budget.Available(2));
        budget.Applied(2);
        Assert.Equal(5,budget.Available(10));
        budget.Applied(5);
        Assert.Equal(250_000,budget.Request(1));
        budget.Received(250_000,250_000);
        budget.Applied(1);
        Assert.Equal(0,budget.Credit);
    }

    [Fact]
    public void NoFreePower()
    {
        var budget = new EnergyBudget();
        budget.Received(1_000_000,0);
        Assert.Throws<ArgumentOutOfRangeException>(()=>budget.Applied(1));
        Assert.Throws<ArgumentOutOfRangeException>(()=>budget.Received(1,2));
        Assert.Throws<ArgumentOutOfRangeException>(()=>budget.Received(1,-1));
        Assert.Equal(0,budget.Available(1));
    }
}
