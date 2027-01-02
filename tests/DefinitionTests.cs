using System.Numerics;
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
        SlotDefinition slot = Vehicle(id).Slots.Single(s => s.Id == HarnessVehicles.Slot);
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

    // It still burns down and blows up (the framework does that only to one with a blast), but harms and fells nobody who stands by.
    [Theory]
    [MemberData(nameof(Vehicles))]
    public void AWreckHurtsNobodyAndKnocksNobodyOut(string id)
    {
        BlastDefinition blast = Assert.IsType<BlastDefinition>(Vehicle(id).Explosion);
        Assert.Equal((0f, 0f, 0f), (blast.Blunt, blast.Cut, blast.Damage));
        Assert.True(blast.Share(0.1f) < blast.KnockOutShare);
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

    private static VehicleDefinition Fitted => HarnessVehicles.Wagon().With(HarnessVehicles.BedSlot, HarnessVehicles.BedSeats);

    private static IEnumerable<SeatDefinition> Passengers => Fitted.Seats.Skip(2);

    // A wagon saved before there were passenger seats has two; the framework drops every rider when the count differs.
    [Fact]
    public void ABareWagonKeepsTheTwoSeatsAnOlderSaveWasMadeWith()
    {
        VehicleDefinition bare = HarnessVehicles.Wagon();
        Assert.Equal(["Coachman", "Shafts"], bare.Seats.Select(s => s.Name));
        Assert.Equal(bare.Seats, Fitted.Seats.Take(2));
    }

    [Fact]
    public void AFittedWagonCarriesFourPassengersWhoDoNothingElse()
    {
        Assert.Null(HarnessVehicles.BedSeats.Problem());
        Assert.Null(Fitted.Problem());
        Assert.Equal(6, Fitted.Seats.Count);
        Assert.All(Passengers, s => Assert.True(!s.Driver && !s.Animals && !s.Walks && s.Clip == "sitting idle"));
        Assert.False(Fitted.Slots.Single(s => s.Id == HarnessVehicles.BedSlot).Required);
        Assert.Equal(2, HarnessVehicles.Cart().Stocked.Seats.Count);
    }

    // The pose is about 8 wide and 11 long (measured on the game's body mesh): inside the side boards, behind the bench, clear of
    // the cargo at the back and of each other.
    [Fact]
    public void PassengersFitTheBed()
    {
        var boxes = Passengers.Select(s => (Left: s.Position.X + 3.4f, Right: s.Position.X - 4.7f,
            Front: s.Position.Z + 4.9f, Back: s.Position.Z - 5.8f, s.Position.Y)).ToList();
        Assert.All(boxes, b => Assert.True(b.Left <= 7.9f && b.Right >= -7.9f && b.Front <= 9.1f && b.Back >= -9.9f && b.Y == -5));
        // Rows may share the space between a front passenger's back and a rear one's feet, never a place.
        Assert.All(Passengers.SelectMany((a, i) => Passengers.Skip(i + 1).Select(b => (a, b))),
            pair => Assert.True(MathF.Abs(pair.a.Position.X - pair.b.Position.X) > 7 || MathF.Abs(pair.a.Position.Z - pair.b.Position.Z) > 8));
    }

    // The framework seats a walker only within its radius and 12 of the middle, and a walk can end 10 short of its point.
    [Fact]
    public void EveryPassengerIsSeatedFromWhereItsWalkEnds()
    {
        float reach = Fitted.Radius + 12;
        Assert.All(Passengers, s => Assert.True(
            new Vector2(Fitted.Size.X / 2 + 5, s.Position.Z).Length() + 10 <= reach, s.Name));
    }

    // Why the harness hitches an animal itself: the framework sits a walker only this near, and the shafts lie further out.
    [Theory]
    [MemberData(nameof(Vehicles))]
    public void TheShaftsLieBeyondTheFrameworksReach(string id)
    {
        VehicleDefinition d = Vehicle(id);
        var shaft = d.Seats.Single(s => s.Walks);
        var point = new Vector2(shaft.Position.X, shaft.Position.Z);
        Assert.True(point.Length() > d.Radius + 12);
        Assert.True(HarnessRules.AtShafts(point - new Vector2(0, 10), point));
        Assert.False(HarnessRules.AtShafts(Vector2.Zero, point));
    }

    [Fact]
    public void EachKitMakesOneOfOurVehicles() =>
        Assert.Equal([HarnessVehicles.CartId, HarnessVehicles.WagonId], HarnessVehicles.Kits.Select(k => k.Vehicle));
}
