using System.Collections.Frozen;

namespace MeitouHarness;

/// <summary>
/// How wide each animal body mesh is (bind pose, units of 10 cm, at age scale 1), by file name: measured from the meshes of every
/// animal race in the base game and the load order this mod was made for. A mesh not listed has not been measured, and its animal
/// is refused. The race's "pathfind footprint radius" is not used: it does not follow the width (an iron spider has 8 and is 51
/// wide, a beak thing 12 and is 18 wide), and pathfinding mods change it.
/// </summary>
internal static class AnimalWidths
{
    private static readonly FrozenDictionary<string, float> Widths = new Dictionary<string, float>
    {
        ["acid wasp2.mesh"] = 9.5f, ["antelope.mesh"] = 4.4f, ["antilop.mesh"] = 3.7f, ["arc_abomination.mesh"] = 13.1f,
        ["arc_dragon.mesh"] = 108.8f, ["arc_dragonbge.mesh"] = 170.0f, ["arc_golemearth.mesh"] = 28.7f,
        ["arc_golemice.mesh"] = 28.7f, ["arc_lion.mesh"] = 45.6f, ["arc_risen.mesh"] = 24.1f, ["ash warg.mesh"] = 9.4f,
        ["attackspider.mesh"] = 27.0f, ["beakbot.mesh"] = 23.6f, ["big-bones.mesh"] = 105.4f, ["blood carrier.mesh"] = 28.1f,
        ["bloodhound.mesh"] = 10.6f, ["bone_cat.mesh"] = 11.7f, ["boneyardwolf.mesh"] = 11.1f, ["bull.mesh"] = 13.6f,
        ["bull_nohorns.mesh"] = 12.7f, ["cage_beast.mesh"] = 35.3f, ["carrion crawler.mesh"] = 45.3f, ["chimpanzee.mesh"] = 29.8f,
        ["churchillbot.mesh"] = 51.4f, ["crab.mesh"] = 49.6f, ["crabinator.mesh"] = 49.6f, ["crimper.mesh"] = 28.5f,
        ["crop louse.mesh"] = 45.3f, ["deathclaw.mesh"] = 12.5f, ["destroyer spider.mesh"] = 57.2f, ["dog.mesh"] = 10.5f,
        ["dreadnought strider.mesh"] = 257.6f, ["elephant_turtle.mesh"] = 62.1f, ["enforcer_club.mesh"] = 12.8f,
        ["enforcer_fist.mesh"] = 12.8f, ["fiddler crab.mesh"] = 49.6f, ["flesh_insect.mesh"] = 27.3f, ["fog stalker.mesh"] = 9.5f,
        ["foulhound.mesh"] = 10.4f, ["frog_gorilla.mesh"] = 29.7f, ["giraffe.mesh"] = 17.7f, ["goat.mesh"] = 6.5f,
        ["grid prowler.mesh"] = 8.9f, ["grievewraith.mesh"] = 27.3f, ["grievewraith_matriarch.mesh"] = 27.3f,
        ["gurygory2.0.mesh"] = 54.6f, ["horse.mesh"] = 27.7f, ["iron hound.mesh"] = 8.9f, ["iron skimmer.mesh"] = 47.4f,
        ["kingcrab.mesh"] = 49.6f, ["land_bat.mesh"] = 12.7f, ["landstrider2.mesh"] = 62.1f, ["lizardbird02.mesh"] = 25.9f,
        ["mammal_beak.mesh"] = 17.7f, ["megahaulerbot.mesh"] = 94.9f, ["mudcrab2.mesh"] = 48.5f, ["no shell thing.mesh"] = 17.7f,
        ["pack_beast.mesh"] = 17.4f, ["raptor_7.mesh"] = 7.7f, ["robot.mesh"] = 5.1f, ["robot_worker.mesh"] = 51.4f,
        ["rust jackle.mesh"] = 8.9f, ["sailback.mesh"] = 25.4f, ["skimmaggot.mesh"] = 26.3f, ["skimmer.mesh"] = 45.3f,
        ["skimnymph.mesh"] = 45.3f, ["spider crab2.mesh"] = 48.2f, ["swamp lurker.mesh"] = 8.9f, ["swamp_duck.mesh"] = 9.9f,
        ["swamp_duck_nospikes.mesh"] = 9.5f, ["titus.mesh"] = 50.5f, ["turtle shell thing.mesh"] = 28.8f, ["tyrant3.mesh"] = 7.9f,
        ["v1.mesh"] = 18.1f, ["vilehound.mesh"] = 10.4f, ["walkerrot.mesh"] = 16.7f, ["wasp drone.mesh"] = 12.1f,
        ["wasp hive.mesh"] = 69.3f, ["whale2.mesh"] = 131.2f, ["wheel spider.mesh"] = 57.2f, ["whipper.mesh"] = 13.9f,
        ["wingbeak.mesh"] = 52.1f,
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    /// <summary>The width at age scale 1 of the mesh at <paramref name="meshPath"/> (a game data path), or null when unmeasured.</summary>
    public static float? Of(string meshPath) =>
        Widths.TryGetValue(meshPath[(meshPath.LastIndexOfAny(['/', '\\']) + 1)..], out float width) ? width : null;
}
