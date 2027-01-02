using MeitouHarness;
using Meitou.Simulation;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using VehicleFramework.Vehicles;

namespace HarnessFixture;

/// <summary>
/// Seats given as jobs, as Board with Shift held gives them for several characters at once (VF 0.6.0): nobody may get the shafts as
/// its job but the animal, or it moves back there whenever the mod has moved it to the bed. Then the crew is called back.
/// </summary>
internal sealed class JobsScript(FixtureLog log) : ITickSystem
{
    /// <summary>VF 0.6.0's SeatJobOrder.Each: a seat for each. VF 0.5 gives no job for it by itself.</summary>
    private const int Each = -1;

    private int _step;
    private bool _failed;
    private CharacterId _coach, _garru;
    private readonly CharacterId[] _p = new CharacterId[4];
    private string _seats = "";
    private int _moves, _inShafts;

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        if (_failed) return;
        try { Run(world, world.SystemOf<VehicleSystem>()!, ++_step); }
        catch (Exception e) { _failed = true; log.Error($"FAIL jobs script stopped at step {_step}: {e}"); }
    }

    private void Run(World world, VehicleSystem vehicles, int step)
    {
        VehicleId Wagon() => log.Spawned[0];
        VehicleSnapshot View() => Script.View(world, vehicles, Wagon());
        VehicleSnapshot Cart() => Script.View(world, vehicles, log.Spawned[1]);

        switch (step)
        {
            case 5: Cast(world); break;
            case 20: CrewScript.Assemble(world, _coach, HarnessVehicles.WagonKit); break;
            case 30: CrewScript.Fit(world, Wagon(), _coach); break;
            case 40:
                CrewScript.Beside(world, vehicles, Wagon(), _coach, 16, 4);
                CrewScript.Beside(world, vehicles, Wagon(), _p[0], 20, 2);
                CrewScript.Beside(world, vehicles, Wagon(), _p[1], -20, 2);
                CrewScript.Beside(world, vehicles, Wagon(), _garru, 22, 18);
                // The animal named last: as a selection may name them.
                world.Commands.Enqueue(new SeatJobOrder([_coach, _p[0], _p[1], _garru], Wagon(), Each) { Tick = world.Tick });
                break;
            case 450: _seats = Taken(View()); break;
            case > 450 and < 750:
                if (Taken(View()) != _seats) { _seats = Taken(View()); _moves++; }
                if (new[] { _coach, _p[0], _p[1] }.Contains(View().Riders[1])) _inShafts++;
                break;
            case 750:
                Check($"Board with Shift: the animal pulls, the people sit (riders {Taken(View())})", Seated(View()));
                Check($"nobody changes seats by itself ({_moves} changes, {_inShafts} ticks with a person in the shafts)",
                    _moves == 0 && _inShafts == 0);
                world.Commands.Enqueue(new LeaveVehicleOrder([_coach, _p[0], _p[1], _garru]) { Tick = world.Tick });
                break;
            case 800:
                world.Commands.Enqueue(new BoardCrewsOrder([Wagon()]) { Tick = world.Tick });
                break;
            case 1200:
                Check($"the crew called back sits as before (riders {Taken(View())})", Seated(View()));
                // A cart has no bed: the second person must not become its puller.
                CrewScript.Assemble(world, _p[2], HarnessVehicles.CartKit);
                break;
            case 1220: CrewScript.Fit(world, log.Spawned[1], _p[2]); break;
            case 1240:
                CrewScript.Beside(world, vehicles, log.Spawned[1], _p[2], 10, 0);
                CrewScript.Beside(world, vehicles, log.Spawned[1], _p[3], -10, 0);
                world.Commands.Enqueue(new SeatJobOrder([_p[2], _p[3]], log.Spawned[1], Each) { Tick = world.Tick });
                _inShafts = 0;
                break;
            case > 1240 and < 1700:
                if (!Cart().Riders[1].IsNone) _inShafts++;
                break;
            case 1700:
                Check($"two people and no animal on a cart: one drives, nobody takes the shafts ({_inShafts} ticks)",
                    Cart().Riders[0] == _p[2] && _inShafts == 0);
                break;

            // The crew is called with the animal's Jobs switch off: it walks on an order then, not on its job.
            case 1710:
                Orders.SetJobs(Script.Cold(world, _garru), false);
                world.Commands.Enqueue(new LeaveVehicleOrder([_garru]) { Tick = world.Tick });
                break;
            case 1760: world.Commands.Enqueue(new BoardCrewsOrder([Wagon()]) { Tick = world.Tick }); break;
            case 2150:
                Check($"called back with Jobs off, the animal is hitched (riders {Taken(View())})", Seated(View()));
                break;
        }
    }

    private bool Seated(VehicleSnapshot view) => view.Riders[1] == _garru
        && new[] { _coach, _p[0], _p[1] }.All(who => Array.IndexOf(view.Riders, who) is 0 or >= 2);

    private string Taken(VehicleSnapshot view) =>
        string.Join("", view.Riders.Select(r => r.IsNone ? '.' : r == _coach ? 'C' : r == _garru ? 'G' : (char)('1' + Array.IndexOf(_p, r))));

    private void Cast(World world)
    {
        CharacterTable table = world.Characters;
        var squad = world.Squads.Find(world.Player.Squad)!;
        _coach = squad.Members.OrderBy(m => m.Slot).First(m =>
            table.TryResolveNext(m, out int s) && table.Next[s].Alive
            && table.Cold(s) is { Animal: null, IsPlayer: true, ModHold: null, Inventory: not null, Medical: not { Incapacitated: true } });
        table.TryResolveNext(squad.Leader, out int leader);
        var at = table.Next[leader].Position;
        var population = world.SystemOf<PopulationSystem>()!;
        string record = Script.Cold(world, _coach).RecordId;
        for (int i = 0; i < _p.Length; i++)
        {
            _p[i] = population.SpawnIntoPlayerSquad(world, squad.Id, record, new System.Numerics.Vector2(at.X + 30 + i * 4, at.Z));
            if (_p[i].IsNone) throw new InvalidOperationException("did not spawn: " + record);
        }

        _garru = population.SpawnIntoPlayerSquad(world, squad.Id, Script.GarruCharacter, new System.Numerics.Vector2(at.X + 60, at.Z));
    }

    private void Check(string what, bool ok) => log.Info($"{(ok ? "PASS" : "FAIL")} {what}");
}
