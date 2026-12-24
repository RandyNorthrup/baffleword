// <copyright file="WeatherAtmosphere.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Controls;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Baffleword.Core.Arcade;

/// <summary>Weather at the horizon and edges of a world, behind every control and tile.</summary>
public sealed class WeatherAtmosphere : Control
{
    /// <summary>Defines the weather painted in the scene.</summary>
    public static readonly StyledProperty<WeatherKind?> WeatherProperty =
        AvaloniaProperty.Register<WeatherAtmosphere, WeatherKind?>(nameof(Weather));

    private static readonly Dictionary<WeatherKind, Layer[]> _skies = BuildSkies();

    static WeatherAtmosphere()
    {
        AffectsRender<WeatherAtmosphere>(WeatherProperty);
    }

    /// <summary>Gets or sets the weather currently showing.</summary>
    public WeatherKind? Weather { get => GetValue(WeatherProperty); set => SetValue(WeatherProperty, value); }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (Weather is not { } kind || !_skies.TryGetValue(kind, out Layer[]? layers))
        {
            return;
        }

        using (context.PushTransform(Matrix.CreateScale(Bounds.Width / 1000, Bounds.Height / 600)))
        {
            foreach (Layer layer in layers)
            {
                context.DrawGeometry(layer.Fill, layer.Stroke, layer.Geometry);
            }
        }
    }

    private static Dictionary<WeatherKind, Layer[]> BuildSkies()
    {
        static Layer Line(string path, string color, double width) => new(Geometry.Parse(path), null, new Pen(Brush.Parse(color), width));
        static Layer Fill(string path, string color) => new(Geometry.Parse(path), Brush.Parse(color), null);
        var skies = new Dictionary<WeatherKind, Layer[]>
        {
            [WeatherKind.Aurora] =
            [
                Fill("M0,15 C210,185 345,-75 536,48 S825,146 1000,8 L1000,78 C820,227 710,124 542,93 S243,234 0,89 Z", "#642BD9A9"),
                Fill("M0,39 C186,177 335,-39 539,66 S853,152 1000,39 L1000,58 C810,192 710,127 530,86 S182,202 0,72 Z", "#7FAD8CF0"),
                Line("M0,46 C200,180 350,-38 538,76 S835,168 1000,42", "#9CE0FFE1", 3),
            ],
            [WeatherKind.Earthquake] =
            [
                Line("M0,445 L61,468 92,460 125,499 160,495 194,546 253,568 M94,461 L109,427 135,411", "#9A68462E", 5),
                Line("M1000,420 L940,472 899,467 866,515 823,528 794,582 M900,467 L888,436", "#99745136", 5),
            ],
            [WeatherKind.Tornado] =
            [
                Fill("M-35,82 C80,32 178,89 217,125 C184,166 148,170 125,213 Q145,245 117,293 Q109,345 141,399 Q71,335 87,274 Q45,239 71,191 Q16,171 -35,132 Z", "#58648392"),
                Line("M-16,95 Q124,42 196,108 Q212,144 112,150 Q17,156 50,177 Q156,189 144,209 Q139,226 87,223 Q91,244 125,246", "#A5ADC9CA", 6),
            ],
            [WeatherKind.Heatwave] =
            [
                Fill("M0,448 Q182,418 327,471 T640,457 T1000,458 L1000,600 0,600 Z", "#41EB812F"),
                Line("M0,387 Q93,355 181,389 T376,383 M649,382 Q754,350 844,383 T1023,374", "#6CFAD897", 4),
                Line("M-15,420 Q103,389 188,421 T359,413 M669,415 Q795,388 873,416 T1012,406", "#54FFE2AE", 3),
            ],
            [WeatherKind.Eclipse] =
            [
                Fill("M0,0 L1000,0 1000,600 0,600 Z", "#70272145"),
                new Layer(new EllipseGeometry(new Rect(830, 28, 86, 86)), Brush.Parse("#DB2D2440"), new Pen(Brush.Parse("#DAF1C896"), 4)),
            ],
            [WeatherKind.MeteorShower] =
            [
                Line("M58,7 L5,67 M187,0 L125,73 M959,15 L865,123 M1033,89 L962,162", "#A2FFE2A3", 4),
                Line("M93,11 L78,31 M895,42 L865,78 M981,90 L931,145", "#76F5A06E", 2),
            ],
            [WeatherKind.PowerSurge] =
            [
                Line("M1,114 L59,118 75,94 92,145 116,110 166,109 M832,93 L884,94 903,55 919,128 943,88 1001,89", "#B27DF0EB", 4),
            ],
        };
        string[] spectrum = ["#95F77C83", "#97FFB66E", "#9BF4DD75", "#9487DCA2", "#9697D7EF", "#979B96DF"];
        skies[WeatherKind.Rainbow] = [.. spectrum.Select((color, i) => Line(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"M-35,{422 + (i * 7)} C165,{(i * 7) - 38} 764,{(i * 7) - 112} 1035,{271 + (i * 7)}"), color, 7))];
        return skies;
    }

    private sealed record Layer(Geometry Geometry, IBrush? Fill, IPen? Stroke);
}
