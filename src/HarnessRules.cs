using System.Globalization;
using System.Numerics;

namespace MeitouHarness;

/// <summary>A draft harness. <paramref name="MinWidth"/> is the narrowest animal it fits (<see cref="HarnessRules.Width"/>).</summary>
public sealed record HarnessTier(string Id, string Name, float MinWidth, float Watts, int Value, float Weight);

/// <summary>
/// What sits in one shaft seat. A person takes the seat too but pulls nothing. <paramref name="Width"/> is null for an animal
/// whose mesh has not been measured.
/// </summary>
public readonly record struct Puller(bool Animal, float? Width);

/// <summary>The rules that need no game types, so the tests run them as they are.</summary>
public static class HarnessRules
{
    // Widths in units of 10 cm. Goats are 4.4 (teen) to 6.5 (adult), bonedogs 9 to 12 grown, bulls 13 to 14, a grown land bat 16,
    // a grown Garru 17 to 21.
    public static readonly HarnessTier Light = new("meitou-harness-light", "Light draft harness", 4f, 700, 600, 4);
    public static readonly HarnessTier Medium = new("meitou-harness-medium", "Medium draft harness", 8.5f, 1500, 1500, 8);
    public static readonly HarnessTier Heavy = new("meitou-harness-heavy", "Heavy draft harness", 12f, 3000, 3500, 16);

    public static readonly IReadOnlyList<HarnessTier> Tiers = [Light, Medium, Heavy];

    /// <summary>
    /// The widest animal the shafts take, whatever the harness: wider ones are drawn through the wood (a wider shaft set is not
    /// made yet). The shafts are 21.3 apart; the little over is for a full-grown pack Garru (21.4), whose widest point is above them.
    /// </summary>
    public const float MaxWidth = 22;

    public static HarnessTier? Tier(string componentId) => Tiers.FirstOrDefault(t => t.Id == componentId);

    /// <summary>How wide an animal with the body mesh at <paramref name="meshPath"/> is at its age scale; null when unmeasured.</summary>
    public static float? Width(string meshPath, float ageScale) => AnimalWidths.Of(meshPath) * ageScale;

    /// <summary>Why a wagon with this harness may not move (English), or null when it may.</summary>
    public static string? Refusal(HarnessTier tier, IReadOnlyList<Puller> shafts)
    {
        var animals = shafts.Where(p => p.Animal).ToList();
        if (animals.Count == 0) return "no animal in the shafts";
        if (animals.Any(p => p.Width is null)) return "the shafts were not made for that kind of animal";
        if (animals.Any(p => p.Width > MaxWidth)) return "the animal is too big for the shafts";
        return animals.Any(p => p.Width < tier.MinWidth) ? $"the animal is too small for the {tier.Name.ToLowerInvariant()}" : null;
    }

    /// <summary>
    /// Whether an animal whose walk ended at <paramref name="at"/> reached the shaft point: a walk can end about 10 units short.
    /// </summary>
    public static bool AtShafts(Vector2 at, Vector2 shafts) => Vector2.Distance(at, shafts) <= 12;

    /// <summary>The job site by which the framework names a seat held as a job; its saves keep it.</summary>
    public static string SeatJobSite(int vehicle, int seat) =>
        string.Create(CultureInfo.InvariantCulture, $"vehicle-seat:{vehicle}:{seat}");

    /// <summary>
    /// Whether an animal at work may be hitched to this seat when it reaches it: only while it walks on that very seat's job. A
    /// guard or a follower walks too, and may pass any cart.
    /// </summary>
    public static bool MayHitchAtWork(bool walking, string? jobSite, int vehicle, int seat) =>
        walking && jobSite == SeatJobSite(vehicle, seat);

    /// <summary>
    /// The <c>profitability</c> that prices a crafted item at <paramref name="value"/>: its price is its ingredients' value times one
    /// plus this. Never below 0, so dear ingredients set the price; null when they are worth nothing and no margin can help.
    /// </summary>
    public static float? Profitability(int value, float ingredientValue) =>
        ingredientValue > 0 ? Math.Max(value / ingredientValue - 1, 0) : null;

    /// <summary>
    /// Whether a hold belongs to somebody else: another mod's ride or cart seat, which a vehicle seat would overwrite. The framework's
    /// own two (its seats, and the short pause after stepping out of a horn's way) do not count.
    /// </summary>
    public static bool HeldByOther(uint? holdOwner, uint frameworkOwner, uint pauseOwner) =>
        holdOwner is { } owner && owner != frameworkOwner && owner != pauseOwner;

    /// <summary>Whether a new vehicle reaching <paramref name="extent"/> round <paramref name="at"/> touches none of the others.</summary>
    public static bool Clear(Vector2 at, float extent, IEnumerable<(Vector2 At, float Extent)> others) =>
        others.All(o => Vector2.Distance(at, o.At) >= extent + o.Extent);

    /// <summary>
    /// Why a cart or wagon may not be packed up (English), or null when it may. Removing it destroys whatever is in it, so it must be
    /// empty; and a new one is whole, so a damaged one would be repaired for nothing.
    /// </summary>
    public static string? PackRefusal(bool wrecked, float speed, bool hitched, bool manned, int items, bool held, bool damaged) =>
        wrecked ? "it is wrecked" :
        MathF.Abs(speed) > 5 ? "it is still moving" : // 5 units/s = the framework's 0.5 m/s exit speed
        hitched ? "an animal is still hitched to it" :
        manned ? "somebody is in it" :
        items > 0 ? "there are still items in it" :
        held ? "somebody is still holding an item from it" :
        damaged ? "it must be repaired first" : null;

    /// <summary>Why a character cannot assemble a kit (English), or null when it can.</summary>
    public static string? AssembleRefusal(bool ownAndAwake, bool busy, bool hasKit) =>
        !ownAndAwake ? "that character cannot do it" :
        busy ? "they must be on their own feet" :
        !hasKit ? "they carry no kit" : null;
}
