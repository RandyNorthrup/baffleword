// <copyright file="FxClockMessage.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Avalonia;

/// <summary>
/// Hands the render thread the clock the effects advance by (see <see cref="FxLayer.TimeProviderProperty"/>).
/// </summary>
/// <param name="Clock">The clock, or <see langword="null"/> for the compositor's frame clock.</param>
internal sealed record FxClockMessage(TimeProvider? Clock);
