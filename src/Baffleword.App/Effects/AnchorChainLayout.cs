// <copyright file="AnchorChainLayout.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

using Avalonia;

/// <summary>
/// Lays the Anchor's chain border along the board tray's border. The art (anchor_chain_hold_loop's frame 1, 672 px, its
/// rim included) is a chain drawn round a board with corner rings and an anchor hanging below; drawn whole, its chains
/// are a quarter of the board's width thick, so they would cover the board's edge tiles or the rails beside it. It is cut
/// instead into its four corners, one length of chain from each side and the anchor, and laid out at the scale that fits
/// the chain between the tiles and the tray's outer edge: the corners at the tray's corners, each side's length repeated
/// to fill it (stretched or squeezed a little so whole links meet), and the anchor beside the board, against the tray's
/// right side at its foot. No chain is drawn over a tile or past the tray, and the anchor never below it, where the
/// feedback line and a targeting prompt are. The cuts fall in the middle of a link, where its rails run straight, so the
/// lengths meet without a seam.
/// </summary>
public static class AnchorChainLayout
{
    /// <summary>The sheet the border is cut from: its frame 1 alone (the sprite build ships it as a still).</summary>
    public const string Sheet = ArcadeTileArt.AnchorHold;

    // The clear hole inside the chains, in frame pixels: every chain and ring lies outside it.
    private const double HoleLeft = 176;
    private const double HoleTop = 133;
    private const double HoleRight = 499;
    private const double HoleBottom = 440;

    // The chains' outer edges (the corner rings reach furthest), the anchor left out.
    private const double OuterLeft = 98;
    private const double OuterTop = 56;
    private const double OuterRight = 574;
    private const double OuterBottom = 517;

    // Where the corners end: the middle of the first link of each side, where its rails run straight.
    private const double TopLeftEnd = 216;
    private const double TopRightStart = 453;
    private const double BottomLeftEnd = 216;
    private const double BottomRightStart = 455;
    private const double SideTopEnd = 173;
    private const double SideBottomStart = 414;

    // How far a length reaches over the next piece, in frame pixels, so no hairline shows where they meet; the chain
    // continues there in the art, so the overlap draws the same links.
    private const double Overlap = 1.5;

    // The gap kept between the chains and the tiles, in device-independent pixels.
    private const double Gap = 2;

    // The anchor's height: a share of the tray's, within limits, in device-independent pixels.
    private const double AnchorShare = 0.12;
    private const double SmallestAnchor = 24;
    private const double LargestAnchor = 72;

    // One length of chain from each side, whole links from the middle of one to the middle of the next.
    private static readonly Rect _topLength = new(296, OuterTop, 79, SideTopEnd - OuterTop);
    private static readonly Rect _bottomLength = new(216, SideBottomStart, 80, OuterBottom - SideBottomStart);
    private static readonly Rect _leftLength = new(OuterLeft, 253, HoleLeft - OuterLeft, 81);
    private static readonly Rect _rightLength = new(HoleRight, 253, OuterRight - HoleRight, 81);

    // The anchor below the bottom chain, its shackle's lower half included.
    private static readonly Rect _anchor = new(286, 507, 100, 95);

    /// <summary>
    /// Lays the border out.
    /// </summary>
    /// <param name="tiles">The board's tiles, from the first's top-left to the last's bottom-right.</param>
    /// <param name="tray">The board tray's outer frame, in the same coordinates.</param>
    /// <returns>The pieces to draw, and the scale of the art (screen units per frame pixel); none when the tray has no
    /// border round its tiles.</returns>
    public static AnchorChainFrame Lay(Rect tiles, Rect tray)
    {
        double scale = Math.Min(
            Math.Min((tiles.Left - tray.Left - Gap) / (HoleLeft - OuterLeft), (tiles.Top - tray.Top - Gap) / (HoleTop - OuterTop)),
            Math.Min((tray.Right - tiles.Right - Gap) / (OuterRight - HoleRight), (tray.Bottom - tiles.Bottom - Gap) / (OuterBottom - HoleBottom)));
        if (!double.IsFinite(scale) || scale <= 0 || tiles.Width <= 0 || tiles.Height <= 0)
        {
            return AnchorChainFrame.Empty;
        }

        var hole = tiles.Inflate(Gap);
        var layout = new Placer(hole, scale);
        List<AnchorChainPiece> pieces = [];

        // The corners, each round its ring.
        pieces.Add(layout.Corner(new Rect(OuterLeft, OuterTop, TopLeftEnd - OuterLeft, SideTopEnd - OuterTop), right: false, bottom: false));
        pieces.Add(layout.Corner(new Rect(TopRightStart, OuterTop, OuterRight - TopRightStart, SideTopEnd - OuterTop), right: true, bottom: false));
        pieces.Add(layout.Corner(new Rect(OuterLeft, SideBottomStart, BottomLeftEnd - OuterLeft, OuterBottom - SideBottomStart), right: false, bottom: true));
        pieces.Add(layout.Corner(new Rect(BottomRightStart, SideBottomStart, OuterRight - BottomRightStart, OuterBottom - SideBottomStart), right: true, bottom: true));

        // The sides, each its length repeated between its corners.
        pieces.AddRange(layout.Across(_topLength, layout.X(TopLeftEnd, right: false), layout.X(TopRightStart, right: true), bottom: false));
        pieces.AddRange(layout.Across(_bottomLength, layout.X(BottomLeftEnd, right: false), layout.X(BottomRightStart, right: true), bottom: true));
        pieces.AddRange(layout.Down(_leftLength, layout.Y(SideTopEnd, bottom: false), layout.Y(SideBottomStart, bottom: true), right: false));
        pieces.AddRange(layout.Down(_rightLength, layout.Y(SideTopEnd, bottom: false), layout.Y(SideBottomStart, bottom: true), right: true));

        // The anchor beside the board, against the tray's right side at its foot: never over a tile, and never below the
        // tray, where the feedback line and a targeting prompt are.
        double height = Math.Clamp(tray.Height * AnchorShare, SmallestAnchor, LargestAnchor);
        double width = height * _anchor.Width / _anchor.Height;
        pieces.Add(new AnchorChainPiece(_anchor, new Rect(tray.Right + Gap, tray.Bottom - height, width, height)));

        return new AnchorChainFrame(pieces, scale);
    }

    // Maps the art's frame pixels onto the screen: the left and top pieces from the hole's left and top, the right and
    // bottom ones from its right and bottom, at one scale.
    private sealed class Placer(Rect hole, double scale)
    {
        public double X(double frameX, bool right) => right ? hole.Right + ((frameX - HoleRight) * scale) : hole.Left + ((frameX - HoleLeft) * scale);

        public double Y(double frameY, bool bottom) => bottom ? hole.Bottom + ((frameY - HoleBottom) * scale) : hole.Top + ((frameY - HoleTop) * scale);

        public AnchorChainPiece Corner(Rect source, bool right, bool bottom)
        {
            double left = X(source.Left, right);
            double top = Y(source.Top, bottom);
            return new AnchorChainPiece(source, new Rect(left, top, source.Width * scale, source.Height * scale));
        }

        // A side along the top or bottom: its length repeated from start to end, as many whole times as fit best.
        public IEnumerable<AnchorChainPiece> Across(Rect length, double start, double end, bool bottom)
        {
            int count = Repeats(end - start, length.Width * scale);
            double step = (end - start) / Math.Max(1, count);
            double top = Y(length.Top, bottom);
            double stretch = step / (length.Width * scale);
            for (int i = 0; i < count; i++)
            {
                var source = new Rect(length.Left, length.Top, length.Width + Overlap, length.Height);
                yield return new AnchorChainPiece(source, new Rect(start + (i * step), top, (length.Width + Overlap) * scale * stretch, length.Height * scale));
            }
        }

        // A side down the left or right: its length repeated from start to end.
        public IEnumerable<AnchorChainPiece> Down(Rect length, double start, double end, bool right)
        {
            int count = Repeats(end - start, length.Height * scale);
            double step = (end - start) / Math.Max(1, count);
            double left = X(length.Left, right);
            double stretch = step / (length.Height * scale);
            for (int i = 0; i < count; i++)
            {
                var source = new Rect(length.Left, length.Top, length.Width, length.Height + Overlap);
                yield return new AnchorChainPiece(source, new Rect(left, start + (i * step), length.Width * scale, (length.Height + Overlap) * scale * stretch));
            }
        }

        private static int Repeats(double span, double length) => span <= 0 || length <= 0 ? 0 : Math.Max(1, (int)Math.Round(span / length));
    }
}
