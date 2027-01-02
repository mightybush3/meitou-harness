using System.Numerics;
using System.Reflection;
using MeitouHarness;
using Meitou.Simulation;
using Meitou.Simulation.Carriers;
using Meitou.Data;
using Meitou.Data.Gameplay.Economy;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using Meitou.Simulation.Production;
using VehicleFramework;
using VehicleFramework.Vehicles;

namespace HarnessFixture;

/// <summary>
/// The scripted scenario, one step per tick on the serial inputs phase: data records, the seat guard, kit to vehicle, then drive orders
/// with the shafts empty, filled, filled with a harness too big, and emptied under way.
/// </summary>
internal sealed class Script(FixtureLog log) : ITickSystem
{
    internal const string GarruCharacter = "42201-rebirth.mod", LandBat = "97572-Newwworld.mod";
    private const string IronSpider = "42069-small_changes_otto.mod";
    private const float Still = 10, MostRoll = 30;
    private const int CoachSeat = 0, ShaftSeat = 1;

    private int _step;
    private bool _failed;
    private CharacterId _coach, _garru, _bat, _spider;
    private Vector3 _from;
    private float _heading = 1;
    private Vector3 _beforeBed;

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        if (_failed) return;
        try
        {
            VehicleSystem vehicles = world.SystemOf<VehicleSystem>() ?? throw new InvalidOperationException("no VehicleSystem");
            Run(world, vehicles, ++_step);
        }
        catch (Exception e)
        {
            _failed = true;
            log.Error($"FAIL script stopped at step {_step}: {e}");
        }
    }

    private void Run(World world, VehicleSystem vehicles, int step)
    {
        VehicleId Cart() => log.Spawned.Count > 0 ? log.Spawned[0] : throw new InvalidOperationException("no cart was spawned");

        switch (step)
        {
            case 3: Records(world); break;
            case 5: Cast(world); break;
            case 40: Give(world, _coach, HarnessVehicles.CartKit.Id); break;
            case 41: Enqueue(world, new AssembleKitCommand(_coach, HarnessVehicles.CartKit.Id) { Tick = world.Tick }); break;
            case 44:
                Check("kit -> assemble -> vehicle exists", log.Spawned.Count == 1 && View(world, vehicles, Cart()).Definition.Id == HarnessVehicles.CartId);
                Check("the kit was consumed", !Carries(world, _coach, HarnessVehicles.CartKit.Id));
                Enqueue(world, new AssembleKitCommand(_coach, HarnessVehicles.CartKit.Id) { Tick = world.Tick });
                break;
            case 47: Check("no kit, no vehicle", log.Spawned.Count == 1); break;

            case 48:
                Give(world, _coach, HarnessVehicles.WagonKit.Id);
                Cold(world, _coach).ModHold = new CharacterHold(new CarrierId(CarrierId.OwnerOf("harness-fixture-other"), 1));
                Enqueue(world, new AssembleKitCommand(_coach, HarnessVehicles.WagonKit.Id) { Tick = world.Tick });
                break;
            case 50:
                Check("held by another mod, no assembly", log.Spawned.Count == 1 && Carries(world, _coach, HarnessVehicles.WagonKit.Id));
                Cold(world, _coach).ModHold = PauseHold();
                Enqueue(world, new AssembleKitCommand(_coach, HarnessVehicles.WagonKit.Id) { Tick = world.Tick });
                break;
            case 53:
                Cold(world, _coach).ModHold = null;
                Check("paused by a horn, the wagon kit assembles a wagon", log.Spawned.Count == 2 && View(world, vehicles, log.Spawned[1]).Definition.Id == HarnessVehicles.WagonId);
                break;

            // Lying in a bed the character is not on its feet. The engine's own way in: a state set by hand is cleared before the order runs.
            case 54:
                Give(world, _coach, HarnessVehicles.CartKit.Id);
                _beforeBed = Position(world, _coach);
                Check("the coachman lies down in a bed", world.Fixtures.All.Any(bed => world.Fixtures.EnterBed(world, _coach, bed)));
                world.TakeMessages();
                Enqueue(world, new AssembleKitCommand(_coach, HarnessVehicles.CartKit.Id) { Tick = world.Tick });
                break;
            case 57:
                Check("in a bed, no assembly and the kit stays", log.Spawned.Count == 2 && Carries(world, _coach, HarnessVehicles.CartKit.Id)
                    && world.TakeMessages().Any(m => m.Contains("on their own feet")));
                world.Fixtures.LeaveBed(world, _coach);
                Place(world, _coach, _beforeBed);
                break;

            case 60:
                var apart = View(world, vehicles, Cart()).Position - View(world, vehicles, log.Spawned[1]).Position;
                Check($"the two were not assembled into each other (apart {apart.Length():F0}, upright)",
                    apart.Length() > 30 && log.Spawned.All(v => Vector3.Transform(Vector3.UnitY, View(world, vehicles, v).Rotation).Y > 0.9f));
                Guard(world, vehicles, log.Spawned[1]);
                break;

            case 70:
                if (!vehicles.Seat(world, Cart(), _coach, CoachSeat)) throw new InvalidOperationException("the coachman could not sit");
                Fit(world, Cart(), HarnessRules.Medium.Id);
                break;
            case 100: Drive(world, vehicles, Cart()); break;
            case 250: Report(world, vehicles, Cart(), "empty shaft -> stopped", moved: false); break;

            // A squad animal roams after the leader: it is put beside the shaft first, then ordered in as the player would.
            case 260:
                var shaft = View(world, vehicles, Cart()).Position + new Vector3(12, 0, 0);
                Place(world, _garru, shaft with { Y = world.Walkability.GroundHeight(shaft.X, shaft.Z, shaft.Y) });
                Enqueue(world, new BoardOrder([_garru], Cart()) { SeatIndex = ShaftSeat, Tick = world.Tick });
                break;
            case 460:
                Check("the Garru is in the shaft", View(world, vehicles, Cart()).Riders[ShaftSeat] == _garru);
                Drive(world, vehicles, Cart());
                break;
            case 610:
                Report(world, vehicles, Cart(), "Garru in the shaft, medium harness -> drives", moved: true);
                vehicles.DriveTo(Cart(), null);
                break;

            // Made young for this phase: a teen Garru is too narrow for the heavy harness.
            case 700:
                Grow(world, _garru, 0.5f);
                Swap(world, Cart(), HarnessRules.Heavy.Id);
                break;
            case 720: Drive(world, vehicles, Cart()); break;
            case 820: Report(world, vehicles, Cart(), $"heavy harness, young Garru (width {Width(world, _garru):F1}) too small -> stopped", moved: false); break;

            case 830:
                Grow(world, _garru);
                Swap(world, Cart(), HarnessRules.Light.Id);
                break;
            case 850: Drive(world, vehicles, Cart()); break;
            case 950: Report(world, vehicles, Cart(), "light harness -> drives", moved: true); break;

            case 951:
                _from = View(world, vehicles, Cart()).Position;
                log.Info($"unseating the puller at speed {View(world, vehicles, Cart()).Speed:F1}");
                vehicles.Unseat(world, _garru);
                break;
            case 1020:
                float rolled = Distance(_from, View(world, vehicles, Cart()).Position);
                Check($"puller lost under way: rolled {rolled:F1} from the unseat tick", rolled < MostRoll);
                _from = View(world, vehicles, Cart()).Position;
                break;
            case 1120: Report(world, vehicles, Cart(), "puller lost under way -> stopped", moved: false); break;

            case 1121:
                vehicles.Unseat(world, _coach);
                if (!vehicles.Seat(world, log.Spawned[1], _coach, CoachSeat)) throw new InvalidOperationException("the coachman could not change to the wagon");
                Fit(world, log.Spawned[1], HarnessRules.Medium.Id);
                break;
            case 1140:
                var pole = View(world, vehicles, log.Spawned[1]).Position + new Vector3(14, 0, 0);
                Place(world, _garru, pole with { Y = world.Walkability.GroundHeight(pole.X, pole.Z, pole.Y) });
                Enqueue(world, new BoardOrder([_garru], log.Spawned[1]) { SeatIndex = ShaftSeat, Tick = world.Tick });
                break;
            case 1350:
                Check("the Garru is in the wagon's shafts", View(world, vehicles, log.Spawned[1]).Riders[ShaftSeat] == _garru);
                Drive(world, vehicles, log.Spawned[1]);
                break;
            case 1500: Report(world, vehicles, log.Spawned[1], "wagon, Garru, medium harness -> drives", moved: true); break;

            // The framework's combat driving steers at a point inside its step, after the add-on's gate has run. The same call
            // made here on every tick, after the gate's turn and before that step, stands in for it. (A DriveTo every tick
            // would not do: its path search never gets time to answer, so nothing moves with or without the gate.)
            case 1501:
                vehicles.DriveTo(log.Spawned[1], null);
                vehicles.Unseat(world, _garru);
                break;
            case 1600:
                _from = View(world, vehicles, log.Spawned[1]).Position;
                foreach (string message in world.TakeMessages()) log.Info("message: " + message);
                break;
            case > 1600 and <= 1800:
                Vector3 ahead = View(world, vehicles, log.Spawned[1]).Position + new Vector3(0, 0, 600 * _heading);
                Steer(vehicles, log.Spawned[1], ahead with { Y = world.Walkability.TerrainHeight(ahead.X, ahead.Z) });
                break;
            case 1801:
                Report(world, vehicles, log.Spawned[1], "wagon, empty shafts, steered as combat does every tick -> stopped", moved: false);
                string[] said = [.. world.TakeMessages()];
                foreach (string message in said) log.Info("message: " + message);
                Check($"said once, not every tick ({said.Count(m => m.Contains("can't move"))} message(s) in 200 ticks)",
                    said.Count(m => m.Contains("can't move")) == 1);
                break;

            // Grown and big animals, under the heavy harness.
            case 1802:
                Swap(world, log.Spawned[1], HarnessRules.Heavy.Id);
                _bat = Spawn(world, LandBat);
                _spider = Spawn(world, IronSpider);
                break;
            case 1830: Hitch(world, vehicles, log.Spawned[1], _garru, "adult Garru"); break;
            case 1980:
                Report(world, vehicles, log.Spawned[1], "adult Garru, heavy harness -> drives", moved: true);
                Unhitch(world, vehicles, log.Spawned[1], _garru);
                break;
            case 2060: Hitch(world, vehicles, log.Spawned[1], _bat, "adult land bat (footprint size 12.5)"); break;
            case 2210:
                Report(world, vehicles, log.Spawned[1], "adult land bat, heavy harness -> drives", moved: true);
                Unhitch(world, vehicles, log.Spawned[1], _bat);
                break;
            case 2290:
                world.TakeMessages();
                Hitch(world, vehicles, log.Spawned[1], _spider, "iron spider");
                break;
            case 2400:
                Report(world, vehicles, log.Spawned[1], "iron spider, heavy harness -> stopped", moved: false);
                Check("the iron spider is called too big", world.TakeMessages().Any(m => m.Contains("too big for the shafts")));
                break;
        }
    }

    private void Records(World world)
    {
        var data = (world.SystemOf<PopulationSystem>() ?? throw new InvalidOperationException("no PopulationSystem")).Data;
        var items = (world.SystemOf<ProductionSystem>() ?? throw new InvalidOperationException("no ProductionSystem")).Items;
        string[] ours = [.. HarnessRules.Tiers.Select(t => t.Id), HarnessVehicles.CartKit.Id, HarnessVehicles.WagonKit.Id];
        Check("every harness and kit is an item", ours.All(id => items.Create(id) is not null));
        Check("all are rows of the Leather Armour Crafting Bench", ours.All(id => Lists(data, "2219-gamedata.base", "item crafts", id)));
        Check("each has ingredients", ours.All(id => data.Db.Find(id)!.GetReferences("ingredients").Count == 2));
        Check("each is unlocked by a research", ours.All(id =>
            Lists(data, "meitou-harness-research-harness", "enable item", id) || Lists(data, "meitou-harness-research-wagon", "enable item", id)));
        Check("shops sell them", new[] { HarnessVehicles.CartKit.Id, HarnessRules.Heavy.Id }.All(id => Lists(data, "63751-rebirth.mod", "items", id))
            && Lists(data, "64869-rebirth.mod", "items", HarnessRules.Medium.Id) && Lists(data, "50386-rebirth.mod", "items", HarnessVehicles.WagonKit.Id));
        Prices(data.Db);
        ShopFit.Run(data, log);
    }

    /// <summary>The engine's own price of each item, as its shops ask it, against the designed one.</summary>
    private void Prices(GameDatabase db)
    {
        PriceConstants k = PriceConstants.FromDatabase(db);
        foreach ((string id, int value) in HarnessRules.Tiers.Select(t => (t.Id, t.Value)).Concat(HarnessVehicles.Kits.Select(c => (c.Id, c.Value))))
        {
            var record = db.Find(id)!;
            // What the game asked with no margin set: the ingredients alone (their amounts are hundredths).
            float ingredients = record.GetReferences("ingredients")
                .Sum(i => ItemValue.Of(db, db.Find(i.TargetStringId)!, 0, true, k) * (i.Values.Value0 / 100f));
            int price = ItemValue.Of(db, record, 0, true, k);
            Check($"price of {id}: {price}, designed {value}, ingredients alone {ingredients:F0}", Math.Abs(price - value) <= record.GetReferences("ingredients").Count);
        }
    }

    private static bool Lists(PopulationData data, string record, string list, string target) =>
        data.Db.Find(record)?.GetReferences(list).Any(r => r.TargetStringId == target) == true;

    private void Cast(World world)
    {
        CharacterTable table = world.Characters;
        var squad = world.Squads.Find(world.Player.Squad) ?? throw new InvalidOperationException("no player squad");
        var at = table.TryResolveNext(squad.Leader, out int leader) ? table.Next[leader].Position : throw new InvalidOperationException("no leader");
        _coach = squad.Members.OrderBy(m => m.Slot).FirstOrDefault(m =>
            table.TryResolveNext(m, out int s) && table.Next[s].Alive
            && table.Cold(s) is { Animal: null, IsPlayer: true, ModHold: null, Inventory: not null, Medical: not { Incapacitated: true } });
        if (_coach.IsNone) throw new InvalidOperationException("no free player character");

        var population = world.SystemOf<PopulationSystem>()!;
        _garru = population.SpawnIntoPlayerSquad(world, squad.Id, GarruCharacter, new Vector2(at.X + 60, at.Z));
        if (_garru.IsNone) throw new InvalidOperationException("the Garru did not spawn");
        CharacterCold garru = Cold(world, _garru);
        log.Info($"cast: coachman slot {_coach.Slot}, Garru slot {_garru.Slot}, width {Width(world, _garru):F1}");
    }

    /// <summary>
    /// Everyone another mod holds now (a real Kenshi Ride rider or Meitou Mounts passenger in those saves), and one with a made-up
    /// hold: none may take a seat, and each keeps its hold.
    /// </summary>
    private void Guard(World world, VehicleSystem vehicles, VehicleId wagon)
    {
        CharacterTable table = world.Characters;
        uint framework = CarrierId.OwnerOf(VehicleFrameworkMod.Id);
        var held = new List<CharacterId>();
        for (int slot = 0; slot < table.HighWater; slot++)
            if (table.Cold(slot) is { IsPlayer: true, ModHold: { } hold } && hold.By.Owner != framework)
                held.Add(table.IdOf(slot));
        log.Info($"guard: {held.Count} character(s) held by another mod in this save");

        CharacterCold coach = Cold(world, _coach);
        coach.ModHold = new CharacterHold(new CarrierId(CarrierId.OwnerOf("harness-fixture-other"), 1));
        held.Add(_coach);

        foreach (CharacterId who in held)
        {
            var before = Cold(world, who).ModHold;
            bool seated = vehicles.Seat(world, wagon, who, 0);
            Check($"held slot {who.Slot} (owner {before?.By.Owner}) takes no seat and keeps its hold",
                !seated && Cold(world, who).ModHold?.By == before?.By && Cold(world, who).Riding is null);
        }

        coach.ModHold = null;
        bool free = vehicles.Seat(world, wagon, _coach, CoachSeat);
        Check("control: the same character, free, takes the seat", free);
        vehicles.Unseat(world, _coach);

        // The framework's own pause after a horn: the character is still on its feet.
        coach.ModHold = PauseHold();
        Check("one paused by a vehicle horn takes the seat", vehicles.Seat(world, wagon, _coach, CoachSeat));
        vehicles.Unseat(world, _coach);
    }

    /// <summary>
    /// The hold the framework really uses, read from it: a copy of the name would still pass after a rename that broke the seat guard.
    /// </summary>
    internal static CharacterHold PauseHold()
    {
        FieldInfo? carrier = typeof(VehicleSystem).Assembly.GetType("VehicleFramework.Vehicles.VehicleHorns")
            ?.GetField("PauseCarrier", BindingFlags.Static | BindingFlags.NonPublic);
        return new((CarrierId)(carrier?.GetValue(null)
            ?? throw new InvalidOperationException("the framework has no VehicleHorns.PauseCarrier any more")));
    }

    internal static float? Width(World world, CharacterId who)
    {
        CharacterCold cold = Cold(world, who);
        return HarnessRules.Width(cold.Appearance?.BodyMesh ?? "", cold.Animal?.Scale(cold.ShownAge) ?? 1);
    }

    internal static CharacterId Spawn(World world, string record)
    {
        var squad = world.Squads.Find(world.Player.Squad)!;
        var at = world.Characters.TryResolveNext(squad.Leader, out int leader) ? world.Characters.Next[leader].Position : default;
        CharacterId id = world.SystemOf<PopulationSystem>()!.SpawnIntoPlayerSquad(world, squad.Id, record, new Vector2(at.X - 60, at.Z));
        if (id.IsNone) throw new InvalidOperationException("did not spawn: " + record);
        Grow(world, id);
        return id;
    }

    /// <summary>Age 1 is grown, 0.5 a teen.</summary>
    internal static void Grow(World world, CharacterId who, float age = 1)
    {
        if (!BodySystem.SetAnimalAge(Cold(world, who), age, refreshLook: true)) throw new InvalidOperationException("could not set the age");
    }

    /// <summary>Seats the animal in the shafts directly and orders the wagon off.</summary>
    private void Hitch(World world, VehicleSystem vehicles, VehicleId vehicle, CharacterId animal, string name)
    {
        var pole = View(world, vehicles, vehicle).Position + new Vector3(14, 0, 0);
        Place(world, animal, pole with { Y = world.Walkability.GroundHeight(pole.X, pole.Z, pole.Y) });
        Check($"{name} (width {Width(world, animal):F1}) is in the shafts", vehicles.Seat(world, vehicle, animal, ShaftSeat));
        Drive(world, vehicles, vehicle);
    }

    private static void Unhitch(World world, VehicleSystem vehicles, VehicleId vehicle, CharacterId animal)
    {
        vehicles.DriveTo(vehicle, null);
        vehicles.Unseat(world, animal);
    }

    internal static CharacterCold Cold(World world, CharacterId id) =>
        world.Characters.TryResolveNext(id, out int slot) ? world.Characters.Cold(slot)! : throw new InvalidOperationException("character gone");

    private static Vector3 Position(World world, CharacterId who) =>
        world.Characters.TryResolveNext(who, out int slot) ? world.Characters.Next[slot].Position : throw new InvalidOperationException("character gone");

    internal static void Place(World world, CharacterId who, Vector3 at)
    {
        CharacterTable table = world.Characters;
        if (!table.TryResolveNext(who, out int slot)) throw new InvalidOperationException("character gone");
        table.Place(slot, at, table.Next[slot].Yaw, (CharacterTask)table.Next[slot].Task);
    }

    internal static void Give(World world, CharacterId who, string record)
    {
        ItemInstance item = world.SystemOf<ProductionSystem>()!.Items.Create(record) ?? throw new InvalidOperationException("no item " + record);
        if (!Cold(world, who).Inventory!.Add(item)) throw new InvalidOperationException("no room for " + record);
    }

    internal static bool Carries(World world, CharacterId who, string record) =>
        Cold(world, who).Inventory!.Searched(carriedBags: false).Any(i => i.Record == record);

    /// <summary>The player's own path: the harness from the coachman's inventory into the slot.</summary>
    private void Fit(World world, VehicleId vehicle, string harness)
    {
        Give(world, _coach, harness);
        Enqueue(world, new InstallComponent(vehicle, HarnessVehicles.Slot) { Character = _coach, Item = harness, Tick = world.Tick });
    }

    private void Swap(World world, VehicleId vehicle, string harness)
    {
        Enqueue(world, new RemoveComponent(vehicle, HarnessVehicles.Slot) { Character = _coach, Tick = world.Tick });
        Fit(world, vehicle, harness);
    }

    private static void Enqueue(World world, SimCommand command) => world.Commands.Enqueue(command);

    private void Drive(World world, VehicleSystem vehicles, VehicleId vehicle)
    {
        _from = View(world, vehicles, vehicle).Position;
        float z = _from.Z + 600 * _heading;
        _heading = -_heading;
        Enqueue(world, new MoveOrder([_coach], new Vector3(_from.X, world.Walkability.TerrainHeight(_from.X, z), z)) { Tick = world.Tick });
    }

    private void Report(World world, VehicleSystem vehicles, VehicleId vehicle, string phase, bool moved)
    {
        var view = View(world, vehicles, vehicle);
        float distance = Distance(_from, view.Position);
        bool upright = Vector3.Transform(Vector3.UnitY, view.Rotation).Y > 0.9f;
        // A stopped vehicle stays well under Still; a driven one may first have to turn round, slowly with a light harness.
        bool ok = upright && (moved ? distance > 3 * Still : distance < Still);
        log.Info($"{(ok ? "PASS" : "FAIL")} {phase}: moved {distance:F1}, speed {view.Speed:F1}, watts {view.Watts:F0}, goal {(view.Goal is null ? "none" : "set")}, operable={view.Operable}, upright={upright}");
    }

    /// <summary>The combat AI's own drive call (<c>VehicleRoute.Steer</c>), internal to the framework.</summary>
    private static void Steer(VehicleSystem vehicles, VehicleId vehicle, Vector3 point)
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        object found = typeof(VehicleSystem).GetMethod("Find", Any)!.Invoke(vehicles, [vehicle])!;
        object route = found.GetType().GetProperty("Route", Any)!.GetValue(found)!;
        MethodInfo steer = route.GetType().GetMethod("Steer", Any)!;
        // Forwards, asking for more than any top speed: all the vehicle gives.
        object how = Activator.CreateInstance(steer.GetParameters()[1].ParameterType, 1000f, false)!;
        steer.Invoke(route, [point, how]);
    }

    internal static float Distance(Vector3 a, Vector3 b) => Vector2.Distance(new(a.X, a.Z), new(b.X, b.Z));

    private void Check(string what, bool ok) => log.Info($"{(ok ? "PASS" : "FAIL")} {what}");

    internal static VehicleSnapshot View(World world, VehicleSystem vehicles, VehicleId vehicle) =>
        vehicles.View(world, vehicle) ?? throw new InvalidOperationException("the vehicle is gone");
}
