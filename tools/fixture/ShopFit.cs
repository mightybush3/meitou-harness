using MeitouHarness;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Construction;
using Meitou.Data.World;
using Meitou.Simulation.Population;

namespace HarnessFixture;

/// <summary>
/// A shop fill drops whatever fits in none of the shop's containers. Houses every town's residents as the game does and asks, for each
/// trader that draws from a list we added to, whether one of its stock containers is big enough for each of our items on that list.
/// </summary>
internal static class ShopFit
{
    private static readonly (string List, string Name)[] Lists =
        [("63751-rebirth.mod", "animal stuff"), ("64869-rebirth.mod", "bull stuff"), ("50386-rebirth.mod", "adventure shop")];

    /// <summary>Each item the mod sells and the cells it takes (the harnesses': their definitions').</summary>
    private static readonly IReadOnlyDictionary<string, (int Width, int Height)> Sizes = HarnessVehicles.Harnesses
        .Select(h => (h.Id, (h.Width, h.Height)))
        .Concat(HarnessVehicles.Kits.Select(k => (k.Id, (k.Width, k.Height))))
        .ToDictionary(x => x.Item1, x => x.Item2);

    public static void Run(PopulationData data, FixtureLog log)
    {
        GameDatabase db = data.Db;
        string player = data.FactionRecord(data.PlayerFaction).Id;
        var shops = new List<(string Town, SquadTemplate Template, TownBuilding Home)>();
        foreach (TownSite site in data.Sites)
        {
            var faction = site.Town.Faction is { } id && db.Find(id) is { } record ? FactionData.From(record) : null;
            shops.AddRange(ResidentHomes.Assign(db, site.Town, faction, site.Buildings, player)
                .Where(h => h.Template.HasShop)
                .Select(h => (site.Town.Name, h.Template, h.Building)));
        }

        SquadTemplate[] templates = [.. SquadTemplate.LoadAll(db).Where(t => t.HasShop)];
        foreach ((string list, string name) in Lists)
        {
            var housed = shops.Where(s => s.Template.Vendors.Any(v => v.Id == list)).ToList();
            // A home without a stock container makes no building shop: the goods are the squad's own, and this check does not judge them.
            var selling = housed.Where(s => s.Home.Fixtures.Any(f => f.HoldsShopStock)).ToList();
            log.Info($"{name}: {selling.Count} town shop(s) with containers, {housed.Count - selling.Count} housed without; "
                + $"{templates.Count(t => t.Vendors.Any(v => v.Id == list) && housed.All(s => s.Template.Id != t.Id))} trader template(s) no town houses");
            string[] ours = [.. db.Find(list)!.GetReferences("items").Select(r => r.TargetStringId).Where(Sizes.ContainsKey)];
            foreach (string item in ours)
            {
                (int width, int height) = Sizes[item];
                string[] without = [.. selling.Where(s => !s.Home.Fixtures.Any(f => Takes(db, f, item, width, height)))
                    .Select(s => $"{s.Town}/{s.Template.Name}")];
                log.Info($"{(selling.Count == 0 ? "info" : selling.Count > without.Length ? "PASS" : "FAIL")} {name}: {item} ({width}x{height}) fits "
                    + $"in {selling.Count - without.Length} of {selling.Count} town shops"
                    + (without.Length == 0 ? "" : ", not in " + string.Join("; ", without.Distinct().Order(StringComparer.Ordinal))));
            }
        }
    }

    /// <summary>A stock container for ordinary items, unrestricted or listing this one, with room for its cells.</summary>
    private static bool Takes(GameDatabase db, TownFixture f, string item, int width, int height)
    {
        if (!f.HoldsShopStock || f.StorageWidth < width || f.StorageHeight < height || db.Find(f.RecordId) is not { } record) return false;
        // As the fill does: only a resource storage is for one type of record, and a list on the container limits it.
        if (MachineData.From(db, record) is not { } machine) return true;
        bool ordinary = machine.Function != MachineData.ResourceStorageFunction || machine.ItemTypeLimit == FcsRecordType.Item;
        return ordinary && (machine.StorageLimit.Count == 0 || machine.StorageLimit.Contains(item));
    }
}
