using HarmonyLib;
using Xunit;

namespace MeitouHarness.Tests;

public sealed class DriveGatePatchTests
{
    /// <summary>The target and both getters resolve on the pinned framework; a failing check then says once that the gate is off.</summary>
    [Fact]
    public void AFailingCheckIsLoggedOnceAndLeavesTheAnswerAlone()
    {
        var errors = new List<string>();
        var harmony = new Harmony("meitou-harness.tests");
        try
        {
            Assert.True(DriveGatePatch.Install(harmony, errors.Add));

            for (int step = 0; step < 3; step++)
            {
                bool runs = true;
                // Neither a world nor a vehicle: the check throws.
                DriveGatePatch.Postfix(null!, new object(), ref runs);
                Assert.True(runs);
            }

            string error = Assert.Single(errors);
            Assert.StartsWith("drive gate off", error);
            Assert.Contains("NullReferenceException", error);
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
        }
    }
}
