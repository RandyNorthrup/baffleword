// <copyright file="FrameTint.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

/// <summary>
/// The code fallback for a frame state without its own art: the normal art tinted once when the look loads. Hover is
/// brighter, pressed is darker, disabled is grayed and faded, and unavailable is grayed only. Pixels are four bytes each, in blue-green-red-alpha
/// or red-green-blue-alpha order, premultiplied or straight; transparent pixels stay transparent.
/// </summary>
public static class FrameTint
{
    /// <summary>How far hover moves each color toward white.</summary>
    public const double HoverLift = 0.14;

    /// <summary>How much pressed darkens each color.</summary>
    public const double PressedDarken = 0.18;

    /// <summary>How much color a disabled frame keeps.</summary>
    public const double DisabledSaturation = 0.3;

    /// <summary>How opaque a disabled frame is.</summary>
    public const double DisabledOpacity = 0.6;

    private const int BytesPerPixel = 4;
    private const int AlphaChannel = 3;
    private const double RedWeight = 0.2126;
    private const double GreenWeight = 0.7152;
    private const double BlueWeight = 0.0722;

    /// <summary>
    /// Tints pixels for a state, in place.
    /// </summary>
    /// <param name="pixels">The pixels.</param>
    /// <param name="state">The state: <see cref="FrameVisualState.Normal"/> leaves them as they are.</param>
    /// <param name="redFirst">Whether the order is red-green-blue-alpha; otherwise blue-green-red-alpha.</param>
    /// <param name="premultiplied">Whether the colors are premultiplied by alpha.</param>
    /// <exception cref="ArgumentException">The span is not whole pixels.</exception>
    public static void Apply(Span<byte> pixels, FrameVisualState state, bool redFirst, bool premultiplied)
    {
        if (pixels.Length % BytesPerPixel != 0)
        {
            throw new ArgumentException("The pixels must be four bytes each.", nameof(pixels));
        }

        if (state == FrameVisualState.Normal)
        {
            return;
        }

        int red = redFirst ? 0 : 2;
        int blue = redFirst ? 2 : 0;
        for (int i = 0; i < pixels.Length; i += BytesPerPixel)
        {
            Span<byte> pixel = pixels.Slice(i, BytesPerPixel);
            byte alpha = pixel[AlphaChannel];
            if (alpha == 0)
            {
                continue;
            }

            // Premultiplied color never exceeds its alpha, and premultiplied white is the alpha itself.
            byte ceiling = premultiplied ? alpha : byte.MaxValue;
            switch (state)
            {
                case FrameVisualState.Hover:
                    for (int c = 0; c < AlphaChannel; c++)
                    {
                        pixel[c] = ToByte(pixel[c] + ((ceiling - pixel[c]) * HoverLift), ceiling);
                    }

                    break;
                case FrameVisualState.Pressed:
                    for (int c = 0; c < AlphaChannel; c++)
                    {
                        pixel[c] = ToByte(pixel[c] * (1 - PressedDarken), ceiling);
                    }

                    break;
                case FrameVisualState.Unavailable:
                    Grey(pixel, red, blue, premultiplied, opacity: 1);
                    break;
                default:
                    Grey(pixel, red, blue, premultiplied, DisabledOpacity);
                    break;
            }
        }
    }

    // Keeps DisabledSaturation of a pixel's color and opacity of its alpha.
    private static void Grey(Span<byte> pixel, int red, int blue, bool premultiplied, double opacity)
    {
        double grey = (RedWeight * pixel[red]) + (GreenWeight * pixel[1]) + (BlueWeight * pixel[blue]);
        byte alpha = ToByte(pixel[AlphaChannel] * opacity, byte.MaxValue);
        double colourScale = premultiplied ? opacity : 1;
        byte ceiling = premultiplied ? alpha : byte.MaxValue;
        for (int c = 0; c < AlphaChannel; c++)
        {
            double kept = grey + ((pixel[c] - grey) * DisabledSaturation);
            pixel[c] = ToByte(kept * colourScale, ceiling);
        }

        pixel[AlphaChannel] = alpha;
    }

    private static byte ToByte(double value, byte ceiling) => (byte)Math.Clamp(Math.Round(value), 0, ceiling);
}
