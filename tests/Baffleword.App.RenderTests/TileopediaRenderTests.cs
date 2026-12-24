// <copyright file="TileopediaRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AwesomeAssertions;
using Baffleword.App.Converters;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Core.Arcade;
using Xunit;

[Collection(HeadlessRenderGroup.Name)]
public sealed class TileopediaRenderTests
{
    [Fact(Timeout = 60_000)]
    public async Task AWorldSpellbookShowsOnlySpellsCastInThatWorld()
    {
        await RenderHost.Session.Dispatch(
            () =>
            {
                var store = new StageIntroCardStore();
                store.Seen.UnionWith(["spell-fire", "spell-water", "world/meadow/spell-fire", "world/glacier/spell-water"]);
                using var book = new TileopediaViewModel(store, Screens.Navigation());
                book.OpenSpellbook("meadow", "Verdant Meadow");
                book.Pages.Should().HaveCount(26);
                book.Selected!.Name.Should().Be("FIRE");
                book.Pages.Should().NotContain(card => card.Name == "WATER");
                book.Progress.Should().Contain("1 of 26");
                var view = new TileopediaView { DataContext = book };
                Window window = RenderHost.Show(view, ThemeVariant.Dark, 800, 600);
                try
                {
                    TextContrast.LowContrast(window).Should().BeEmpty();
                    RenderHost.SaveCapture(window, "journal/meadow-spellbook.png");
                    book.Filter = "fills a well";
                    book.IsHiddenSpell.Should().BeTrue();
                    book.ExampleDice.Should().HaveCount(5).And.OnlyContain(die => die.Face == "?");
                    book.Filter = "WATER";
                    book.Pages.Should().BeEmpty();
                    book.OpenSpellbook("storm", "Storm Coast");
                    book.Filter = string.Empty;
                    book.Progress.Should().Be("0 of 26 discovered");
                    RenderHost.Pump(3);
                    TextContrast.LowContrast(window).Should().BeEmpty();
                    RenderHost.SaveCapture(window, "journal/undiscovered-spellbook.png");
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);
    }

    [Fact(Timeout = 60_000)]
    public async Task EveryPageHasARealIllustrationAndSearchShowsOneDetailOrAnEmptyMessage()
    {
        await RenderHost.Session.Dispatch(
            () =>
            {
                var store = new StageIntroCardStore();
                store.Seen.Add("giant-octopus");
                var journal = new TileopediaViewModel(store, Screens.Navigation());
                var view = new TileopediaView { DataContext = journal };
                Window window = RenderHost.Show(view, ThemeVariant.Dark, 800, 600);
                try
                {
                    var catalogued = new HashSet<string>(StringComparer.Ordinal);
                    for (int group = 0; group < TileopediaViewModel.Groups.Count; group++)
                    {
                        journal.Group = group;
                        foreach (IntroCard page in journal.Pages)
                        {
                            journal.Selected = page;
                            catalogued.Add(page.Id).Should().BeTrue(page.Id);
                            ArcadeIconConverter.Load(journal.Icon!).Should().NotBeNull(page.Name);
                        }
                    }

                    catalogued.Count.Should().Be(IntroCardCatalog.Default.Cards.Count);
                    journal.Group = 2;
                    journal.Filter = "octopus";
                    RenderHost.Pump();
                    journal.Discovery.Should().Be("Discovered");
                    view.GetVisualDescendants().OfType<TextBlock>().Where(b => b.IsEffectivelyVisible).Should().NotContain(b => b.Text == "No matching entries");
                    RenderHost.SaveCapture(window, "campaign/tileopedia-800x600.png");
                    journal.Filter = "no such creature";
                    RenderHost.Pump();
                    journal.Selected.Should().BeNull();
                    view.GetVisualDescendants().OfType<TextBlock>().Where(b => b.IsEffectivelyVisible).Should().Contain(b => b.Text == "No matching entries");
                }
                finally
                {
                    window.Close();
                }
            },
            TestContext.Current.CancellationToken);
    }
}
