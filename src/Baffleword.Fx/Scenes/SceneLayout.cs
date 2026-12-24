// <copyright file="SceneLayout.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Scenes;

/// <summary>
/// How a painted scene sits behind a screen: the safe area that every supported aspect ratio keeps in view, the
/// content area (centered) behind which the scene softens, and the strength of the parallax drift, depth of field
/// and vignette.
/// </summary>
/// <param name="SafeArea">The safe area as fractions of the master image (x, y, width, height).</param>
/// <param name="ContentWidth">The content area's width as a fraction of the screen width.</param>
/// <param name="ContentHeight">The content area's height as a fraction of the screen height.</param>
/// <param name="Parallax">The drift amplitude as a fraction of the screen width; 0 keeps the scene still.</param>
/// <param name="DepthOfField">How strongly the scene blurs behind the content area, from 0 to 1.</param>
/// <param name="Vignette">How strongly the corners darken, from 0 to 1.</param>
public sealed record SceneLayout(
    FxRect SafeArea,
    float ContentWidth,
    float ContentHeight,
    float Parallax,
    float DepthOfField,
    float Vignette)
{
    /// <summary>The largest drift amplitude a look may ask for, as a fraction of the screen width.</summary>
    public const float MaxParallax = 0.03f;

    /// <summary>
    /// Gets the layout the placeholder scenes use: a 3:2 master whose center 87.5% by 82.8% survives 16:9, 16:10 and
    /// 4:3 crops, softened behind the middle 74% by 86% of the screen.
    /// </summary>
    public static SceneLayout Default { get; } = new(new FxRect(0.0625f, 0.0859f, 0.875f, 0.8281f), 0.74f, 0.86f, 0.006f, 0.65f, 0.35f);
}
