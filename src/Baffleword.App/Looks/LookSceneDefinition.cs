// <copyright file="LookSceneDefinition.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using System.Collections.Frozen;
using Avalonia.Media;
using Baffleword.Fx.Scenes;

/// <summary>
/// A look's painted scene: the art per variant (with an optional depth map for parallax), the room scenes that
/// replace it on particular screens, and how it is framed and softened behind the screen's content.
/// </summary>
public sealed class LookSceneDefinition
{
    /// <summary>
    /// Initializes a new instance of the <see cref="LookSceneDefinition"/> class.
    /// </summary>
    /// <param name="image">The scene art in each variant.</param>
    /// <param name="depth">The depth map in each variant (white is near), or <see langword="null"/> for a still scene.</param>
    /// <param name="rooms">The room scenes: art and depth per room, sharing this layout.</param>
    /// <param name="layout">The safe area, content area, parallax, depth of field and vignette.</param>
    /// <param name="tint">The color laid softly behind the content area in each variant.</param>
    /// <param name="thumbnail">A small copy of the scene for the scape picker, or <see langword="null"/> (the menu look).</param>
    public LookSceneDefinition(
        LookImageSet image,
        LookImageSet? depth,
        IReadOnlyDictionary<LookRoom, (LookImageSet Image, LookImageSet? Depth)> rooms,
        SceneLayout layout,
        IReadOnlyDictionary<LookVariant, Color> tint,
        LookImageSet? thumbnail = null)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(rooms);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(tint);
        Image = image;
        Depth = depth;
        Rooms = rooms.ToFrozenDictionary();
        Layout = layout;
        Tint = tint.ToFrozenDictionary();
        Thumbnail = thumbnail;
    }

    /// <summary>Gets the small copy of the scene the scape picker shows, or <see langword="null"/>.</summary>
    public LookImageSet? Thumbnail { get; }

    /// <summary>Gets the scene art in each variant.</summary>
    public LookImageSet Image { get; }

    /// <summary>Gets the depth map in each variant, or <see langword="null"/> for a still scene.</summary>
    public LookImageSet? Depth { get; }

    /// <summary>Gets the room scenes.</summary>
    public FrozenDictionary<LookRoom, (LookImageSet Image, LookImageSet? Depth)> Rooms { get; }

    /// <summary>Gets the framing and softening.</summary>
    public SceneLayout Layout { get; }

    /// <summary>Gets the content-area tint in each variant.</summary>
    public FrozenDictionary<LookVariant, Color> Tint { get; }

    /// <summary>
    /// Gets the art and depth map a room shows: its own scene, or the main scene.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <returns>The art and the depth map (which may be <see langword="null"/>).</returns>
    public (LookImageSet Image, LookImageSet? Depth) For(LookRoom room) =>
        Rooms.TryGetValue(room, out (LookImageSet Image, LookImageSet? Depth) own) ? own : (Image, Depth);
}
