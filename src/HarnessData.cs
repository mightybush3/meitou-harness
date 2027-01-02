using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Economy;
using Meitou.Modding;
using VehicleFramework.Vehicles;

namespace MeitouHarness;

/// <summary>
/// The mod's game data, made in the data phase: the harness and kit items, two researches, the Leather Armour Crafting Bench's rows and
/// the shop lists. Vanilla records only gain references of ours.
/// </summary>
internal static class HarnessData
{
    public const string HarnessResearch = "meitou-harness-research-harness", WagonResearch = "meitou-harness-research-wagon";

    public const string LeatherBench = "2219-gamedata.base", AnimalStuff = "63751-rebirth.mod", BullStuff = "64869-rebirth.mod",
        AdventureShop = "50386-rebirth.mod";

    private const string LeatherArmourCrafting = "2026-gamedata.base", Book = "16855-nodes_otto1.mod", AncientBook = "43953-rebirth.mod";
    private const string Leather = "2292-gamedata.base", Fabrics = "584-gamedata.base", IronPlates = "42159-gamedata.base",
        BuildingMaterial = "580-gamedata.base";

    public static void Add(ModDataContext data)
    {
        VehicleComponents.AddRecords(data, [.. HarnessVehicles.Harnesses, HarnessVehicles.BedSeats]);
        Recipe(data, HarnessRules.Light.Id, 6, (Leather, 1), (Fabrics, 1));
        Recipe(data, HarnessRules.Medium.Id, 8, (Leather, 2), (IronPlates, 1));
        Recipe(data, HarnessRules.Heavy.Id, 12, (Leather, 4), (IronPlates, 3));

        foreach (Kit kit in HarnessVehicles.Kits) AddKit(data, kit);
        Recipe(data, HarnessVehicles.CartKit.Id, 16, (IronPlates, 4), (BuildingMaterial, 6));
        Recipe(data, HarnessVehicles.WagonKit.Id, 32, (IronPlates, 12), (BuildingMaterial, 16));

        AddResearch(data, HarnessResearch, "Draft harnesses", level: 2, hours: 8,
            "Collars, traces and shafts: put an animal in front of a cart and let it do the walking.",
            requires: LeatherArmourCrafting, cost: [new(Book, 3, 0, 0)],
            unlocks: [HarnessRules.Light.Id, HarnessRules.Medium.Id, HarnessVehicles.CartKit.Id]);
        AddResearch(data, WagonResearch, "Draft wagons", level: 3, hours: 12,
            "Four wheels, a longer bed and a harness for the strongest beasts.",
            requires: HarnessResearch, cost: [new(Book, 4, 0, 0), new(AncientBook, 1, 0, 0)],
            unlocks: [HarnessRules.Heavy.Id, HarnessVehicles.WagonKit.Id]);

        Append(data, LeatherBench, "item crafts",
            [.. HarnessRules.Tiers.Select(t => t.Id).Concat(HarnessVehicles.Kits.Select(k => k.Id)).Select(id => new FcsReference(id, 0, 100, 0))]);

        // Value0 is the shop's chance for the item.
        Append(data, AnimalStuff, "items",
            [new(HarnessRules.Light.Id, 100, 0, 0), new(HarnessRules.Medium.Id, 100, 0, 0), new(HarnessRules.Heavy.Id, 50, 0, 0),
                new(HarnessVehicles.CartKit.Id, 50, 0, 0)]);
        Append(data, BullStuff, "items",
            [new(HarnessRules.Medium.Id, 100, 0, 0), new(HarnessRules.Heavy.Id, 50, 0, 0), new(HarnessVehicles.CartKit.Id, 50, 0, 0)]);
        Append(data, AdventureShop, "items", [new(HarnessVehicles.WagonKit.Id, 20, 0, 0)]);
    }

    /// <summary>What the bench takes to make an item; the amounts are hundredths in the data.</summary>
    private static void Recipe(ModDataContext data, string item, int hours, params (string Item, int Count)[] ingredients)
    {
        var change = new FcsRecord { StringId = item, RecordType = FcsRecordType.Item, Flags = 1 };
        change.Ints["production time"] = hours;
        change.Bools["trade item"] = true;
        change.References["ingredients"] = [.. ingredients.Select(i => new FcsReference(i.Item, i.Count * 100, 0, 0))];
        data.Apply(change);
    }

    /// <summary>
    /// Sets each item's margin so that the game asks its design value for it. The design value is the final base price, whatever the
    /// CONSTANTS price multipliers: the game prices a crafted item from its ingredients and <c>profitability</c>, not its <c>value</c>.
    /// Called in the late pass, so that other mods' changes to the recipes, the ingredients and the multipliers are counted.
    /// </summary>
    public static void Price(ModDataContext data)
    {
        PriceConstants prices = PriceConstants.FromDatabase(data.Data);
        var designed = HarnessRules.Tiers.Select(t => (t.Id, t.Value))
            .Concat(HarnessVehicles.Kits.Select(k => (k.Id, k.Value)));
        foreach ((string item, int value) in designed)
        {
            if (data.Data.Find(item) is not { } record)
            {
                data.Log($"no record {item}: it is not priced");
                continue;
            }

            float cost = record.GetReferences("ingredients").Sum(i => data.Data.Find(i.TargetStringId) is { } part
                ? ItemValue.Of(data.Data, part, 0, true, prices) * (i.Values.Value0 / 100f)
                : 0);
            if (HarnessRules.Profitability(value, cost) is not { } profitability)
            {
                data.Log($"{item}: its ingredients are worth nothing, so it is not priced at {value}");
                continue;
            }

            var change = new FcsRecord { StringId = item, RecordType = FcsRecordType.Item, Flags = 1 };
            change.Floats["profitability"] = profitability;
            data.Apply(change);
        }
    }

    private static void AddKit(ModDataContext data, Kit kit)
    {
        FcsRecord record = data.Add(kit.Id, FcsRecordType.Item, kit.Name);
        record.Strings["description"] = kit.Description;
        record.Ints["value"] = kit.Value;
        record.Ints["inventory footprint width"] = kit.Width;
        record.Ints["inventory footprint height"] = kit.Height;
        record.Ints["stackable"] = 1;
        record.Ints["slot"] = 7;
        record.Floats["weight kg"] = kit.Weight;
        record.Floats["icon zoom"] = 2.7f;
        record.Floats["icon offset yaw"] = 90;
        record.Bools["auto icon image"] = true;
        // The vanilla iron plate bundle stands in for a kit's own mesh.
        record.Filenames["mesh"] = record.Filenames["ground mesh"] = @".\data\items\meshes\Item_Armor_Plating.mesh";
        record.Filenames["physics file"] = @".\data\items\meshes\Item_Generic.xml";
    }

    private static void AddResearch(ModDataContext data, string id, string name, int level, int hours, string description,
        string requires, FcsReference[] cost, string[] unlocks)
    {
        FcsRecord record = data.Add(id, FcsRecordType.Research, name);
        record.Strings["category"] = "Crafting";
        record.Strings["description"] = description;
        record.Ints["level"] = level;
        record.Ints["time"] = hours;
        record.Floats["production mult"] = 1;
        record.Floats["repeat mult"] = 1;
        record.References["requirements"] = [new(requires, 0, 0, 0)];
        record.References["cost"] = [.. cost];
        record.References["enable item"] = [.. unlocks.Select(u => new FcsReference(u, 0, 0, 0))];
    }

    private static void Append(ModDataContext data, string record, string list, FcsReference[] references)
    {
        // A total conversion may have dropped the vanilla record; the rest of the mod still works.
        if (data.Data.Find(record) is null)
        {
            data.Log($"no record {record}: nothing added to its '{list}'");
            return;
        }

        data.Edit(record).References[list] = [.. references];
    }
}
