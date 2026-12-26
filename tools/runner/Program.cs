using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using Meitou.Content;
using Meitou.Data;
using Meitou.Modding;

// DataCheck <save folder> <ticks> <mod folder>...
//
// mod-check's own setup and comparison (its private helpers, by reflection), with the data phase run between preparing and starting
// the mods, as the game does. Reads the game folders only; the save given should be a copy.
internal static class Program
{
    private static readonly string GameDir = typeof(Program).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .First(a => a.Key == "MeitouGameDir").Value!;

    private static int Main(string[] args)
    {
        if (args.Length < 3 || !int.TryParse(args[1], out int ticks))
        {
            Console.Error.WriteLine("usage: DataCheck <save folder> <ticks> <mod folder>...");
            return 2;
        }

        AssemblyLoadContext.Default.Resolving += (context, name) =>
            Path.Combine(GameDir, name.Name + ".dll") is var path && File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
        int code = Run(Path.GetFullPath(args[0]), ticks, [.. args[2..].Select(Path.GetFullPath)]);
        // A thread of the game's or a mod's can outlive the run: nothing of it is wanted now.
        Environment.Exit(code);
        return code;
    }

    // Apart from Main, so the game's types are bound only once the resolver is in place.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Run(string save, int ticks, List<string> folders)
    {
        Type check = Assembly.LoadFrom(Path.Combine(GameDir, "meitou-tools.dll")).GetTypes().Single(t => t.Name == "ModCheck");
        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Static;
        object Call(string name, params object[] parameters) => check.GetMethod(name, Hidden)!.Invoke(null, parameters)!;

        GameInstall install = GameInstall.Locate() ?? throw new InvalidOperationException("no Kenshi install found");
        object setup = Call("LoadSetup", install);
        var db = (GameDatabase)setup.GetType().GetProperty("Db")!.GetValue(setup)!;
        var population = (Meitou.Simulation.Population.PopulationData)setup.GetType().GetProperty("Data")!.GetValue(setup)!;
        var current = check.GetField("s_current", Hidden)!;

        List<ModInfo> mods = [.. folders.Select(f => new ModInfo(Path.GetFileName(f), Path.Combine(f, Path.GetFileName(f) + ".mod"), ModSource.Local))];
        ModHost host = ModHost.Prepare(mods);
        host.EditData(db, mods.Select(m => m.Name).ToHashSet());
        host.Start(new ModHostOptions(mods, db, population, () => (Meitou.Simulation.World?)current.GetValue(null)));
        foreach (string notice in host.Notices) Console.Error.WriteLine("mods      " + notice);

        Type optionsType = check.GetNestedType("Options", BindingFlags.NonPublic)!;
        object options = Activator.CreateInstance(optionsType, save, ticks, 4, folders)!;
        return (int)Call("Compare", options, setup, host);
    }
}
