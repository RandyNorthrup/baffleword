// <copyright file="ConsumableEffectRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Globalization;
using Avalonia.Controls;
using Avalonia.Styling;
using AwesomeAssertions;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Fx.Avalonia;
using Xunit;

/// <summary>
/// On screen: each consumable plays its own effect on the arcade's overlay (Slow-mo's ripple, Clock Freeze's
/// frost and +15 s's burst over the clock, Shake's dice, the Torch's flame wall across the board, the Anchor's chains
/// dropping along the tray, the Hammer's smash), and its feedback says what it did; under reduced motion no particle moves, the feedback
/// stays, and the sheets crossfade where they land.
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class ConsumableEffectRenderTests
{
    private const string Ice = """[{ "modifier": "frozen", "chance": 1.0, "maximum": 2 }]""";

    [Theory(Timeout = 240_000)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EachConsumable_PlaysItsOwnEffect_AndUnderReducedMotionOnlyItsFeedbackAndStillSheets(bool reducedMotion)
    {
        string[] consumables = ["slow-mo", "clock-freeze", "plus-15", "shake", "torch", "anchor", "hammer"];
        List<(string Id, string Feedback, int Particles, int Sprites, bool Chains)> seen = await RenderHost.Session.Dispatch(
            () =>
            {
                List<(string Id, string Feedback, int Particles, int Sprites, bool Chains)> results = [];
                foreach (string id in consumables)
                {
                    var stage = new ArcadeStage(bank: [new(id, 1)], catalog: ArcadeStage.WithSpawns(Ice));
                    stage.EconomyStore.State = stage.EconomyStore.State! with { Loadout = [id, null, null] };
                    stage.Effects.SetReducedMotion(reducedMotion);
                    stage.EffectsSettings.SetupGet(settings => settings.ReducedMotion).Returns(reducedMotion);
                    ArcadeGameView view = stage.Game();
                    var game = (ArcadeGameViewModel)view.DataContext!;
                    var clock = new SteppedClock();
                    FxLayer.SetTimeProvider(view, clock);
                    Window window = RenderHost.Show(view, ThemeVariant.Light, 1280, 800);
                    try
                    {
                        RenderHost.Pump(4);
                        stage.PlayFor(game, TimeSpan.FromSeconds(1));
                        game.Slots[0].UseCommand.Execute(null);
                        if (game.Targeting.IsActive)
                        {
                            game.BeginDragSelection(game.Tiles.First(tile => tile.IsTargetable));
                        }

                        RenderHost.Pump(2);
                        FxLayer overlay = RenderHost.Find<FxLayer>(view, layer => layer.Name == "ArcadeOverlayFx");
                        int particles = 0;
                        int sprites = 0;
                        for (int frame = 0; frame < 12; frame++)
                        {
                            clock.Advance(TimeSpan.FromMilliseconds(1000.0 / 60));
                            RenderHost.Pump(1);
                            particles = Math.Max(particles, overlay.Diagnostics.ParticleCount);
                            sprites = Math.Max(sprites, overlay.Diagnostics.SpriteCount);
                        }

                        RawFrame.Last(window).SavePng(string.Create(CultureInfo.InvariantCulture, $"arcade/consumables/{id}-{(reducedMotion ? "reduced" : "full")}.png"));
                        bool chains = RenderHost.Find<Control>(view, control => control.Name == "AnchorHold").IsEffectivelyVisible;
                        results.Add((id, game.FeedbackText, particles, sprites, chains));
                    }
                    finally
                    {
                        window.Close();
                        game.Dispose();
                        RenderHost.Pump(1);
                    }
                }

                return results;
            },
            TestContext.Current.CancellationToken);

        seen.Select(item => item.Id).Should().Equal(consumables);
        seen.Should().AllSatisfy(item => item.Feedback.Should().NotBeNullOrWhiteSpace($"{item.Id} says what it did"));
        if (reducedMotion)
        {
            seen.Should().AllSatisfy(item => item.Particles.Should().Be(0, $"{item.Id}'s effect moves nothing under reduced motion"));
            seen.Where(item => item.Id is "plus-15" or "torch" or "hammer")
                .Should().AllSatisfy(item => item.Sprites.Should().BeGreaterThan(0, $"{item.Id}'s sheet still crossfades where it lands"));
            seen.Single(item => item.Id == "anchor").Chains.Should().BeTrue("the Anchor's chains hold along the tray at once");
        }
        else
        {
            seen.Where(item => item.Id != "anchor").Should().AllSatisfy(item => (item.Particles + item.Sprites).Should().BeGreaterThan(0, $"{item.Id} plays its own effect"));
            seen.Single(item => item.Id == "anchor").Chains.Should().BeTrue("the Anchor's chains drop along the tray");
        }
    }
}
