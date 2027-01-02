using System.Collections.Frozen;
using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Production;
using VehicleFramework;
using VehicleFramework.Vehicles;

namespace MeitouHarness;

/// <summary>Player order: this character turns a kit it carries into the vehicle, beside itself.</summary>
public sealed record AssembleKitCommand(CharacterId Who, string Kit) : SimCommand;

/// <summary>
/// Player order: the first of these characters that can turns an empty cart or wagon beside it back into its kit and harness.
/// </summary>
public sealed record PackUpCommand(IReadOnlyList<CharacterId> Who, VehicleId Vehicle) : SimCommand;

/// <summary>
/// The one place the system and the menu meet: which player characters carry which kits, and which vehicles are ours. The framework
/// also tells it when a vehicle comes or goes, so that the system looks the vehicles over only then.
/// </summary>
internal sealed class KitView : IVehicleListener
{
    public volatile FrozenDictionary<CharacterId, IReadOnlyList<Kit>> Holders = FrozenDictionary<CharacterId, IReadOnlyList<Kit>>.Empty;
    public volatile FrozenDictionary<VehicleId, Kit> Vehicles = FrozenDictionary<VehicleId, Kit>.Empty;

    /// <summary>Raised by one for every vehicle spawned or removed, in any world. Only says when to look again.</summary>
    public int Changes { get; private set; }

    void IVehicleListener.Spawned(World world, VehicleSystem vehicles, VehicleId vehicle) => Changes++;

    void IVehicleListener.Removed(World world, VehicleSystem vehicles, VehicleId vehicle) => Changes++;
}

/// <summary>
/// The shaft rule's orders and messages, kit assembly and packing up, and the wagon's bed seats, all on the serial phases. What keeps
/// a refused wagon still is <see cref="DriveGatePatch"/>; this drops its orders and says why. Nothing it keeps changes the simulation
/// (nothing to save or hash): which vehicles are ours and who pulls them is read from the world.
/// </summary>
internal sealed class HarnessSystem(KitView shared, Action<string> logError) : ITickSystem, IContainerSource
{
    /// <summary>Clear space between the character and a new vehicle's body.</summary>
    private const float Gap = 6;

    private bool _faulted;
    private bool _noSeats;

    /// <summary>Who has had a pack-up order carried out this tick: a second one, sent by a double click, is dropped.</summary>
    private readonly HashSet<CharacterId> _served = [];

    /// <summary>
    /// <see cref="KitView.Changes"/> and the vehicle count when the vehicles were last looked over. The count covers vehicles read
    /// from a save, which the framework does not announce.
    /// </summary>
    private (int Changes, int Count) _scanned = (-1, -1);

    /// <summary>What each refused vehicle's player was last told; forgotten once the vehicle may move again.</summary>
    private readonly Dictionary<VehicleId, string> _told = [];

    /// <summary>Our vehicles as last looked over, in this world.</summary>
    private VehicleId[] _ours = [];

    /// <summary>The vehicle numbers found so far, and the highest one looked at (see <see cref="Standing"/>).</summary>
    private readonly List<VehicleId> _found = [];
    private int _looked;

    public void Inputs(World world, IReadOnlyList<SimCommand> commands) => Guarded(() =>
    {
        _served.Clear();
        foreach (SimCommand command in commands)
        {
            if (command is AssembleKitCommand assemble) Assemble(world, assemble);
            else if (command is PackUpCommand pack) PackUp(world, pack);
        }

        // After the framework has taken the player's orders and before its step, so a refused order moves nothing.
        Gate(world);
    });

    // Again after the framework's step: its column following and combat driving set routes there.
    public void SlowWorld(World world) => Guarded(() =>
    {
        Gate(world);
        LookOver(world);
        HitchAtWork(world);
        Publish(world);
    });

    public Fixture? Container(World world, string site) => null;

    /// <summary>The bed seats are a part of the wagon: they cannot be dragged out of it.</summary>
    public string? Refuses(World world, in ContainerSectionAsk ask) =>
        ask.Use == StorageUse.Take && ask.Section.Name == HarnessVehicles.BedSlot
            ? "The seats are part of the wagon."
            : ask.Refusal;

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
            if (view.Definition.Id == HarnessVehicles.WagonId) ShaftsToBed(world, vehicles, view);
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

    /// <summary>
    /// An animal that has the shafts as its job walks to the shaft point, where the framework does not seat it (as with a board
    /// order, <see cref="BoardingOrders"/>): it is hitched when its walk brings it there.
    /// </summary>
    private void HitchAtWork(World world)
    {
        if (_ours.Length == 0 || world.SystemOf<VehicleSystem>() is not { } vehicles) return;

        CharacterTable table = world.Characters;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (table.Cold(slot) is not { IsPlayer: true, Riding: null, Running: { Source: TaskSource.Job } run } cold
                || (uint)run.Job >= (uint)cold.Jobs.Count || !SquadRegistry.IsAnimal(cold)) continue;

            // What was started and what the character does now: a walk that has ended leaves its provenance behind.
            bool walking = run.Task == CharacterTask.GoTo && table.Next[slot].Task == (byte)CharacterTask.GoTo;
            string? site = cold.Jobs[run.Job].Site;
            foreach (VehicleId id in _ours)
                if (vehicles.View(world, id) is { Usable: true } view
                    && HarnessRules.MayHitchAtWork(walking, site, id.Value, BoardingOrders.Shafts(view.Definition))
                    && BoardingOrders.Hitch(world, vehicles, view, slot))
                    break;
        }
    }

    /// <summary>
    /// A person pulls nothing, so one who got into the wagon's shafts (a board order takes the first free seat) moves to a free
    /// place on the bed and leaves the shafts to the animal.
    /// </summary>
    private static void ShaftsToBed(World world, VehicleSystem vehicles, VehicleSnapshot view)
    {
        CharacterTable table = world.Characters;
        VehicleDefinition d = view.Definition;
        for (int s = 0; s < view.Riders.Length; s++)
        {
            CharacterId who = view.Riders[s];
            if (!d.Seats[s].Walks || who.IsNone) continue;
            if (!table.TryResolveNext(who, out int slot) || table.Cold(slot) is not { } cold || SquadRegistry.IsAnimal(cold)) continue;

            // Read again: an earlier one of these may have taken a place.
            if (vehicles.View(world, view.Id) is not { } now) return;
            int free = Enumerable.Range(0, now.Riders.Length)
                .FirstOrDefault(i => !d.Seats[i].Walks && !d.Seats[i].Driver && now.Riders[i].IsNone, -1);
            if (free >= 0 && vehicles.Unseat(world, who)) vehicles.Seat(world, view.Id, who, free);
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
            busy: !OnItsFeet(cold),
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
    /// The framework's own "on its feet" rule (VF 0.5.1 VehicleHorns.cs:169-171), for assembling and packing up alike: not seated, on a
    /// deck, in a bed or cage, or carried, and held by no other mod. One the framework only pauses after a horn is free.
    /// </summary>
    private static bool OnItsFeet(CharacterCold cold) =>
        cold is { Riding: null, Aboard: null, InSomething: HeldState.None } && cold.CarriedBy.IsNone && !SeatGuardPatch.HeldByOther(cold);

    private static string? Unable(CharacterTable table, int slot, CharacterCold cold) =>
        !cold.IsPlayer || cold.Animal is not null || cold.Inventory is null || !table.Next[slot].Alive
            || cold.Medical is { Incapacitated: true } ? "that character cannot do it" :
        OnItsFeet(cold) ? null : "they must be on their own feet";

    private static string? Unfit(World world, VehicleSnapshot view)
    {
        CharacterTable table = world.Characters;
        bool hitched = view.Riders.Any(r => table.TryResolveNext(r, out int s) && table.Cold(s) is { } c && SquadRegistry.IsAnimal(c));
        return HarnessRules.PackRefusal(view.Destroyed, view.Speed, hitched,
            manned: view.Riders.Any(r => !r.IsNone) || view.Aboard.Length > 0,
            items: view.Items + view.AmmoItems, held: OnSomeonesMouse(world, view), damaged: view.Broken || view.Health < 1);
    }

    /// <summary>
    /// Whether a player holds an item lifted out of this vehicle's storage or components: it goes back there when let go, and would
    /// be lost with the vehicle gone.
    /// </summary>
    private static bool OnSomeonesMouse(World world, VehicleSnapshot view) => world.Players.Seats.Any(seat =>
        seat.Held?.From is { Holder: ItemHolder.Site } from
        && (from.Site == view.ComponentsKey || view.Stores.Any(s => s.Key == from.Site)));

    /// <summary>
    /// The reverse of <see cref="Assemble"/>. The vehicle goes first, in the same serial step as its items are handed over, so a
    /// second order for it finds nothing and nothing can be got twice.
    /// </summary>
    private void PackUp(World world, PackUpCommand command)
    {
        CharacterTable table = world.Characters;
        if (world.SystemOf<VehicleSystem>() is not { } vehicles) return;
        // Already packed up, or gone some other way: nothing to say.
        if (vehicles.View(world, command.Vehicle) is not { } view) return;
        if (HarnessVehicles.Kits.FirstOrDefault(k => k.Vehicle == view.Definition.Id) is not { } kit) return;

        void Refuse(CharacterCold who, string reason) => world.PostAbout(who, $"Can't pack up the {kit.VehicleName}: {reason}.");

        CharacterCold? first = null;
        string? firstReason = null;
        foreach (CharacterId who in command.Who)
        {
            if (!table.TryResolveNext(who, out int slot) || table.Cold(slot) is not { IsPlayer: true } cold) continue;

            string? unable = Unable(table, slot, cold);
            if (unable is null && Unfit(world, view) is { } reason)
            {
                // The vehicle's own state first: a wreck has no components to reach, so the reach test would say "too far".
                if (_served.Add(who)) Refuse(cold, reason);
                return;
            }

            unable ??= vehicles.Reaches(world, slot, view.ComponentsKey) ? null : "they are too far from it";
            if (unable is not null)
            {
                (first, firstReason) = (first ?? cold, firstReason ?? unable);
                continue;
            }

            if (!_served.Add(who)) return;
            if (!Pack(world, vehicles, view, kit, cold, table.Next[slot].Position, table.Next[slot].Yaw))
                Refuse(cold, "its parts cannot be taken out");
            return;
        }

        if (first is not null) Refuse(first, firstReason!);
    }

    /// <summary>
    /// Removes the vehicle and hands over the kit and the fitted harness; what does not fit the character lies at its feet. The bed
    /// seats stay with the wagon: a new one has its own.
    /// </summary>
    private static bool Pack(World world, VehicleSystem vehicles, VehicleSnapshot view, Kit kit, CharacterCold cold, Vector3 feet, float yaw)
    {
        ItemInstance? packed = world.SystemOf<ProductionSystem>()?.Items.Create(kit.Id);
        // The installed items themselves, so that whatever an item carries goes with it.
        List<ItemInstance> parts = [.. vehicles.Container(world, view.ComponentsKey)?.Contents?.Items ?? []];
        if (packed is null || parts.Count != view.Definition.Installed.Count) return false;

        vehicles.Remove(world, view.Id);
        foreach (ItemInstance item in parts.Where(p => p.Record != HarnessVehicles.BedSeats.Id).Prepend(packed))
        {
            item.Section = "main";
            if (!cold.Inventory!.Add(item)) world.GroundItems.Place(item, feet, yaw, null, -1);
        }

        return true;
    }

    /// <summary>
    /// Walkable ground right, left, behind or in front of the character, clear of every vehicle: one spawned inside another is thrown over.
    /// </summary>
    private Vector3? Spot(World world, VehicleSystem vehicles, Kit kit, Vector3 from, float yaw)
    {
        float extent = HarnessVehicles.Extent(kit.Vehicle);
        List<(Vector2 At, float Extent)> others =
            [.. Standing(world, vehicles).Select(v => (new Vector2(v.Position.X, v.Position.Z), HarnessVehicles.Extent(v.Definition)))];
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
    /// Every vehicle there is. The framework lists none publicly, but counts them and numbers them upwards without reusing a
    /// number, and tells a listener nothing of the ones read from a save. So the numbers found are kept, and the search goes on
    /// from the last one looked at until all the framework counts are there.
    /// </summary>
    private List<VehicleSnapshot> Standing(World world, VehicleSystem vehicles)
    {
        // Only so that a miscount could never hang the game.
        const int MostAtOnce = 1_000_000;
        var found = new List<VehicleSnapshot>();

        _found.RemoveAll(id =>
        {
            if (vehicles.View(world, id) is not { } view) return true;
            found.Add(view);
            return false;
        });

        for (int tries = 0; found.Count < vehicles.Count && tries < MostAtOnce; tries++)
        {
            var id = new VehicleId(++_looked);
            if (vehicles.View(world, id) is not { } view) continue;
            _found.Add(id);
            found.Add(view);
        }

        return found;
    }

    /// <summary>
    /// When a vehicle came or went: tells the menu which are ours, and gives a wagon without bed seats them (a new one, or one saved
    /// before there were any, whose riders the framework has by then put back in the two seats it was saved with).
    /// </summary>
    private void LookOver(World world)
    {
        if (world.SystemOf<VehicleSystem>() is not { } vehicles) return;
        (int Changes, int Count) now = (shared.Changes, vehicles.Count);
        if (now == _scanned) return;

        var ours = new Dictionary<VehicleId, Kit>();
        foreach (VehicleSnapshot view in Standing(world, vehicles))
        {
            if (HarnessVehicles.Kits.FirstOrDefault(k => k.Vehicle == view.Definition.Id) is not { } kit) continue;
            ours[view.Id] = kit;
            if (view.Definition.Id == HarnessVehicles.WagonId && !view.Definition.Installed.ContainsKey(HarnessVehicles.BedSlot))
                FitBedSeats(world, vehicles, view);
        }

        shared.Vehicles = ours.ToFrozenDictionary();
        _ours = [.. ours.Keys.OrderBy(id => id.Value)];
        _scanned = now;
    }

    /// <summary>
    /// Puts the part in the wagon's components, as the player's own drag does; the framework fits the wagon to what lies there at
    /// its next step. Appended seats leave those in the first two where they are. A wreck has no components to put it in.
    /// <para>The wagon's combat AI is turned off with it, once in its life: left on, it moves a passenger to the bench when the
    /// coachman is down and drives on. The player may turn it on again; a stance already chosen is kept.</para>
    /// </summary>
    private void FitBedSeats(World world, VehicleSystem vehicles, VehicleSnapshot view)
    {
        if (vehicles.Container(world, view.ComponentsKey)?.Contents is not { } parts) return;
        if (world.SystemOf<ProductionSystem>()?.Items.Create(HarnessVehicles.BedSeats.Id) is not { } seats)
        {
            if (!_noSeats) logError("the wagon's bed seats could not be made: a wagon has no passenger seats (logged once)");
            _noSeats = true;
            return;
        }

        (seats.Section, seats.X, seats.Y) = (HarnessVehicles.BedSlot, 0, 0);
        parts.Items.Add(seats);
        if (view.CombatStance == CombatStance.Auto)
            world.Commands.Enqueue(new SetCombatStance(view.Id, CombatStance.Off) { Tick = world.Tick });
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
