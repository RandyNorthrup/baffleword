// <copyright file="FrameSkin.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using System.Collections.Frozen;
using Avalonia;
using Avalonia.Media;

/// <summary>
/// A loaded 9-slice frame of a look in one theme variant: its pictures (the normal art, any state art it ships and the
/// tints that stand in for the rest), its corner insets and how it fills. One skin is shared by every frame drawing
/// that slot; the look service disposes it, with its pictures, when the look is swapped out.
/// </summary>
public sealed class FrameSkin : IDisposable
{
    private readonly FrozenDictionary<FrameArt, IImage> _art;
    private int _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="FrameSkin"/> class.
    /// </summary>
    /// <param name="slot">The frame slot.</param>
    /// <param name="art">The pictures; must include <see cref="FrameArt.Normal"/>. The skin owns them.</param>
    /// <param name="imageSize">The pictures' size in pixels.</param>
    /// <param name="insets">The corner insets in image pixels.</param>
    /// <param name="padding">How far in from each edge the art's rim and corner ornaments reach, in image pixels: as a
    /// frame clears them at any shape, and drawn narrow.</param>
    /// <param name="scale">Image pixels per device-independent pixel.</param>
    /// <param name="edges">How the edges fill.</param>
    /// <param name="center">How the center fills.</param>
    /// <exception cref="ArgumentException">The normal art is missing.</exception>
    public FrameSkin(LookFrameSlot slot, IReadOnlyDictionary<FrameArt, IImage> art, PixelSize imageSize, Thickness insets, LookFramePadding padding, int scale, FrameFill edges, FrameFill center)
    {
        ArgumentNullException.ThrowIfNull(art);
        if (!art.ContainsKey(FrameArt.Normal))
        {
            throw new ArgumentException("A frame skin needs its normal art.", nameof(art));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scale);
        Slot = slot;
        _art = art.ToFrozenDictionary();
        ImageSize = imageSize;
        Insets = insets;
        Padding = padding;
        Scale = scale;
        Edges = edges;
        Center = center;
    }

    /// <summary>Gets the frame slot.</summary>
    public LookFrameSlot Slot { get; }

    /// <summary>Gets the pictures' size in pixels.</summary>
    public PixelSize ImageSize { get; }

    /// <summary>Gets the corner insets in image pixels.</summary>
    public Thickness Insets { get; }

    /// <summary>
    /// Gets how far in from each edge the art's rim and corner ornaments reach, in image pixels: the text drawn on the
    /// frame does not read on them. Zero for art whose content may come up to its edges.
    /// </summary>
    public LookFramePadding Padding { get; }

    /// <summary>Gets the image pixels per device-independent pixel.</summary>
    public int Scale { get; }

    /// <summary>Gets how the edges fill.</summary>
    public FrameFill Edges { get; }

    /// <summary>Gets how the center fills.</summary>
    public FrameFill Center { get; }

    /// <summary>Gets the pictures the skin has.</summary>
    public IReadOnlyCollection<FrameArt> Art => _art.Keys;

    /// <summary>Gets the corner size in device-independent pixels: the insets divided by the scale.</summary>
    public Thickness Corners => new(Insets.Left / Scale, Insets.Top / Scale, Insets.Right / Scale, Insets.Bottom / Scale);

    /// <summary>
    /// Gets the least padding a frame drawing this skin keeps around its content, in device-independent pixels: the
    /// standard padding divided by the scale.
    /// </summary>
    public Thickness ContentPadding => InUnits(Padding.Standard);

    /// <summary>
    /// Gets the least padding a frame drawn narrow (a rail beside the board) keeps around its content, in
    /// device-independent pixels: the narrow padding divided by the scale.
    /// </summary>
    public Thickness NarrowContentPadding => InUnits(Padding.Narrow);

    /// <summary>Gets a value indicating whether the skin and its pictures have been disposed.</summary>
    public bool IsDisposed => Volatile.Read(ref _disposed) != 0;

    /// <summary>
    /// Chooses the picture a frame draws: a state's own art when it has it, otherwise its tint of the normal art; at rest,
    /// the focused art while focused (when there is one) or the normal art. Hover, pressed and disabled outrank focus;
    /// the focus ring is drawn on top in every state.
    /// </summary>
    /// <param name="state">The interaction state.</param>
    /// <param name="focused">Whether the frame has keyboard focus.</param>
    /// <param name="has">Whether a picture exists.</param>
    /// <returns>The picture to draw.</returns>
    public static FrameArt Choose(FrameVisualState state, bool focused, Func<FrameArt, bool> has)
    {
        ArgumentNullException.ThrowIfNull(has);
        (FrameArt own, FrameArt tint) = state switch
        {
            FrameVisualState.Hover => (FrameArt.Hover, FrameArt.HoverTint),
            FrameVisualState.Pressed => (FrameArt.Pressed, FrameArt.PressedTint),
            FrameVisualState.Disabled => (FrameArt.Disabled, FrameArt.DisabledTint),
            FrameVisualState.Unavailable => (FrameArt.Disabled, FrameArt.UnavailableTint),
            _ => (FrameArt.Normal, FrameArt.Normal),
        };
        if (state == FrameVisualState.Normal)
        {
            return focused && has(FrameArt.Focus) ? FrameArt.Focus : FrameArt.Normal;
        }

        if (has(own))
        {
            return own;
        }

        return has(tint) ? tint : FrameArt.Normal;
    }

    /// <summary>
    /// Gets the picture a frame draws in a state.
    /// </summary>
    /// <param name="state">The interaction state.</param>
    /// <param name="focused">Whether the frame has keyboard focus.</param>
    /// <returns>The picture.</returns>
    public IImage ImageFor(FrameVisualState state, bool focused) => _art[Choose(state, focused, _art.ContainsKey)];

    /// <summary>
    /// Gets one of the skin's pictures.
    /// </summary>
    /// <param name="art">The picture.</param>
    /// <param name="image">The picture when the skin has it.</param>
    /// <returns><see langword="true"/> when the skin has the picture.</returns>
    public bool TryGet(FrameArt art, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out IImage? image) => _art.TryGetValue(art, out image);

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        // Frames still on screen hold their own references to the pictures they last drew, so this is safe mid-frame.
        foreach (IImage image in _art.Values)
        {
            (image as IDisposable)?.Dispose();
        }
    }

    private Thickness InUnits(Thickness pixels) => new(pixels.Left / Scale, pixels.Top / Scale, pixels.Right / Scale, pixels.Bottom / Scale);
}
