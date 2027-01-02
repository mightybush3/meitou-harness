using Meitou.Simulation;
using VehicleFramework.Vehicles;

namespace MeitouHarness;

/// <summary>
/// Everybody gets off a cart or wagon that is destroyed. The framework tells this before its blast, which throws whoever still has a
/// seat and knocks them out for some seconds; no setting of the blast turns that off (<see cref="HarnessVehicles"/> spares those who stand
/// by). It keeps nothing, so there is nothing to save or hash.
/// </summary>
internal sealed class WreckListener : IVehicleListener
{
    void IVehicleListener.Destroyed(World world, VehicleSystem vehicles, VehicleId vehicle)
    {
        // Other mods' vehicles are told here too.
        if (vehicles.View(world, vehicle) is not { } view || HarnessVehicles.Kits.All(k => k.Vehicle != view.Definition.Id)) return;
        foreach (CharacterId rider in view.Riders.Where(r => !r.IsNone).ToList()) vehicles.Unseat(world, rider);
    }
}
