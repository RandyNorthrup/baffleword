// <copyright file="FixedTimeProvider.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

/// <summary>
/// A clock stopped at one instant, so captured screens show the same dates on every run.
/// </summary>
/// <param name="now">The instant the clock reports.</param>
internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow() => now;
}
