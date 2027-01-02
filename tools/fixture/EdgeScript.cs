using System.Numerics;
using MeitouHarness;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using VehicleFramework.Vehicles;

namespace HarnessFixture;

/// <summary>
/// Boarding and packing up by somebody in a bed and by those a horn has paused, hitching from far off on every side, packing up while
/// an item of the vehicle is on the mouse, and a coachman who falls in a fight with passengers aboard.
/// </summary>
internal sealed class EdgeScript(FixtureLog log) : ITickSystem
{
    private const string IronPlates = "42159-gamedata.base";

    /// <summary>Where the animal is sent from, off the vehicle's middle: front, left, right, front left.</summary>
    private static readonly (string Side, float X, float Z)[] From = [("front", 0, 75), ("left", 60, 0), ("right", -60, 0), ("front left", 45, 45)];

    private const int Walk = 150, FirstHitch = 250, Hitches = 10 * Walk, Held = FirstHitch + Hitches, Fight = Held + 60;

    private int _step;
    private bool _failed, _moved;
    private CharacterId _coach, _garru, _first, _second;
    private Vector3 _stood;

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        if (_failed) return;
        try { Run(world, world.SystemOf<VehicleSystem>()!, ++_step); }
        catch (Exception e) { _failed = true; log.Error($"FAIL edge script stopped at step {_step}: {e}"); }
    }

    private void Run(World world, VehicleSystem vehicles, int step)
    {
        VehicleId Cart() => log.Spawned[0];
        VehicleId Wagon() => log.Spawned[1];
        VehicleSnapshot View(VehicleId id) => Script.View(world, vehicles, id);

        if (step is >= FirstHitch and < FirstHitch + Hitches)
        {
            // Cart then wagon, each from every side, and one order taken back by a stop on each.
            int number = (step - FirstHitch) / Walk, tick = (step - FirstHitch) % Walk;
            VehicleId vehicle = number < 5 ? Cart() : Wagon();
            string name = View(vehicle).Definition.Name.ToLowerInvariant();
            bool stopped = number % 5 == 4;
            (string side, float x, float z) = From[stopped ? 0 : number % 5];
            if (tick == 0)
            {
                CrewScript.Beside(world, vehicles, vehicle, _garru, x, z);
                world.Commands.Enqueue(new BoardOrder([_garru], vehicle) { Tick = world.Tick });
            }
            else if (tick == 3 && stopped) world.Commands.Enqueue(new StopCommand([_garru]) { Tick = world.Tick });
            else if (tick == Walk - 2)
            {
                bool hitched = View(vehicle).Riders[1] == _garru;
                if (stopped) Check($"{name}: a stop on the way leaves the animal unhitched", !hitched);
                else Check($"{name}: an animal sent from the {side} is hitched", hitched);
                if (hitched) vehicles.Unseat(world, _garru);
            }

            return;
        }

        switch (step)
        {
            case 5: Cast(world); break;
            case 20: CrewScript.Assemble(world, _coach, HarnessVehicles.CartKit); break;
            case 30:
                CrewScript.Fit(world, Cart(), _coach);
                Script.Place(world, _first, Wagons.Position(world, _coach) + new Vector3(200, 0, 0));
                break;
            case 40: CrewScript.Assemble(world, _first, HarnessVehicles.WagonKit); break;
            case 60:
                Check($"a new wagon has its combat AI off ({View(Wagon()).CombatStance}), a cart keeps it",
                    View(Wagon()).CombatStance == CombatStance.Off && View(Cart()).CombatStance == CombatStance.Auto);
                Script.Place(world, _first, Wagons.Position(world, _coach));
                break;
            // Not before the new wagon has stopped settling on its wheels: the framework changes no part of a moving vehicle.
            case 66: CrewScript.Fit(world, Wagon(), _coach); break;

            // One order for all, the one in a bed named first. The pause holds the Garru on its way for ten ticks.
            case 70:
                Check("somebody lies down in a bed", world.Fixtures.All.Any(bed => world.Fixtures.EnterBed(world, _second, bed)));
                CrewScript.Beside(world, vehicles, Wagon(), _first, 16, 4);
                CrewScript.Beside(world, vehicles, Wagon(), _coach, -16, 0);
                CrewScript.Beside(world, vehicles, Wagon(), _garru, 0, 75);
                foreach (CharacterId paused in (CharacterId[])[_first, _garru]) Script.Cold(world, paused).ModHold = Script.PauseHold();
                world.Commands.Enqueue(new BoardOrder([_second, _first, _coach, _garru], Wagon()) { Tick = world.Tick });
                break;
            case 80:
                Check("one in a bed stays there and takes no place from the others",
                    Script.Cold(world, _second) is { Riding: null, InSomething: HeldState.Bed } && Array.IndexOf(View(Wagon()).Riders, _coach) >= 2);
                Check("one paused by a horn takes the bench", View(Wagon()).Riders[0] == _first);
                Check("the animal waits while a horn pauses it", View(Wagon()).Riders[1].IsNone);
                Script.Cold(world, _garru).ModHold = null;
                world.TakeMessages();
                world.Commands.Enqueue(new PackUpCommand([_second], Wagon()) { Tick = world.Tick });
                break;
            case 82:
                Said(world, "packing up from a bed is refused", "on their own feet");
                world.Fixtures.LeaveBed(world, _second);
                break;
            case 230:
                Check("an animal a horn paused on its way is hitched", View(Wagon()).Riders[1] == _garru);
                foreach (CharacterId who in (CharacterId[])[_first, _coach, _garru]) vehicles.Unseat(world, who);
                break;

            case Held:
                CrewScript.Beside(world, vehicles, Wagon(), _first, 16, 0);
                CrewScript.Beside(world, vehicles, Wagon(), _second, -16, 0);
                world.Commands.Enqueue(new StowVehicleItems(Wagon(), IronPlates, 1) { Tick = world.Tick });
                break;
            case Held + 3: // the engine lifts from a storage only through its open window
                world.Commands.Enqueue(new OpenContainerOrder([_first], View(Wagon()).Stores.First(s => !s.Ammo).Key) { Tick = world.Tick });
                break;
            case Held + 5:
                Lift(world, vehicles, View(Wagon()).Stores.First(s => !s.Ammo).Key, _first);
                break;
            case Held + 10: PackHeld(world, View(Wagon()).Items, "an item of the storage"); break;
            case Held + 12: Said(world, "packing it is refused", "holding"); break;
            case Held + 15:
                Check("the wagon stays while its item is held", vehicles.View(world, Wagon()) is not null);
                world.Commands.Enqueue(new ReturnHeld { Tick = world.Tick });
                break;
            case Held + 20:
                Check("the item went back into the storage", View(Wagon()).Items == 1);
                foreach (Inventory grid in Wagons.Grids(vehicles, Wagon())) grid.Items.Clear();
                Lift(world, vehicles, View(Wagon()).ComponentsKey, _first);
                break;
            case Held + 25: PackHeld(world, View(Wagon()).Items, "the harness"); break;
            case Held + 27: Said(world, "packing it is refused", "holding"); break;
            case Held + 30: world.Commands.Enqueue(new ReturnHeld { Tick = world.Tick }); break;

            case Fight:
                CrewScript.Beside(world, vehicles, Wagon(), _coach, 16, 4);
                Check("the wagon is manned",
                    vehicles.Seat(world, Wagon(), _coach, 0) && vehicles.Seat(world, Wagon(), _garru, 1)
                    && vehicles.Seat(world, Wagon(), _first, 2) && vehicles.Seat(world, Wagon(), _second, 3));
                break;
            case Fight + 20:
                _stood = View(Wagon()).Position;
                var population = world.SystemOf<PopulationSystem>()!;
                foreach (float side in (float[])[40, -40])
                {
                    CharacterId foe = population.SpawnSandbox(world, Script.Cold(world, _coach).RecordId,
                        new Vector2(_stood.X + side, _stood.Z + 20), player: false, aggro: true);
                    world.GiveOrder(foe, TaskType.MeleeAttack, target: _coach);
                }

                break;
            case Fight + 100: Script.Cold(world, _coach).Medical!.KnockOut(600); break;
            case > Fight + 100 and <= Fight + 400:
                var view = View(Wagon());
                _moved |= view.Riders[0] != _coach && !view.Riders[0].IsNone || Script.Distance(_stood, view.Position) > 10;
                if (step == Fight + 400)
                    Check($"the coachman falls in a fight: no passenger takes the bench, the wagon stays (moved {Script.Distance(_stood, view.Position):F0})",
                        !_moved);
                break;
        }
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
        var population = world.SystemOf<PopulationSystem>()!;
        string record = Script.Cold(world, _coach).RecordId;
        CharacterId Spawn(string what, float x) => population.SpawnIntoPlayerSquad(world, squad.Id, what, new Vector2(at.X + x, at.Z));
        (_first, _second, _garru) = (Spawn(record, 30), Spawn(record, 38), Spawn(Script.GarruCharacter, 60));
    }

    private static void Lift(World world, VehicleSystem vehicles, string site, CharacterId who)
    {
        ItemInstance item = vehicles.Container(world, site)!.Contents!.Items.First(i => i.Record != HarnessVehicles.BedSeats.Id);
        var token = new InventoryItemToken(0, item.Record, item.Section, item.X, item.Y, item.Quantity, item.Quality);
        world.Commands.Enqueue(new LiftItem(who, ItemOwner.AtSite(site), token, item.Quantity) { Tick = world.Tick });
    }

    private void PackHeld(World world, int items, string what)
    {
        Check($"{what} is on the mouse (storage counts {items})", world.Players.Seats.Any(s => s.Held is not null) && items == 0);
        world.TakeMessages();
        world.Commands.Enqueue(new PackUpCommand([_second], log.Spawned[1]) { Tick = world.Tick });
    }

    private void Said(World world, string what, string words)
    {
        string[] said = [.. world.TakeMessages().Where(m => m.Contains("Can't pack up"))];
        foreach (string message in said) log.Info("message: " + message);
        Check(what, said.Length == 1 && said[0].Contains(words));
    }

    private void Check(string what, bool ok) => log.Info($"{(ok ? "PASS" : "FAIL")} {what}");
}
