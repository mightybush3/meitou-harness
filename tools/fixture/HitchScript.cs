using System.Numerics;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using Meitou.Simulation.Production;
using MeitouHarness;
using VehicleFramework.Vehicles;

namespace HarnessFixture;

/// <summary>
/// Which animals may be hitched on their way past empty shafts: the one ordered there, and the one whose job or crew call names
/// those very shafts; no guard, follower, passer-by or bystander. And who Board with Shift held may move out of a seat. Every case
/// has its own vehicles and characters, in a row of its own, and they all run at once.
/// </summary>
internal sealed class HitchScript(FixtureLog log) : ITickSystem
{
    /// <summary>VF 0.6.0's SeatJobOrder.Each: a seat for each. VF 0.5 gives no job for it by itself.</summary>
    private const int Each = -1;

    /// <summary>A guard animal, let go with the coachman on the bench, and what the coachman does then.</summary>
    private sealed record Follow(string Name, TaskType Job, VehicleId Cart, CharacterId Coach, CharacterId Animal, CharacterId Packer)
    {
        public int Hitched;
        public float Nearest = float.MaxValue;
    }

    private int _step;
    private bool _failed;
    private World _world = null!;
    private VehicleSystem _vehicles = null!;
    private Vector3 _origin;
    private string _person = "";
    private Follow[] _follow = [];
    private VehicleId _first, _named, _closeFirst, _closeNamed, _passed, _stoodAt, _callA, _callB, _pulled, _wagon, _wagon2;
    private CharacterId _going, _goingClose, _passer, _passerCoach, _stander, _standerCoach, _holderA, _holderB,
        _puller, _other, _pullerCoach, _absent, _seated, _absent2, _seated2, _third;

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        if (_failed) return;
        _world = world;
        _vehicles = world.SystemOf<VehicleSystem>()!;
        try { Run(++_step); }
        catch (Exception e) { _failed = true; log.Error($"FAIL hitch script stopped at step {_step}: {e}"); }
    }

    private void Run(int step)
    {
        if (step == 10) Origin();
        if (step == 20) Vehicles();
        if (step < 30) return;
        if (step == 30) Characters();
        foreach (Follow follow in _follow) Watch(follow, step);
        Others(step);
    }

    // The usual pack animal guards or stays close to the coachman.
    private void Watch(Follow f, int step)
    {
        if (step == 40)
        {
            float z = ShaftZ(f.Cart);
            At(f.Cart, f.Coach, 14, 0);
            At(f.Cart, f.Animal, 10, z + 20);
            if (!PermaJobs.Give(Cold(f.Animal), f.Job, PermaJob.OfCharacter(f.Job, f.Coach)))
                throw new InvalidOperationException("job not given: " + f.Job);
            Order(new BoardOrder([f.Coach], f.Cart) { Tick = 0, SeatIndex = 0 });
            Order(new BoardOrder([f.Animal], f.Cart) { Tick = 0, SeatIndex = 1 });
        }

        // Soon after it is hitched: a guard or follower also gets out of the shafts by itself after a while.
        if (step == 100)
        {
            Check($"{f.Name}: ordered to the shafts, it is hitched (riders {Taken(f.Cart, f.Animal)})", Rides(f.Cart, f.Animal, 1));
            Order(new LeaveVehicleOrder([f.Animal]) { Tick = 0 });
        }

        if (step > 102)
        {
            if (Rides(f.Cart, f.Animal, 1)) f.Hitched++;
            else if (step < 1000) f.Nearest = MathF.Min(f.Nearest, FromShafts(f.Cart, f.Animal));
        }

        switch (step)
        {
            case 300:
                Check($"{f.Name}: let go with the coachman on the bench, it stays out ({f.Hitched} ticks hitched)", f.Hitched == 0);
                f.Hitched = 0;
                Order(new LeaveVehicleOrder([f.Coach]) { Tick = 0 });
                break;
            case 500: Order(new MoveOrder([f.Coach], Beside(f.Cart, -30, ShaftZ(f.Cart))) { Tick = 0 }); break;
            case 650: Order(new MoveOrder([f.Coach], Beside(f.Cart, 6, ShaftZ(f.Cart) + 4)) { Tick = 0 }); break;
            case 800: Order(new BoardOrder([f.Coach], f.Cart) { Tick = 0, SeatIndex = 0 }); break;
            case 1000:
                Check($"{f.Name}: the coachman gets out, walks round, stops at the shafts and gets in again; it stays out " +
                    $"({f.Hitched} ticks hitched, {f.Nearest:F0} from the shaft point at the nearest)", f.Hitched == 0);
                Order(new LeaveVehicleOrder([f.Coach]) { Tick = 0 });
                break;
            case 1040:
                At(f.Cart, f.Packer, 16, 0);
                Order(new PackUpCommand([f.Packer], f.Cart) { Tick = 0 });
                break;
            case 1060: Check($"{f.Name}: the cart is packed up", _vehicles.View(_world, f.Cart) is null); break;
        }
    }

    private void Others(int step)
    {
        if (step == 40)
        {
            // Its own job is the shafts of the far cart; the way there leads past the empty ones of the near cart.
            At(_first, _going, 60, ShaftZ(_first));
            Order(new SeatJobOrder([_going], _named, 1) { Tick = 0 });
            At(_closeFirst, _goingClose, 60, ShaftZ(_closeFirst));
            Order(new SeatJobOrder([_goingClose], _closeNamed, 1) { Tick = 0 });

            // A crew call while one animal passes on the player's order, and another only stands at the shafts.
            At(_passed, _passerCoach, 20, -40);
            At(_passed, _passer, 60, ShaftZ(_passed));
            Order(new SeatJobOrder([_passerCoach], _passed, 0) { Tick = 0 });
            At(_stoodAt, _standerCoach, 20, -40);
            Order(new SeatJobOrder([_standerCoach], _stoodAt, 0) { Tick = 0 });

            // Two called carts, Jobs off so that only the call moves the animals; B's animal comes past A's shafts.
            At(_callA, _holderA, 60, ShaftZ(_callA) + 60);
            At(_callA, _holderB, 60, ShaftZ(_callA));
            Order(new SeatJobOrder([_holderA], _callA, 1) { Tick = 0 });
            Order(new SeatJobOrder([_holderB], _callB, 1) { Tick = 0 });

            // One animal pulls, another is named first with Shift held.
            At(_pulled, _pullerCoach, 14, 0);
            At(_pulled, _puller, 10, ShaftZ(_pulled) + 20);
            At(_pulled, _other, 40, ShaftZ(_pulled) + 30);
            Order(new SeatJobOrder([_puller], _pulled, 1) { Tick = 0 });

            // The bench of each wagon is the job of somebody far away.
            Order(new SeatJobOrder([_absent], _wagon, 0) { Tick = 0 });
            Order(new SeatJobOrder([_absent2], _wagon2, 0) { Tick = 0 });
        }

        if (step == 41)
        {
            foreach (CharacterId away in new[] { _holderA, _holderB, _absent, _absent2 }) Orders.SetJobs(Cold(away), false);
            At(_wagon, _absent, 300, 0);
            At(_wagon2, _absent2, 300, 0);
            At(_wagon, _seated, 16, 4);
            At(_wagon2, _seated2, 16, 4);
            At(_wagon2, _third, 22, ShaftZ(_wagon2) + 12);
        }

        if (step == 45) Order(new MoveOrder([_passer], Beside(_passed, -80, ShaftZ(_passed))) { Tick = 0 });
        if (step == 46) At(_stoodAt, _stander, 3, ShaftZ(_stoodAt) + 3);
        if (step == 47)
        {
            Call(_passed);
            Call(_stoodAt);
            At(_callA, _holderA, 60, ShaftZ(_callA) + 60);
            Call(_callA, _callB);
        }

        if (step == 60)
        {
            Order(new SeatJobOrder([_seated], _wagon, Each) { Tick = 0 });
            Order(new SeatJobOrder([_seated2, _third], _wagon2, Each) { Tick = 0 });
        }

        if (step == 300) Order(new SeatJobOrder([_other, _puller, _pullerCoach], _pulled, Each) { Tick = 0 });

        if (step == 70)
        {
            Check($"Board with Shift, one person: the absent holder keeps the bench (holder [{Jobs(_absent)}], other [{Jobs(_seated)}])",
                Has(_absent, _wagon, 0) && !Has(_seated, _wagon, 0) && Jobs(_seated).Length > 0);
            Check($"Board with Shift, a person and an animal: the same (holder [{Jobs(_absent2)}], other [{Jobs(_seated2)}])",
                Has(_absent2, _wagon2, 0) && !Has(_seated2, _wagon2, 0) && Jobs(_seated2).Length > 0 && Has(_third, _wagon2, 1));
        }

        if (step == 320)
            Check($"Board with Shift, another animal named first: the one that pulls keeps the shafts (puller [{Jobs(_puller)}], " +
                $"other [{Jobs(_other)}])", Has(_puller, _pulled, 1) && !Has(_other, _pulled, 1) && Rides(_pulled, _puller, 1));

        if (step != 900) return;
        Check($"an animal passes empty shafts on the way to its own cart's (near cart {Taken(_first, _going)}, own {Taken(_named, _going)})",
            Empty(_first) && Rides(_named, _going, 1));
        Check($"the same with the two carts close together (near cart {Taken(_closeFirst, _goingClose)}, own {Taken(_closeNamed, _goingClose)})",
            Empty(_closeFirst) && Rides(_closeNamed, _goingClose, 1));
        if (CrewCall is null) return;
        Check($"a crew call leaves an animal on the player's order alone ({FromShafts(_passed, _passer):F0} from the shafts)",
            Empty(_passed) && FromShafts(_passed, _passer) > 40);
        Check($"a crew call leaves an animal that only stands at the shafts (riders {Taken(_stoodAt, _stander)})", Empty(_stoodAt));
        Check($"a call for two carts hitches each one's own animal (A {Taken(_callA, _holderA)}, B {Taken(_callB, _holderB)})",
            Rides(_callA, _holderA, 1) && Rides(_callB, _holderB, 1));
    }

    private static Type? CrewCall => typeof(VehicleSystem).Assembly.GetType("VehicleFramework.Vehicles.BoardCrewsOrder");

    private void Call(params VehicleId[] carts)
    {
        if (CrewCall is { } type) Order((SimCommand)Activator.CreateInstance(type, (IReadOnlyList<VehicleId>)carts)!);
    }

    private void Origin()
    {
        var squad = _world.Squads.Find(_world.Player.Squad)!;
        _world.Characters.TryResolveNext(squad.Leader, out int leader);
        var at = _world.Characters.Next[leader].Position;
        _origin = new Vector3(at.X, at.Y, at.Z);
        _person = Script.Cold(_world, squad.Members.OrderBy(m => m.Slot).First(m =>
            _world.Characters.TryResolveNext(m, out int s) && _world.Characters.Cold(s) is { Animal: null, IsPlayer: true })).RecordId;
    }

    private void Vehicles()
    {
        VehicleId Put(int row, float x, string? vehicle = null)
        {
            Vector3 p = _origin + new Vector3(150 + x, 0, 160 * row);
            return _vehicles.Spawn(_world, vehicle ?? HarnessVehicles.CartId,
                p with { Y = _world.Walkability.GroundHeight(p.X, p.Z, p.Y) }, 0);
        }

        _follow =
        [
            new("guard job", TaskType.Bodyguard, Put(0, 0), default, default, default),
            new("stay-close job", TaskType.StayCloseToTarget, Put(1, 0), default, default, default),
        ];
        (_first, _named) = (Put(2, 0), Put(2, -90));
        (_closeFirst, _closeNamed) = (Put(3, 0), Put(3, -14));
        _passed = Put(4, 0);
        _stoodAt = Put(5, 0);
        (_callA, _callB) = (Put(6, 0), Put(6, -90));
        _pulled = Put(7, 0);
        _wagon = Put(8, 0, HarnessVehicles.WagonId);
        _wagon2 = Put(9, 0, HarnessVehicles.WagonId);
    }

    private void Characters()
    {
        var population = _world.SystemOf<PopulationSystem>()!;
        int squad = _world.Squads.Find(_world.Player.Squad)!.Id;
        int spawned = 0;
        CharacterId Spawn(string record)
        {
            var at = new Vector2(_origin.X - 20 - 6 * (spawned % 5), _origin.Z - 20 - 6 * (spawned++ / 5));
            CharacterId id = population.SpawnIntoPlayerSquad(_world, squad, record, at);
            return id.IsNone ? throw new InvalidOperationException("did not spawn: " + record) : id;
        }

        CharacterId Person() => Spawn(_person);
        CharacterId Animal() => Spawn(Script.GarruCharacter);

        _follow = [.. _follow.Select(f => f with { Coach = Person(), Animal = Animal(), Packer = Person() })];
        (_going, _goingClose) = (Animal(), Animal());
        (_passer, _passerCoach) = (Animal(), Person());
        (_stander, _standerCoach) = (Animal(), Person());
        (_holderA, _holderB) = (Animal(), Animal());
        (_puller, _other, _pullerCoach) = (Animal(), Animal(), Person());
        (_absent, _seated) = (Person(), Person());
        (_absent2, _seated2, _third) = (Person(), Person(), Animal());
    }

    private CharacterCold Cold(CharacterId who) => Script.Cold(_world, who);

    private VehicleSnapshot View(VehicleId id) => Script.View(_world, _vehicles, id);

    private float ShaftZ(VehicleId id) => View(id).Definition.Seats[1].Position.Z;

    private void Order(SimCommand command) => _world.Commands.Enqueue(command with { Tick = _world.Tick });

    private void At(VehicleId vehicle, CharacterId who, float x, float z) => CrewScript.Beside(_world, _vehicles, vehicle, who, x, z);

    private Vector3 Beside(VehicleId vehicle, float x, float z)
    {
        VehicleSnapshot view = View(vehicle);
        Vector3 at = view.Position + Vector3.Transform(new Vector3(x, 0, z), view.Rotation);
        return at with { Y = _world.Walkability.TerrainHeight(at.X, at.Z) };
    }

    private float FromShafts(VehicleId vehicle, CharacterId who)
    {
        VehicleSnapshot view = View(vehicle);
        return Script.Distance(Wagons.Position(_world, who), view.Position + Vector3.Transform(view.Definition.Seats[1].Position, view.Rotation));
    }

    private bool Rides(VehicleId vehicle, CharacterId who, int seat) => _vehicles.View(_world, vehicle) is { } v && v.Riders[seat] == who;

    private bool Empty(VehicleId vehicle) => View(vehicle).Riders[1].IsNone;

    private string Taken(VehicleId vehicle, CharacterId animal) =>
        _vehicles.View(_world, vehicle) is { } v
            ? string.Join("", v.Riders.Select(r => r.IsNone ? '.' : r == animal ? 'G' : 'x'))
            : "gone";

    private string Jobs(CharacterId who) => string.Join(",", Cold(who).Jobs.Select(j => j.Site));

    private bool Has(CharacterId who, VehicleId vehicle, int seat) =>
        Cold(who).Jobs.Any(j => j.Site == $"vehicle-seat:{vehicle.Value}:{seat}");

    private void Check(string what, bool ok) => log.Info($"{(ok ? "PASS" : "FAIL")} {what}");
}
