using System.Numerics;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Player;
using VehicleFramework.Vehicles;

namespace MeitouHarness;

/// <summary>
/// What the framework's "board" order needs for a cart or wagon. Several characters at a wagon are dealt out seat by seat before
/// the framework takes the order: it seats them in the seats' order, so the second person would take the shafts and the animal would
/// be left standing. Animals go first (only the shafts take one), then each person gets a place of its own, the coachman's first;
/// those there is no place for stay where they are. And an animal sent to the shafts is hitched when its walk ends there: the
/// framework seats a walker only near the vehicle's middle, and the shaft point lies further out than that.
/// <para>Seats given as jobs to several at once (Board with Shift held, VF 0.6.0) are dealt out here too: the framework would give a
/// person the shafts as its job, and the person would return there however often the mod moved it to the bed.</para>
/// </summary>
internal sealed class BoardingOrders(Action<string> logError) : IOrderTaker, IStateHashed
{
    private bool _faulted;

    /// <summary>The animals walking to a vehicle's shafts, in order of their orders. Not saved: nor are the framework's walks.</summary>
    private readonly List<(CharacterId Animal, VehicleId Vehicle)> _hitching = [];

    public IReadOnlyList<SimCommand> Take(World world, IReadOnlyList<SimCommand> commands)
    {
        try
        {
            if (world.SystemOf<VehicleSystem>() is { } all)
                foreach (SimCommand command in commands) Follow(world, all, command);

            if (!commands.Any(c => c is BoardOrder { SeatIndex: < 0, Characters.Count: > 1 } or SeatJobOrder { SeatIndex: < 0 })) return commands;
            if (world.SystemOf<VehicleSystem>() is not { } vehicles) return commands;

            var dealt = new List<SimCommand>();
            foreach (SimCommand command in commands)
            {
                if (command is BoardOrder { SeatIndex: < 0, Characters.Count: > 1 } board
                    && vehicles.View(world, board.Vehicle) is { Usable: true } view && view.Definition.Id == HarnessVehicles.WagonId)
                    dealt.AddRange(Deal(world.Characters, view, board));
                // A negative seat is SeatJobOrder.Each, a seat for each; written so because VF 0.5 has no name for it.
                else if (command is SeatJobOrder { SeatIndex: < 0 } jobs
                    && vehicles.View(world, jobs.Vehicle) is { Destroyed: false } ours && IsOurs(ours))
                    dealt.AddRange(DealJobs(world, ours, jobs));
                else dealt.Add(command);
            }

            return dealt;
        }
        catch (Exception e)
        {
            if (!_faulted) logError($"boarding order left as it was (logged once): {e}");
            _faulted = true;
            return commands;
        }
    }

    // Before the framework's step of the same tick: an animal that has reached the shafts is seated here, and the framework then drops
    // its own entry for it. A walk ordered from the spot itself (a crew call just after it was let go) does not end, so none is waited for.
    public void SlowWorld(World world)
    {
        try
        {
            if (_hitching.Count == 0 || world.SystemOf<VehicleSystem>() is not { } vehicles) return;

            CharacterTable table = world.Characters;
            for (int i = _hitching.Count - 1; i >= 0; i--)
            {
                (CharacterId animal, VehicleId vehicle) = _hitching[i];
                bool found = table.TryResolveNext(animal, out int slot);
                CharacterCold? cold = found ? table.Cold(slot) : null;
                if (cold is { Riding: null } && vehicles.View(world, vehicle) is { Usable: true } view
                    && !Hitch(world, vehicles, view, slot) && cold.Running?.Row == TaskType.MoveCusOrdered) continue;

                _hitching.RemoveAt(i);
            }
        }
        catch (Exception e)
        {
            if (!_faulted) logError($"hitching failed (logged once): {e}");
            _faulted = true;
        }
    }

    public void Hash(ref StateHasher hasher)
    {
        hasher.Add(_hitching.Count);
        foreach ((CharacterId animal, VehicleId vehicle) in _hitching)
        {
            hasher.Add(animal);
            hasher.Add(vehicle.Value);
        }
    }

    /// <summary>Remembers the animals a board order sends to our shafts; any other order to one of them ends that.</summary>
    private void Follow(World world, VehicleSystem vehicles, SimCommand command)
    {
        // VF 0.6.0's crew call, by name: VF 0.5 has no such type.
        if (command.GetType().Name == "BoardCrewsOrder")
        {
            FollowCrews(world, vehicles, command);
            return;
        }

        IReadOnlyList<CharacterId>? named = command switch
        {
            BoardOrder o => o.Characters,
            StopCommand o => o.Characters,
            LeaveVehicleOrder o => o.Characters,
            _ => OrderGiver.Ordered(command),
        };
        if (named is null) return;
        if (named.Count == 0) named = [.. world.Player.Selection];

        _hitching.RemoveAll(h => named.Contains(h.Animal));
        if (command is not BoardOrder board || vehicles.View(world, board.Vehicle) is not { Usable: true } view
            || !IsOurs(view)
            || board.SeatIndex >= 0 && board.SeatIndex != Shafts(view.Definition))
            return;

        CharacterTable table = world.Characters;
        foreach (CharacterId who in named)
            if (table.TryResolveNext(who, out int slot) && table.Cold(slot) is { } cold && SquadRegistry.IsAnimal(cold))
                _hitching.Add((who, view.Id));
    }

    /// <summary>
    /// A crew call sends an animal to its shafts by an order when its Jobs switch is off. Only the animal that has a called vehicle's
    /// shafts as its job is followed, to that vehicle.
    /// </summary>
    private void FollowCrews(World world, VehicleSystem vehicles, SimCommand command)
    {
        if (command.GetType().GetProperty("Vehicles")?.GetValue(command) is not IEnumerable<VehicleId> called) return;

        CharacterTable table = world.Characters;
        foreach (VehicleId id in called.Distinct())
        {
            if (vehicles.View(world, id) is not { Usable: true } view || !IsOurs(view)) continue;
            int seat = Shafts(view.Definition);
            for (int slot = 0; slot < table.HighWater; slot++)
            {
                if (table.Cold(slot) is not { IsPlayer: true, Riding: null } cold || !SquadRegistry.IsAnimal(cold)
                    || !HasAsJob(cold, id, seat)) continue;

                CharacterId animal = table.IdOf(slot);
                _hitching.RemoveAll(h => h.Animal == animal);
                _hitching.Add((animal, id));
            }
        }
    }

    /// <summary>Puts the animal in <paramref name="slot"/> into the empty shafts it stands at.</summary>
    internal static bool Hitch(World world, VehicleSystem vehicles, VehicleSnapshot view, int slot)
    {
        int seat = Shafts(view.Definition);
        if (!view.Riders[seat].IsNone) return false;

        Vector3 point = view.Position + Vector3.Transform(view.Definition.Seats[seat].Position, view.Rotation);
        Vector3 at = world.Characters.Next[slot].Position;
        return HarnessRules.AtShafts(new Vector2(at.X, at.Z), new Vector2(point.X, point.Z))
            && vehicles.Seat(world, view.Id, world.Characters.IdOf(slot), seat);
    }

    private static bool HasAsJob(CharacterCold cold, VehicleId vehicle, int seat) =>
        cold.Jobs.Any(j => j.Site == HarnessRules.SeatJobSite(vehicle.Value, seat));

    /// <summary>The seats of the vehicle that a living character has as a job, absent or not.</summary>
    private static Dictionary<int, CharacterId> Holders(CharacterTable table, VehicleSnapshot view)
    {
        var holders = new Dictionary<int, CharacterId>();
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!table.Next[slot].Alive || table.Cold(slot) is not { Jobs.Count: > 0 } cold) continue;
            for (int seat = 0; seat < view.Riders.Length; seat++)
                if (HasAsJob(cold, view.Id, seat)) holders[seat] = table.IdOf(slot);
        }

        return holders;
    }

    private static bool IsOurs(VehicleSnapshot view) => HarnessVehicles.Kits.Any(k => k.Vehicle == view.Definition.Id);

    internal static int Shafts(VehicleDefinition d) => Enumerable.Range(0, d.Seats.Count).First(s => d.Seats[s].Walks);

    /// <summary>
    /// The framework's rule for taking a seat (VF 0.5.1 VehicleRiders.CanSit) with the seat guard's: not down, carried, carrying, in a bed
    /// or cage, or held by another mod. One in another vehicle may: it gets out first.
    /// </summary>
    private static bool CanTakeSeat(CharacterCold cold) =>
        cold is { InSomething: HeldState.None, Medical: not { Incapacitated: true } } && cold.CarriedBy.IsNone && cold.Carrying.IsNone
        && !SeatGuardPatch.HeldByOther(cold);

    private static IEnumerable<SimCommand> Deal(CharacterTable table, VehicleSnapshot view, BoardOrder board)
    {
        var animals = new List<CharacterId>();
        var people = new List<CharacterId>();
        foreach (CharacterId who in board.Characters)
        {
            if (!table.TryResolveNext(who, out int slot) || table.Cold(slot) is not { } cold) continue;
            if (SquadRegistry.IsAnimal(cold)) animals.Add(who);
            // One who is aboard already keeps its place, and one the framework will not seat takes none from the others.
            else if (cold.Riding?.Vehicle != view.Id && table.Next[slot].Alive && CanTakeSeat(cold)) people.Add(who);
        }

        if (animals.Count > 0) yield return board with { Characters = animals };

        IEnumerable<int> free = Enumerable.Range(0, view.Riders.Length)
            .Where(s => !view.Definition.Seats[s].Walks && view.Riders[s].IsNone);
        foreach ((CharacterId who, int seat) in people.Zip(free))
            yield return board with { Characters = [who], SeatIndex = seat };
    }

    /// <summary>
    /// The shafts for the animals, and for each person a seat that is not the shafts: the one it has as a job, else the one it sits
    /// in, else the next empty one. A seat somebody has as a job goes to nobody else, as when the framework deals seats out. The
    /// framework gives the shafts to the animal named first, so the one that pulls, then the one whose job they are, is named first.
    /// </summary>
    private static IEnumerable<SimCommand> DealJobs(World world, VehicleSnapshot view, SeatJobOrder jobs)
    {
        CharacterTable table = world.Characters;
        var animals = new List<(CharacterId Id, CharacterCold Cold)>();
        var people = new List<CharacterId>();
        foreach (CharacterId who in jobs.Characters.Count > 0 ? jobs.Characters : [.. world.Player.Selection])
        {
            if (!table.TryResolveNext(who, out int slot) || !table.Next[slot].Alive
                || table.Cold(slot) is not { IsPlayer: true } cold) continue;
            if (SquadRegistry.IsAnimal(cold)) animals.Add((who, cold));
            else people.Add(who);
        }

        int shafts = Shafts(view.Definition);
        if (animals.Count > 0)
        {
            IEnumerable<CharacterId> pullerFirst = animals
                .OrderByDescending(a => view.Riders[shafts] == a.Id)
                .ThenByDescending(a => HasAsJob(a.Cold, view.Id, shafts))
                .Select(a => a.Id);
            yield return jobs with { Characters = [.. pullerFirst], SeatIndex = shafts };
        }

        Dictionary<int, CharacterId> held = Holders(table, view);
        int[] places = [.. Enumerable.Range(0, view.Riders.Length).Where(s => !view.Definition.Seats[s].Walks)];
        var free = new Queue<int>(places.Where(s => view.Riders[s].IsNone && !held.ContainsKey(s)));
        foreach (CharacterId who in people)
        {
            int seat = places.FirstOrDefault(s => held.TryGetValue(s, out CharacterId holder) && holder == who, -1);
            if (seat < 0)
                seat = places.FirstOrDefault(s => view.Riders[s] == who && !held.ContainsKey(s), -1);
            if (seat < 0 && !free.TryDequeue(out seat)) continue;

            yield return jobs with { Characters = [who], SeatIndex = seat };
        }
    }
}
