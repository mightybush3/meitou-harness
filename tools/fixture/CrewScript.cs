using System.Numerics;
using MeitouHarness;
using Meitou.Simulation;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using Meitou.Simulation.Production;
using VehicleFramework.Vehicles;

namespace HarnessFixture;

/// <summary>Passengers with the framework's own orders, what happens to them, and packing up.</summary>
internal sealed class CrewScript(FixtureLog log) : ITickSystem
{
    private const string IronPlates = "42159-gamedata.base";

    private int _step;
    private bool _failed;
    private CharacterId _coach, _garru;
    private readonly CharacterId[] _p = new CharacterId[5];
    private Vector3 _from;
    private int _kits, _harnesses, _seat2, _seat3, _down;
    private float[] _flesh = [];

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        if (_failed) return;
        try { Run(world, world.SystemOf<VehicleSystem>()!, ++_step); }
        catch (Exception e) { _failed = true; log.Error($"FAIL crew script stopped at step {_step}: {e}"); }
    }

    private void Run(World world, VehicleSystem vehicles, int step)
    {
        VehicleId Wagon() => log.Spawned[0];
        VehicleSnapshot View() => Script.View(world, vehicles, Wagon());
        bool Riding(CharacterId who) => Script.Cold(world, who).Riding is not null;
        bool Bed(params int[] people) => people.All(i => Array.IndexOf(View().Riders, _p[i]) >= 2);

        switch (step)
        {
            case 5: Cast(world); break;
            case 20: Assemble(world, _coach, HarnessVehicles.WagonKit); break;
            case 30: Fit(world, Wagon(), _coach); break;
            case 40:
                Check("a new wagon has six seats", View().Riders.Length == 6 && View().Definition.Installed.ContainsKey(Wagons.BedSlot));
                var site = View().ComponentsKey;
                Fixture(world, vehicles, site, out Inventory parts);
                ItemInstance seats = parts.Items.Single(i => i.Section == Wagons.BedSlot);
                string? refusal = ((IContainerSource)world.SystemsOf<IContainerSource>().Single(s => s.GetType().Name == "HarnessSystem"))
                    .Refuses(world, new ContainerSectionAsk(world.Tick, site, new ContainerSection(Wagons.BedSlot, 1, 1), seats, _coach, StorageUse.Take, null));
                Check($"the seats cannot be dragged out of the wagon ({refusal})", refusal is not null);
                Beside(world, vehicles, Wagon(), _coach, 16, 4);
                for (int i = 0; i < 4; i++) Beside(world, vehicles, Wagon(), _p[i], i % 2 == 0 ? 20 : -20, i < 2 ? 2 : -8);
                Beside(world, vehicles, Wagon(), _garru, 22, 18);
                world.TakeMessages();
                // One order for all, the animal named last: as the right click on the wagon with all of them selected.
                world.Commands.Enqueue(new BoardOrder([_coach, _p[0], _p[1], _p[2], _p[3], _garru], Wagon()) { Tick = world.Tick });
                break;

            case 400:
                Check("group order: the coachman drives and the Garru is in the shafts", View().Riders[0] == _coach && View().Riders[1] == _garru);
                Check($"group order: four people on the bed (riders {Taken(View())})", Bed(0, 1, 2, 3));
                Check("every rider is at its seat", Wagons.AtTheirSeats(world, View()));
                Check("passengers sit on the deck", Enumerable.Range(0, 4).All(i => Script.Cold(world, _p[i]).ModClip?.Name == "sitting idle"));
                Beside(world, vehicles, Wagon(), _p[4], 16, -4);
                world.Commands.Enqueue(new BoardOrder([_p[4]], Wagon()) { Tick = world.Tick });
                world.Commands.Enqueue(new BoardOrder([_p[4], _p[0]], Wagon()) { Tick = world.Tick });
                break;
            case 450:
                Check("a full wagon takes nobody more, and nobody swaps places", !Riding(_p[4]) && Bed(0, 1, 2, 3) && View().Riders[0] == _coach);
                _from = View().Position;
                Move(world, [_coach, _p[0], _p[1], _p[2], _p[3]]);
                break;
            case 560:
                Check($"move order to all aboard: it drives ({Script.Distance(_from, View().Position):F0}), the passengers stay",
                    Script.Distance(_from, View().Position) > 30 && Bed(0, 1, 2, 3) && Wagons.AtTheirSeats(world, View()));
                world.TakeMessages();
                world.Commands.Enqueue(new PackUpCommand([_p[4]], Wagon()) { Tick = world.Tick });
                break;
            case 562:
                Said(world, "packing a moving wagon is refused", "still moving");
                world.Commands.Enqueue(new StopVehicle(Wagon()) { Tick = world.Tick });
                break;

            case 700:
                (_seat2, _seat3) = (Array.IndexOf(View().Riders, _p[2]), Array.IndexOf(View().Riders, _p[3]));
                world.Commands.Enqueue(new LeaveVehicleOrder([_p[2], _p[3]]) { Tick = world.Tick });
                break;
            case 730:
                Check("two told to get out do, the others stay", !Riding(_p[2]) && !Riding(_p[3]) && Bed(0, 1) && View().Riders[0] == _coach);
                Check("they stand beside the wagon", new[] { _p[2], _p[3] }.All(p => Script.Distance(Wagons.Position(world, p), View().Position) is > 9 and < 30));
                // As the Board menu does it, one seat picked for one person: each takes the other's old place.
                world.Commands.Enqueue(new BoardOrder([_p[2]], Wagon()) { SeatIndex = _seat3, Tick = world.Tick });
                world.Commands.Enqueue(new BoardOrder([_p[3]], Wagon()) { SeatIndex = _seat2, Tick = world.Tick });
                break;
            case 950:
                Check($"each boards the seat picked for it (riders {Taken(View())})",
                    View().Riders[_seat3] == _p[2] && View().Riders[_seat2] == _p[3] && Bed(0, 1, 2, 3));
                world.TakeMessages();
                Beside(world, vehicles, Wagon(), _p[4], 16, 0);
                world.Commands.Enqueue(new PackUpCommand([_p[4]], Wagon()) { Tick = world.Tick });
                break;
            case 952:
                Said(world, "packing a hitched wagon is refused", "still hitched");
                Script.Cold(world, _p[0]).Medical!.KnockOut(600);
                break;
            case 990:
                Check("a passenger knocked out stays in its place", Bed(0));
                Script.Cold(world, _p[1]).Medical!.Kill();
                break;
            case 1030:
                Check("a passenger who dies is put out, the others stay", !Riding(_p[1]) && Bed(0, 2, 3) && !View().Riders.Contains(_p[1]));
                Script.Cold(world, _coach).Medical!.KnockOut(20);
                Script.Cold(world, _garru).Medical!.KnockOut(600);
                break;
            case 1070:
                Check("the coachman down stays on the bench, the animal down leaves the shafts, the passengers stay",
                    View().Riders[0] == _coach && View().Riders[1].IsNone && Bed(0, 2, 3) && View().Goal is null);
                Beside(world, vehicles, Wagon(), _p[4], 16, 0);
                _flesh = [.. new[] { _coach, _p[0], _p[2], _p[3] }.Select(p => PersistScript.Flesh(world, p))];
                world.Commands.Enqueue(new DamageVehicle(Wagon(), 100000) { Tick = world.Tick });
                break;
            case > 1070 and < 1200:
                if (new[] { _p[2], _p[3], _p[4] }.Any(p => Script.Cold(world, p).Medical is { Incapacitated: true })) _down++;
                break;
            case 1200:
                Check($"the wreck knocks out neither the passengers who were awake nor somebody beside it ({_down} ticks)", _down == 0);
                float lies = Script.Distance(Wagons.Position(world, _p[0]), View().Position);
                Check($"one who was down already lies beside the wreck ({lies:F0})", lies is > 9 and < 30 &&
                    Script.Cold(world, _p[0]) is { Medical.Incapacitated: true, ModHold: null, InSomething: HeldState.None, CarriedBy.IsNone: true });
                Check("a destroyed wagon has nobody in it", View().Destroyed && View().Riders.All(r => r.IsNone)
                    && new[] { _coach, _p[0], _p[2], _p[3] }.All(p => !Riding(p)));
                float[] flesh = [.. new[] { _coach, _p[0], _p[2], _p[3] }.Select(p => PersistScript.Flesh(world, p))];
                Check($"the wreck wounds neither coachman nor passengers ({string.Join(' ', _flesh.Zip(flesh, (b, a) => $"{b:F0}->{a:F0}"))})",
                    flesh.Zip(_flesh).All(f => f.First >= f.Second - 0.5f));
                Beside(world, vehicles, Wagon(), _p[4], 16, 0);
                world.TakeMessages();
                world.Commands.Enqueue(new PackUpCommand([_p[4]], Wagon()) { Tick = world.Tick });
                break;
            case 1202:
                Said(world, "a wreck is not packed up", "wrecked");
                vehicles.Remove(world, Wagon());
                break;

            case 1810:
                Assemble(world, _p[4], HarnessVehicles.CartKit);
                break;
            case 1820: Fit(world, log.Spawned[1], _p[4]); break;
            case 1830:
                Check("a person may still stand in the shafts of a hand cart", vehicles.Seat(world, log.Spawned[1], _p[3], 1));
                world.Commands.Enqueue(new StowVehicleItems(log.Spawned[1], IronPlates, 3) { Tick = world.Tick });
                Beside(world, vehicles, log.Spawned[1], _p[4], 10, 0);
                break;
            case 1840:
                world.TakeMessages();
                world.Commands.Enqueue(new PackUpCommand([_p[4]], log.Spawned[1]) { Tick = world.Tick });
                break;
            case 1842:
                Said(world, "a cart with a person in its shafts is not packed up", "somebody is in it");
                vehicles.Unseat(world, _p[3]);
                Beside(world, vehicles, log.Spawned[1], _p[4], 10, 0);
                world.Commands.Enqueue(new PackUpCommand([_p[4]], log.Spawned[1]) { Tick = world.Tick });
                break;
            case 1844:
                Said(world, "a cart with cargo is not packed up", "items in it");
                foreach (Inventory grid in Wagons.Grids(vehicles, log.Spawned[1])) grid.Items.Clear();
                break;
            case 1860:
                _kits = Wagons.Carried(world, _p[4], HarnessVehicles.CartKit.Id) + Wagons.Carried(world, _p[3], HarnessVehicles.CartKit.Id);
                Beside(world, vehicles, log.Spawned[1], _p[4], 10, 0);
                Beside(world, vehicles, log.Spawned[1], _p[3], -10, 0);
                // Two people in one order, and a second order as a double click or another player sends.
                world.Commands.Enqueue(new PackUpCommand([_p[4], _p[3]], log.Spawned[1]) { Tick = world.Tick });
                world.Commands.Enqueue(new PackUpCommand([_p[3]], log.Spawned[1]) { Tick = world.Tick });
                break;
            case 1863:
                Check("the empty cart is gone", vehicles.View(world, log.Spawned[1]) is null);
                int kits = Wagons.Carried(world, _p[4], HarnessVehicles.CartKit.Id) + Wagons.Carried(world, _p[3], HarnessVehicles.CartKit.Id)
                    + Wagons.OnGround(world, HarnessVehicles.CartKit.Id) - _kits;
                Check($"two packing at once got one kit ({kits})", kits == 1);
                Check("the harness came back with it", Wagons.Carried(world, _p[4], HarnessRules.Medium.Id) + Wagons.OnGround(world, HarnessRules.Medium.Id) == 1);
                break;

            // No room at all: the wagon's kit and harness lie at the packer's feet, and the seats are not handed out.
            case 1870: Assemble(world, _p[2], HarnessVehicles.WagonKit); break;
            case 1880: Fit(world, log.Spawned[2], _p[2]); break;
            case 1890:
                ItemFactory factory = world.SystemOf<ProductionSystem>()!.Items;
                foreach (string filler in (string[])[HarnessVehicles.CartKit.Id, HarnessRules.Light.Id, IronPlates])
                    for (int i = 0; i < 2000 && Script.Cold(world, _p[2]).Inventory!.Add(factory.Create(filler)!); i++) { }
                _kits = Wagons.OnGround(world, HarnessVehicles.WagonKit.Id);
                _harnesses = Wagons.OnGround(world, HarnessRules.Medium.Id);
                Beside(world, vehicles, log.Spawned[2], _p[2], 16, 0);
                Script.Cold(world, _p[2]).ModHold = Script.PauseHold();
                world.Commands.Enqueue(new PackUpCommand([_p[2]], log.Spawned[2]) { Tick = world.Tick });
                break;
            case 1893:
                Script.Cold(world, _p[2]).ModHold = null;
                Check("full pockets, and paused by a horn: the wagon is packed", vehicles.View(world, log.Spawned[2]) is null);
                Check("full pockets: kit and harness lie on the ground",
                    Wagons.OnGround(world, HarnessVehicles.WagonKit.Id) == _kits + 1 && Wagons.OnGround(world, HarnessRules.Medium.Id) == _harnesses + 1);
                Check("the seats are not handed out", Wagons.OnGround(world, "meitou-harness-bed-seats") == 0
                    && Wagons.Carried(world, _p[2], "meitou-harness-bed-seats") == 0);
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
        for (int i = 0; i < _p.Length; i++)
        {
            _p[i] = population.SpawnIntoPlayerSquad(world, squad.Id, record, new Vector2(at.X + 30 + i * 4, at.Z));
            if (_p[i].IsNone) throw new InvalidOperationException("did not spawn: " + record);
        }

        _garru = population.SpawnIntoPlayerSquad(world, squad.Id, Script.GarruCharacter, new Vector2(at.X + 60, at.Z));
    }

    internal static void Assemble(World world, CharacterId who, Kit kit)
    {
        Script.Give(world, who, kit.Id);
        world.Commands.Enqueue(new AssembleKitCommand(who, kit.Id) { Tick = world.Tick });
    }

    internal static void Fit(World world, VehicleId vehicle, CharacterId who)
    {
        Script.Give(world, who, HarnessRules.Medium.Id);
        world.Commands.Enqueue(new InstallComponent(vehicle, HarnessVehicles.Slot) { Character = who, Item = HarnessRules.Medium.Id, Tick = world.Tick });
    }

    internal static void Beside(World world, VehicleSystem vehicles, VehicleId vehicle, CharacterId who, float x, float z)
    {
        var view = Script.View(world, vehicles, vehicle);
        Vector3 at = view.Position + Vector3.Transform(new Vector3(x, 0, z), view.Rotation);
        Script.Place(world, who, at with { Y = world.Walkability.GroundHeight(at.X, at.Z, at.Y) });
    }

    private void Move(World world, CharacterId[] who)
    {
        Vector3 ahead = _from with { Z = _from.Z + 900 };
        world.Commands.Enqueue(new MoveOrder(who, ahead with { Y = world.Walkability.TerrainHeight(ahead.X, ahead.Z) }) { Tick = world.Tick });
    }

    private static void Fixture(World world, VehicleSystem vehicles, string site, out Inventory parts) =>
        parts = vehicles.Container(world, site)!.Contents!;

    private string Taken(VehicleSnapshot view) =>
        string.Join("", view.Riders.Select(r => r.IsNone ? '.' : r == _coach ? 'C' : r == _garru ? 'G' : (char)('1' + Array.IndexOf(_p, r))));

    private void Said(World world, string what, string words)
    {
        string[] said = [.. world.TakeMessages().Where(m => m.Contains("Can't pack up"))];
        foreach (string message in said) log.Info("message: " + message);
        Check(what, said.Length == 1 && said[0].Contains(words));
    }

    private void Check(string what, bool ok) => log.Info($"{(ok ? "PASS" : "FAIL")} {what}");
}
