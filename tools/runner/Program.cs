using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Save;
using Meitou.Data.World;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Population;
using Meitou.Simulation.Saving;

// DataCheck <save folder> <ticks> [--save-after <ticks>] <mod folder>...
//
// mod-check's own setup and comparison (its private helpers, by reflection), with the data phase run between preparing and starting
// the mods, as the game does. With --save-after the save is first played that many ticks, saved beside itself as <save folder>-saved,
// and that save is what gets compared: every run of the comparison loads it. Reads the game folders only; the save given should be a
// copy.
internal static class Program
{
    private static readonly string GameDir = typeof(Program).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .First(a => a.Key == "MeitouGameDir").Value!;

    private static int Main(string[] args)
    {
        int saveAfter = 0;
        bool saving = args.Length > 3 && args[2] == "--save-after" && int.TryParse(args[3], out saveAfter);
        int first = saving ? 4 : 2;
        if (args.Length <= first || !int.TryParse(args[1], out int ticks))
        {
            Console.Error.WriteLine("usage: DataCheck <save folder> <ticks> [--save-after <ticks>] <mod folder>...");
            return 2;
        }

        AssemblyLoadContext.Default.Resolving += (context, name) =>
            Path.Combine(GameDir, name.Name + ".dll") is var path && File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
        int code = Run(Path.GetFullPath(args[0]), ticks, saveAfter, [.. args[first..].Select(Path.GetFullPath)]);
        // A thread of the game's or a mod's can outlive the run: nothing of it is wanted now.
        Environment.Exit(code);
        return code;
    }

    // Apart from Main, so the game's types are bound only once the resolver is in place.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Run(string save, int ticks, int saveAfter, List<string> folders)
    {
        Type check = Assembly.LoadFrom(Path.Combine(GameDir, "meitou-tools.dll")).GetTypes().Single(t => t.Name == "ModCheck");
        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Static;
        object Call(string name, params object[] parameters) => check.GetMethod(name, Hidden)!.Invoke(null, parameters)!;

        GameInstall install = GameInstall.Locate() ?? throw new InvalidOperationException("no Kenshi install found");
        object setup = Call("LoadSetup", install);
        var db = (GameDatabase)setup.GetType().GetProperty("Db")!.GetValue(setup)!;
        var population = (PopulationData)setup.GetType().GetProperty("Data")!.GetValue(setup)!;
        var current = check.GetField("s_current", Hidden)!;

        List<ModInfo> mods = [.. folders.Select(f => new ModInfo(Path.GetFileName(f), Path.Combine(f, Path.GetFileName(f) + ".mod"), ModSource.Local))];
        ModHost host = ModHost.Prepare(mods);
        host.EditData(db, mods.Select(m => m.Name).ToHashSet());
        host.Start(new ModHostOptions(mods, db, population, () => (World?)current.GetValue(null)));
        foreach (string notice in host.Notices) Console.Error.WriteLine("mods      " + notice);

        if (saveAfter > 0) save = PlayAndSave(save, saveAfter, db, population, host, w => current.SetValue(null, w));

        Type optionsType = check.GetNestedType("Options", BindingFlags.NonPublic)!;
        object options = Activator.CreateInstance(optionsType, save, ticks, 4, folders)!;
        return (int)Call("Compare", options, setup, host);
    }

    /// <summary>Loads the save as mod-check does, plays it, and writes what the game's own save would: the world and the mods' data.</summary>
    private static string PlayAndSave(string save, int ticks, GameDatabase db, PopulationData population, ModHost host,
        Action<World?> current)
    {
        GameInstall install = GameInstall.Locate()!;
        WorldLevelData levels = WorldLevelData.Load(install, includeInteriors: true);
        population.LevelBuildingIds ??= new LevelBuildingIds(levels);
        var map = TerrainHeightmap.Open(install);
        var walk = new OpenGroundWalkability((x, z) => map.HeightAt(x, z));
        var systems = StandardSystems.Build(population, walk, new StandardSystemOptions
        {
            SynchronousPaths = true, Extensions = host.Simulation, Population = new PopulationSettings { Background = false },
        }).Systems;

        using var world = new World(new WorldSettings { Seed = 1, Threads = 1, PublishSnapshots = false }, walk, systems);
        current(world);
        SaveGame from = SaveGame.Load(SaveFolder.Open(save));
        LoadedSave loaded = SaveLoader.Load(world, from, population, new SaveLoadOptions { Appearances = population.Appearances });
        host.RestoreSaveData(world, from.ModData);
        CharacterId leader = world.Squads.Find(world.Player.Squad)!.Leader;
        world.Commands.Enqueue(new FocusCommand(world.Characters.Previous[leader.Slot].Position) { Tick = world.Tick });
        for (int i = 0; i < ticks; i++) world.RunTick();

        double hours = world.GameHours;
        var clock = new SaveClock((int)(hours / 24), (int)(hours % 24), (int)(hours * 60 % 60));
        SaveGame written = SaveCapture.Capture(world, population, clock, loaded, new SaveCaptureOptions { Levels = levels });
        host.CaptureSaveData(world, written.ModData);
        string folder = save.TrimEnd('/', '\\') + "-saved";
        written.Write(folder);
        current(null);
        Console.WriteLine($"save      written after {ticks} ticks");
        return folder;
    }
}
