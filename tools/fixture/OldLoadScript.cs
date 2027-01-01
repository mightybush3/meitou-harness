using System.Globalization;
using MeitouHarness;
using Meitou.Simulation;
using Meitou.Simulation.Player;
using VehicleFramework.Vehicles;

namespace HarnessFixture;

/// <summary>
/// Loads a save the 0.2.0 build made (two wagons with two seats: one under way with a Garru, one standing with a person in the
/// shafts) and what it wrote beside it: <c>id;x;z;had a goal;coachman shafts</c> by lasting id, in HARNESS_EXPECT.
/// </summary>
internal sealed class OldLoadScript(FixtureLog log) : ITickSystem
{
    private sealed record Old(VehicleId Id, float X, float Z, bool Moving, string Coach, string Shafts);

    private readonly Old[] _old =
    [
        .. File.ReadAllLines(Environment.GetEnvironmentVariable("HARNESS_EXPECT")!).Select(line =>
        {
            string[] part = line.Split(';');
            string[] riders = part[4].Split(' ');
            return new Old(new VehicleId(int.Parse(part[0], CultureInfo.InvariantCulture)), float.Parse(part[1], CultureInfo.InvariantCulture),
                float.Parse(part[2], CultureInfo.InvariantCulture), bool.Parse(part[3]), riders[0], riders[1]);
        }),
    ];

    private int _step;
    private bool _failed;
    private System.Numerics.Vector3 _from;

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        if (_failed) return;
        try { Run(world, world.SystemOf<VehicleSystem>()!, ++_step); }
        catch (Exception e) { _failed = true; log.Error($"FAIL old-load script stopped at step {_step}: {e}"); }
    }

    private static string Who(World world, CharacterId id) => id.IsNone ? "0" : world.LastingIds.GetOrGive(id).ToString();

    private void Run(World world, VehicleSystem vehicles, int step)
    {
        Old moving = _old[0], standing = _old[1];
        VehicleSnapshot View(Old old) => Script.View(world, vehicles, old.Id);

        switch (step)
        {
            case 10:
                Check("old save: both wagons are there", vehicles.Count == 2);
                foreach (Old old in _old)
                {
                    VehicleSnapshot view = View(old);
                    string name = old.Moving ? "under way" : "standing";
                    log.Info($"loaded wagon {old.Id.Value} ({name}): seats {view.Riders.Length}, riders [{string.Join(' ', view.Riders.Select(r => Who(world, r)))}]");
                    Check($"old save, {name}: six seats", view.Riders.Length == 6);
                    Check($"old save, {name}: where it was", MathF.Abs(view.Position.X - old.X) < 8 && MathF.Abs(view.Position.Z - old.Z) < 8);
                    Check($"old save, {name}: the coachman drives", Who(world, view.Riders[0]) == old.Coach);
                    Check($"old save, {name}: the harness is fitted", view.Definition.Installed.ContainsKey(HarnessVehicles.Slot));
                    Check($"old save, {name}: the cargo is kept ({view.Items} items)", view.Items > 0);
                    Check($"old save, {name}: every rider is at its seat", Wagons.AtTheirSeats(world, view));
                }

                Check("old save, under way: the Garru is still in the shafts", Who(world, View(moving).Riders[1]) == moving.Shafts);
                VehicleSnapshot other = View(standing);
                int bed = Array.FindIndex(other.Riders, r => Who(world, r) == standing.Shafts);
                Check($"old save, standing: the person from the shafts sits on the bed (seat {bed}), the shafts are free",
                    bed >= 2 && other.Riders[1].IsNone);
                break;

            case 20:
                Check("old save: both wagons have their combat AI turned off", _old.All(o => View(o).CombatStance == CombatStance.Off));
                VehicleSnapshot wagon = View(moving);
                _from = wagon.Position;
                world.Commands.Enqueue(new MoveOrder([wagon.Riders[0]], _from with
                    { Z = _from.Z + 1500, Y = world.Walkability.TerrainHeight(_from.X, _from.Z + 1500) }) { Tick = world.Tick });
                break;
            case 170:
                float went = Script.Distance(_from, View(moving).Position);
                Check($"old save: it drives again (moved {went:F0}) with its riders", went > 30 && !View(moving).Riders[0].IsNone && !View(moving).Riders[1].IsNone);
                vehicles.DriveTo(moving.Id, null);
                break;
        }
    }

    private void Check(string what, bool ok) => log.Info($"{(ok ? "PASS" : "FAIL")} {what}");
}
