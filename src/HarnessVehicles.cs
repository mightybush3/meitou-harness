using System.Numerics;
using VehicleFramework.Vehicles;

namespace MeitouHarness;

/// <summary>A kit item and the vehicle it becomes.</summary>
public sealed record Kit(string Id, string Name, string Vehicle, int Value, float Weight, int Width, int Height, string Description)
{
    /// <summary>What the player is told the vehicle is: "draft cart", "draft wagon".</summary>
    public string VehicleName => Name.Replace(" kit", "").ToLowerInvariant();
}

/// <summary>The two vehicles, their harness components and their kits. Lengths are in units (10 a metre), y up, z forward.</summary>
public static class HarnessVehicles
{
    public const string CartId = "meitou-harness-cart", WagonId = "meitou-harness-wagon", Slot = "meitou-harness",
        BedSlot = "meitou-harness-bed";

    private const string SlotKind = "meitou-harness", BedKind = "meitou-harness-bed";
    private const float WagonDeck = -5;
    private const string ItemMesh = @".\data\items\meshes\Item_Leather.mesh";

    public static readonly Kit CartKit = new("meitou-harness-cart-kit", "Draft cart kit", CartId, 4000, 25, 4, 4,
        "Wheels, an axle and two shafts. Assemble it beside you, fit a draft harness and hitch an animal.");

    public static readonly Kit WagonKit = new("meitou-harness-wagon-kit", "Draft wagon kit", WagonId, 12000, 60, 6, 5,
        "A wagon bed, four wheels and shafts for one animal. Assemble it beside you, fit a draft harness and hitch an animal.");

    public static readonly IReadOnlyList<Kit> Kits = [CartKit, WagonKit];

    /// <summary>An engine that burns nothing: its watts are what the harness lets the animals pull.</summary>
    public static readonly IReadOnlyList<ComponentDefinition> Harnesses =
    [
        .. HarnessRules.Tiers.Select(t => new ComponentDefinition(t.Id)
        {
            Name = t.Name,
            Description = "Fits a draft cart or wagon. A bigger harness pulls harder and needs a bigger animal in the shafts.",
            Kind = SlotKind,
            Width = 3,
            Height = 3,
            Weight = t.Weight,
            Value = t.Value,
            Watts = t.Watts,
            Mesh = ItemMesh,
            PickerCategory = "Meitou Harness",
        }),
    ];

    /// <summary>
    /// The wagon's four passenger places, as a part of the wagon rather than seats of its own: a wagon saved with two seats loads
    /// with two, so the framework puts its riders back, and the part is fitted afterwards (<see cref="HarnessSystem"/>, to a new
    /// wagon too). Seats of the definition would not match the save, and the framework then drops every rider. Passengers sit on the deck: under the canvas there is no room for a chair.
    /// </summary>
    public static readonly ComponentDefinition BedSeats = new("meitou-harness-bed-seats")
    {
        Name = "Wagon bed seats",
        Description = "Room for four passengers on a draft wagon's bed. Part of the wagon.",
        Kind = BedKind,
        Mesh = ItemMesh,
        // +x is the left. The pose reaches further to its right than to its left, hence the uneven x.
        Seats =
        [
            Passenger("Front left", 4.2f, 4.1f), Passenger("Front right", -3, 4.1f),
            Passenger("Rear left", 4.2f, -4), Passenger("Rear right", -3, -4),
        ],
    };

    /// <summary>How far a vehicle reaches from its origin on the ground: its body, or the animals at its shafts.</summary>
    public static float Extent(VehicleDefinition d) =>
        d.Seats.Where(s => s.Walks).Select(s => MathF.Abs(s.Position.Z)).Append(MathF.Max(d.Size.X, d.Size.Z) / 2).Max();

    public static float Extent(string vehicle) => Extent(vehicle == CartId ? Cart() : Wagon());

    private const float Travel = 1.5f;

    // Sizes, wheel hubs and seat feet are the meshes' own (tools/blender/build_handcart.py and build_wagon.py).
    private const float CartGround = -7.5f, WagonGround = -13;

    public static VehicleDefinition Cart()
    {
        var rear = Wheel(new Vector3(5.6f, -3.5f, -0.5f), 4, "meitou_harness_handcart_wheel.mesh") with { Driven = true };
        // The animal bears the front of a two-wheeled cart; a pair of wheels without a mesh stands in for it, so the bed stays level.
        var front = Wheel(new Vector3(4.5f, CartGround + 3, 12), 3, mesh: null) with { Steers = true, Share = 0.35f };
        return Base(CartId, "Draft cart") with
        {
            Size = new Vector3(10, 6, 12),
            Mass = 90,
            DesignLoad = 100,
            Health = 200,
            CentreOfMass = new Vector3(0, -2.5f, 2.5f),
            TopSpeed = 70,
            Parts = [new VehiclePart("meitou_harness_handcart_body.mesh"), new VehiclePart("meitou_harness_handcart_shafts.mesh")],
            Wheels = [.. Pair(rear), .. Pair(front)],
            Seats = [Coachman(new Vector3(0, -2.4f, 3.5f)), Shaft(new Vector3(0, CartGround, 35))],
            Inventory = new InventoryDefinition(20, 20),
        };
    }

    public static VehicleDefinition Wagon()
    {
        VehicleDefinition wagon = Base(WagonId, "Draft wagon");
        var rear = Wheel(new Vector3(10, -8, -10), 5, "meitou_harness_wagon_wheel_rear.mesh") with { Driven = true };
        var front = Wheel(new Vector3(11, -9, 10), 4, "meitou_harness_wagon_wheel_front.mesh") with { Steers = true };
        return wagon with
        {
            Slots = [.. wagon.Slots, new SlotDefinition(BedSlot) { Name = "Bed seats", Kind = BedKind, Draws = false }],
            Size = new Vector3(18, 12, 30),
            Mass = 180,
            DesignLoad = 250,
            Health = 350,
            TopSpeed = 60,
            // More and the front wheels cut into the bed's stakes.
            MaxSteer = 0.35f,
            Parts = [new VehiclePart("meitou_harness_wagon_body.mesh"), new VehiclePart("meitou_harness_wagon_shafts.mesh")],
            Wheels = [.. Pair(rear), .. Pair(front)],
            Seats = [Coachman(new Vector3(0, -5, 12.6f)), Shaft(new Vector3(0, WagonGround, 35))],
            Inventory = new InventoryDefinition(24, 24) { Count = 2 },
        };
    }

    private static VehicleDefinition Base(string id, string name) => new(id)
    {
        Name = name,
        CentreOfMass = new Vector3(0, -2.5f, 0),
        // No power of its own: everything comes from the harness slot.
        Power = VehiclePower.Engine(0),
        MaxSteer = 0.5f,
        Braking = 30,
        Horn = null,
        // An "engine" vehicle explodes when destroyed unless told otherwise; a wooden cart hurts nobody and knocks nobody over. The blast
        // knocks out whoever stands by and gets at least KnockOutShare of it: 1 is only at its very middle. For riders see WreckListener.
        Blast = new BlastDefinition { Impulse = 0, Blunt = 0, Cut = 0, Damage = 0, Fling = 0, Parts = 0, KnockOutShare = 1 },
        Slots = [new SlotDefinition(Slot) { Name = "Harness", Kind = SlotKind, Width = 3, Height = 3, Required = true, Draws = false }],
    };

    /// <summary>A wheel by where its hub rests; the mount lies above by the travel the spring still has to droop.</summary>
    private static WheelDefinition Wheel(Vector3 hub, float radius, string? mesh) =>
        new(hub with { Y = hub.Y + Travel * 0.6f }, radius) { Travel = Travel, Frequency = 3, Damping = 0.5f, Mesh = mesh };

    private static WheelDefinition[] Pair(WheelDefinition left) =>
        [left, left with { Mount = left.Mount with { X = -left.Mount.X }, Mirrored = true }];

    private static SeatDefinition Coachman(Vector3 feet) => new(feet) { Name = "Coachman", Driver = true, Secured = false, Animals = false };

    private static SeatDefinition Passenger(string name, float x, float z) => new(new Vector3(x, WagonDeck, z))
    {
        Name = name,
        Clip = "sitting idle",
        Side = x > 0 ? 1 : -1,
        Secured = false,
        // An open seat takes animals unless told otherwise.
        Animals = false,
    };

    private static SeatDefinition Shaft(Vector3 feet) => new(feet) { Name = "Shafts", Walks = true, Animals = true, Secured = false };
}
