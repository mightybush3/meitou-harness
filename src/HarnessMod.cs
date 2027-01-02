using Meitou.Modding;
using Meitou.Simulation;
using VehicleFramework;
using VehicleFramework.Vehicles;

namespace MeitouHarness;

/// <summary>Entry point: two animal-drawn vehicles for the Vehicle Framework, their harnesses and kits.</summary>
public sealed class HarnessMod : IMod, IModDataPhase
{
    public void EditData(ModDataContext context) => HarnessData.Add(context);

    public void EditLateData(ModDataContext context) => HarnessData.Price(context);

    public void Initialize(ModContext context)
    {
        // Registration failures throw on purpose: the engine then refuses the mod, which beats half of it running.
        var framework = context.Dependency<VehicleFrameworkMod>(VehicleFrameworkMod.Id)
            ?? throw new InvalidOperationException("Vehicle Framework is not loaded");
        foreach (ComponentDefinition harness in HarnessVehicles.Harnesses) framework.AddComponent(harness);
        framework.AddComponent(HarnessVehicles.BedSeats);
        framework.AddVehicle(HarnessVehicles.Cart());
        framework.AddVehicle(HarnessVehicles.Wagon());
        VehicleComponents.AddPickerCategories(context, HarnessVehicles.Harnesses);
        foreach (Kit kit in HarnessVehicles.Kits) context.AddItemPickerCategory(kit.Id, "Meitou Harness", "");

        try
        {
            if (!SeatGuardPatch.Install(context.Harmony)) context.Log("seat guard off: the framework's seat check was not found");
        }
        catch (Exception e)
        {
            context.Log($"seat guard off: {e.GetType().Name}: {e.Message}");
        }

        try
        {
            if (!DriveGatePatch.Install(context.Harmony, context.LogError)) context.Log("drive gate off: the framework's engine step was not found");
        }
        catch (Exception e)
        {
            context.Log($"drive gate off: {e.GetType().Name}: {e.Message}");
        }

        // VF 0.5 has neither a seat for each nor a crew call; a later one that has the first should still have the second.
        Type? crewCall = typeof(VehicleSystem).Assembly.GetType("VehicleFramework.Vehicles.BoardCrewsOrder");
        if ((crewCall is not null || typeof(SeatJobOrder).GetField("Each") is not null) && crewCall?.GetProperty("Vehicles") is null)
            context.Log("crew call hitching off: the framework's crew call was not found");

        var shared = new KitView();
        framework.AddListener(shared);
        framework.AddListener(new WreckListener());
        // Ahead of the framework's system, so that a board order is still there to be dealt out.
        context.AddSystem("harness-boarding", _ => new BoardingOrders(context.LogError), SystemAnchor.Before(StandardParts.Animation));
        context.AddSystem("harness", _ => new HarnessSystem(shared, context.LogError), SystemAnchor.End);
        context.AddUi(new KitMenu(shared));
        context.Log("meitou-harness initialized: draft cart and wagon, 3 harness tiers");
    }
}
