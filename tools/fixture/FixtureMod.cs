using Meitou.Modding;
using Meitou.Simulation;
using VehicleFramework;
using VehicleFramework.Vehicles;

namespace HarnessFixture;

internal sealed class FixtureLog(Action<string> info, Action<string> error) : IVehicleListener
{
    /// <summary>The vehicles spawned in this world, in order. One log instance per world (see <see cref="FixtureMod"/>).</summary>
    public List<VehicleId> Spawned { get; } = [];

    public void Info(string message) => info(message);

    public void Error(string message) => error(message);

    void IVehicleListener.Spawned(World world, VehicleSystem vehicles, VehicleId vehicle) => Spawned.Add(vehicle);
}

public sealed class FixtureMod : IMod
{
    public void Initialize(ModContext context)
    {
        var framework = context.Dependency<VehicleFrameworkMod>(VehicleFrameworkMod.Id)
            ?? throw new InvalidOperationException("Vehicle Framework is not loaded");
        // mod-check builds several worlds: each script listens with a log of its own, which clears when a new world is made.
        var log = new FixtureLog(context.Log, context.LogError);
        framework.AddListener(log);
        framework.AddVehicle(WreckScript.Foreign);
        // run.sh picks the scenario: the drive script (none named), "persist", "crew", "jobs", "hitch", "edge", "wreck", "shops" or "oldload".
        string? scenario = Environment.GetEnvironmentVariable("HARNESS_SCENARIO");
        context.AddSystem("harness-fixture", _ =>
        {
            log.Spawned.Clear();
            return scenario switch
            {
                "persist" => new PersistScript(log),
                "crew" => new CrewScript(log),
                "jobs" => new JobsScript(log),
                "hitch" => new HitchScript(log),
                "edge" => new EdgeScript(log),
                "wreck" => new WreckScript(log),
                "shops" => new ShopScript(log),
                "oldload" => new OldLoadScript(log),
                _ => new Script(log),
            };
        }, SystemAnchor.End);
    }
}
