using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Meitou.Simulation;
using Meitou.Simulation.Factions;
using VehicleFramework.Vehicles;

[assembly: InternalsVisibleTo("MeitouHarness.Tests")]

namespace MeitouHarness;

/// <summary>
/// The shaft rule at the drive input. The framework's combat and column driving set routes and drive them inside its own step, so
/// clearing routes from outside comes too late. Its engine step is asked right before the driver: a wagon the rule refuses is told
/// its engine does not run, and holds its brakes whoever set the route. Internal, so found by name; without it the rule only drops
/// orders (<see cref="HarnessSystem"/>) and the failure is logged. Only the step's answer changes: the vehicle's own "engine runs"
/// flag stays true, so a refused wagon still reports a running engine. Cosmetic: its engine of no watts has no sound.
/// </summary>
internal static class DriveGatePatch
{
    private const string Vehicle = "VehicleFramework.Vehicles.Vehicle";

    private static Func<object, VehicleDefinition>? _definition;
    private static Func<object, CharacterId[]>? _riders;
    private static Action<string>? _logError;
    private static bool _faulted;

    public static bool Install(Harmony harmony, Action<string> logError)
    {
        if (AccessTools.Method("VehicleFramework.Vehicles.VehicleEngines:Step") is not { } step) return false;
        if (AccessTools.PropertyGetter(Vehicle + ":Definition") is not { } definition) return false;
        if (AccessTools.PropertyGetter(Vehicle + ":Riders") is not { } riders) return false;

        // Compiled once: the step asks for both on every vehicle.
        _definition = Getter<VehicleDefinition>(definition);
        _riders = Getter<CharacterId[]>(riders);
        (_logError, _faulted) = (logError, false);
        harmony.Patch(step, postfix: new HarmonyMethod(typeof(DriveGatePatch), nameof(Postfix)));
        return true;
    }

    /// <summary>The getter of an internal type's property, callable with the instance as an object.</summary>
    private static Func<object, T> Getter<T>(MethodInfo getter)
    {
        ParameterExpression instance = Expression.Parameter(typeof(object));
        return Expression.Lambda<Func<object, T>>(
            Expression.Convert(Expression.Call(Expression.Convert(instance, getter.DeclaringType!), getter), typeof(T)), instance).Compile();
    }

    internal static void Postfix(World world, object v, ref bool __result)
    {
        try
        {
            if (__result && HarnessSystem.ShaftRefusal(world.Characters, _definition!(v), _riders!(v)) is not null) __result = false;
        }
        catch (Exception e)
        {
            // Never break the framework's step: the vehicle drives as the framework says.
            if (_faulted) return;
            _faulted = true;
            _logError?.Invoke($"drive gate off: its check failed, so a wagon the shaft rule refuses may still drive (logged once): {e.GetType().Name}: {e.Message}");
        }
    }
}
