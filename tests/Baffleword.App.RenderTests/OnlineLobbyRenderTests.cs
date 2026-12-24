// <copyright file="OnlineLobbyRenderTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AwesomeAssertions;
using Baffleword.App.ViewModels;
using Xunit;

/// <summary>
/// The online lobby's tabs: the section showing is the one lit, whether the player pressed its tab or the game opened it
/// (after a match, or to ask for a sign-in).
/// </summary>
[Collection(HeadlessRenderGroup.Name)]
public sealed class OnlineLobbyRenderTests
{
    [Fact(Timeout = 60_000)]
    public async Task TheTabs_FollowTheSection_WhicheverOpensIt()
    {
        (List<string> Opened, List<string> Pressed) lit = await RenderHost.Session.Dispatch(
            () =>
            {
                Control view = Screens.All.Single(s => s.Id == "26-online-play").Create(ThemeVariant.Dark);
                var lobby = (OnlineLobbyViewModel)view.DataContext!;
                Window window = RenderHost.Show(view, ThemeVariant.Dark, 800, 600);
                try
                {
                    List<string> opened = [];
                    foreach (int tab in (int[])[2, 4, 3, 1, 0])
                    {
                        lobby.Tab = tab;
                        RenderHost.Pump(2);
                        opened.Add(Lit(window));
                    }

                    List<string> pressed = [];
                    foreach (RadioButton tab in Tabs(window).Reverse())
                    {
                        tab.IsChecked = true;
                        RenderHost.Pump(2);
                        pressed.Add(Lit(window) + " " + lobby.Tab);
                    }

                    return (opened, pressed);
                }
                finally
                {
                    window.Close();
                    lobby.Dispose();
                }
            },
            TestContext.Current.CancellationToken);

        lit.Opened.Should().Equal("Account", "Word Cup", "Head-to-Head", "Friends", "Ranked Boards");
        lit.Pressed.Should().Equal("Account 2", "Word Cup 4", "Head-to-Head 3", "Friends 1", "Ranked Boards 0");
    }

    private static IEnumerable<RadioButton> Tabs(Window window) =>
        RenderHost.Find<ItemsControl>(window, list => list.Name == "SectionTabs").GetVisualDescendants().OfType<RadioButton>();

    private static string Lit(Window window) =>
        string.Join(" and ", Tabs(window).Where(tab => tab.IsChecked == true).Select(tab => ((SetupChoiceViewModel)tab.DataContext!).Label));
}
