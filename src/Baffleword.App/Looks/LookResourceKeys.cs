// <copyright file="LookResourceKeys.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

using System.Collections.Frozen;

/// <summary>
/// The resource keys a look provides while it shows. Screens bind to them with <c>DynamicResource</c>, so swapping the
/// look re-skins every screen at once. The color tokens become the theme brushes they name (see
/// <see cref="LookColorTokens"/>); the frames and scenes have keys of their own.
/// </summary>
public static class LookResourceKeys
{
    /// <summary>The prefix of every look-only key.</summary>
    public const string Prefix = "Look.";

    /// <summary>The key of the look's main scene.</summary>
    public const string Scene = Prefix + "Scene";

    /// <summary>The key of the heading gradient built from the look's two heading fill tokens.</summary>
    public const string HeadingFill = "HeadingFillBrush";

    /// <summary>The key of the look's id (not per theme).</summary>
    public const string Id = Prefix + "Id";

    /// <summary>
    /// The key of the title the look dresses (a <see cref="TitleArt"/>), or <see langword="null"/> for a look without
    /// one; the title screen then shows its live wordmark.
    /// </summary>
    public const string Title = Prefix + "Title";

    /// <summary>The key of the celebration set's score medallion, or <see langword="null"/> when the set can't be read.</summary>
    public const string Medallion = Prefix + "Celebration.Medallion";

    /// <summary>The key of the medallion's glow, or <see langword="null"/>.</summary>
    public const string MedallionGlow = Prefix + "Celebration.MedallionGlow";

    /// <summary>The key of the glow's opacity over the look's trophy scene (a <see cref="double"/>).</summary>
    public const string GlowOpacity = Prefix + "Celebration.GlowOpacity";

    /// <summary>The key of the ribbon in the look's colourway (a <see cref="RibbonArt"/>), or <see langword="null"/>.</summary>
    public const string Ribbon = Prefix + "Celebration.Ribbon";

    /// <summary>The key of the brush of the heading on the look's ribbon.</summary>
    public const string RibbonText = Prefix + "Celebration.RibbonText";

    /// <summary>The key of the award rosette in the look's colourway, or <see langword="null"/>.</summary>
    public const string Rosette = Prefix + "Celebration.Rosette";

    /// <summary>The key of the confetti's frames (a list of pictures, empty when the set can't be read).</summary>
    public const string Confetti = Prefix + "Celebration.Confetti";

    /// <summary>
    /// Gets every look-only key in each theme dictionary: every frame, every room's scene, the title and the celebration
    /// set.
    /// </summary>
    public static FrozenSet<string> All { get; } = Enum.GetValues<LookFrameSlot>().Select(Frame)
        .Concat(Enum.GetValues<LookRoom>().Select(RoomScene))
        .Concat([Scene, Title, Medallion, MedallionGlow, GlowOpacity, Ribbon, RibbonText, Rosette, Confetti])
        .ToFrozenSet(StringComparer.Ordinal);

    /// <summary>
    /// Gets the key of a frame slot.
    /// </summary>
    /// <param name="slot">The slot.</param>
    /// <returns>The key, for example <c>Look.Frame.ButtonPrimary</c>.</returns>
    public static string Frame(LookFrameSlot slot) => $"{Prefix}Frame.{slot}";

    /// <summary>
    /// Gets the key of a room's scene: the room's own scene, or the look's main scene when it has none.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <returns>The key, for example <c>Look.Scene.Statistics</c>.</returns>
    public static string RoomScene(LookRoom room) => $"{Scene}.{room}";
}
