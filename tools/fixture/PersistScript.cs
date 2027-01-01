using System.Numerics;
using System.Reflection;
using MeitouHarness;
using Meitou.Simulation;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Items;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using VehicleFramework.Vehicles;

namespace HarnessFixture;

/// <summary>
/// Save and reload. The first world (the runner's <c>--save-after</c>) sets up a wagon under way with an animal hitched, cargo loaded
/// and a second kit carried; every later world loads that save and checks what came back.
/// </summary>
internal sealed class PersistScript(FixtureLog log) : ITickSystem
{
    /// <summary>What the first world had when it was saved; a static outlives the world.</summary>
    private static Saved? s_saved;

    /// <summary>Characters by their lasting ids: a load may give them other slots.</summary>
    private sealed record Saved(VehicleId Wagon, LastingId Coach, LastingId Garru, string Cargo);

    /// <summary>The tick the first world records itself on: the runner saves right after it.</summary>
    private const int SaveStep = 130;

    private const string IronPlates = "42159-gamedata.base", Leather = "2292-gamedata.base";

    private readonly Saved? _saved = s_saved;
    private int _step;
    private bool _failed;
    private CharacterId _coach, _garru;
    private Vector3 _from;
    private float _damage;
    private (float Coach, float Garru) _flesh;
    private int _ground;
    private CharacterId _bystander;
    private float _upAfter;

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        if (_failed) return;
        try
        {
            VehicleSystem vehicles = world.SystemOf<VehicleSystem>() ?? throw new InvalidOperationException("no VehicleSystem");
            if (_saved is { } saved) Loaded(world, vehicles, saved, ++_step);
            else Prepare(world, vehicles, ++_step);
        }
        catch (Exception e)
        {
            _failed = true;
            log.Error($"FAIL persist script stopped at step {_step}: {e}");
        }
    }

    private void Prepare(World world, VehicleSystem vehicles, int step)
    {
        VehicleId Wagon() => log.Spawned.Count > 0 ? log.Spawned[0] : throw new InvalidOperationException("no wagon was spawned");

        switch (step)
        {
            case 5: Cast(world); break;
            case 40:
                Script.Give(world, _coach, HarnessVehicles.WagonKit.Id);
                world.Commands.Enqueue(new AssembleKitCommand(_coach, HarnessVehicles.WagonKit.Id) { Tick = world.Tick });
                break;
            case 50:
                Script.Give(world, _coach, HarnessRules.Medium.Id);
                world.Commands.Enqueue(new InstallComponent(Wagon(), HarnessVehicles.Slot)
                    { Character = _coach, Item = HarnessRules.Medium.Id, Tick = world.Tick });
                world.Commands.Enqueue(new StowVehicleItems(Wagon(), IronPlates, 6) { Tick = world.Tick });
                world.Commands.Enqueue(new StowVehicleItems(Wagon(), Leather, 20) { Tick = world.Tick });
                break;
            case 60:
                Check("the coachman sits", vehicles.Seat(world, Wagon(), _coach, 0));
                Vector3 pole = Script.View(world, vehicles, Wagon()).Position + new Vector3(14, 0, 0);
                Script.Place(world, _garru, pole with { Y = world.Walkability.GroundHeight(pole.X, pole.Z, pole.Y) });
                Check("the Garru is hitched", vehicles.Seat(world, Wagon(), _garru, 1));
                Script.Give(world, _coach, HarnessVehicles.CartKit.Id);
                break;
            case 80:
                Vector3 from = Script.View(world, vehicles, Wagon()).Position;
                float z = from.Z + 1500;
                world.Commands.Enqueue(new MoveOrder([_coach], new Vector3(from.X, world.Walkability.TerrainHeight(from.X, z), z)) { Tick = world.Tick });
                break;
            case SaveStep:
                VehicleSnapshot view = Script.View(world, vehicles, Wagon());
                string cargo = Cargo(vehicles, Wagon());
                Check($"saved under way (speed {view.Speed:F0}) with cargo [{cargo}]", view.Goal is not null && view.Speed > 1 && cargo.Length > 0);
                s_saved = new Saved(Wagon(), world.LastingIds.GetOrGive(_coach), world.LastingIds.GetOrGive(_garru), cargo);
                break;
        }
    }

    private void Loaded(World world, VehicleSystem vehicles, Saved saved, int step)
    {
        CharacterId coach = world.LastingIds.Find(saved.Coach), garru = world.LastingIds.Find(saved.Garru);
        switch (step)
        {
            case 3:
                VehicleSnapshot view = Script.View(world, vehicles, saved.Wagon);
                Check("loaded: the wagon is there", view.Definition.Id == HarnessVehicles.WagonId && vehicles.Count == 1);
                Check("loaded: the harness is still fitted", view.Definition.Installed.TryGetValue(HarnessVehicles.Slot, out var fitted)
                    && fitted.Id == HarnessRules.Medium.Id && view.Watts == HarnessRules.Medium.Watts);
                Check("loaded: coachman and Garru are in their seats", view.Riders[0] == coach && view.Riders[1] == garru);
                string cargo = Cargo(vehicles, saved.Wagon);
                Check($"loaded: the cargo is the same [{cargo}]", cargo == saved.Cargo);
                Check("loaded: the carried cart kit is still carried", Script.Carries(world, coach, HarnessVehicles.CartKit.Id));
                // The framework saves no route: a vehicle under way when the game was saved stands until it is ordered again.
                Check("loaded: it stands, with no order", view.Goal is null);
                break;
            case 20:
                _from = Script.View(world, vehicles, saved.Wagon).Position;
                world.Commands.Enqueue(new MoveOrder([coach], new Vector3(_from.X,
                    world.Walkability.TerrainHeight(_from.X, _from.Z + 1500), _from.Z + 1500)) { Tick = world.Tick });
                break;
            case 150:
                VehicleSnapshot later = Script.View(world, vehicles, saved.Wagon);
                float went = Script.Distance(_from, later.Position);
                Check($"loaded: drives when ordered again (moved {went:F0})", went > 30);
                string[] said = [.. world.TakeMessages().Where(m => m.Contains("can't move"))];
                Check($"loaded: nothing said about the shafts ({said.Length})", said.Length == 0);
                vehicles.DriveTo(saved.Wagon, null);
                break;

            // Wagons read from a save are told to no listener: the add-on has to find them itself to keep a new one clear of them.
            case 160:
                vehicles.Unseat(world, coach);
                world.Commands.Enqueue(new AssembleKitCommand(coach, HarnessVehicles.CartKit.Id) { Tick = world.Tick });
                break;
            case 163:
                Check("loaded: the carried kit assembles", log.Spawned.Count == 1);
                float apart = Script.Distance(Script.View(world, vehicles, saved.Wagon).Position, Script.View(world, vehicles, log.Spawned[0]).Position);
                float need = HarnessVehicles.Extent(HarnessVehicles.WagonId) + HarnessVehicles.Extent(HarnessVehicles.CartId);
                Check($"loaded: the new cart is clear of the loaded wagon (apart {apart:F0}, needs {need:F0})", apart >= need - 1);
                break;
            default: Wreck(world, vehicles, saved.Wagon, coach, garru, step); break;
        }
    }

    /// <summary>
    /// The loaded wagon, crewed and full, is broken, left to burn and then destroyed.
    /// </summary>
    private void Wreck(World world, VehicleSystem vehicles, VehicleId wagon, CharacterId coach, CharacterId garru, int step)
    {
        switch (step)
        {
            case 170: Check("wreck: the coachman sits again", vehicles.Seat(world, wagon, coach, 0)); break;
            case 180:
                VehicleDefinition d = Script.View(world, vehicles, wagon).Definition;
                Hurt(world, vehicles, wagon, d.BrokenAt * d.Health + 1);
                _damage = Damage(vehicles, wagon);
                _flesh = (Flesh(world, coach), Flesh(world, garru));
                _ground = world.GroundItems.Count;
                break;

            // Somebody standing by, well clear of the body and within the reach of a default explosion.
            case 290:
                _bystander = Script.Spawn(world, Script.LandBat);
                Vector3 near = Script.View(world, vehicles, wagon).Position + new Vector3(45, 0, 0);
                Script.Place(world, _bystander, near with { Y = world.Walkability.GroundHeight(near.X, near.Z, near.Y) });
                break;
            case 300:
                VehicleSnapshot broken = Script.View(world, vehicles, wagon);
                float now = Damage(vehicles, wagon);
                Check($"wreck: broken is not destroyed yet, burning={broken.Burning}", broken is { Broken: true, Destroyed: false });
                // What the framework does with a broken engine vehicle: it loses health on its own until somebody repairs it.
                Check($"wreck: a broken wagon left alone loses health ({_damage:F1} -> {now:F1} of {broken.Definition.Health})", now > _damage);
                world.TakeMessages();
                Hurt(world, vehicles, wagon, broken.Definition.Health);
                break;
            case 302:
                log.Info($"wreck: 45 units away, a bystander is knocked out = {Down(world, _bystander)}, "
                    + $"{Flesh(world, _bystander):F0} flesh; coachman knocked out = {Down(world, coach)}, Garru = {Down(world, garru)}");
                break;
            case > 302 and < 850 when _upAfter == 0 && !Down(world, coach) && !Down(world, garru) && !Down(world, _bystander):
                _upAfter = (step - 300) * world.TickSeconds;
                break;
            case 850:
                Check($"wreck: everybody is back up (after {_upAfter:F0} s of game time)", _upAfter > 0);
                VehicleSnapshot wreck = Script.View(world, vehicles, wagon);
                Check("wreck: destroyed, nobody in a seat", wreck.Destroyed && wreck.Riders.All(r => r.IsNone));
                foreach ((string name, CharacterId who, float before) in new[] { ("coachman", coach, _flesh.Coach), ("Garru", garru, _flesh.Garru) })
                {
                    CharacterCold cold = Script.Cold(world, who);
                    Check($"wreck: the {name} is free, unhurt ({before:F0} -> {Flesh(world, who):F0}) and still the player's",
                        cold is { Riding: null, ModHold: null, IsPlayer: true } && Flesh(world, who) >= before - 0.5f);
                }

                Check("wreck: the storage is gone", Cargo(vehicles, wagon).Length == 0);
                log.Info($"wreck: {world.GroundItems.Count - _ground} of 26 cargo units lie on the ground");
                Check("wreck: the harness stays in the wreck's slot", wreck.Definition.Installed.ContainsKey(HarnessVehicles.Slot));
                world.Commands.Enqueue(new RemoveComponent(wagon, HarnessVehicles.Slot) { Character = coach, Tick = world.Tick });
                break;
            case 860:
                bool taken = Script.Carries(world, coach, HarnessRules.Medium.Id);
                log.Info($"wreck: the harness {(taken ? "can" : "cannot")} be taken out of the wreck into a bag");
                foreach (string message in world.TakeMessages()) log.Info("message: " + message);
                break;
        }
    }

    private static void Hurt(World world, VehicleSystem vehicles, VehicleId vehicle, float damage)
    {
        MethodInfo hurt = typeof(VehicleSystem).GetMethod("Hurt", Any)!;
        object other = Enum.Parse(hurt.GetParameters()[3].ParameterType, "Other");
        hurt.Invoke(vehicles, [world, Find(vehicles, vehicle), damage, other, null, 0]);
    }

    private static float Damage(VehicleSystem vehicles, VehicleId vehicle)
    {
        object found = Find(vehicles, vehicle);
        return (float)found.GetType().GetProperty("Damage", Any)!.GetValue(found)!;
    }

    private static bool Down(World world, CharacterId who) => Script.Cold(world, who).Medical is { Incapacitated: true };

    internal static float Flesh(World world, CharacterId who) => Script.Cold(world, who).Medical?.Parts.Sum(p => p.Flesh) ?? 0;

    private void Cast(World world)
    {
        CharacterTable table = world.Characters;
        var squad = world.Squads.Find(world.Player.Squad) ?? throw new InvalidOperationException("no player squad");
        _coach = squad.Members.OrderBy(m => m.Slot).FirstOrDefault(m =>
            table.TryResolveNext(m, out int s) && table.Next[s].Alive
            && table.Cold(s) is { Animal: null, IsPlayer: true, ModHold: null, Inventory: not null, Medical: not { Incapacitated: true } });
        if (_coach.IsNone) throw new InvalidOperationException("no free player character");

        var at = table.TryResolveNext(squad.Leader, out int leader) ? table.Next[leader].Position : throw new InvalidOperationException("no leader");
        _garru = world.SystemOf<PopulationSystem>()!.SpawnIntoPlayerSquad(world, squad.Id, Script.GarruCharacter, new Vector2(at.X + 60, at.Z));
        if (_garru.IsNone) throw new InvalidOperationException("the Garru did not spawn");
    }

    /// <summary>The vehicle's storage as text, one entry per record with its count. The framework shows the grids to no one else.</summary>
    internal static string Cargo(VehicleSystem vehicles, VehicleId vehicle)
    {
        object found = Find(vehicles, vehicle);
        var grids = (IEnumerable<Inventory>)found.GetType().GetProperty("Inventories", Any)!.GetValue(found)!;
        return string.Join(", ", grids.SelectMany(g => g.Items).GroupBy(i => i.Record).OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => $"{g.Key} x{g.Sum(i => i.Quantity)}"));
    }

    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static object Find(VehicleSystem vehicles, VehicleId vehicle) =>
        typeof(VehicleSystem).GetMethod("Find", Any)!.Invoke(vehicles, [vehicle])!;

    private void Check(string what, bool ok) => log.Info($"{(ok ? "PASS" : "FAIL")} {what}");
}
