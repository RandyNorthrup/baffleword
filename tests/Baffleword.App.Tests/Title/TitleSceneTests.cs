// <copyright file="TitleSceneTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Title;

using AwesomeAssertions;
using Baffleword.App.Looks;
using Baffleword.App.Services;
using Baffleword.App.Title;
using Xunit;

/// <summary>
/// Each spot shows its world's prop once the world is reached and its everyday stand-in before, never both;
/// until Arcade progress exists every world counts as reached.
/// </summary>
public sealed class TitleSceneTests
{
    private static readonly LookTitleDefinition _title = new LookCatalogLoader().Load(LookCatalogLoader.ShippedFolder).MenuLook.Title!;

    [Fact]
    public void UntilArcadeProgressExists_EveryWorldIsReached_SoEveryPropShows()
    {
        IReadOnlyList<TitlePiece> pieces = TitleScene.Pieces(_title, new AllWorldsReached());

        pieces.Where(piece => piece.Spot is not null).Should().HaveCount(12).And.OnlyContain(piece => piece.IsProp && ReferenceEquals(piece.Item, piece.Spot!.Prop));
        pieces.Where(piece => piece.Spot is null).Select(piece => piece.Item).Should().BeEquivalentTo(_title.Creatures.Select(creature => creature.Item));
    }

    [Fact]
    public void AWorldNotYetReached_ShowsItsStandIn_AndNeverBoth()
    {
        var progress = new SetProgress("glacier-peaks", "neon-arcade");

        IReadOnlyList<TitlePiece> pieces = TitleScene.Pieces(_title, progress);

        foreach (LookTitleSpot spot in _title.Spots)
        {
            List<TitlePiece> shown = [.. pieces.Where(piece => ReferenceEquals(piece.Spot, spot))];
            shown.Should().ContainSingle($"{spot.WorldId} holds exactly one sprite");
            bool reached = progress.HasReached(spot.WorldId);
            shown[0].IsProp.Should().Be(reached);
            shown[0].Item.Should().BeSameAs(reached ? spot.Prop : spot.StandIn);
            shown[0].PinBox.Should().Be(spot.Prop.Box, "the prop and its stand-in move together");
        }
    }

    [Fact]
    public void ThePieces_DrawInLayoutOrder()
    {
        IReadOnlyList<TitlePiece> pieces = TitleScene.Pieces(_title, new SetProgress());

        pieces.Select(piece => piece.Item.Z).Should().BeInAscendingOrder();
        pieces.Should().HaveCount(15);
    }

    [Fact]
    public void TheAllWorldsProgress_NeverChanges_AndRefusesABlankWorld()
    {
        var progress = new AllWorldsReached();
        int raised = 0;
        EventHandler handler = (_, _) => raised++;

        progress.Changed += handler;
        progress.HasReached("starfall-void").Should().BeTrue();
        progress.HasReached("a-world-from-a-later-update").Should().BeTrue();
        progress.Changed -= handler;

        raised.Should().Be(0);
        ((Action)(() => progress.HasReached(" "))).Should().Throw<ArgumentException>();
    }

    // The worlds a player has reached, as a set.
    private sealed class SetProgress(params string[] reached) : IWorldProgress
    {
        public event EventHandler? Changed
        {
            add { _ = value; }
            remove { _ = value; }
        }

        public IReadOnlyList<string> Worlds => reached;

        public bool HasReached(string worldId) => reached.Contains(worldId, StringComparer.Ordinal);
    }
}
