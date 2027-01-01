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

            if (!commands.Any(c => c is BoardOrder { SeatIndex: < 0, Characters.Count: > 1 })) return commands;
            if (world.SystemOf<VehicleSystem>() is not { } vehicles) return commands;

            var dealt = new List<SimCommand>();
            foreach (SimCommand command in commands)
            {
                if (command is BoardOrder { SeatIndex: < 0, Characters.Count: > 1 } board
                    && vehicles.View(world, board.Vehicle) is { Usable: true } view && view.Definition.Id == HarnessVehicles.WagonId)
                    dealt.AddRange(Deal(world.Characters, view, board));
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

    // Before the framework's step of the same tick: an animal whose walk has ended is seated here, and the framework then drops its own
    // entry for it.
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
                if (cold is { Riding: null, Running.Row: TaskType.MoveCusOrdered }) continue;

                _hitching.RemoveAt(i);
                if (cold is not { Riding: null } || vehicles.View(world, vehicle) is not { Usable: true } view) continue;

                int seat = Shafts(view.Definition);
                Vector3 point = view.Position + Vector3.Transform(view.Definition.Seats[seat].Position, view.Rotation);
                Vector3 at = table.Next[slot].Position;
                if (HarnessRules.AtShafts(new Vector2(at.X, at.Z), new Vector2(point.X, point.Z)))
                    vehicles.Seat(world, vehicle, animal, seat);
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
            || !HarnessVehicles.Kits.Any(k => k.Vehicle == view.Definition.Id)
            || board.SeatIndex >= 0 && board.SeatIndex != Shafts(view.Definition))
            return;

        CharacterTable table = world.Characters;
        foreach (CharacterId who in named)
            if (table.TryResolveNext(who, out int slot) && table.Cold(slot) is { } cold && SquadRegistry.IsAnimal(cold))
                _hitching.Add((who, view.Id));
    }

    private static int Shafts(VehicleDefinition d) => Enumerable.Range(0, d.Seats.Count).First(s => d.Seats[s].Walks);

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
}
