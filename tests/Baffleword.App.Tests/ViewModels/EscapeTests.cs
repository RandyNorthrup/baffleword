// <copyright file="EscapeTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Navigation;
using Baffleword.App.ViewModels;
using Moq;
using Xunit;

/// <summary>
/// Escape that nothing on screen handled goes to the screen showing, which answers it as Back on the
/// sub-screens. (The rounds, About, the window's routing and the Play hub's picker are covered with their screens.)
/// </summary>
public sealed class EscapeTests
{
    private readonly Mock<INavigationService> _navigation = new();

    [Fact]
    public void Run_ExecutesACommandThatCanRun_AndReportsIt()
    {
        int runs = 0;
        var enabled = new RelayCommand(() => runs++);
        var disabled = new RelayCommand(() => runs += 10, () => false);

        IEscapeHandler.Run(enabled).Should().BeTrue();
        IEscapeHandler.Run(disabled).Should().BeFalse("a command that can't run leaves Escape unhandled");

        runs.Should().Be(1);
    }

    [Fact]
    public void HowToPlay_AnswersEscape_AsBack()
    {
        var sut = new HowToPlayViewModel(_navigation.Object);

        sut.HandleEscape().Should().BeTrue();

        _navigation.Verify(n => n.NavigateTo<MainMenuViewModel>(), Times.Once);
    }
}
