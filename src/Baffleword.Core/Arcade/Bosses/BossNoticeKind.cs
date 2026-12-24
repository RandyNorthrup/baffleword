// <copyright file="BossNoticeKind.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// What a tick's boss notice tells the screen.
/// </summary>
public enum BossNoticeKind
{
    /// <summary>The countdown ended: the boss telegraphs the attacks named.</summary>
    Telegraph,

    /// <summary>The boss attacked: the attacks named landed on the squares named.</summary>
    Attack,
}
