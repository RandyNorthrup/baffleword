// <copyright file="LookServiceTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Looks;

using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using AwesomeAssertions;
using Baffleword.App.Looks;
using Baffleword.Core.Repositories;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The look service: the menus show the tabletop, a round shows the scape chosen for its play style (Custom with
/// Casual, Practice with Daily), a swap hands the screens the new dictionary and frees the old look's pictures, and
/// each style's scape choice is kept in the settings with sensible defaults. Each family is offered
/// its own scapes, the seasonal ones join Casual in their windows on the player's local date (Carnival Lights as the
/// default from 20 January to Ash Wednesday and pickable any day, Marigold Night only from 28 October to 2 November),
/// the player's own choice wins, every reached Arcade world joins the Casual scapes in world order, and a stored choice
/// the family can't pick today shows the default without an error and comes back when it can.
/// </summary>
public sealed class LookServiceTests : IDisposable
{
    private static readonly LookCatalog _catalog = new LookCatalogLoader().Load(LookCatalogLoader.ShippedFolder);

    // A day in no season, so the defaults are the year-round ones unless a test moves the clock.
    private static readonly DateTimeOffset _summer = new(2026, 7, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly string[] _tournament = ["tournament-arena", "tournament-hall", "tournament-reading-room", "tournament-study"];

    // By name: Beach at Sunset, Galaxy Vista, Lazy Morning Café, Rainy Cabin, The Library.
    private static readonly string[] _casual = ["casual-beach", "casual-galaxy", "casual-cafe", "casual-cabin", "casual-library"];

    private readonly InMemorySettingsRepository _settings = new();
    private readonly FakeLookAssetLoader _loader = new();
    private readonly FakeLookTarget _target = new();
    private readonly ManualTimeProvider _clock = new(_summer);
    private readonly FakeWorldProgress _worlds = new();
    private readonly LookService _sut;

    public LookServiceTests()
    {
        _sut = Create(_settings);
    }

    [Fact]
    public async Task Loading_ShowsTheMenuLook_WithEveryFrameSceneAndColourInBothThemes()
    {
        await _sut.LoadAsync();

        _sut.Current!.Id.Should().Be("tabletop");
        _target.Current.Should().BeSameAs(_sut.Active!.Resources);
        foreach (ThemeVariant theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            var variant = (ResourceDictionary)_sut.Active.Resources.ThemeDictionaries[theme];
            variant.Keys.Select(key => key.ToString()).Should().Contain(LookResourceKeys.All);
            variant.Keys.Select(key => key.ToString()).Should().Contain(LookColorTokens.Required.Select(LookColorTokens.ResourceKey));
            variant[LookResourceKeys.HeadingFill].Should().BeAssignableTo<IGradientBrush>();
        }

        _sut.Active.Resources[LookResourceKeys.Id].Should().Be("tabletop");
    }

    [Fact]
    public async Task TheMenuLook_GivesTheTitleAndEverySubScreenItsOwnRoom_AndThePlayHubTheTable()
    {
        await _sut.LoadAsync();
        LookRoom[] own = [LookRoom.Title, LookRoom.Custom, LookRoom.Statistics, LookRoom.Settings, LookRoom.Achievements, LookRoom.HighScores, LookRoom.HowToPlay, LookRoom.About];

        foreach ((ThemeVariant theme, string variant) in new[] { (ThemeVariant.Light, "light"), (ThemeVariant.Dark, "dark") })
        {
            var resources = (ResourceDictionary)_sut.Active!.Resources.ThemeDictionaries[theme];
            foreach (LookRoom room in own)
            {
                resources[LookResourceKeys.RoomScene(room)].Should().BeOfType<Baffleword.Fx.Scenes.SceneAsset>()
                    .Which.Name.Should().Be($"tabletop/{variant}/{room}", $"the {room} screen shows its own room");
            }

            foreach (LookRoom room in new[] { LookRoom.Play, LookRoom.Game, LookRoom.Results })
            {
                resources[LookResourceKeys.RoomScene(room)].Should().BeSameAs(resources[LookResourceKeys.Scene], $"the {room} screen shows the table itself");
            }

            resources[LookResourceKeys.Scene].Should().BeOfType<Baffleword.Fx.Scenes.SceneAsset>().Which.Name.Should().Be($"tabletop/{variant}");
        }
    }

    [Fact]
    public async Task TheMenuLook_DressesTheTitle_InEachTheme_AndAScapeDoesNot()
    {
        await _sut.LoadAsync();
        var light = (ResourceDictionary)_sut.Active!.Resources.ThemeDictionaries[ThemeVariant.Light];
        var dark = (ResourceDictionary)_sut.Active.Resources.ThemeDictionaries[ThemeVariant.Dark];

        light[LookResourceKeys.Title].Should().BeOfType<TitleArt>().Which.Variant.Should().Be(LookVariant.Light);
        dark[LookResourceKeys.Title].Should().BeOfType<TitleArt>().Which.Variant.Should().Be(LookVariant.Dark);
        _loader.Titles.Should().HaveCount(2).And.OnlyContain(title => title.LoadedCount == 0, "a title's pictures load only when it is shown");

        _sut.Show(LookContext.Round(PlayStyle.Casual));

        var round = (ResourceDictionary)_sut.Active!.Resources.ThemeDictionaries[ThemeVariant.Light];
        round.ContainsKey(LookResourceKeys.Title).Should().BeTrue("every look provides the key");
        round[LookResourceKeys.Title].Should().BeNull("a scape has no title");
        _loader.Titles.Should().OnlyContain(title => !title.IsDisposed, "the menu look's title art stays for the menus to come back to");
    }

    [Fact]
    public async Task ATitlesPictures_LoadOnce_StayWhileARoundShows_AndAreFreedWithTheLook()
    {
        await _sut.LoadAsync();
        TitleArt art = _loader.Titles[0];
        LookTitleItem logo = art.Definition.Logo;

        IImage first = art.Image(logo);
        IImage again = art.Image(logo);
        art.Image(art.Definition.Spots[0].Prop);

        again.Should().BeSameAs(first);
        art.LoadedCount.Should().Be(2);
        _sut.Show(LookContext.Round(PlayStyle.Tournament));
        art.IsDisposed.Should().BeFalse("the menu look stays loaded while a round shows");
        _sut.Dispose();
        art.IsDisposed.Should().BeTrue();
        ((FakeImage)first).IsDisposed.Should().BeTrue();
    }

    [Theory]
    [InlineData(PlayStyle.Tournament, "tournament-hall")]
    [InlineData(PlayStyle.Casual, "casual-cafe")]
    [InlineData(PlayStyle.Custom, "casual-cafe")]
    [InlineData(PlayStyle.Daily, "daily-terrace")]
    [InlineData(PlayStyle.Practice, "daily-terrace")]
    public async Task ARound_ShowsTheDefaultScapeOfItsPlayStyle(PlayStyle style, string expected)
    {
        await _sut.LoadAsync();

        _sut.Show(LookContext.Round(style));

        _sut.Current!.Id.Should().Be(expected);
        _sut.Context.Should().Be(LookContext.Round(style));
    }

    [Fact]
    public async Task TheMenus_ComeBackToTheTabletop()
    {
        await _sut.LoadAsync();
        _sut.Show(LookContext.Round(PlayStyle.Casual));

        _sut.Show(LookContext.Menus);

        _sut.Current!.Id.Should().Be("tabletop");
    }

    [Fact]
    public async Task AnArcadeWorld_ShowsItsOwnLook_WithItsTrophyStage_InBothThemes()
    {
        await _sut.LoadAsync();

        _sut.Show(LookContext.ArcadeWorld("verdant-meadow"));

        _sut.Current!.Id.Should().Be("verdant-meadow");
        foreach (ThemeVariant theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            var resources = (ResourceDictionary)_sut.Active!.Resources.ThemeDictionaries[theme];
            resources[LookResourceKeys.Scene].Should().BeOfType<Baffleword.Fx.Scenes.SceneAsset>().Which.Name.Should().Be("verdant-meadow/light", "a one-variant look shows its variant in both themes");
            resources[LookResourceKeys.RoomScene(LookRoom.Game)].Should().BeSameAs(resources[LookResourceKeys.Scene], "the round is played in the world's scene");
            resources[LookResourceKeys.RoomScene(LookRoom.Trophy)].Should().BeOfType<Baffleword.Fx.Scenes.SceneAsset>().Which.Name.Should().Be("verdant-meadow/light/Trophy");
        }
    }

    [Fact]
    public async Task AOneVariantLook_CanBeHostedByTheApp_AndServesBothThemes()
    {
        await _sut.LoadAsync();
        _sut.Show(LookContext.ArcadeWorld("ember-caldera"));
        var host = new Border();

        host.Resources.MergedDictionaries.Add(_sut.Active!.Resources);

        host.Resources.TryGetResource(LookResourceKeys.Scene, ThemeVariant.Light, out object? light).Should().BeTrue();
        host.Resources.TryGetResource(LookResourceKeys.Scene, ThemeVariant.Dark, out object? dark).Should().BeTrue();
        dark.Should().BeSameAs(light, "a look with one variant shows the same scene in both themes, loaded once");
        _sut.Active.Resources.ThemeDictionaries[ThemeVariant.Dark].Should().NotBeSameAs(_sut.Active.Resources.ThemeDictionaries[ThemeVariant.Light], "a dictionary has one owner");
    }

    [Fact]
    public async Task AnArcadeWorldWithoutALook_ShowsTheMenuLook()
    {
        await _sut.LoadAsync();

        _sut.Show(LookContext.ArcadeWorld("ember-caves"));

        _sut.Current!.Id.Should().Be("tabletop");
    }

    /// <summary>
    /// A swap hands the screens the new dictionary. The menu look's pictures stay loaded while a round shows, and a round look's are freed when another round look replaces it.
    /// </summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ASwap_HandsTheScreensTheNewDictionary_KeepsTheMenuLook_AndFreesARoundLooksPictures()
    {
        await _sut.LoadAsync();
        LookAssets menus = _sut.Active!;
        List<FakeImage> menuImages = [.. _loader.Images];
        int changes = 0;
        _sut.LookChanged += (_, _) => changes++;

        _sut.Show(LookContext.Round(PlayStyle.Tournament));
        LookAssets tournament = _sut.Active!;
        List<FakeImage> tournamentImages = [.. _loader.Images.Skip(menuImages.Count)];
        int tournamentScenes = _loader.Scenes.Count;

        _target.Current.Should().BeSameAs(tournament.Resources).And.NotBeSameAs(menus.Resources);
        menus.IsDisposed.Should().BeFalse("the menu look stays loaded while a round shows");
        menuImages.Should().NotBeEmpty().And.OnlyContain(image => !image.IsDisposed);

        _sut.Show(LookContext.Round(PlayStyle.Casual));

        tournament.IsDisposed.Should().BeTrue("a round look another replaces is freed");
        tournamentImages.Should().NotBeEmpty().And.OnlyContain(image => image.IsDisposed, "every frame picture of the old round look is freed");
        _loader.Scenes.Skip(tournamentScenes).Should().OnlyContain(scene => !scene.IsDisposed, "the showing look keeps its scenes");
        menus.IsDisposed.Should().BeFalse();
        changes.Should().Be(2);
    }

    /// <summary>
    /// After a round, the menu look comes back as it was, its pictures reused, not loaded again.
    /// </summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task AfterARound_TheMenuLookIsReused_NotLoadedAgain()
    {
        await _sut.LoadAsync();
        LookAssets menus = _sut.Active!;
        _sut.Show(LookContext.Round(PlayStyle.Casual));
        int loadedBeforeReturning = _loader.Images.Count;
        LookAssets round = _sut.Active!;

        _sut.Show(LookContext.Menus);

        _sut.Active.Should().BeSameAs(menus, "the menu look's own assets come back");
        _target.Current.Should().BeSameAs(menus.Resources);
        _loader.Images.Should().HaveCount(loadedBeforeReturning, "nothing is loaded again");
        round.IsDisposed.Should().BeTrue("the round's look is freed when the menus come back");
    }

    /// <summary>
    /// Pressing a Play card pre-loads the round's look, so the round shows it without loading it again;
    /// a pre-load that another replaces, or that is never shown, is freed.
    /// </summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task PressingAPlayCard_PreloadsTheRoundsLook_SoTheRoundShowsItWithoutLoadingAgain()
    {
        await _sut.LoadAsync();
        int menuImages = _loader.Images.Count;

        _sut.Preload(LookContext.Round(PlayStyle.Tournament));
        int preloadedImages = _loader.Images.Count;
        _sut.Show(LookContext.Round(PlayStyle.Tournament));

        preloadedImages.Should().BeGreaterThan(menuImages, "the pre-load loads the round's pictures");
        _loader.Images.Should().HaveCount(preloadedImages, "the round shows the pre-loaded look");
        _sut.Current!.Id.Should().Be(_sut.ScapeFor(ScapeFamily.Tournament)!.Id);

        _sut.Show(LookContext.Menus);
        _sut.Preload(LookContext.Round(PlayStyle.Casual));
        List<FakeImage> casual = [.. _loader.Images.Skip(preloadedImages)];
        _sut.Preload(LookContext.Round(PlayStyle.Tournament));

        casual.Should().NotBeEmpty().And.OnlyContain(image => image.IsDisposed, "a pre-load another replaces is freed");
    }

    [Fact]
    public async Task ShowingTheLookAlreadyShowing_ChangesNothing()
    {
        await _sut.LoadAsync();
        LookAssets menus = _sut.Active!;
        int swaps = _target.Swaps;
        int loaded = _loader.Images.Count;
        int changes = 0;
        _sut.LookChanged += (_, _) => changes++;

        _sut.Show(LookContext.Menus);

        _sut.Active.Should().BeSameAs(menus);
        _target.Swaps.Should().Be(swaps);
        _loader.Images.Should().HaveCount(loaded, "nothing is loaded again");
        changes.Should().Be(0);
    }

    [Fact]
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Major Code Smell",
        "S1215:\"GC.Collect\" should not be called",
        Justification = "A leak test must force a collection to prove that nothing still holds the swapped-out looks.")]
    public async Task SwappingLooksAgainAndAgain_LeavesOnlyTheShowingLookAlive()
    {
        await _sut.LoadAsync();
        List<WeakReference> swappedOut = [];
        for (int i = 0; i < 6; i++)
        {
            swappedOut.Add(SwapAndForget(i % 2 == 0 ? LookContext.Round(PlayStyle.Casual) : LookContext.Menus));
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        // The round looks swapped out go; the menu look's dictionary stays for the menus to come back to.
        swappedOut.Where((_, index) => index % 2 == 1).Should().OnlyContain(reference => !reference.IsAlive, "no swapped-out round look's dictionary is kept");
        _loader.Images.Count(image => !image.IsDisposed).Should().Be(_sut.Active!.Frames.Count, "with the menus showing, only the menu look's pictures are alive");
    }

    [Fact]
    public async Task WithNothingStored_EveryFamilyHasItsDefaultScape()
    {
        await _sut.LoadAsync();

        _sut.ScapeFor(ScapeFamily.Tournament)!.Id.Should().Be("tournament-hall");
        _sut.ScapeFor(ScapeFamily.Casual)!.Id.Should().Be("casual-cafe");
        _sut.ScapeFor(ScapeFamily.Daily)!.Id.Should().Be("daily-terrace");
        _sut.ScapesFor(ScapeFamily.Daily).Select(look => look.Id).Should().Equal("daily-terrace");
    }

    [Fact]
    public async Task AChosenScape_IsStoredPerFamily_AndRestoredNextTime()
    {
        await _sut.LoadAsync();

        await _sut.ChooseScapeAsync(ScapeFamily.Casual, "casual-cabin");

        _settings.Values.Should().Contain(LookService.SettingKey(ScapeFamily.Casual), "casual-cabin");
        _settings.Values.Should().NotContainKey(LookService.SettingKey(ScapeFamily.Tournament));
        using LookService restarted = Create(_settings, new FakeLookTarget());
        await restarted.LoadAsync();
        restarted.ScapeFor(ScapeFamily.Casual)!.Id.Should().Be("casual-cabin");
        restarted.ScapeFor(ScapeFamily.Tournament)!.Id.Should().Be("tournament-hall", "other families keep their defaults");
        restarted.Show(LookContext.Round(PlayStyle.Custom));
        restarted.Current!.Id.Should().Be("casual-cabin", "Custom rounds share the Casual scape");
    }

    [Theory]
    [InlineData("casual-cafe")]
    [InlineData("tabletop")]
    [InlineData("no-such-look")]
    public async Task AStoredChoiceTheFamilyCannotPick_IsIgnored(string stored)
    {
        _settings.Values[LookService.SettingKey(ScapeFamily.Tournament)] = stored;

        await _sut.LoadAsync();

        _sut.ScapeFor(ScapeFamily.Tournament)!.Id.Should().Be("tournament-hall");
    }

    [Fact]
    public async Task ChoosingTheScapeOfTheRoundShowing_ReskinsItAtOnce()
    {
        await _sut.LoadAsync();
        _sut.Show(LookContext.Round(PlayStyle.Tournament));
        LookAssets hall = _sut.Active!;

        await _sut.ChooseScapeAsync(ScapeFamily.Tournament, "tournament-arena");

        _sut.Current!.Id.Should().Be("tournament-arena");
        hall.IsDisposed.Should().BeTrue();
    }

    [Fact]
    public async Task ChoosingAnotherFamilysScape_LeavesTheShowingLookAlone()
    {
        await _sut.LoadAsync();
        _sut.Show(LookContext.Round(PlayStyle.Tournament));
        LookAssets hall = _sut.Active!;

        await _sut.ChooseScapeAsync(ScapeFamily.Casual, "casual-beach");

        _sut.Active.Should().BeSameAs(hall);
        _sut.ScapeFor(ScapeFamily.Casual)!.Id.Should().Be("casual-beach");
    }

    [Theory]
    [InlineData(ScapeFamily.Tournament, "casual-cafe")]
    [InlineData(ScapeFamily.Casual, "tabletop")]
    [InlineData(ScapeFamily.Casual, "glacier-peaks")]
    [InlineData(ScapeFamily.Casual, "undersea-atlantis")]
    [InlineData(ScapeFamily.Tournament, "verdant-meadow")]
    [InlineData(ScapeFamily.Casual, "seasonal-marigold-night")]
    [InlineData(ScapeFamily.Daily, "no-such-look")]
    public async Task ChoosingAScapeTheFamilyCannotPick_IsRefused_AndNothingIsStored(ScapeFamily family, string lookId)
    {
        await _sut.LoadAsync();

        Func<Task> act = () => _sut.ChooseScapeAsync(family, lookId);

        await act.Should().ThrowAsync<ArgumentException>();
        _settings.Values.Should().BeEmpty();
    }

    [Fact]
    public async Task ABrokenCatalog_LeavesThePlainPalette_AndNeverStopsStartUp()
    {
        using var broken = new LookService(_settings, _loader, _target, _worlds, _clock, NullLogger<LookService>.Instance, () => throw new LookCatalogException(["Look 'tabletop' is missing the frame 'card'."]));

        await broken.LoadAsync();
        broken.Show(LookContext.Round(PlayStyle.Casual));

        broken.Catalog.Should().BeNull();
        broken.Current.Should().BeNull();
        broken.ScapesFor(ScapeFamily.Casual).Should().BeEmpty();
        broken.ScapeFor(ScapeFamily.Casual).Should().BeNull();
        _target.Swaps.Should().Be(0, "the screens keep the plain palette");
    }

    [Fact]
    public async Task ALookWhosePicturesFailToLoad_KeepsTheCurrentLook_AndFreesWhatItLoaded()
    {
        await _sut.LoadAsync();
        LookAssets menus = _sut.Active!;
        int before = _loader.Images.Count;
        _loader.Unreadable.Add("casual-cafe");

        _sut.Show(LookContext.Round(PlayStyle.Casual));

        _sut.Active.Should().BeSameAs(menus);
        menus.IsDisposed.Should().BeFalse();
        _target.Current.Should().BeSameAs(menus.Resources);
        _loader.Images.Skip(before).Should().OnlyContain(image => image.IsDisposed, "a half-loaded look leaks nothing");
    }

    [Fact]
    public async Task AStoredChoiceThatCannotBeRead_FallsBackToTheDefault()
    {
        var settings = new Mock<ISettingsRepository>();
        settings.Setup(s => s.GetAsync(It.IsAny<string>())).ThrowsAsync(new IOException("The settings table is locked."));
        using LookService sut = Create(settings.Object, new FakeLookTarget());

        await sut.LoadAsync();

        sut.Current!.Id.Should().Be("tabletop");
        sut.ScapeFor(ScapeFamily.Casual)!.Id.Should().Be("casual-cafe");
    }

    [Fact]
    public async Task Disposing_FreesTheShowingLook()
    {
        await _sut.LoadAsync();
        LookAssets menus = _sut.Active!;

        _sut.Dispose();

        menus.IsDisposed.Should().BeTrue();
        _loader.Images.Should().OnlyContain(image => image.IsDisposed);
    }

    [Fact]
    public async Task EachFamily_IsOfferedItsOwnScapes_AndNoSeasonalScapeReachesTournamentOrTheDaily()
    {
        _clock.SetUtcNow(new DateTimeOffset(2026, 10, 30, 12, 0, 0, TimeSpan.Zero));
        await _sut.LoadAsync();

        Offered(ScapeFamily.Tournament).Should().Equal(_tournament, "Tournament picks A1 to A4, by name");
        Offered(ScapeFamily.Daily).Should().Equal(["daily-terrace"], "the Daily and Practice keep the terrace alone");
        Offered(ScapeFamily.Casual).Should().Equal([.. _casual, "seasonal-carnival-lights", "seasonal-marigold-night", "verdant-meadow"], "Casual picks B1 to B5, then the seasonal scapes, then the worlds reached");
        _sut.ScapeFor(ScapeFamily.Tournament)!.Id.Should().Be("tournament-hall", "no seasonal scape is ever Tournament's default");
        _sut.ScapeFor(ScapeFamily.Daily)!.Id.Should().Be("daily-terrace", "no seasonal scape is ever the Daily's default");
    }

    [Fact]
    public async Task ASeasonalScapeListingEveryFamily_IsStillOfferedToCasualAlone()
    {
        using var folders = new LookFolders();
        folders.Edit("seasonal-carnival-lights", look => look["styles"] = new System.Text.Json.Nodes.JsonArray("Tournament", "Casual", "Daily"));
        using LookService sut = Create(_settings, new FakeLookTarget(), On(2026, 2, 1), new FakeWorldProgress(), folders.Load());

        await sut.LoadAsync();

        sut.ScapesFor(ScapeFamily.Tournament).Select(look => look.Id).Should().Equal(["tournament-hall"], "Tournament stays focused");
        sut.ScapesFor(ScapeFamily.Daily).Select(look => look.Id).Should().Equal(["daily-terrace"], "the Daily keeps its own scene");
        sut.ScapeFor(ScapeFamily.Tournament)!.Id.Should().Be("tournament-hall");
        sut.ScapeFor(ScapeFamily.Daily)!.Id.Should().Be("daily-terrace");
        sut.ScapeFor(ScapeFamily.Casual)!.Id.Should().Be("seasonal-carnival-lights", "Casual takes it in its window");
        await FluentActions.Awaiting(() => sut.ChooseScapeAsync(ScapeFamily.Tournament, "seasonal-carnival-lights")).Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task StoredChoices_AreRestored_AndMUi1sIds_StillResolve()
    {
        _settings.Values[LookService.SettingKey(ScapeFamily.Tournament)] = "tournament-hall";
        _settings.Values[LookService.SettingKey(ScapeFamily.Casual)] = "casual-cafe";
        _settings.Values[LookService.SettingKey(ScapeFamily.Daily)] = "daily-terrace";
        _clock.SetUtcNow(new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero));

        await _sut.LoadAsync();

        _sut.ScapeFor(ScapeFamily.Tournament)!.Id.Should().Be("tournament-hall", "the first Hall id still resolves");
        _sut.ScapeFor(ScapeFamily.Casual)!.Id.Should().Be("casual-cafe", "the first café id still resolves, and the player's choice wins over Carnival Lights in season");
        _sut.ScapeFor(ScapeFamily.Daily)!.Id.Should().Be("daily-terrace");
    }

    [Theory]
    [InlineData("tournament-hall")]
    [InlineData("casual-cafe")]
    public async Task TheHallOrTheCafeStoredForTheDaily_ShowsTheTerrace_WithoutAnError(string stored)
    {
        _settings.Values[LookService.SettingKey(ScapeFamily.Daily)] = stored;

        await _sut.LoadAsync();
        _sut.Show(LookContext.Round(PlayStyle.Daily));

        _sut.ScapeFor(ScapeFamily.Daily)!.Id.Should().Be("daily-terrace");
        _sut.Current!.Id.Should().Be("daily-terrace");
        _settings.Values[LookService.SettingKey(ScapeFamily.Daily)].Should().Be(stored, "nothing is rewritten");
    }

    [Theory]
    [InlineData(2026, 1, 19, "casual-cafe")]
    [InlineData(2026, 1, 20, "seasonal-carnival-lights")]
    [InlineData(2026, 2, 18, "seasonal-carnival-lights")]
    [InlineData(2026, 2, 19, "casual-cafe")]
    [InlineData(2027, 2, 10, "seasonal-carnival-lights")]
    [InlineData(2027, 2, 11, "casual-cafe")]
    public async Task CarnivalLights_IsTheCasualDefault_From20January_ToAshWednesday(int year, int month, int day, string expected)
    {
        _clock.SetUtcNow(new DateTimeOffset(year, month, day, 12, 0, 0, TimeSpan.Zero));
        await _sut.LoadAsync();

        _sut.Show(LookContext.Round(PlayStyle.Custom));

        _sut.ScapeFor(ScapeFamily.Casual)!.Id.Should().Be(expected);
        _sut.Current!.Id.Should().Be(expected, "Custom rounds share the Casual scape");
        Offered(ScapeFamily.Casual).Should().Contain("seasonal-carnival-lights", "Carnival Lights can be picked on any date");
    }

    [Fact]
    public async Task CarnivalLights_CanBePicked_OutsideItsWindow()
    {
        await _sut.LoadAsync();

        await _sut.ChooseScapeAsync(ScapeFamily.Casual, "seasonal-carnival-lights");

        _sut.ScapeFor(ScapeFamily.Casual)!.Id.Should().Be("seasonal-carnival-lights");
        _settings.Values.Should().Contain(LookService.SettingKey(ScapeFamily.Casual), "seasonal-carnival-lights");
    }

    [Theory]
    [InlineData(10, 27, false)]
    [InlineData(10, 28, true)]
    [InlineData(10, 31, true)]
    [InlineData(11, 2, true)]
    [InlineData(11, 3, false)]
    [InlineData(10, 1, false)]
    public async Task MarigoldNight_IsOffered_AsTheDefaultAndInThePicker_Only28OctoberTo2November(int month, int day, bool inWindow)
    {
        _clock.SetUtcNow(new DateTimeOffset(2026, month, day, 12, 0, 0, TimeSpan.Zero));
        await _sut.LoadAsync();

        Offered(ScapeFamily.Casual).Contains("seasonal-marigold-night").Should().Be(inWindow);
        _sut.ScapeFor(ScapeFamily.Casual)!.Id.Should().Be(inWindow ? "seasonal-marigold-night" : "casual-cafe");
        if (!inWindow)
        {
            await FluentActions.Awaiting(() => _sut.ChooseScapeAsync(ScapeFamily.Casual, "seasonal-marigold-night")).Should().ThrowAsync<ArgumentException>("outside its window it isn't listed");
        }
    }

    [Fact]
    public async Task AStoredMarigoldNight_ShowsTheDefaultOutsideItsWindow_AndReturnsInItsNextWindow()
    {
        _clock.SetUtcNow(new DateTimeOffset(2026, 10, 30, 12, 0, 0, TimeSpan.Zero));
        await _sut.LoadAsync();
        await _sut.ChooseScapeAsync(ScapeFamily.Casual, "seasonal-marigold-night");

        using LookService november = Create(_settings, new FakeLookTarget(), On(2026, 11, 3), _worlds, _catalog);
        await november.LoadAsync();
        november.Show(LookContext.Round(PlayStyle.Casual));
        using LookService nextOctober = Create(_settings, new FakeLookTarget(), On(2027, 10, 28), _worlds, _catalog);
        await nextOctober.LoadAsync();

        november.ScapeFor(ScapeFamily.Casual)!.Id.Should().Be("casual-cafe", "outside its window a stored Marigold Night shows the default");
        november.Current!.Id.Should().Be("casual-cafe");
        _settings.Values[LookService.SettingKey(ScapeFamily.Casual)].Should().Be("seasonal-marigold-night", "nothing is rewritten");
        nextOctober.ScapeFor(ScapeFamily.Casual)!.Id.Should().Be("seasonal-marigold-night", "the stored choice shows again in its next window");
    }

    [Fact]
    public async Task ThePlayersOwnCasualChoice_WinsOverTheInSeasonDefault()
    {
        _clock.SetUtcNow(new DateTimeOffset(2026, 10, 30, 12, 0, 0, TimeSpan.Zero));
        await _sut.LoadAsync();

        await _sut.ChooseScapeAsync(ScapeFamily.Casual, "casual-cabin");
        _clock.SetUtcNow(new DateTimeOffset(2027, 2, 1, 12, 0, 0, TimeSpan.Zero));

        _sut.ScapeFor(ScapeFamily.Casual)!.Id.Should().Be("casual-cabin", "the player's choice wins over Marigold Night and Carnival Lights in their windows");
    }

    [Fact]
    public async Task TheSeasons_FollowThePlayersLocalDate()
    {
        // 03:00 on 19 February in UTC is still Ash Wednesday evening, 18 February, five hours west.
        var west = TimeZoneInfo.CreateCustomTimeZone("UTC-5", TimeSpan.FromHours(-5), "UTC-5", "UTC-5");
        using LookService sut = Create(_settings, new FakeLookTarget(), new ManualTimeProvider(new DateTimeOffset(2026, 2, 19, 3, 0, 0, TimeSpan.Zero), west), _worlds, _catalog);

        await sut.LoadAsync();

        sut.ScapeFor(ScapeFamily.Casual)!.Id.Should().Be("seasonal-carnival-lights");
    }

    [Fact]
    public async Task ARoundsScape_IsSettledWhenItsRoundsStart_SoASeasonEndingMidRound_DoesNotReskinIt()
    {
        var west = TimeZoneInfo.CreateCustomTimeZone("UTC-5", TimeSpan.FromHours(-5), "UTC-5", "UTC-5");
        var clock = new ManualTimeProvider(new DateTimeOffset(2026, 2, 19, 4, 58, 0, TimeSpan.Zero), west);
        using LookService sut = Create(_settings, new FakeLookTarget(), clock, _worlds, _catalog);
        await sut.LoadAsync();

        sut.Show(LookContext.Round(PlayStyle.Casual));
        clock.Advance(TimeSpan.FromMinutes(5));
        sut.Show(LookContext.Round(PlayStyle.Casual));

        sut.Current!.Id.Should().Be("seasonal-carnival-lights", "the round and its results keep the scape it started in, past midnight");
        sut.ScapeFor(ScapeFamily.Casual)!.Id.Should().Be("casual-cafe", "the window has closed");
        sut.Show(LookContext.Menus);
        sut.Show(LookContext.Round(PlayStyle.Casual));
        sut.Current!.Id.Should().Be("casual-cafe", "the next rounds started from the menus take today's scape");
    }

    [Fact]
    public async Task TheCasualScapes_OfferEveryReachedWorld_InWorldOrder_AndFollowTheProgress()
    {
        await _sut.LoadAsync();
        int changes = 0;
        _sut.ScapesChanged += (_, _) => changes++;

        Offered(ScapeFamily.Casual).Should().EndWith(["seasonal-carnival-lights", "verdant-meadow"], "a new player has reached the first world");
        _worlds.Reach("storm-coast", "glacier-peaks");

        changes.Should().Be(1, "the pickers follow the progress");
        Offered(ScapeFamily.Casual).Should().EndWith(["verdant-meadow", "glacier-peaks", "storm-coast"], "the worlds come in world order");
        Offered(ScapeFamily.Casual).Should().NotContain(["ember-caldera", "shifting-sands"], "an unreached world isn't offered");
        Offered(ScapeFamily.Tournament).Should().Equal(_tournament, "worlds join Casual only");
        Offered(ScapeFamily.Daily).Should().Equal(["daily-terrace"], "worlds join Casual only");
    }

    [Fact]
    public async Task AtlantisAndTheAmusementPark_AreOfferedAfterTheyAreReached()
    {
        _worlds.ReachAll();
        await _sut.LoadAsync();

        List<string> worlds = [.. _sut.ScapesFor(ScapeFamily.Casual).Where(look => look.Kind == LookKind.World).Select(look => look.Id)];

        worlds.Should().Equal(Baffleword.Core.Arcade.ArcadeCatalog.Default.Worlds.Select(world => world.LookId), "every world the Arcade has, in its order");
        worlds.Should().Contain(["undersea-atlantis", "amusement-park"]);
        await _sut.ChooseScapeAsync(ScapeFamily.Casual, "undersea-atlantis");
        _sut.ScapeFor(ScapeFamily.Casual)!.Id.Should().Be("undersea-atlantis");
    }

    [Fact]
    public async Task AStoredWorldChoice_SurvivesStartUp_AndIsHonouredOnceItsWorldIsReached()
    {
        _settings.Values[LookService.SettingKey(ScapeFamily.Casual)] = "glacier-peaks";

        // Start-up reads the looks before the Arcade's progress, so the world isn't reached yet.
        await _sut.LoadAsync();
        _sut.ScapeFor(ScapeFamily.Casual)!.Id.Should().Be("casual-cafe", "the default shows until the world is reached");
        _worlds.Reach("glacier-peaks");
        _sut.Show(LookContext.Round(PlayStyle.Casual));

        _sut.ScapeFor(ScapeFamily.Casual)!.Id.Should().Be("glacier-peaks", "the stored world choice survived start-up");
        _sut.Current!.Id.Should().Be("glacier-peaks");
        _settings.Values[LookService.SettingKey(ScapeFamily.Casual)].Should().Be("glacier-peaks");
    }

    [Fact]
    public async Task AStoredLookTheArcadeHasNoWorldFor_IsIgnored()
    {
        _settings.Values[LookService.SettingKey(ScapeFamily.Casual)] = "unknown-world";
        _worlds.ReachAll();

        await _sut.LoadAsync();

        _sut.ScapeFor(ScapeFamily.Casual)!.Id.Should().Be("casual-cafe");
    }

    [Fact]
    public async Task AScapesThumbnail_IsLoadedForThePicker_AndAnUnreadableOne_IsLoggedNotThrown()
    {
        await _sut.LoadAsync();
        _catalog.TryGet("casual-cabin", out LookDefinition? cabin).Should().BeTrue();
        _catalog.TryGet("casual-beach", out LookDefinition? beach).Should().BeTrue();
        _loader.UnreadableThumbnails.Add("casual-beach");

        _sut.LoadThumbnail(cabin!).Should().BeSameAs(_loader.Thumbnails["casual-cabin"]);
        _sut.LoadThumbnail(beach!).Should().BeNull();
    }

    /// <inheritdoc/>
    public void Dispose() => _sut.Dispose();

    private static LookService Create(ISettingsRepository settings, FakeLookTarget target, TimeProvider clock, FakeWorldProgress worlds, LookCatalog catalog) =>
        new(settings, new FakeLookAssetLoader(), target, worlds, clock, NullLogger<LookService>.Instance, () => catalog);

    private static ManualTimeProvider On(int year, int month, int day) => new(new DateTimeOffset(year, month, day, 12, 0, 0, TimeSpan.Zero));

    private LookService Create(ISettingsRepository settings, FakeLookTarget? target = null) =>
        new(settings, _loader, target ?? _target, _worlds, _clock, NullLogger<LookService>.Instance, () => _catalog);

    private List<string> Offered(ScapeFamily family) => [.. _sut.ScapesFor(family).Select(look => look.Id)];

    // Kept out of line so the JIT holds no hidden reference to the swapped-out dictionary.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private WeakReference SwapAndForget(LookContext next)
    {
        var showing = new WeakReference(_sut.Active!.Resources);
        _sut.Show(next);
        return showing;
    }
}
