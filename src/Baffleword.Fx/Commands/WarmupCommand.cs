// <copyright file="WarmupCommand.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx;

/// <summary>
/// Asks the engine to render every registered preset once offscreen on the next frame, so first use of an effect
/// never stalls on shader compilation or texture upload. Send it at mode start.
/// </summary>
public sealed record WarmupCommand : FxCommand
{
    /// <summary>Gets the shared instance; the command carries no data.</summary>
    public static WarmupCommand Instance { get; } = new();

    /// <inheritdoc/>
    public override FxCommandKind Kind => FxCommandKind.Warmup;
}
