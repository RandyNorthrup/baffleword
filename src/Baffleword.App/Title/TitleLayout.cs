// <copyright file="TitleLayout.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Title;

using Avalonia;
using Baffleword.App.Looks;
using Baffleword.Fx;
using Baffleword.Fx.Scenes;

/// <summary>
/// Where the title's sprites go on a screen. Every sprite is mapped with the very crop the title's living scene draws
/// its painting with (<see cref="SceneRenderer.StillCrop"/>: cover-cropped around the safe area, one drift margin
/// larger than the screen), so each sits on the painting where the layout puts it. When the screen's shape crops an
/// edge a sprite is pinned to, the sprite moves inward just enough to keep the overflow it was designed with, and to
/// keep a margin of <see cref="EdgeMargin"/> layout pixels (or its designed margin, if that is smaller): props near an
/// edge stay whole, and props away from the edges stay put, so nothing is pushed toward the menu. The logo keeps the
/// same margin from the top but never comes lower than it was designed: on a wide screen it shrinks a little about its
/// top center instead of covering the creatures below it.
/// </summary>
public sealed class TitleLayout
{
    /// <summary>The margin, in layout pixels, a pinned sprite keeps from a cropped edge (unless designed closer).</summary>
    public const double EdgeMargin = 16;

    private TitleLayout(PixelSize layout, SceneCrop crop)
    {
        LayoutSize = layout;
        Crop = crop;
    }

    /// <summary>Gets the layout's reference size.</summary>
    public PixelSize LayoutSize { get; }

    /// <summary>Gets the crop of the layout the screen shows.</summary>
    public SceneCrop Crop { get; }

    /// <summary>Gets the screen pixels per layout pixel.</summary>
    public double Scale => Crop.Scale;

    /// <summary>
    /// Frames a title on a screen, with the crop its scene is drawn with.
    /// </summary>
    /// <param name="layout">The title layout's reference size (the title scene's size).</param>
    /// <param name="scene">The layout the title scene is drawn with.</param>
    /// <param name="screen">The screen (the stage's and the scene's) size, in device-independent pixels.</param>
    /// <param name="pixelScale">Device pixels per device-independent pixel.</param>
    /// <returns>The layout.</returns>
    public static TitleLayout For(PixelSize layout, SceneLayout scene, Size screen, double pixelScale)
    {
        SceneCrop crop = SceneRenderer.StillCrop(
            scene, layout.Width, layout.Height, (float)Math.Max(1, screen.Width), (float)Math.Max(1, screen.Height), (float)Math.Max(0.01, pixelScale));
        return new TitleLayout(layout, crop);
    }

    /// <summary>
    /// Gets how far a pinned sprite moves, in layout pixels, so the crop doesn't cut it more than its design does.
    /// </summary>
    /// <param name="box">The sprite's (or its spot's) layout box.</param>
    /// <param name="pin">The edges it is pinned to.</param>
    /// <returns>The shift in layout pixels.</returns>
    public Vector Shift(Rect box, TitleEdges pin)
    {
        FxRect shown = Crop.Source;
        double dx = 0;
        double dy = 0;
        if (pin.HasFlag(TitleEdges.Left))
        {
            dx += Inward(box.X, shown.X);
        }

        if (pin.HasFlag(TitleEdges.Right))
        {
            dx -= Inward(LayoutSize.Width - box.Right, LayoutSize.Width - shown.Right);
        }

        if (pin.HasFlag(TitleEdges.Top))
        {
            dy += Inward(box.Y, shown.Y);
        }

        if (pin.HasFlag(TitleEdges.Bottom))
        {
            dy -= Inward(LayoutSize.Height - box.Bottom, LayoutSize.Height - shown.Bottom);
        }

        return new Vector(dx, dy);
    }

    /// <summary>
    /// Gets where the logo goes on the screen: where the layout puts it, unless the crop takes its top margin. Pinned to
    /// the top, it then keeps <see cref="EdgeMargin"/> (or its designed margin, if smaller) below the top of the screen
    /// and shrinks about its top center so its bottom stays where it was designed, clear of the creatures; it also
    /// shrinks to keep the margin at the sides of a narrow screen.
    /// </summary>
    /// <param name="box">The logo's layout box.</param>
    /// <param name="pin">The edges it is pinned to.</param>
    /// <returns>The logo's screen rectangle.</returns>
    public Rect LogoToScreen(Rect box, TitleEdges pin)
    {
        FxRect shown = Crop.Source;
        double top = box.Y;
        if (pin.HasFlag(TitleEdges.Top) && box.Y >= 0 && shown.Y > 0)
        {
            top = Math.Max(box.Y, shown.Y + Math.Min(box.Y, EdgeMargin));
        }

        double fit = Math.Min(1, (box.Bottom - top) / box.Height);
        fit = Math.Min(fit, Math.Max(0, shown.Width - (2 * EdgeMargin)) / box.Width);
        var fitted = new Rect(box.Center.X - (box.Width * fit / 2), top, box.Width * fit, box.Height * fit);
        return ToScreen(fitted, default);
    }

    /// <summary>
    /// Maps a layout rectangle, moved by a shift, onto the screen.
    /// </summary>
    /// <param name="box">The layout rectangle.</param>
    /// <param name="shift">The shift in layout pixels.</param>
    /// <returns>The screen rectangle.</returns>
    public Rect ToScreen(Rect box, Vector shift) =>
        new((box.X + shift.X - Crop.Source.X) * Scale, (box.Y + shift.Y - Crop.Source.Y) * Scale, box.Width * Scale, box.Height * Scale);

    /// <summary>
    /// Maps a layout point, moved by a shift, onto the screen.
    /// </summary>
    /// <param name="point">The layout point.</param>
    /// <param name="shift">The shift in layout pixels.</param>
    /// <returns>The screen point.</returns>
    public Point ToScreen(Point point, Vector shift) =>
        new((point.X + shift.X - Crop.Source.X) * Scale, (point.Y + shift.Y - Crop.Source.Y) * Scale);

    // How far to move inward from one edge. `margin` is the designed distance from the layout's edge (negative when the
    // sprite runs past it on purpose); `cut` is how much of the layout the crop removes at that edge.
    private static double Inward(double margin, double cut)
    {
        if (cut <= 0)
        {
            return 0;
        }

        return margin <= 0 ? cut : Math.Max(0, cut - Math.Max(0, margin - EdgeMargin));
    }
}
