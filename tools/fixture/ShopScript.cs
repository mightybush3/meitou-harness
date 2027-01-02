using System.Collections;
using System.Numerics;
using System.Reflection;
using MeitouHarness;
using Meitou.Data.Gameplay;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using Meitou.Simulation.Population;
using Meitou.Simulation.Trading;
using VehicleFramework.Vehicles;

namespace HarnessFixture;

/// <summary>
/// Goes to every town with an animal shop and lets the engine restock it many times: what really lies in its containers, ours and the
/// shop's own. A shop places its dearest goods first and loses what finds no room, so run it on two builds to see what an item pushes out.
/// </summary>
internal sealed class ShopScript(FixtureLog log) : ITickSystem
{
    private const string AnimalStuff = "63751-rebirth.mod";
    private const int Restocks = 200, Stay = 60;
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static readonly (string Id, string Name)[] Ours =
    [
        (HarnessRules.Light.Id, "light"), (HarnessRules.Medium.Id, "medium"), (HarnessRules.Heavy.Id, "heavy"), (HarnessVehicles.CartKit.Id, "cart kit"),
    ];

    private readonly HashSet<int> _done = [];
    private readonly Dictionary<string, int[]> _with = [];
    private readonly SortedDictionary<string, int> _others = new(StringComparer.Ordinal);
    private List<(string Town, Vector3 At)>? _towns;
    private HashSet<string> _templates = [];
    private int _step, _rolled, _otherUnits;
    private bool _failed;

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        if (_failed) return;
        try { Run(world, ++_step); }
        catch (Exception e) { _failed = true; log.Error($"FAIL shop script stopped at step {_step}: {e}"); }
    }

    private void Run(World world, int step)
    {
        PopulationData data = world.SystemOf<PopulationSystem>()!.Data;
        _towns ??= Towns(data);
        // One stay at home first: the save is still loading what stands round the player.
        if (step <= Stay) return;
        int town = (step - 1) / Stay - 1, tick = (step - 1) % Stay;
        if (town > _towns.Count) return;
        // Shops exist only in towns that are loaded: somebody has to be there.
        if (tick == 0 && town < _towns.Count) Script.Place(world, Traveller(world), _towns[town].At);
        if (tick != Stay - 1) return;
        if (town < _towns.Count) Restock(world, data, _towns[town].Town);
        else Report();
    }

    /// <summary>A player character who can be moved: the leader may ride an animal.</summary>
    private static CharacterId Traveller(World world) => world.Squads.Find(world.Player.Squad)!.Members.OrderBy(m => m.Slot).First(m =>
        world.Characters.TryResolveNext(m, out int s) && world.Characters.Next[s].Alive
        && world.Characters.Cold(s) is { Animal: null, IsPlayer: true, ModHold: null, Riding: null });

    private List<(string, Vector3)> Towns(PopulationData data)
    {
        string player = data.FactionRecord(data.PlayerFaction).Id;
        var towns = new List<(string, Vector3)>();
        foreach (TownSite site in data.Sites)
        {
            var faction = site.Town.Faction is { } id && data.Db.Find(id) is { } record ? FactionData.From(record) : null;
            string[] shops = [.. ResidentHomes.Assign(data.Db, site.Town, faction, site.Buildings, player)
                .Where(h => h.Template.HasShop && h.Template.Vendors.Any(v => v.Id == AnimalStuff)).Select(h => h.Template.Id)];
            if (shops.Length == 0) continue;
            towns.Add((site.Town.Name, site.Position));
            _templates.UnionWith(shops);
        }

        log.Info($"animal shops stand in {towns.Count} towns: {string.Join(", ", towns.Select(t => t.Item1))}");
        return towns;
    }

    private void Restock(World world, PopulationData data, string town)
    {
        TradeSystem trade = world.SystemOf<TradeSystem>()!;
        MethodInfo refill = typeof(TradeSystem).GetMethod("Refill", Any)!, boxes = typeof(TradeSystem).GetMethod("BoxesOf", Any)!;
        int before = _done.Count;
        foreach (var squad in world.Squads.All.ToList())
        {
            // A shop stays loaded for a while after one leaves: counted once.
            if (squad.Shop is not { Building: not null } shop || !_templates.Contains(squad.TemplateId) || !_done.Add(squad.Id)) continue;
            SquadTemplate template = SquadTemplate.From(data.Db.Find(squad.TemplateId)!);
            int[] with = _with[$"{town}/{template.Name} ({squad.Id})"] = new int[Ours.Length];
            int units = 0, fills = shop.Fills;
            for (int k = 0; k < Restocks; k++)
            {
                refill.Invoke(trade, [world, squad, shop, template]);
                // The box type is the engine's own, hence by name.
                List<ItemInstance> stock = [.. ((IEnumerable)boxes.Invoke(trade, [world, shop, squad, null])!).Cast<object>()
                    .SelectMany(b => ((Inventory)b.GetType().GetProperty("Grid", Any)!.GetValue(b)!).Items).Where(i => !i.Unique)];
                for (int i = 0; i < Ours.Length; i++)
                    if (stock.Any(s => s.Record == Ours[i].Id)) with[i]++;
                foreach (ItemInstance item in stock.Where(s => Ours.All(o => o.Id != s.Record)))
                {
                    units += item.Quantity;
                    _others[item.Record] = _others.GetValueOrDefault(item.Record) + item.Quantity;
                }
            }

            if (shop.Fills - fills != Restocks) throw new InvalidOperationException($"{town}: {shop.Fills - fills} of {Restocks} restocks ran");
            _rolled += Restocks;
            _otherUnits += units;
            log.Info($"shop {town}/{template.Name} ({squad.Id}): in {Restocks} restocks "
                + string.Join(", ", Ours.Select((o, i) => $"{o.Name} {with[i]}")) + $"; {units / (float)Restocks:F1} other units each");
        }

        if (_done.Count == before) log.Info($"{town}: no new animal shop is loaded there");
    }

    private void Report()
    {
        for (int i = 0; i < Ours.Length; i++)
        {
            int shops = _with.Values.Count(w => w[i] > 0);
            Check($"animal shops sell the {Ours[i].Name}: {shops} of {_with.Count} shops, {_with.Values.Sum(w => w[i])} of {_rolled} restocks", shops > 0);
        }

        log.Info($"all shops: {_otherUnits / (float)_rolled:F2} units of other goods a restock, {_others.Count} kinds: "
            + string.Join(" ", _others.Select(o => $"{o.Key}={o.Value}")));
    }

    private void Check(string what, bool ok) => log.Info($"{(ok ? "PASS" : "FAIL")} {what}");
}
