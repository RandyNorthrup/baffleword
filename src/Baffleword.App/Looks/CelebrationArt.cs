// <copyright file="CelebrationArt.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using Avalonia.Media;

/// <summary>
/// The celebration set every look's results and trophy stage share (UI-6, built by
/// <c>tools/art-pipeline/build_celebration.py</c>): the score medallion and its glow, the ribbon and the rosette in
/// each colourway, and the confetti's frames. A look picks the colourway and the glow's opacity
/// (<see cref="LookCelebration"/>). The loader that read the set owns its pictures.
/// </summary>
/// <param name="Medallion">The score medallion.</param>
/// <param name="MedallionGlow">Its glow, drawn behind it.</param>
/// <param name="Ribbons">The 3-slice ribbon of each colourway.</param>
/// <param name="Rosettes">The award rosette of each colourway.</param>
/// <param name="ConfettiFrames">The confetti's frames: a square's tumble, a strip's, a curl, a star and two paper pieces.</param>
public sealed record CelebrationArt(
    IImage Medallion,
    IImage MedallionGlow,
    IReadOnlyDictionary<CelebrationColourway, RibbonArt> Ribbons,
    IReadOnlyDictionary<CelebrationColourway, IImage> Rosettes,
    IReadOnlyList<IImage> ConfettiFrames);
