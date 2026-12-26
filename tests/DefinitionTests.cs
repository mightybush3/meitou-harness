using VehicleFramework.Vehicles;
using Xunit;

namespace MeitouHarness.Tests;

public class DefinitionTests
{
    public static TheoryData<string> Vehicles => [HarnessVehicles.CartId, HarnessVehicles.WagonId];

    private static VehicleDefinition Vehicle(string id) => id == HarnessVehicles.CartId ? HarnessVehicles.Cart() : HarnessVehicles.Wagon();

    [Theory]
    [MemberData(nameof(Vehicles))]
    public void TheFrameworkAcceptsTheDefinition(string id) => Assert.Null(Vehicle(id).Problem());

    [Theory]
    [MemberData(nameof(Vehicles))]
    public void TheHarnessSlotIsRequiredAndStartsEmpty(string id)
    {
        SlotDefinition slot = Assert.Single(Vehicle(id).Slots);
        Assert.True(slot.Required);
        Assert.Null(slot.Stock);
    }

    [Theory]
    [MemberData(nameof(Vehicles))]
    public void ShaftSeatsTakeAnimalsAheadOfTheBodyAndOnlyTheyDo(string id)
    {
        VehicleDefinition d = Vehicle(id);
        var shafts = d.Seats.Where(s => s.Walks).ToList();
        Assert.NotEmpty(shafts);
        Assert.All(shafts, s => Assert.True(s.Animals && !s.Driver && s.Position.Z > d.Size.Z / 2));
        Assert.All(d.Seats.Except(shafts), s => Assert.False(s.Animals));
    }

    [Fact]
    public void EveryHarnessFitsTheSlot()
    {
        SlotDefinition slot = HarnessVehicles.Cart().Slots[0];
        Assert.All(HarnessVehicles.Harnesses, h =>
        {
            Assert.Null(h.Problem());
            Assert.Equal((slot.Kind, slot.Width, slot.Height), (h.Kind, h.Width, h.Height));
            Assert.Equal(0, h.Burn);
        });
    }

    [Fact]
    public void EachKitMakesOneOfOurVehicles() =>
        Assert.Equal([HarnessVehicles.CartId, HarnessVehicles.WagonId], HarnessVehicles.Kits.Select(k => k.Vehicle));
}
