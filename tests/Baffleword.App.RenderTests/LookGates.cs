// <copyright file="LookGates.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Baffleword.App.Looks;
using Xunit;

/// <summary>
/// The look gates' cases: every world and scape of the shipped catalog, on each of its gameplay screens,
/// its pause menu, Finish confirmation and achievement toast over a round, and every world's Arcade screens
/// (its pause, level complete, level failed, shop, Endless over and world cleared), in both themes,
/// at 800 x 600 and 1280 x 800 (the Small trait, which every push runs), at 1920 x 1080 (Large) and at the 3840 x 2160
/// layout (FourK); and the Arcade's intro card in the looks of the worlds that bring the tiles. The
/// Large and FourK cases run locally, in batches of their own, before a pull request is marked
/// ready, and in a manual CI run. Headless windows render at a scale of 1, so the 4K case is a 3840 x 2160 layout.
/// </summary>
internal static class LookGates
{
    /// <summary>The look gate that raises the achievement toast over a round, in the game's own window.</summary>
    public const string ToastScreen = "20-toast-over-round";

    /// <summary>The Arcade's intro card over a level that brings tiles the player hasn't met.</summary>
    public const string IntroCardScreen = "18k-arcade-intro-card";

    /// <summary>The trait the look gates carry, so CI can run the small sizes alone.</summary>
    public const string Size = "LookGateSize";

    /// <summary>The trait value of 800 x 600 and 1280 x 800.</summary>
    public const string Small = "Small";

    /// <summary>The trait value of 1920 x 1080.</summary>
    public const string Large = "Large";

    /// <summary>The trait value of the 3840 x 2160 layout.</summary>
    public const string FourK = "FourK";

    private static readonly (int Width, int Height)[] _smallSizes = [(800, 600), (1280, 800)];
    private static readonly (int Width, int Height)[] _largeSizes = [(1920, 1080)];
    private static readonly (int Width, int Height)[] _fourKSizes = [(3840, 2160)];
    private static readonly string[] _themes = ["light", "dark"];

    // The gameplay screens: the classic round, the Casual HUD and the Arcade game.
    private static readonly string[] _gameplay = ["02-game", "02b-game-casual", "18-arcade-game"];

    // The screens over a round every look dresses (a world's look too, as a Casual scape): pause, Finish, the toast.
    private static readonly string[] _round = ["03-game-paused", "02c-game-casual-finish", ToastScreen];

    // The Arcade's screens every world's look dresses.
    private static readonly string[] _arcade =
    [
        "18e-arcade-paused", "18c-arcade-level-complete", "18g-arcade-level-failed", "18d-arcade-shop", "18h-arcade-endless-over", "18i-arcade-world-cleared",
    ];

    // The worlds whose levels bring the tiles, and so their intro cards.
    private static readonly string[] _introCardLooks = ["verdant-meadow", "glacier-peaks"];

    // The parts of each gameplay screen that must be whole on screen.
    private static readonly string[] _classicParts = ["Hud", "BoardTray"];
    private static readonly string[] _arcadeParts = ["Hud", "BoardTray", "SlotRail", "ComboRail", "FeedbackCard"];

    /// <summary>Gets every world and scape the game ships, by id.</summary>
    public static IReadOnlyList<string> LookIds { get; } =
        [.. new LookCatalogLoader().Load(LookCatalogLoader.ShippedFolder).Looks.Where(look => look.Kind != LookKind.Menu).Select(look => look.Id)];

    /// <summary>Gets every look's gameplay screens at the small sizes, in both themes.</summary>
    public static TheoryData<string, string, int, int, string> GameplayAtTheSmallSizes => Cases(_gameplay, _smallSizes);

    /// <summary>Gets every look's gameplay screens at 1920 x 1080, in both themes.</summary>
    public static TheoryData<string, string, int, int, string> GameplayAtFullHd => Cases(_gameplay, _largeSizes);

    /// <summary>Gets every look's gameplay screens at the 3840 x 2160 layout, in both themes.</summary>
    public static TheoryData<string, string, int, int, string> GameplayAtFourK => Cases(_gameplay, _fourKSizes);

    /// <summary>Gets every look's screens over a round and every world's Arcade screens at the small sizes, in both themes.</summary>
    public static TheoryData<string, string, int, int, string> RoundAndArcadeAtTheSmallSizes => RoundAndArcade(_smallSizes);

    /// <summary>Gets every look's screens over a round and every world's Arcade screens at 1920 x 1080, in both themes.</summary>
    public static TheoryData<string, string, int, int, string> RoundAndArcadeAtFullHd => RoundAndArcade(_largeSizes);

    /// <summary>Gets every look's screens over a round and every world's Arcade screens at the 3840 x 2160 layout, in both themes.</summary>
    public static TheoryData<string, string, int, int, string> RoundAndArcadeAtFourK => RoundAndArcade(_fourKSizes);

    /// <summary>Gets the intro card in the looks of the worlds that bring A's tiles at the small sizes, in both themes.</summary>
    public static TheoryData<string, string, int, int, string> IntroCardAtTheSmallSizes => IntroCard(_smallSizes);

    /// <summary>Gets the intro card in the looks of the worlds that bring A's tiles at 1920 x 1080, in both themes.</summary>
    public static TheoryData<string, string, int, int, string> IntroCardAtFullHd => IntroCard(_largeSizes);

    /// <summary>Gets the intro card in the looks of the worlds that bring A's tiles at the 3840 x 2160 layout, in both themes.</summary>
    public static TheoryData<string, string, int, int, string> IntroCardAtFourK => IntroCard(_fourKSizes);

    /// <summary>Gets every world look the game ships, by id.</summary>
    public static IReadOnlyList<string> WorldIds { get; } =
        [.. new LookCatalogLoader().Load(LookCatalogLoader.ShippedFolder).Looks.Where(look => look.Kind == LookKind.World).Select(look => look.Id)];

    /// <summary>
    /// Gets where a look gate's capture is saved, under the capture folder.
    /// </summary>
    /// <param name="lookId">The look.</param>
    /// <param name="width">The window width.</param>
    /// <param name="height">The window height.</param>
    /// <param name="theme">The theme's name.</param>
    /// <param name="screenId">The screen.</param>
    /// <returns>The relative path.</returns>
    public static string Capture(string lookId, int width, int height, string theme, string screenId) =>
        Path.Combine("looks", lookId, string.Create(CultureInfo.InvariantCulture, $"{width}x{height}"), $"{theme}-{screenId}.png");

    /// <summary>
    /// Gets the margin report of a look in a theme, under the capture folder.
    /// </summary>
    /// <param name="lookId">The look.</param>
    /// <param name="theme">The theme's name.</param>
    /// <returns>The relative path.</returns>
    public static string MarginReport(string lookId, string theme) => Path.Combine("looks", $"margins-{lookId}-{theme}.txt");

    /// <summary>
    /// Finds the key parts of a gameplay screen that are missing or not whole inside the window.
    /// </summary>
    /// <param name="window">The shown window.</param>
    /// <param name="screenId">The screen.</param>
    /// <returns>A description of each part that doesn't fit.</returns>
    public static IEnumerable<string> Outside(Window window, string screenId)
    {
        var client = new Rect(window.ClientSize).Inflate(0.5);

        // A dialog (pause, Finish, a result, the shop) and the toast must be whole on screen.
        foreach (Control dialog in RenderHost.FindAll<Control>(window, control => control.IsEffectivelyVisible && (control.Classes.Contains("dialog") || control.Classes.Contains("toast"))))
        {
            var bounds = new Rect(dialog.Bounds.Size).TransformToAABB(dialog.TransformToVisual(window) ?? Matrix.Identity);
            if (!client.Contains(bounds))
            {
                yield return $"the {(dialog.Classes.Contains("toast") ? "toast" : "dialog")} {dialog.Name} doesn't fit the window ({bounds})";
            }
        }

        if (!_gameplay.Contains(screenId))
        {
            yield break;
        }

        foreach (string name in screenId.StartsWith("18", StringComparison.Ordinal) ? _arcadeParts : _classicParts)
        {
            Control? part = RenderHost.FindAll<Control>(window, control => control.Name == name && control.IsEffectivelyVisible).FirstOrDefault();
            if (part is null)
            {
                yield return $"{name} is missing";
                continue;
            }

            var bounds = new Rect(part.Bounds.Size).TransformToAABB(part.TransformToVisual(window) ?? Matrix.Identity);
            if (!client.Contains(bounds))
            {
                yield return $"{name} doesn't fit the window ({bounds})";
            }
        }
    }

    private static TheoryData<string, string, int, int, string> RoundAndArcade((int Width, int Height)[] sizes)
    {
        var data = new TheoryData<string, string, int, int, string>();
        foreach (string look in LookIds)
        {
            foreach (string screen in WorldIds.Contains(look) ? [.. _round, .. _arcade] : _round)
            {
                foreach ((int width, int height) in sizes)
                {
                    foreach (string theme in _themes)
                    {
                        data.Add(look, screen, width, height, theme);
                    }
                }
            }
        }

        return data;
    }

    private static TheoryData<string, string, int, int, string> IntroCard((int Width, int Height)[] sizes)
    {
        var data = new TheoryData<string, string, int, int, string>();
        foreach (string look in _introCardLooks)
        {
            foreach ((int width, int height) in sizes)
            {
                foreach (string theme in _themes)
                {
                    data.Add(look, IntroCardScreen, width, height, theme);
                }
            }
        }

        return data;
    }

    private static TheoryData<string, string, int, int, string> Cases(string[] screens, (int Width, int Height)[] sizes)
    {
        var data = new TheoryData<string, string, int, int, string>();
        foreach (string look in LookIds)
        {
            foreach (string screen in screens)
            {
                foreach ((int width, int height) in sizes)
                {
                    foreach (string theme in _themes)
                    {
                        data.Add(look, screen, width, height, theme);
                    }
                }
            }
        }

        return data;
    }
}
