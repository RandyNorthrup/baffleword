// <copyright file="OnlineLobbyViewModelTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.Services.Online;
using Baffleword.App.ViewModels;
using Moq;
using Xunit;

/// <summary>
/// The online lobby's sections and board choices: exactly one section is chosen, whether the player or a finished
/// competition opened it, and a named board keeps the width the service is asked for.
/// </summary>
public sealed class OnlineLobbyViewModelTests : IDisposable
{
    private readonly OnlineService _online;
    private readonly OnlineLobbyViewModel _lobby;

    public OnlineLobbyViewModelTests()
    {
        // Signed out, so nothing here opens a connection.
        var endpoint = new Uri("http://127.0.0.1:9/v1/");
        string folder = Path.Combine(Path.GetTempPath(), "baffleword-online-tests", Guid.NewGuid().ToString("N"));
        _online = new OnlineService(endpoint, new OnlineVault(endpoint, folder), TimeProvider.System);
        _lobby = new OnlineLobbyViewModel(_online, Mock.Of<IGameSession>(), Mock.Of<INavigationService>(), Mock.Of<IClipboardService>());
    }

    private IEnumerable<string> Chosen => _lobby.Sections.Where(section => section.IsSelected).Select(section => section.Label);

    public void Dispose()
    {
        _lobby.Dispose();
        _online.Dispose();
    }

    [Fact]
    public void TheLobby_OpensOnRankedBoards()
    {
        Chosen.Should().Equal("Ranked Boards");
        _lobby.IsBoards.Should().BeTrue();
    }

    [Theory]
    [InlineData("Friends", 1)]
    [InlineData("Account", 2)]
    [InlineData("Head-to-Head", 3)]
    [InlineData("Word Cup", 4)]
    public void PickingASection_OpensIt_AndLeavesTheOthers(string label, int tab)
    {
        _lobby.Sections.Single(section => section.Label == label).IsSelected = true;

        _lobby.Tab.Should().Be(tab);
        Chosen.Should().Equal(label);
    }

    [Fact]
    public void AFinishedMatch_ReturnsToHeadToHead_WithItsSectionChosen()
    {
        _lobby.ReturnToCompetition("Claim", size: 5);

        Chosen.Should().Equal("Head-to-Head");
        _lobby.Format.Should().Be(1);
        _lobby.Size.Should().Be(5);
        OnlineLobbyViewModel.Sizes[_lobby.SizeIndex].Should().Contain("5 × 5");
    }

    [Fact]
    public void PickingABoardByName_SetsItsWidth()
    {
        for (int index = 0; index < OnlineLobbyViewModel.Sizes.Count; index++)
        {
            _lobby.SizeIndex = index;
            OnlineLobbyViewModel.Sizes[index].Should().EndWith($"{_lobby.Size} × {_lobby.Size}");
        }

        // A picker clears its selection while its list changes; the board stays.
        _lobby.SizeIndex = -1;
        _lobby.Size.Should().Be(6);
    }
}
