// <copyright file="FirstReleaseScreens.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using Avalonia.Controls;
using Baffleword.App.Services;
using Baffleword.App.Services.Online;
using Baffleword.App.ViewModels;
using Baffleword.App.Views;
using Baffleword.Core.Arcade;
using Moq;

/// <summary>The player collection and a journal containing ready, claimed and in-progress quests.</summary>
internal static class FirstReleaseScreens
{
    private static readonly Uri _local = new UriBuilder(Uri.UriSchemeHttp, "127.0.0.1", 8787, "v1/").Uri;
    private static readonly OnlineService _publicLobby = new(_local, new OnlineVault(_local, Path.GetTempPath()), TimeProvider.System);

    /// <summary>Shows the opt-in screen without opening a network connection.</summary>
    /// <returns>The public lobby.</returns>
    public static Control Online() => new OnlineLobbyView
    {
        DataContext = new OnlineLobbyViewModel(_publicLobby, new Mock<IGameSession>().Object, Screens.Navigation(), new Mock<IClipboardService>().Object),
    };

    /// <summary>Shows a real unlockable in its wardrobe.</summary>
    /// <param name="trails">Open the trail selector.</param>
    /// <returns>The collection page.</returns>
    public static Control Styles(bool trails)
    {
        var styles = new BoardStylesViewModel(HeadlessTestApp.Looks, Screens.Navigation());
        if (trails)
        {
            styles.TrailsCommand.Execute(null);
        }

        styles.Selected = styles.Choices.Single(choice => choice.Style.Id == (trails ? "prism" : "mastery-glacier"));
        return new BoardStylesView { DataContext = styles };
    }

    /// <summary>Shows representative saved experience and quests.</summary>
    /// <returns>The journal.</returns>
    public static Control Journal()
    {
        DateOnly day = new(2026, 11, 26);
        var clock = new FixedTimeProvider(new DateTimeOffset(day, new TimeOnly(15, 0), TimeSpan.Zero));
        var store = new Mock<IPlayerJournalStore>();
        IReadOnlyList<DailyQuest> quests = DailyQuest.For(day);
        var journal = new PlayerJournal(430, [new QuestStanding(quests[0], quests[0].Target, true), new QuestStanding(quests[1], 1, false), new QuestStanding(quests[2], quests[2].Target, false)]);
        store.Setup(s => s.ReadAsync(It.IsAny<DateOnly>())).ReturnsAsync(journal);
        return new PlayerJournalView { DataContext = new PlayerJournalViewModel(store.Object, new ArcadeStage().Economy, clock, Screens.Navigation()) };
    }

    /// <summary>Shows a populated local bank.</summary>
    /// <returns>The loadout editor.</returns>
    public static Control Loadout()
    {
        var stage = new ArcadeStage(bank: ArcadeCatalog.Default.Economy.Consumables.Select(item => KeyValuePair.Create(item.Id, 2)), catalog: ArcadeCatalog.Default);
        return new LoadoutView { DataContext = new LoadoutViewModel(stage.Economy, Screens.Navigation()) };
    }
}
