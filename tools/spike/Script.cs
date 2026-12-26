using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using VehicleFramework.Vehicles;

namespace HarnessSpike;

/// <summary>
/// The scripted scenario, one step per tick on the serial inputs phase. Each phase orders the coachman 600 units away and reports
/// how far the wagon got. The gate is route B's whole rule: a harness wagon with nobody in the shaft has no goal.
/// </summary>
internal sealed class Script(Action<string> log, Action<string> logError) : ITickSystem
{
    private const string GarruCharacter = "42201-rebirth.mod";

    /// <summary>Displacement (units) below which a phase counts as "did not move": settling on the wheels stays under it.</summary>
    private const float Still = 10;

    private int _step;
    private bool _gate, _failed;
    private CharacterId _coach, _garru;
    private VehicleId _wagon;
    private Vector3 _from;
    private float _heading = 1;

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        if (_failed) return;
        try
        {
            VehicleSystem vehicles = world.SystemOf<VehicleSystem>() ?? throw new InvalidOperationException("no VehicleSystem");
            Run(world, vehicles, ++_step);
            if (_gate) Gate(world, vehicles);
        }
        catch (Exception e)
        {
            _failed = true;
            logError($"FAIL script stopped at step {_step}: {e}");
        }
    }

    private void Gate(World world, VehicleSystem vehicles)
    {
        if (vehicles.View(world, _wagon) is { Goal: not null } view && view.Riders[SpikeMod.ShaftSeat].IsNone)
            vehicles.DriveTo(_wagon, null);
    }

    private void Run(World world, VehicleSystem vehicles, int step)
    {
        switch (step)
        {
            case 5: Cast(world); break;
            case 60: Spawn(world, vehicles); break;

            case 120: Drive(world, vehicles); break;
            case 320: Report(world, vehicles, "P1 control: fitted, shaft empty, no gate", moved: true); vehicles.DriveTo(_wagon, null); _gate = true; break;

            case 420: Drive(world, vehicles); break;
            case 620: Report(world, vehicles, "P2 gate: fitted, shaft empty", moved: false); break;

            case 630: Board(world); break;
            case 830: Drive(world, vehicles); break;
            case 930: Report(world, vehicles, "P3 gate: fitted, Garru in the shaft", moved: true); LogGarru(world, vehicles); break;

            // An ordered exit: VF holds it until the vehicle slows, so the puller cannot be ordered out at speed.
            case 931: world.Commands.Enqueue(new LeaveVehicleOrder([_garru]) { Tick = world.Tick }); break;
            case 970: LogOrderedExit(world, vehicles); break;
            // A forced loss of the puller mid-drive (what a knock-down does to a walking seat), through the public Unseat.
            case 971: vehicles.Unseat(world, _garru); break;
            case 1040: _from = Position(world, vehicles); break;
            case 1140: Report(world, vehicles, "P4 gate: puller lost mid-drive (measured from 70 ticks later)", moved: false); break;

            // The player's own paths: the component out into the coachman's inventory, later back in from it.
            case 1150:
                world.Commands.Enqueue(new RemoveComponent(_wagon, SpikeMod.HarnessSlot) { Character = _coach, Tick = world.Tick });
                _gate = false;
                Board(world);
                break;
            case 1400: Drive(world, vehicles); break;
            case 1500: Report(world, vehicles, "P5 no component, Garru in the shaft, no gate", moved: false); break;

            case 1510:
                world.Commands.Enqueue(new InstallComponent(_wagon, SpikeMod.HarnessSlot) { Character = _coach, Item = SpikeMod.HarnessId, Tick = world.Tick });
                _gate = true;
                break;
            case 1530: Drive(world, vehicles); break;
            case 1730: Report(world, vehicles, "P6 gate: component reinstalled, Garru in the shaft", moved: true); LogGarru(world, vehicles); break;
        }
    }

    private void LogOrderedExit(World world, VehicleSystem vehicles)
    {
        var view = View(world, vehicles);
        log($"INFO ordered exit, 39 ticks after the order while driving: shaft={(view.Riders[SpikeMod.ShaftSeat].IsNone ? "empty" : "still taken")}, speed {view.Speed:F1}");
    }

    private void Cast(World world)
    {
        var table = world.Characters;
        var squad = world.Squads.Find(world.Player.Squad) ?? throw new InvalidOperationException("no player squad");
        var at = table.TryResolveNext(squad.Leader, out int leader) ? table.Next[leader].Position : throw new InvalidOperationException("no leader");

        _coach = squad.Members.OrderBy(m => m.Slot).FirstOrDefault(m =>
            table.TryResolveNext(m, out int s) && table.Next[s].Alive
            && table.Cold(s) is { Animal: null, IsPlayer: true, ModHold: null, Medical: not { Incapacitated: true } });
        if (_coach.IsNone) throw new InvalidOperationException("no free player character to drive (the leader rides under Kenshi Ride)");

        var population = world.SystemOf<PopulationSystem>() ?? throw new InvalidOperationException("no PopulationSystem");
        _garru = population.SpawnIntoPlayerSquad(world, squad.Id, GarruCharacter, new Vector2(at.X + 60, at.Z));
        if (_garru.IsNone) throw new InvalidOperationException("the Garru did not spawn");
        log($"cast: coachman slot {_coach.Slot}, fresh Garru slot {_garru.Slot}");
    }

    private void Spawn(World world, VehicleSystem vehicles)
    {
        var at = Character(world, _garru) + new Vector3(0, 0, 40);
        _wagon = vehicles.Spawn(world, SpikeMod.WagonId, at, yaw: 0);
        if (_wagon.IsNone) throw new InvalidOperationException("Spawn returned VehicleId.None");
        if (!vehicles.Seat(world, _wagon, _coach, SpikeMod.CoachSeat)) throw new InvalidOperationException("the coachman could not sit");
        var view = View(world, vehicles);
        log($"spawned wagon {_wagon.Value}: operable={view.Operable} watts={view.Definition.Power.Watts:F0} topSpeed={view.Definition.TopSpeed:F0} burn={view.Definition.Burn}");
    }

    private void Board(World world) => world.Commands.Enqueue(new BoardOrder([_garru], _wagon) { SeatIndex = SpikeMod.ShaftSeat, Tick = world.Tick });

    /// <summary>The player's own order: a MoveOrder to the seated driver, alternately north and south to stay on known ground.</summary>
    private void Drive(World world, VehicleSystem vehicles)
    {
        _from = Position(world, vehicles);
        float z = _from.Z + 600 * _heading;
        _heading = -_heading;
        world.Commands.Enqueue(new MoveOrder([_coach], new Vector3(_from.X, world.Walkability.TerrainHeight(_from.X, z), z)) { Tick = world.Tick });
    }

    private void Report(World world, VehicleSystem vehicles, string phase, bool moved)
    {
        var view = View(world, vehicles);
        float distance = Vector2.Distance(new(_from.X, _from.Z), new(view.Position.X, view.Position.Z));
        bool ok = moved ? distance > 5 * Still : distance < Still;
        log($"{(ok ? "PASS" : "FAIL")} {phase}: moved {distance:F1} (expected {(moved ? "movement" : "none")}), " +
            $"speed {view.Speed:F1}, goal {(view.Goal is null ? "none" : "set")}, operable={view.Operable}, " +
            $"missing=[{string.Join(",", view.Missing.Select(s => s.Id))}], shaft={(view.Riders[SpikeMod.ShaftSeat].IsNone ? "empty" : "taken")}, watts={view.Watts:F0}");
    }

    private void LogGarru(World world, VehicleSystem vehicles)
    {
        var view = View(world, vehicles);
        bool seated = world.Characters.TryResolveNext(_garru, out int slot) && world.Characters.Cold(slot)?.Riding is { } seat
            && seat.Vehicle == _wagon && seat.Seat == SpikeMod.ShaftSeat;
        var seatPoint = view.Position + Vector3.Transform(view.Definition.Seats[SpikeMod.ShaftSeat].Position, view.Rotation);
        var garru = Character(world, _garru);
        log($"Garru: in shaft seat={seated}, passive={view.Passive[SpikeMod.ShaftSeat]}, " +
            $"horizontal gap to seat point {Vector2.Distance(new(garru.X, garru.Z), new(seatPoint.X, seatPoint.Z)):F1}");
    }

    private VehicleSnapshot View(World world, VehicleSystem vehicles) =>
        vehicles.View(world, _wagon) ?? throw new InvalidOperationException("the wagon is gone");

    private Vector3 Position(World world, VehicleSystem vehicles) => View(world, vehicles).Position;

    private static Vector3 Character(World world, CharacterId id) =>
        world.Characters.TryResolveNext(id, out int slot) ? world.Characters.Next[slot].Position : throw new InvalidOperationException("character gone");
}
