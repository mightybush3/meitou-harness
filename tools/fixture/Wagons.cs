using System.Numerics;
using System.Reflection;
using MeitouHarness;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using VehicleFramework.Vehicles;

namespace HarnessFixture;

/// <summary>What the passenger, old-save and pack-up scripts read of a wagon. Only calls the 0.2.0 build has too.</summary>
internal static class Wagons
{
    internal const string BedSlot = "meitou-harness-bed";

    /// <summary>Whether every rider sits or walks at its seat's point of the vehicle.</summary>
    internal static bool AtTheirSeats(World world, VehicleSnapshot view) =>
        Enumerable.Range(0, view.Riders.Length).Where(s => !view.Riders[s].IsNone).All(s =>
        {
            SeatDefinition seat = view.Definition.Seats[s];
            Vector3 at = view.Position + Vector3.Transform(seat.Position, view.Rotation);
            Vector3 is_ = Position(world, view.Riders[s]);
            float off = seat.Walks ? Script.Distance(at, is_) : Vector3.Distance(at, is_);
            return off < 1.5f;
        });

    internal static Vector3 Position(World world, CharacterId who) =>
        world.Characters.TryResolveNext(who, out int slot) ? world.Characters.Next[slot].Position : throw new InvalidOperationException("character gone");

    /// <summary>The storage grids. The framework shows them to no one else.</summary>
    internal static IEnumerable<Inventory> Grids(VehicleSystem vehicles, VehicleId vehicle)
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        object found = typeof(VehicleSystem).GetMethod("Find", Any)!.Invoke(vehicles, [vehicle])!;
        return (IEnumerable<Inventory>)found.GetType().GetProperty("Inventories", Any)!.GetValue(found)!;
    }

    internal static int Carried(World world, CharacterId who, string record) =>
        Script.Cold(world, who).Inventory!.Searched(carriedBags: true).Count(i => i.Record == record);

    internal static int OnGround(World world, string record) => world.GroundItems.All.Count(g => g.Item.Record == record);
}
