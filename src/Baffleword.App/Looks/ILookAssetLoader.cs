// <copyright file="ILookAssetLoader.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using Baffleword.Fx.Scenes;

/// <summary>
/// Loads a look's pictures when the look starts showing: its frames (decoded at once, with the tints that stand in for
/// state art it lacks) and its scenes (decoded the first time a screen shows them).
/// </summary>
public interface ILookAssetLoader
{
    /// <summary>
    /// Loads a frame in one theme variant.
    /// </summary>
    /// <param name="frame">The frame.</param>
    /// <param name="variant">The variant.</param>
    /// <returns>The skin; the caller owns it.</returns>
    FrameSkin LoadFrame(LookFrameDefinition frame, LookVariant variant);

    /// <summary>
    /// Prepares a scene in one theme variant; its pictures are decoded the first time it is shown.
    /// </summary>
    /// <param name="look">The look.</param>
    /// <param name="image">The scene art.</param>
    /// <param name="depth">The depth map, or <see langword="null"/>.</param>
    /// <param name="variant">The variant.</param>
    /// <param name="name">A name for logs, for example "tabletop/light/Statistics".</param>
    /// <returns>The scene; the caller owns it.</returns>
    SceneAsset CreateScene(LookDefinition look, LookImageSet image, LookImageSet? depth, LookVariant variant, string name);

    /// <summary>
    /// Prepares a look's title in one theme variant; each sprite is decoded the first time the title draws it.
    /// </summary>
    /// <param name="look">The look.</param>
    /// <param name="title">The look's title.</param>
    /// <param name="variant">The variant.</param>
    /// <returns>The title art; the caller owns it.</returns>
    TitleArt CreateTitle(LookDefinition look, LookTitleDefinition title, LookVariant variant);

    /// <summary>
    /// Decodes a look's thumbnail for the scape picker, in the variant the look shows in the light theme (each world
    /// and scape has one variant, which it shows in both themes).
    /// </summary>
    /// <param name="look">A world or scape look, which has a thumbnail.</param>
    /// <returns>The thumbnail; the caller owns it.</returns>
    /// <exception cref="ArgumentException">The look has no thumbnail.</exception>
    Avalonia.Media.IImage LoadThumbnail(LookDefinition look);

    /// <summary>
    /// Gets the celebration set every look's results and trophy stage share, read once and kept: the loader owns its
    /// pictures, so a look's assets never free them.
    /// </summary>
    /// <returns>The set, or <see langword="null"/> (logged) when it cannot be read.</returns>
    CelebrationArt? LoadCelebration();
}
