// <copyright file="LookTrailColorsTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Effects;

using Avalonia.Media;
using AwesomeAssertions;
using Baffleword.App.Effects;
using Baffleword.App.Looks;
using Baffleword.App.Tests.Looks;
using Baffleword.Fx;
using Baffleword.Fx.Engine;
using Microsoft.Extensions.Logging.Abstractions;
using SkiaSharp;
using Xunit;

/// <summary>
/// The word trail takes the showing look's trail colors, handed to the effects whenever the look (or the
/// theme) changes, and keeps its own colors where a look sets none.
/// </summary>
public sealed class LookTrailColorsTests : IDisposable
{
    private static readonly LookCatalog _catalog = new LookCatalogLoader().Load(LookCatalogLoader.ShippedFolder);

    private readonly LookService _looks = new(new InMemorySettingsRepository(), new FakeLookAssetLoader(), new FakeLookTarget(), new FakeWorldProgress(), new ManualTimeProvider(), NullLogger<LookService>.Instance, () => _catalog);
    private readonly RecordingFxService _effects = new();
    private LookVariant _theme = LookVariant.Light;

    [Fact]
    public async Task TheTrail_TakesEachShowingLooksColours_AndItsOwnWhereALookSetsNone()
    {
        await _looks.LoadAsync();
        using var sut = new LookTrailColors(_looks, _effects, () => _theme);

        sut.Start();
        _effects.TrailColors.Should().BeNull("the menu look sets no trail colors, so the trail keeps its own");

        _looks.Show(LookContext.ArcadeWorld("ember-caldera"));
        _effects.TrailColors.Should().Be(Expected("ember-caldera"));

        _looks.Show(LookContext.Round(Baffleword.Core.Setup.PlayStyle.Tournament));
        _effects.TrailColors.Should().Be(Expected("tournament-hall"));
        _effects.TrailColors.Should().NotBe(Expected("ember-caldera"), "each look colors the trail its own way");

        _looks.Show(LookContext.Menus);
        _effects.TrailColors.Should().BeNull();
    }

    [Fact]
    public async Task EveryShippedWorldAndScape_ColoursTheTrail_InBothThemes()
    {
        await _looks.LoadAsync();

        foreach (LookDefinition look in _catalog.Looks.Where(look => look.Kind != LookKind.Menu))
        {
            LookTrailColors.ColorsOf(look, LookVariant.Light).Should().NotBeNull($"{look.Id} sets its trail colors");
            LookTrailColors.ColorsOf(look, LookVariant.Dark).Should().Be(LookTrailColors.ColorsOf(look, LookVariant.Light), $"{look.Id} shows its one variant in both themes");
        }
    }

    [Fact]
    public async Task AThemeChange_HandsTheColoursAgain_AndDisposingStopsFollowingTheLook()
    {
        await _looks.LoadAsync();
        using var sut = new LookTrailColors(_looks, _effects, () => _theme);
        sut.Start();
        _looks.Show(LookContext.ArcadeWorld("glacier-peaks"));
        int handed = _effects.CommandsOf<SetTrailColorsCommand>().Count;

        _theme = LookVariant.Dark;
        sut.Refresh();

        _effects.CommandsOf<SetTrailColorsCommand>().Should().HaveCount(handed + 1);
        _effects.TrailColors.Should().Be(Expected("glacier-peaks"));

        sut.Dispose();
        _looks.Show(LookContext.Menus);
        _effects.TrailColors.Should().Be(Expected("glacier-peaks"), "a disposed follower hands nothing more");
    }

    /// <inheritdoc/>
    public void Dispose() => _looks.Dispose();

    private static FxTrailColors Expected(string lookId)
    {
        LookDefinition look = _catalog.Looks.Single(candidate => candidate.Id == lookId);
        IReadOnlyDictionary<string, Color> colors = look.Colors[look.Variants[0]];
        return new FxTrailColors(Skia(colors["TrailOutline"]), Skia(colors["TrailGlow"]), Skia(colors["TrailBody"]), Skia(colors["TrailCore"]));
    }

    private static SKColor Skia(Color color) => new(color.R, color.G, color.B, color.A);
}
