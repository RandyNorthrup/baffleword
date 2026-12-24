// <copyright file="LookFrameDefinition.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using System.Collections.Frozen;
using Avalonia;

/// <summary>
/// One 9-slice frame of a look, as its look.json describes it: the art per variant, the optional state art, the
/// corner insets, the padding its rim needs and how the edges and center fill.
/// </summary>
public sealed class LookFrameDefinition
{
    /// <summary>
    /// Initializes a new instance of the <see cref="LookFrameDefinition"/> class.
    /// </summary>
    /// <param name="slot">The slot the frame fills.</param>
    /// <param name="image">The frame art in each variant.</param>
    /// <param name="states">The optional state art.</param>
    /// <param name="imageSize">The art's size in pixels (every variant and state is this size).</param>
    /// <param name="insets">The corner insets in image pixels: left, top, right and bottom.</param>
    /// <param name="padding">How far in from each edge the art's rim and corner ornaments reach, in image pixels.</param>
    /// <param name="scale">Image pixels per device-independent pixel: 2 for art drawn at 2x.</param>
    /// <param name="edges">How the edges fill along their length.</param>
    /// <param name="center">How the center fills.</param>
    public LookFrameDefinition(
        LookFrameSlot slot,
        LookImageSet image,
        IReadOnlyDictionary<FrameStateImage, LookImageSet> states,
        PixelSize imageSize,
        Thickness insets,
        LookFramePadding padding,
        int scale,
        FrameFill edges,
        FrameFill center)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(states);
        Slot = slot;
        Image = image;
        States = states.ToFrozenDictionary();
        ImageSize = imageSize;
        Insets = insets;
        Padding = padding;
        Scale = scale;
        Edges = edges;
        Center = center;
    }

    /// <summary>Gets the slot the frame fills.</summary>
    public LookFrameSlot Slot { get; }

    /// <summary>Gets the frame art in each variant.</summary>
    public LookImageSet Image { get; }

    /// <summary>Gets the optional state art; a state without art is tinted from the normal art.</summary>
    public FrozenDictionary<FrameStateImage, LookImageSet> States { get; }

    /// <summary>Gets the art's size in pixels.</summary>
    public PixelSize ImageSize { get; }

    /// <summary>Gets the corner insets in image pixels.</summary>
    public Thickness Insets { get; }

    /// <summary>
    /// Gets how far in from each edge the art's rim and corner ornaments reach, in image pixels (zero when the look.json
    /// gives no padding; the narrow padding is the standard one when it gives none): a frame drawing this art keeps its
    /// content at least that far in.
    /// </summary>
    public LookFramePadding Padding { get; }

    /// <summary>Gets the image pixels per device-independent pixel.</summary>
    public int Scale { get; }

    /// <summary>Gets how the edges fill along their length.</summary>
    public FrameFill Edges { get; }

    /// <summary>Gets how the center fills.</summary>
    public FrameFill Center { get; }
}
