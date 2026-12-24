// <copyright file="LookTrailColors.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

using Avalonia.Media;
using Baffleword.App.Looks;
using Baffleword.Fx;
using Baffleword.Fx.Engine;
using SkiaSharp;

/// <summary>
/// Keeps the word trail in the showing look's colors: whenever the look changes (and when the theme changes, since a
/// look with two variants colors each its own way), it hands the effects the look's four trail tokens, or nothing
/// when the look sets none, so the trail keeps its own colors. UI thread only.
/// </summary>
public sealed class LookTrailColors : IDisposable
{
    private readonly ILookService _looks;
    private readonly IFxService _effects;
    private readonly Func<LookVariant> _theme;
    private bool _started;

    /// <summary>
    /// Initializes a new instance of the <see cref="LookTrailColors"/> class.
    /// </summary>
    /// <param name="looks">The look service whose changes it follows.</param>
    /// <param name="effects">The effects the colors go to.</param>
    /// <param name="theme">Gets the theme variant the app shows.</param>
    public LookTrailColors(ILookService looks, IFxService effects, Func<LookVariant> theme)
    {
        _looks = looks ?? throw new ArgumentNullException(nameof(looks));
        _effects = effects ?? throw new ArgumentNullException(nameof(effects));
        _theme = theme ?? throw new ArgumentNullException(nameof(theme));
    }

    /// <summary>
    /// Gets a look's trail colors in a theme: its four trail tokens from the variant it shows there, or
    /// <see langword="null"/> when there is no look or it sets none of them.
    /// </summary>
    /// <param name="look">The look, or <see langword="null"/>.</param>
    /// <param name="theme">The theme variant the app shows.</param>
    /// <returns>The colors, or <see langword="null"/> for the trail's own.</returns>
    public static FxTrailColors? ColorsOf(LookDefinition? look, LookVariant theme)
    {
        if (look is null || !look.Colors.TryGetValue(look.VariantFor(theme), out IReadOnlyDictionary<string, Color>? colors))
        {
            return null;
        }

        IReadOnlyList<string> tokens = LookColorTokens.Trail;
        if (!tokens.All(colors.ContainsKey))
        {
            return null;
        }

        return new FxTrailColors(Skia(colors[tokens[0]]), Skia(colors[tokens[1]]), Skia(colors[tokens[2]]), Skia(colors[tokens[3]]));
    }

    /// <summary>Gets the palette and geometry of an earned trail.</summary>
    /// <param name="id">Saved trail identifier.</param>
    /// <returns>The material, or null to follow the scenery.</returns>
    public static FxTrailColors? ForStyle(string id) => id switch
    {
        "frost" => new(new SKColor(20, 52, 91), new SKColor(112, 204, 244), new SKColor(56, 151, 203), new SKColor(237, 254, 255), TrailFinish.Frost),
        "embers" => new(new SKColor(70, 26, 13), new SKColor(247, 116, 38), new SKColor(221, 76, 24), new SKColor(255, 229, 139), TrailFinish.Embers),
        "storm" => new(new SKColor(35, 27, 76), new SKColor(164, 144, 255), new SKColor(101, 94, 229), new SKColor(249, 249, 255), TrailFinish.Storm),
        "starlight" => new(new SKColor(25, 27, 70), new SKColor(254, 214, 98), new SKColor(149, 108, 210), new SKColor(255, 245, 187), TrailFinish.Starlight),
        "prism" => new(new SKColor(35, 39, 79), new SKColor(132, 221, 238), new SKColor(73, 164, 178), new SKColor(245, 255, 242), TrailFinish.Prism),
        "dragon-scale" => new(new SKColor(65, 18, 33), new SKColor(255, 160, 56), new SKColor(180, 54, 54), new SKColor(255, 229, 158), TrailFinish.Scales),
        "silk-weave" => new(new SKColor(47, 31, 69), new SKColor(204, 181, 235), new SKColor(139, 112, 162), new SKColor(248, 244, 255), TrailFinish.Silk),
        "gold-leaves" => new(new SKColor(32, 58, 35), new SKColor(232, 209, 95), new SKColor(115, 154, 65), new SKColor(255, 241, 154), TrailFinish.Leaves),
        "claw-marks" => new(new SKColor(24, 30, 52), new SKColor(146, 196, 225), new SKColor(71, 101, 150), new SKColor(222, 249, 255), TrailFinish.Claws),
        _ => null,
    };

    /// <summary>
    /// Starts following the look and hands the effects the showing look's colors.
    /// </summary>
    public void Start()
    {
        if (!_started)
        {
            _started = true;
            _looks.LookChanged += OnLookChanged;
        }

        Refresh();
    }

    /// <summary>
    /// Hands the effects the showing look's colors again (the theme changed).
    /// </summary>
    public void Refresh()
    {
        FxTrailColors? equipped = _looks is LookService service ? ForStyle(service.EquippedStyle(true).Id) : null;
        _effects.SetTrailColors(equipped ?? ColorsOf(_looks.Current, _theme()));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_started)
        {
            _looks.LookChanged -= OnLookChanged;
            _started = false;
        }
    }

    private static SKColor Skia(Color color) => new(color.R, color.G, color.B, color.A);

    private void OnLookChanged(object? sender, EventArgs e) => Refresh();
}
