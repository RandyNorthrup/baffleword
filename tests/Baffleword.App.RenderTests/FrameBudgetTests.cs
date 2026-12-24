// <copyright file="FrameBudgetTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using AwesomeAssertions;
using Xunit;

/// <summary>
/// A frame's time is judged where the evidence runs, on the
/// project's own machine, and only reported on a shared CI runner, whose speed varies from run to run; the tests'
/// controls and their zero-allocation checks hold everywhere.
/// </summary>
public sealed class FrameBudgetTests
{
    [Fact]
    public void AFrameOverItsBudget_FailsOnTheProjectsMachine()
    {
        Action judge = () => FrameBudget.Check(9.5, 8, "the frame takes under half of a 60 fps frame", onSharedRunner: false);

        judge.Should().Throw<Exception>().WithMessage("*under half of a 60 fps frame*");
    }

    [Fact]
    public void AFrameOverItsBudget_IsOnlyReported_OnASharedCiRunner()
    {
        Action judge = () => FrameBudget.Check(21.9, 8, "the frame takes under half of a 60 fps frame", onSharedRunner: true);

        judge.Should().NotThrow("a shared runner's speed varies from run to run");
    }

    [Fact]
    public void AFrameWithinItsBudget_PassesEverywhere()
    {
        FrameBudget.Check(4.2, 8, "the frame takes under half of a 60 fps frame", onSharedRunner: false);
        FrameBudget.Check(4.2, 8, "the frame takes under half of a 60 fps frame", onSharedRunner: true);
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("TRUE", true)]
    [InlineData("false", false)]
    [InlineData(null, false)]
    public void ASharedRunner_IsWhereCiIsSetToTrue(string? ci, bool shared) =>
        FrameBudget.IsSharedRunner(ci).Should().Be(shared);

    [Fact]
    public void TheReport_SaysWhereTheBudgetIsAsserted()
    {
        FrameBudget.Where(onSharedRunner: true).Should().Be("reported only, on a shared CI runner");
        FrameBudget.Where(onSharedRunner: false).Should().Be("asserted");
    }
}
