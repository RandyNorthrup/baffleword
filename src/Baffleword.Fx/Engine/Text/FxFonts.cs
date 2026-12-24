// <copyright file="FxFonts.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// The bundled fonts. Effects never use operating-system fonts, so labels look the same on every platform and
/// offscreen renders are reproducible.
/// </summary>
public static class FxFonts
{
    /// <summary>The manifest resource name of the display face (Inter Display ExtraBold 4.1).</summary>
    public const string DisplayResourceName = "Baffleword.Fx.Fonts.InterDisplay-ExtraBold.ttf";

    /// <summary>The manifest resource name of the Inter license (SIL Open Font License 1.1).</summary>
    public const string LicenseResourceName = "Baffleword.Fx.Fonts.Inter-OFL.txt";

    private static readonly Lazy<SKTypeface> _display = new(LoadDisplay, LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>Gets the display face used for score labels; loaded once and shared.</summary>
    public static SKTypeface Display => _display.Value;

    /// <summary>
    /// Reads the bundled font license text, for the credits screen.
    /// </summary>
    /// <returns>The license text.</returns>
    public static string ReadLicense()
    {
        using Stream stream = OpenResource(LicenseResourceName);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static SKTypeface LoadDisplay()
    {
        using Stream stream = OpenResource(DisplayResourceName);
        using SKData data = SKData.Create(stream);
        return SKTypeface.FromData(data) ?? throw new InvalidOperationException("The bundled display font could not be loaded.");
    }

    private static Stream OpenResource(string name) =>
        typeof(FxFonts).Assembly.GetManifestResourceStream(name)
        ?? throw new InvalidOperationException($"Missing embedded resource '{name}'.");
}
