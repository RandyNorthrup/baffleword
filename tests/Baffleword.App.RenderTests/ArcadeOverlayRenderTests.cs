// <copyright file="ArcadeOverlayRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia.Styling;
using AwesomeAssertions;
using Baffleword.App.Effects;
using Baffleword.App.ViewModels;
using Baffleword.Fx;
using Baffleword.Fx.Engine;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// The arcade overlay layer on screen. Joined to the effects in its own role, as the game's layers are, above
/// a row of tiles it plays a Gold tile's burst over its tile and flies coins from a tile to a counter, in both themes,
/// on the host's stepped clock; under reduced motion no coin flies; and the About screen credits the shipped sheets and
/// icons as the game's own AI-assisted art. Each one-shot of the tiles plays over its tile and, under
/// reduced motion, crossfades there.
/// </summary>
public sealed class ArcadeOverlayRenderTests
{
    private static readonly FxPoint _counter = new((float)SpriteScene.Width - 24f, 24f);

    /// <summary>Gets the one-shots the tiles play over a tile: ice breaking and melting, vines cut, a Clock's and a Gem's use.</summary>
    public static TheoryData<string> TileOneShots { get; } = ["ice_shatter", "ice_melt", "vine_cut_retract", "clock_bonus", "gem_shatter"];

    [Fact(Timeout = 120_000)]
    public async Task TheOverlay_PlaysABurstOverItsTile_AndFliesCoinsToTheCounter_InBothThemes()
    {
        List<string> failures = await RenderHost.Session.Dispatch(
            () =>
            {
                List<string> problems = [];
                using SpriteLibrary sprites = ArcadeSprites.Load(NullLogger.Instance);
                foreach (ThemeVariant theme in RenderHost.Themes)
                {
                    using var scene = new SpriteScene(theme, sprites);
                    string name = RenderHost.Name(theme);
                    RenderHost.PumpUntil(() => scene.Overlay.Diagnostics.LastWarmup is not null || scene.Overlay.Diagnostics.FramesRendered > 0, "the overlay's first frame");
                    scene.RenderNow();
                    RawFrame before = RawFrame.Last(scene.Window);

                    scene.Effects.SpritePlayed(FxSpriteNames.GoldBurst, SpriteScene.EffectsTile(0));
                    scene.Step(12);
                    RawFrame burst = RawFrame.Last(scene.Window);
                    burst.SavePng($"sprites/overlay-gold-burst-{name}.png");
                    if (scene.Overlay.Diagnostics.SpriteCount != 1 || burst.ChangedPixels(before, SpriteScene.TileRect(0)) == 0)
                    {
                        problems.Add($"{name}: the burst did not show over its tile ({scene.Overlay.Diagnostics.SpriteCount} sprites)");
                    }

                    if (burst.ChangedPixels(before, SpriteScene.TileRect(2)) != 0)
                    {
                        problems.Add($"{name}: the burst reached a tile two places away");
                    }

                    scene.Step(48);
                    scene.Effects.CoinsFlown(SpriteScene.EffectsTile(2), _counter, 3);
                    scene.Step(24);
                    int flying = scene.Overlay.Diagnostics.FlyingCoinCount;
                    RawFrame.Last(scene.Window).SavePng($"sprites/overlay-coins-leaving-{name}.png");
                    if (flying != 3)
                    {
                        problems.Add($"{name}: {flying} coins were in flight 400 ms after the collect, not 3");
                    }

                    scene.Step(18);
                    RawFrame.Last(scene.Window).SavePng($"sprites/overlay-coins-in-flight-{name}.png");
                    scene.Step(54);
                    if (scene.Overlay.Diagnostics.FlyingCoinCount != 0 || scene.Overlay.Diagnostics.SpriteCount != 0)
                    {
                        problems.Add($"{name}: the coins never landed ({scene.Overlay.Diagnostics.FlyingCoinCount} still flying)");
                    }

                    if (scene.Overlay.Diagnostics.LastError is not null)
                    {
                        problems.Add($"{name}: the overlay failed: {scene.Overlay.Diagnostics.LastError.Message}");
                    }
                }

                return problems;
            },
            TestContext.Current.CancellationToken);

        failures.Should().BeEmpty();
    }

    [Theory(Timeout = 60_000)]
    [MemberData(nameof(TileOneShots))]
    public async Task EachOfIncrementAsOneShots_PlaysOverItsTile_AndUnderReducedMotion_Crossfades(string sheet)
    {
        (int playing, int onTile, int twoAway, int fading, int faded) = await RenderHost.Session.Dispatch(
            () =>
            {
                using SpriteLibrary sprites = ArcadeSprites.Load(NullLogger.Instance);
                (int Playing, int OnTile, int TwoAway) played;
                using (var scene = new SpriteScene(ThemeVariant.Dark, sprites))
                {
                    RenderHost.PumpUntil(() => scene.Overlay.Diagnostics.LastWarmup is not null || scene.Overlay.Diagnostics.FramesRendered > 0, "the overlay's first frame");
                    scene.RenderNow();
                    RawFrame before = RawFrame.Last(scene.Window);
                    scene.Effects.SpritePlayed(sheet, SpriteScene.EffectsTile(0));
                    scene.Step(6);
                    RawFrame during = RawFrame.Last(scene.Window);
                    during.SavePng($"sprites/overlay-{sheet}.png");
                    played = (scene.Overlay.Diagnostics.SpriteCount, during.ChangedPixels(before, SpriteScene.TileRect(0)), during.ChangedPixels(before, SpriteScene.TileRect(2)));
                }

                using var still = new SpriteScene(ThemeVariant.Light, sprites);
                still.Effects.SetReducedMotion(true);
                still.RenderNow();
                still.Effects.SpritePlayed(sheet, SpriteScene.EffectsTile(1));
                still.Step(6);
                int crossfading = still.Overlay.Diagnostics.SpriteCount;
                still.Step(12);
                return (played.Playing, played.OnTile, played.TwoAway, crossfading, still.Overlay.Diagnostics.SpriteCount);
            },
            TestContext.Current.CancellationToken);

        playing.Should().Be(1, $"{sheet} plays on the overlay");
        onTile.Should().BePositive($"{sheet} draws over its tile");
        twoAway.Should().Be(0, $"{sheet} stays clear of a tile two places away");
        (fading, faded).Should().Be((1, 0), $"under reduced motion {sheet} crossfades on its tile in 180 ms");
    }

    [Fact(Timeout = 60_000)]
    public async Task UnderReducedMotion_TheCoinFadesOnItsTile_AndNoCoinFlies()
    {
        (int fading, int flyingThen, int flyingAfter, int leftAfter) = await RenderHost.Session.Dispatch(
            () =>
            {
                using SpriteLibrary sprites = ArcadeSprites.Load(NullLogger.Instance);
                using var scene = new SpriteScene(ThemeVariant.Light, sprites);
                scene.Effects.SetReducedMotion(true);
                scene.RenderNow();
                scene.Effects.CoinsFlown(SpriteScene.EffectsTile(1), _counter, 3);
                scene.Step(6);
                (int Sprites, int Flying) during = (scene.Overlay.Diagnostics.SpriteCount, scene.Overlay.Diagnostics.FlyingCoinCount);
                scene.Step(18);
                return (during.Sprites, during.Flying, scene.Overlay.Diagnostics.FlyingCoinCount, scene.Overlay.Diagnostics.SpriteCount);
            },
            TestContext.Current.CancellationToken);

        fading.Should().Be(1, "the collect sheet crossfades on its tile, so the overlay did take the coins");
        flyingThen.Should().Be(0);
        flyingAfter.Should().Be(0, "no coin flies under reduced motion");
        leftAfter.Should().Be(0, "the 180 ms crossfade has ended");
    }

    [Fact(Timeout = 60_000)]
    public async Task TheAboutScreen_CreditsTheArcadeArt_AsTheGamesOwnAiAssistedArt()
    {
        List<(string Title, bool AiGenerated, string Author)> art = await RenderHost.Session.Dispatch(
            () =>
            {
                AboutViewModel about = Screens.About();
                return about.CreditGroups.SelectMany(group => group.Entries)
                    .Where(entry => entry.Title.Contains("Arcade sprite sheets", StringComparison.Ordinal))
                    .Select(entry => (entry.Title, entry.IsAiGenerated, entry.Entry.Author))
                    .ToList();
            },
            TestContext.Current.CancellationToken);

        art.Should().ContainSingle();
        art[0].AiGenerated.Should().BeTrue("the About screen discloses AI-generated art");
        art[0].Author.Should().StartWith("Randy Northrup", "the art is the game's own");
    }
}
