// <copyright file="LookCelebration.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

/// <summary>
/// How a look shows the celebration set on its results and its trophy stage: the colourway of the ribbon and the
/// rosette, and how strongly the medallion's glow shows over the look's trophy scene.
/// </summary>
/// <param name="Colourway">The ribbon and rosette colourway.</param>
/// <param name="GlowOpacity">The medallion glow's opacity, from 0 to 1.</param>
public sealed record LookCelebration(CelebrationColourway Colourway, double GlowOpacity);
