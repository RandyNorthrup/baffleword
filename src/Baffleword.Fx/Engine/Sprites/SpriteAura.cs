// <copyright file="SpriteAura.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using System.Globalization;
using SkiaSharp;

/// <summary>
/// A sheet's enraged aura: a glow mask the art pipeline derived from each frame (its alpha dilated and
/// blurred, at half size, padded by the glow's reach), which the game tints with <see cref="Color"/> and pulses between
/// <see cref="StrengthMin"/> and <see cref="StrengthMax"/>, behind the frame, in a boss's phase 2.
/// </summary>
public sealed record SpriteAura
{
    /// <summary>Gets the glow's color, #RRGGBB.</summary>
    public string Color { get; init; } = "#FFFFFF";

    /// <summary>Gets the glow's least strength (opacity) as it pulses.</summary>
    public float StrengthMin { get; init; }

    /// <summary>Gets the glow's greatest strength as it pulses.</summary>
    public float StrengthMax { get; init; }

    /// <summary>Gets the pulse's period, in milliseconds.</summary>
    public float PulsePeriodMs { get; init; }

    /// <summary>Gets how far the glow was dilated, in the sheet's pixels.</summary>
    public float SpreadPx { get; init; }

    /// <summary>Gets the glow's blur, in the sheet's pixels.</summary>
    public float BlurPx { get; init; }

    /// <summary>Gets how far each mask frame reaches past the sheet's frame box, in the sheet's pixels.</summary>
    public int PadPx { get; init; }

    /// <summary>Gets how many of the sheet's pixels a mask pixel covers (2: the masks are at half size).</summary>
    public int Scale { get; init; }

    /// <summary>Gets a mask frame's width, in mask pixels.</summary>
    public int FrameWidth { get; init; }

    /// <summary>Gets a mask frame's height, in mask pixels.</summary>
    public int FrameHeight { get; init; }

    /// <summary>Gets where the mask frames are.</summary>
    public SpriteAtlas? Atlas { get; init; }

    /// <summary>Gets the glow's color.</summary>
    public SKColor Tint => Color is ['#', ..] && Color.Length == 7 && uint.TryParse(Color.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb)
        ? new SKColor((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)
        : SKColors.White;

    /// <summary>
    /// Gets the glow's strength at a time, pulsing: <c>min + (max - min) * (0.5 + 0.5 * sin(2 pi t / period))</c>; held at
    /// the middle under reduced motion.
    /// </summary>
    /// <param name="time">The time since the glow began.</param>
    /// <param name="still">Whether reduced motion holds the pulse still.</param>
    /// <returns>The strength, from <see cref="StrengthMin"/> to <see cref="StrengthMax"/>.</returns>
    public float StrengthAt(TimeSpan time, bool still)
    {
        double wave = still || PulsePeriodMs <= 0 ? 0 : Math.Sin(2 * Math.PI * time.TotalMilliseconds / PulsePeriodMs);
        return (float)(StrengthMin + ((StrengthMax - StrengthMin) * (0.5 + (0.5 * wave))));
    }
}
