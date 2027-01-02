using System.Numerics;
using Xunit;

namespace MeitouHarness.Tests;

public class HarnessRulesTests
{
    private static readonly Puller Garru = new(Animal: true, Width: 17.4f);
    private static readonly Puller Person = new(Animal: false, Width: null);

    private static string? Refusal(HarnessTier tier, float? width) => HarnessRules.Refusal(tier, [new Puller(Animal: true, width)]);

    [Fact]
    public void EmptyShaftsStopTheWagon() =>
        Assert.Equal("no animal in the shafts", HarnessRules.Refusal(HarnessRules.Light, []));

    [Fact]
    public void APersonPullsNothing() =>
        Assert.Equal("no animal in the shafts", HarnessRules.Refusal(HarnessRules.Light, [Person]));

    [Theory]
    [InlineData("meitou-harness-light", 4f)]
    [InlineData("meitou-harness-medium", 8.5f)]
    [InlineData("meitou-harness-heavy", 12f)]
    public void EachHarnessTakesItsNarrowestAndNothingNarrower(string harness, float narrowest)
    {
        HarnessTier tier = HarnessRules.Tier(harness)!;
        Assert.Null(Refusal(tier, narrowest));
        Assert.Contains("too small", Refusal(tier, narrowest - 0.1f));
    }

    [Theory]
    [InlineData("meitou-harness-light")]
    [InlineData("meitou-harness-medium")]
    [InlineData("meitou-harness-heavy")]
    public void EveryHarnessTakesUpToTheShaftsAndNoWider(string harness)
    {
        HarnessTier tier = HarnessRules.Tier(harness)!;
        Assert.True(tier.MinWidth < HarnessRules.MaxWidth);
        Assert.Null(Refusal(tier, HarnessRules.MaxWidth));
        Assert.Equal("the animal is too big for the shafts", Refusal(tier, HarnessRules.MaxWidth + 0.1f));
    }

    [Fact]
    public void AnUnmeasuredAnimalIsRefused() =>
        Assert.Equal("the shafts were not made for that kind of animal", Refusal(HarnessRules.Light, null));

    // Game data: the mesh and the animal record's age scales (min at age 0, max at age 1).
    [Theory]
    [InlineData("goat.mesh", 1f, true, false, false)]
    [InlineData("dog.mesh", 0.85f, true, true, false)]
    [InlineData("bull.mesh", 1f, true, true, true)]
    [InlineData("bull_nohorns.mesh", 1f, true, true, true)]
    [InlineData("pack_beast.mesh", 1f, true, true, true)]
    [InlineData("pack_beast.mesh", 1.23f, true, true, true)]
    [InlineData("land_bat.mesh", 1.25f, true, true, true)]
    [InlineData("Mammal_beak.mesh", 1f, true, true, true)]
    [InlineData("frog_gorilla.mesh", 0.85f, false, false, false)]
    [InlineData("flesh_insect.mesh", 1f, false, false, false)]
    [InlineData("skimmer.mesh", 0.8f, false, false, false)]
    [InlineData("robot_worker.mesh", 1f, false, false, false)]
    [InlineData("Crimper.mesh", 1.5f, false, false, false)]
    [InlineData("whale2.mesh", 0.95f, false, false, false)]
    public void RealAnimalsFitAsTheReadmeSays(string mesh, float scale, bool light, bool medium, bool heavy)
    {
        float? width = HarnessRules.Width(mesh, scale);
        Assert.NotNull(width);
        Assert.Equal([light, medium, heavy], HarnessRules.Tiers.Select(t => Refusal(t, width) is null));
    }

    [Theory]
    [InlineData(@".\data\character\meshes\Pack_Beast.MESH", 0.5f, 8.7f)]
    [InlineData("./mods/x/goat.mesh", 1f, 6.5f)]
    public void WidthIsTheMeshByFileNameTimesTheAgeScale(string path, float scale, float width) =>
        Assert.Equal(width, HarnessRules.Width(path, scale)!.Value, 0.001f);

    [Fact]
    public void AnUnknownMeshHasNoWidth() => Assert.Null(HarnessRules.Width("not-a-mesh.mesh", 1));

    [Fact]
    public void OneAnimalOfAPairIsEnough() =>
        Assert.Null(HarnessRules.Refusal(HarnessRules.Medium, [Garru, Person]));

    [Fact]
    public void ATooSmallAnimalInAPairStopsTheWagon() =>
        Assert.Contains("too small", HarnessRules.Refusal(HarnessRules.Medium, [Garru, new Puller(Animal: true, Width: 6.5f)]));

    [Fact]
    public void TiersGrowInSizeAndPower()
    {
        Assert.Equal(HarnessRules.Tiers.OrderBy(t => t.MinWidth), HarnessRules.Tiers);
        Assert.Equal(HarnessRules.Tiers.OrderBy(t => t.Watts), HarnessRules.Tiers);
        Assert.Null(HarnessRules.Tier("some-other-component"));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(7u, false)]
    [InlineData(8u, true)]
    [InlineData(9u, false)]
    public void OnlyAnotherModsHoldBlocksASeat(uint? owner, bool blocked) =>
        Assert.Equal(blocked, HarnessRules.HeldByOther(owner, frameworkOwner: 7, pauseOwner: 9));

    [Theory]
    [InlineData(40, true)]
    [InlineData(30, false)]
    public void ANewVehicleKeepsClearOfTheOthers(float distance, bool clear) =>
        Assert.Equal(clear, HarnessRules.Clear(Vector2.Zero, 18, [(new Vector2(distance, 0), 18)]));

    [Theory]
    [InlineData(true, false, true, true)]
    [InlineData(false, false, true, false)]
    [InlineData(true, true, true, false)]
    [InlineData(true, false, false, false)]
    public void AssemblingNeedsAFreeOwnCharacterWithAKit(bool ownAndAwake, bool busy, bool hasKit, bool allowed) =>
        Assert.Equal(allowed, HarnessRules.AssembleRefusal(ownAndAwake, busy, hasKit) is null);

    [Theory]
    [InlineData(600, 200, 2f)]
    [InlineData(4000, 4000, 0f)]
    [InlineData(600, 900, 0f)]
    [InlineData(600, 0, null)]
    public void TheMarginBringsTheIngredientsToTheDesignValueAndIsNeverALoss(int value, float ingredients, float? margin) =>
        Assert.Equal(margin, HarnessRules.Profitability(value, ingredients));

    [Theory]
    [InlineData(false, 0, false, false, 0, false, false, null)]
    [InlineData(false, -5, false, false, 0, false, false, null)]
    [InlineData(true, 30, true, true, 1, false, true, "it is wrecked")]
    [InlineData(false, -6, true, true, 1, false, true, "it is still moving")]
    [InlineData(false, 0, true, true, 1, false, true, "an animal is still hitched to it")]
    [InlineData(false, 0, false, true, 1, false, true, "somebody is in it")]
    [InlineData(false, 0, false, false, 1, false, true, "there are still items in it")]
    [InlineData(false, 0, false, false, 0, false, true, "it must be repaired first")]
    [InlineData(false, 0, false, false, 0, true, false, "somebody is still holding an item from it")]
    public void OnlyAWholeEmptyStandingCartIsPackedUp(
        bool wrecked, float speed, bool hitched, bool manned, int items, bool held, bool damaged, string? refusal) =>
        Assert.Equal(refusal, HarnessRules.PackRefusal(wrecked, speed, hitched, manned, items, held, damaged));

    [Theory]
    [InlineData(true, "vehicle-seat:3:1", true)]
    [InlineData(false, "vehicle-seat:3:1", false)] // it stands
    [InlineData(true, "vehicle-seat:4:1", false)] // another cart's shafts
    [InlineData(true, "vehicle-seat:3:0", false)] // the coachman's seat
    [InlineData(true, null, false)] // a guard or a follower: its job names a character, not a site
    public void AnAnimalAtWorkIsHitchedOnlyOnItsWayToThoseShafts(bool walking, string? jobSite, bool hitched) =>
        Assert.Equal(hitched, HarnessRules.MayHitchAtWork(walking, jobSite, vehicle: 3, seat: 1));
}
