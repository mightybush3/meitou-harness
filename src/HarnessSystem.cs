using System.Collections.Frozen;
using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Items;
using VehicleFramework.Vehicles;

namespace MeitouHarness;

/// <summary>Player order: this character turns a kit it carries into the vehicle, beside itself.</summary>
public sealed record AssembleKitCommand(CharacterId Who, string Kit) : SimCommand;

/// <summary>The one place the system and the menu meet: which player characters carry which kits.</summary>
internal sealed class KitView
{
    public volatile FrozenDictionary<CharacterId, IReadOnlyList<Kit>> Holders = FrozenDictionary<CharacterId, IReadOnlyList<Kit>>.Empty;
}

/// <summary>
/// The shaft rule's orders and messages, and kit assembly, both on the serial phases. What keeps a refused wagon still is
/// <see cref="DriveGatePatch"/>; this drops its orders and says why. Nothing it keeps changes the simulation (nothing to save or
/// hash): which vehicles are ours and who pulls them is read from the riders each tick.
/// </summary>
internal sealed class HarnessSystem(KitView shared, Action<string> logError) : ITickSystem
{
    /// <summary>Clear space between the character and a new vehicle's body.</summary>
    private const float Gap = 6;

    private bool _faulted;

    /// <summary>What each refused vehicle's player was last told; forgotten once the vehicle may move again.</summary>
    private readonly Dictionary<VehicleId, string> _told = [];

    /// <summary>The vehicle numbers found so far, and the highest one looked at (see <see cref="Standing"/>).</summary>
    private readonly List<VehicleId> _found = [];
    private int _looked;

    public void Inputs(World world, IReadOnlyList<SimCommand> commands) => Guarded(() =>
    {
        foreach (AssembleKitCommand command in commands.OfType<AssembleKitCommand>()) Assemble(world, command);
        // After the framework has taken the player's orders and before its step, so a refused order moves nothing.
        Gate(world);
    });

    // Again after the framework's step: its column following and combat driving set routes there.
    public void SlowWorld(World world) => Guarded(() =>
    {
        Gate(world);
        Publish(world);
    });

    private void Guarded(Action step)
    {
        try
        {
            step();
        }
        catch (Exception e)
        {
            if (!_faulted) logError($"harness step failed (logged once): {e}");
            _faulted = true;
        }
    }

    /// <summary>
    /// Why this vehicle's shafts keep it from moving (English), or null when they do not, or it is not one of ours with a harness
    /// fitted (without one the framework itself refuses: a required slot).
    /// </summary>
    internal static string? ShaftRefusal(CharacterTable table, VehicleDefinition d, IReadOnlyList<CharacterId> riders) =>
        d.Installed.TryGetValue(HarnessVehicles.Slot, out var installed) && HarnessRules.Tier(installed.Id) is { } tier
            ? HarnessRules.Refusal(tier, Pullers(table, d, riders))
            : null;

    private void Gate(World world)
    {
        if (world.SystemOf<VehicleSystem>() is not { } vehicles) return;

        CharacterTable table = world.Characters;
        var manned = new List<VehicleId>();
        for (int slot = 0; slot < table.HighWater; slot++)
            if (table.Cold(slot)?.Riding is { } seat && !manned.Contains(seat.Vehicle))
                manned.Add(seat.Vehicle);

        // A vehicle removed or left empty is told again when it is next refused.
        foreach (VehicleId id in _told.Keys.Where(id => !manned.Contains(id)).ToList()) _told.Remove(id);

        foreach (VehicleId id in manned)
        {
            if (vehicles.View(world, id) is not { } view) continue;
            if (ShaftRefusal(table, view.Definition, view.Riders) is not { } reason)
            {
                _told.Remove(id);
                continue;
            }

            if (view.Goal is null) continue;
            vehicles.DriveTo(id, null);

            // Said once for each reason, however often a route is set again.
            if (_told.GetValueOrDefault(id) == reason) continue;

            CharacterCold? rider = view.Riders.Where(r => !r.IsNone)
                .Select(r => table.TryResolveNext(r, out int s) ? table.Cold(s) : null).FirstOrDefault(c => c is { IsPlayer: true });
            if (rider is null) continue;
            world.PostAbout(rider, $"{view.Definition.Name} can't move: {reason}.");
            _told[id] = reason;
        }
    }

    private static List<Puller> Pullers(CharacterTable table, VehicleDefinition d, IReadOnlyList<CharacterId> riders)
    {
        var pullers = new List<Puller>();
        for (int i = 0; i < riders.Count; i++)
        {
            if (!d.Seats[i].Walks || riders[i].IsNone) continue;
            if (!table.TryResolveNext(riders[i], out int slot) || table.Cold(slot) is not { } cold) continue;
            float? width = HarnessRules.Width(cold.Appearance?.BodyMesh ?? "", cold.Animal?.Scale(cold.ShownAge) ?? 1);
            pullers.Add(new Puller(SquadRegistry.IsAnimal(cold), width));
        }

        return pullers;
    }

    private void Assemble(World world, AssembleKitCommand command)
    {
        CharacterTable table = world.Characters;
        if (world.SystemOf<VehicleSystem>() is not { } vehicles) return;
        if (!table.TryResolveNext(command.Who, out int slot) || table.Cold(slot) is not { } cold) return;
        if (HarnessVehicles.Kits.FirstOrDefault(k => k.Id == command.Kit) is not { } kit) return;

        ItemInstance? item = cold.Inventory?.Searched(carriedBags: false).FirstOrDefault(i => i.Record == kit.Id);
        string? refusal = HarnessRules.AssembleRefusal(
            ownAndAwake: cold.IsPlayer && table.Next[slot].Alive && cold.Medical is not { Incapacitated: true },
            busy: cold.Riding is not null || cold.ModHold is not null || !cold.CarriedBy.IsNone,
            hasKit: item is not null);
        if (refusal is not null)
        {
            world.PostAbout(cold, $"Can't assemble the {kit.Name.ToLowerInvariant()}: {refusal}.");
            return;
        }

        // Spawned first and consumed only on success, in one serial step: a failure leaves the kit where it was.
        float yaw = table.Next[slot].Yaw;
        VehicleId id = Spot(world, vehicles, kit, table.Next[slot].Position, yaw) is { } at
            ? vehicles.Spawn(world, kit.Vehicle, at, yaw)
            : VehicleId.None;
        if (id.IsNone)
        {
            world.PostAbout(cold, $"Can't assemble the {kit.Name.ToLowerInvariant()}: no room here.");
            return;
        }

        // No kit taken, no vehicle.
        if (!cold.Inventory!.RemoveOne(item!))
        {
            vehicles.Remove(world, id);
            world.PostAbout(cold, $"Can't assemble the {kit.Name.ToLowerInvariant()}: the kit could not be used up.");
        }
    }

    /// <summary>
    /// Walkable ground right, left, behind or in front of the character, clear of every vehicle: one spawned inside another is thrown over.
    /// </summary>
    private Vector3? Spot(World world, VehicleSystem vehicles, Kit kit, Vector3 from, float yaw)
    {
        float extent = HarnessVehicles.Extent(kit.Vehicle);
        List<(Vector2 At, float Extent)> others = Standing(world, vehicles);
        Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);

        for (int ring = 1; ring <= 3; ring++)
            foreach (Vector3 side in (Vector3[])[Vector3.UnitX, -Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitZ])
            {
                Vector3 p = from + Vector3.Transform(side * ((extent + Gap) * ring), turn);
                if (world.Walkability.IsWalkable(p.X, p.Z, from.Y) && HarnessRules.Clear(new Vector2(p.X, p.Z), extent, others))
                    return p with { Y = world.Walkability.GroundHeight(p.X, p.Z, from.Y) };
            }

        return null;
    }

    /// <summary>
    /// Where every vehicle stands. The framework lists none publicly, but counts them and numbers them upwards without reusing a
    /// number, and tells a listener nothing of the ones read from a save. So the numbers found are kept, and the search goes on
    /// from the last one looked at until all the framework counts are there.
    /// </summary>
    private List<(Vector2 At, float Extent)> Standing(World world, VehicleSystem vehicles)
    {
        // Only so that a miscount could never hang the game.
        const int MostAtOnce = 1_000_000;
        var found = new List<(Vector2, float)>();
        void Add(VehicleSnapshot view) =>
            found.Add((new Vector2(view.Position.X, view.Position.Z), HarnessVehicles.Extent(view.Definition)));

        _found.RemoveAll(id =>
        {
            if (vehicles.View(world, id) is not { } view) return true;
            Add(view);
            return false;
        });

        for (int tries = 0; found.Count < vehicles.Count && tries < MostAtOnce; tries++)
        {
            var id = new VehicleId(++_looked);
            if (vehicles.View(world, id) is not { } view) continue;
            _found.Add(id);
            Add(view);
        }

        return found;
    }

    private void Publish(World world)
    {
        CharacterTable table = world.Characters;
        var holders = new Dictionary<CharacterId, IReadOnlyList<Kit>>();
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (table.Cold(slot) is not { IsPlayer: true, Inventory: { } inventory }) continue;
            List<Kit>? held = null;
            foreach (ItemInstance item in inventory.Searched(carriedBags: false))
                if (HarnessVehicles.Kits.FirstOrDefault(k => k.Id == item.Record) is { } kit && held?.Contains(kit) != true)
                    (held ??= []).Add(kit);
            if (held is not null) holders[table.IdOf(slot)] = held;
        }

        var old = shared.Holders;
        if (old.Count != holders.Count || holders.Any(h => !old.TryGetValue(h.Key, out var kits) || !kits.SequenceEqual(h.Value)))
            shared.Holders = holders.ToFrozenDictionary();
    }
}
