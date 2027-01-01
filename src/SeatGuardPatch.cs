using HarmonyLib;
using Meitou.Simulation;
using Meitou.Simulation.Carriers;
using VehicleFramework;

namespace MeitouHarness;

/// <summary>
/// The framework seats a character without looking at another mod's hold and overwrites it (a Kenshi Ride rider, a Meitou Mounts cart
/// passenger). This makes such a character unable to take any vehicle seat until that mod lets it go. The method is internal, so it is
/// found by name; without it the guard is off and logged.
/// </summary>
internal static class SeatGuardPatch
{
    private const string Target = "VehicleFramework.Vehicles.VehicleRiders:CanSit";

    private static readonly uint Framework = CarrierId.OwnerOf(VehicleFrameworkMod.Id);

    /// <summary>The framework's hold on one who stepped out of a honking vehicle's way (internal there, so its name is repeated).</summary>
    private static readonly uint Pause = CarrierId.OwnerOf(VehicleFrameworkMod.Id + ".pause");

    public static bool HeldByOther(CharacterCold? cold) => HarnessRules.HeldByOther(cold?.ModHold?.By.Owner, Framework, Pause);

    public static bool Install(Harmony harmony)
    {
        if (AccessTools.Method(Target) is not { } method) return false;
        harmony.Patch(method, prefix: new HarmonyMethod(typeof(SeatGuardPatch), nameof(Prefix)));
        return true;
    }

    private static bool Prefix(World world, int slot, ref bool __result)
    {
        try
        {
            if (!HeldByOther(world.Characters.Cold(slot))) return true;
            __result = false;
            return false;
        }
        catch
        {
            return true; // Never break the framework's own check.
        }
    }
}
