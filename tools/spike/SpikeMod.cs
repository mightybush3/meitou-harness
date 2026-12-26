using System.Numerics;
using Meitou.Modding;
using Meitou.Simulation;
using VehicleFramework;
using VehicleFramework.Vehicles;

namespace HarnessSpike;

public sealed class SpikeMod : IMod, IModDataPhase
{
    internal const string WagonId = "harness-spike-wagon";
    internal const string HarnessId = "harness-spike-harness";
    internal const string HarnessSlot = "harness";
    internal const int CoachSeat = 0, ShaftSeat = 1;

    /// <summary>The route B component: an engine with no Burn. Its watts are what "the harness pulls".</summary>
    private static readonly ComponentDefinition Harness = new(HarnessId)
    {
        Name = "Draft harness (spike)",
        Kind = "harness",
        Width = 2,
        Height = 2,
        Weight = 8,
        Value = 500,
        Watts = 1500,
        Burn = 0,
    };

    public void EditData(ModDataContext context) => VehicleComponents.AddRecords(context, [Harness]);

    public void Initialize(ModContext context)
    {
        var framework = context.Dependency<VehicleFrameworkMod>(VehicleFrameworkMod.Id)
            ?? throw new InvalidOperationException("Vehicle Framework is not loaded");
        framework.AddComponent(Harness);
        framework.AddVehicle(Wagon());
        framework.AddListener(new LogListener(context.Log));
        context.AddSystem("harness-spike", _ => new Script(context.Log, context.LogError), SystemAnchor.End);
    }

    private static VehicleDefinition Wagon()
    {
        const float ground = -6, radius = 4, travel = 1.5f, wheelX = 7, axle = 8;
        var rear = new WheelDefinition(new Vector3(wheelX, ground + radius + travel * 0.6f, -axle), radius)
        {
            Travel = travel, Frequency = 3, Damping = 0.5f, Driven = true,
        };
        var front = rear with { Mount = rear.Mount with { Z = axle }, Driven = false, Steers = true };
        return new(WagonId)
        {
            Name = "Spike wagon",
            Size = new Vector3(12, 8, 24),
            Mass = 150,
            DesignLoad = 100,
            Health = 200,
            CentreOfMass = new Vector3(0, -2.5f, 0),
            // No power of its own: everything comes from the harness slot.
            Power = VehiclePower.Engine(0),
            TopSpeed = 60,
            MaxSteer = 0.5f,
            Braking = 30,
            Ground = GroundResponse.Default,
            Wheels = [front, front with { Mount = front.Mount with { X = -wheelX } }, rear, rear with { Mount = rear.Mount with { X = -wheelX } }],
            Slots = [new SlotDefinition(HarnessSlot) { Name = "Harness", Kind = "harness", Width = 2, Height = 2, Required = true, Stock = Harness }],
            Seats =
            [
                new SeatDefinition(new Vector3(0, 2, 8)) { Name = "Coachman", Driver = true, Secured = false, Animals = false },
                new SeatDefinition(new Vector3(0, ground, 24)) { Name = "Shaft", Walks = true, Animals = true, Secured = false },
            ],
        };
    }

    private sealed class LogListener(Action<string> log) : IVehicleListener
    {
        public void Spawned(World world, VehicleSystem vehicles, VehicleId vehicle) => log($"listener Spawned vehicle {vehicle.Value}");

        public void Boarded(World world, VehicleSystem vehicles, VehicleId vehicle, CharacterId character, int seat) =>
            log($"listener Boarded vehicle {vehicle.Value} seat {seat}");

        public void Left(World world, VehicleSystem vehicles, VehicleId vehicle, CharacterId character, int seat) =>
            log($"listener Left vehicle {vehicle.Value} seat {seat}");
    }
}
