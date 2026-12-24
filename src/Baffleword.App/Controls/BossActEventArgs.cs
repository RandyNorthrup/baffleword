// <copyright file="BossActEventArgs.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

using Baffleword.App.ViewModels;

/// <summary>
/// The act a boss stage's sprite reports on: the one-shot that ended, or the attack whose impact frame came.
/// </summary>
/// <param name="act">The act.</param>
public sealed class BossActEventArgs(BossAct act) : EventArgs
{
    /// <summary>Gets the act.</summary>
    public BossAct Act { get; } = act;
}
