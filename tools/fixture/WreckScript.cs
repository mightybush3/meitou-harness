using System.Numerics;
using MeitouHarness;
using Meitou.Simulation;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using VehicleFramework.Vehicles;

namespace HarnessFixture;

/// <summary>
/// A cart and a wagon, each wrecked standing and at full speed, with a crew, an animal in the shafts, cargo and people standing by:
/// nobody goes down or is wounded, and everybody can walk off. Last a vehicle that is not ours, whose riders the framework still throws:
/// it shows that this check sees somebody go down.
/// </summary>
internal sealed class WreckScript(FixtureLog log) : ITickSystem
{
    /// <summary>A cart of "another mod": ours under another name, with a blast that only knocks out.</summary>
    internal static readonly VehicleDefinition Foreign = HarnessVehicles.Cart() with
    {
        Id = "harness-fixture-cart", Name = "Other mod's cart",
        Blast = new BlastDefinition { Impulse = 0, Blunt = 0, Cut = 0, Damage = 0, Fling = 0, Parts = 0 },
    };

    private static readonly (string Vehicle, bool Moving)[] Rounds =
        [(HarnessVehicles.CartId, false), (HarnessVehicles.CartId, true), (HarnessVehicles.WagonId, false), (HarnessVehicles.WagonId, true),
            (Foreign.Id, false)];

    private const string IronPlates = "42159-gamedata.base", Leather = "2292-gamedata.base";
    private const int Length = 560, Hit = 260, First = 20;

    private int _step, _ground;
    private bool _failed;
    private Vector3 _home;
    private CharacterId _coach, _garru, _near, _far;
    private readonly CharacterId[] _p = new CharacterId[2];
    private readonly Dictionary<CharacterId, (float Flesh, float Least, int Down, Vector3 At)> _seen = [];

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        if (_failed) return;
        try { Run(world, world.SystemOf<VehicleSystem>()!, ++_step); }
        catch (Exception e) { _failed = true; log.Error($"FAIL wreck script stopped at step {_step}: {e}"); }
    }

    private void Run(World world, VehicleSystem vehicles, int step)
    {
        if (step == 5) Cast(world);
        int round = (step - First) / Length, tick = (step - First) % Length;
        if (step < First || round >= Rounds.Length) return;

        (string kind, bool moving) = Rounds[round];
        string name = $"{(kind == Foreign.Id ? "another mod's cart" : kind == HarnessVehicles.CartId ? "cart" : "wagon")} {(moving ? "under way" : "standing")}";
        VehicleId It() => log.Spawned[round];
        (string Name, CharacterId Who)[] riders = kind == HarnessVehicles.WagonId
            ? [("coachman", _coach), ("Garru", _garru), ("passenger 1", _p[0]), ("passenger 2", _p[1])]
            : [("coachman", _coach), ("Garru", _garru)];
        (string Name, CharacterId Who)[] all = [.. riders, ("bystander beside it", _near), ("bystander 4.5 m off", _far)];

        switch (tick)
        {
            case 0:
                if (vehicles.Spawn(world, kind, _home with { Y = world.Walkability.GroundHeight(_home.X, _home.Z, _home.Y) }, 0).IsNone)
                    throw new InvalidOperationException("no room for " + name);
                break;
            case 20:
                CrewScript.Beside(world, vehicles, It(), _coach, 14, 0);
                CrewScript.Fit(world, It(), _coach);
                break;
            case 30:
                CrewScript.Beside(world, vehicles, It(), _garru, 14, 30);
                for (int s = 0; s < riders.Length; s++)
                    if (!vehicles.Seat(world, It(), riders[s].Who, s)) throw new InvalidOperationException($"{riders[s].Name} could not sit");
                world.Commands.Enqueue(new StowVehicleItems(It(), IronPlates, 6) { Tick = world.Tick });
                world.Commands.Enqueue(new StowVehicleItems(It(), Leather, 20) { Tick = world.Tick });
                break;
            case 70 when moving:
                Vector3 goal = _home with { Z = _home.Z + 2500 };
                world.Commands.Enqueue(new MoveOrder([_coach], goal with { Y = world.Walkability.TerrainHeight(goal.X, goal.Z) }) { Tick = world.Tick });
                break;
            case Hit:
                VehicleSnapshot before = Script.View(world, vehicles, It());
                Check($"{name}: ready (speed {before.Speed:F0}, {before.Items} items)", before.Items > 0 && before.Speed > 20 == moving);
                CrewScript.Beside(world, vehicles, It(), _near, 16, 4);
                CrewScript.Beside(world, vehicles, It(), _far, -45, 0);
                _seen.Clear();
                foreach ((_, CharacterId who) in all) _seen[who] = (PersistScript.Flesh(world, who), float.MaxValue, 0, default);
                _ground = world.GroundItems.Count;
                world.Commands.Enqueue(new DamageVehicle(It(), 100000) { Tick = world.Tick });
                break;
            case Hit + 2:
                VehicleSnapshot wreck = Script.View(world, vehicles, It());
                Check($"{name}: destroyed, nobody in a seat", wreck.Destroyed && wreck.Riders.All(r => r.IsNone));
                float[] off = [.. riders.Select(r => Script.Distance(Wagons.Position(world, r.Who), wreck.Position))];
                Check($"{name}: everybody is beside it ({string.Join(' ', off.Select(o => $"{o:F0}"))})", off.All(o => o < 45));
                log.Info($"{name}: {world.GroundItems.Count - _ground} cargo stacks on the ground");
                break;
            // Up again or never down, everybody is told to walk.
            case Hit + 150 when kind != Foreign.Id:
                foreach ((_, CharacterId who) in all) _seen[who] = _seen[who] with { At = Wagons.Position(world, who) };
                Vector3 away = _home with { X = _home.X + 300 };
                world.Commands.Enqueue(new MoveOrder([.. all.Select(a => a.Who)], away with { Y = world.Walkability.TerrainHeight(away.X, away.Z) })
                    { Tick = world.Tick });
                break;
            case Length - 1:
                foreach ((string who, CharacterId id) in all) Report(world, $"{name}: the {who}", id, ours: kind != Foreign.Id, far: id == _far);
                if (kind != Foreign.Id) Check($"{name}: cargo lies on the ground ({world.GroundItems.Count - _ground})", world.GroundItems.Count > _ground);
                vehicles.Remove(world, It());
                break;
        }

        if (tick > Hit)
            foreach ((_, CharacterId who) in all)
            {
                var seen = _seen[who];
                _seen[who] = seen with
                {
                    Least = MathF.Min(seen.Least, PersistScript.Flesh(world, who)),
                    Down = seen.Down + (Script.Cold(world, who).Medical is { Incapacitated: true } ? 1 : 0),
                };
            }
    }

    private void Report(World world, string who, CharacterId id, bool ours, bool far)
    {
        (float flesh, float least, int down, Vector3 at) = _seen[id];
        string told = $"down {down * world.TickSeconds:F1} s, flesh {flesh:F0} -> {least:F0}";
        if (!ours)
        {
            Check($"{who} is knocked out as the framework does it ({told})", down > 0);
            return;
        }

        CharacterCold cold = Script.Cold(world, id);
        Check($"{who} stays up ({told})", down == 0);
        Check($"{who} is not wounded", least >= flesh - 0.5f);
        float walked = Script.Distance(at, Wagons.Position(world, id));
        Check($"{who} is free and walks off when told ({walked:F0})",
            cold is { Riding: null, ModHold: null, InSomething: HeldState.None, IsPlayer: true } && walked > 20);
    }

    private void Cast(World world)
    {
        CharacterTable table = world.Characters;
        var squad = world.Squads.Find(world.Player.Squad)!;
        _coach = squad.Members.OrderBy(m => m.Slot).First(m =>
            table.TryResolveNext(m, out int s) && table.Next[s].Alive
            && table.Cold(s) is { Animal: null, IsPlayer: true, ModHold: null, Inventory: not null, Medical: not { Incapacitated: true } });
        table.TryResolveNext(squad.Leader, out int leader);
        var at = table.Next[leader].Position;
        _home = at with { X = at.X + 100 };
        var population = world.SystemOf<PopulationSystem>()!;
        string record = Script.Cold(world, _coach).RecordId;
        CharacterId Spawn(string what, float x) => population.SpawnIntoPlayerSquad(world, squad.Id, what, new Vector2(at.X + x, at.Z - 20)) is { IsNone: false } id
            ? id : throw new InvalidOperationException("did not spawn: " + what);
        (_p[0], _p[1], _near, _far, _garru) = (Spawn(record, 30), Spawn(record, 34), Spawn(record, 38), Spawn(record, 42), Spawn(Script.GarruCharacter, 60));
    }

    private void Check(string what, bool ok) => log.Info($"{(ok ? "PASS" : "FAIL")} {what}");
}
