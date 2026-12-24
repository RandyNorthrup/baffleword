// <copyright file="BossStep.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// What a boss fight did as play time passed: its board changes, in order, for the session to apply, and its notices.
/// </summary>
/// <param name="Effects">The board changes.</param>
/// <param name="Notices">The telegraphs started and the attacks made.</param>
internal sealed record BossStep(IReadOnlyList<ModifierEffect> Effects, IReadOnlyList<BossNotice> Notices);
