// <copyright file="FrameBudget.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using AwesomeAssertions;

/// <summary>
/// Judges a frame's time against its budget. The budget is asserted where the
/// evidence runs, on the project's own machine; on a shared CI runner (<c>CI=true</c>), whose speed varies from run to
/// run, the time is only reported. A test's controls and its zero-allocation checks hold everywhere.
/// </summary>
internal static class FrameBudget
{
    /// <summary>Gets a value indicating whether the tests run on a shared CI runner.</summary>
    public static bool OnSharedRunner { get; } = IsSharedRunner(Environment.GetEnvironmentVariable("CI"));

    /// <summary>
    /// Tells whether a <c>CI</c> environment value names a shared CI runner.
    /// </summary>
    /// <param name="ci">The <c>CI</c> environment variable, or <see langword="null"/> when it isn't set.</param>
    /// <returns><see langword="true"/> on a shared CI runner.</returns>
    public static bool IsSharedRunner(string? ci) => string.Equals(ci, "true", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Says, for a timing report, where the budget is judged.
    /// </summary>
    /// <param name="onSharedRunner">Whether the tests run on a shared CI runner.</param>
    /// <returns>"asserted", or that it is only reported on a shared CI runner.</returns>
    public static string Where(bool onSharedRunner) => onSharedRunner ? "reported only, on a shared CI runner" : "asserted";

    /// <summary>
    /// Asserts a frame's median time is under its budget, unless the tests run on a shared CI runner.
    /// </summary>
    /// <param name="median">The median frame time, in milliseconds.</param>
    /// <param name="budget">The budget, in milliseconds.</param>
    /// <param name="because">Why the budget holds.</param>
    /// <param name="onSharedRunner">Whether the tests run on a shared CI runner.</param>
    public static void Check(double median, double budget, string because, bool onSharedRunner)
    {
        if (!onSharedRunner)
        {
            median.Should().BeLessThan(budget, because);
        }
    }

    /// <summary>
    /// Asserts a frame's median time is under its budget where the tests run (see <see cref="OnSharedRunner"/>).
    /// </summary>
    /// <param name="median">The median frame time, in milliseconds.</param>
    /// <param name="budget">The budget, in milliseconds.</param>
    /// <param name="because">Why the budget holds.</param>
    public static void Check(double median, double budget, string because) => Check(median, budget, because, OnSharedRunner);
}
