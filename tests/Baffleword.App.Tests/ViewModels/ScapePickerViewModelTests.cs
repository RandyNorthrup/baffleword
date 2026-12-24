// <copyright file="ScapePickerViewModelTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Looks;
using Baffleword.App.Tests.Looks;
using Baffleword.App.ViewModels;
using Baffleword.Core.Setup;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The scape pickers on the Play hub: each shows the scape its family's rounds show now, and
/// opens a card per scape the family is offered today, with its thumbnail and name (no "(placeholder)"), the seasonal
/// ones and the Arcade worlds marked and the current one chosen. Picking a card stores and applies the choice and closes
/// the picker; the open cards follow the Arcade's progress; the thumbnails are freed when the picker closes.
/// </summary>
public sealed class ScapePickerViewModelTests : IDisposable
{
    private static readonly LookCatalog _catalog = new LookCatalogLoader().Load(LookCatalogLoader.ShippedFolder);

    private readonly InMemorySettingsRepository _settings = new();
    private readonly FakeLookAssetLoader _loader = new();
    private readonly FakeWorldProgress _worlds = new("verdant-meadow", "glacier-peaks");

    // Marigold Night's window: both seasonal scapes are offered, and Marigold Night is the Casual default.
    private readonly ManualTimeProvider _clock = new(new DateTimeOffset(2026, 10, 30, 12, 0, 0, TimeSpan.Zero));
    private readonly LookService _looks;

    public ScapePickerViewModelTests()
    {
        _looks = new LookService(_settings, _loader, new FakeLookTarget(), _worlds, _clock, NullLogger<LookService>.Instance, () => _catalog);
    }

    [Theory]
    [InlineData(ScapeFamily.Tournament, "Tournament")]
    [InlineData(ScapeFamily.Casual, "Casual and Custom")]
    [InlineData(ScapeFamily.Daily, "Daily and Practice")]
    public async Task EachPicker_NamesThePlayStylesItDresses(ScapeFamily family, string title)
    {
        await _looks.LoadAsync();

        using var picker = new ScapePickerViewModel(family, _looks, NullLogger.Instance);

        picker.Title.Should().Be(title);
        picker.Heading.Should().Be($"{title} Scape");
    }

    [Theory]
    [InlineData(ScapeFamily.Tournament, "Scape: Championship Hall")]
    [InlineData(ScapeFamily.Casual, "Scape: Marigold Night")]
    [InlineData(ScapeFamily.Daily, "Scape: Daily Sunrise Terrace")]
    public async Task ThePickersButton_ShowsTheScapeTheFamilysRoundsShowNow(ScapeFamily family, string button)
    {
        await _looks.LoadAsync();

        using var picker = new ScapePickerViewModel(family, _looks, NullLogger.Instance);

        picker.ButtonText.Should().Be(button);
        picker.HasScapes.Should().BeTrue();
        picker.IsOpen.Should().BeFalse();
        picker.Cards.Should().BeEmpty("the thumbnails load only when the picker opens");
    }

    [Fact]
    public async Task Opening_ShowsACardPerScapeTheFamilyIsOffered_WithItsThumbnailAndName_AndMarks()
    {
        await _looks.LoadAsync();
        using var picker = new ScapePickerViewModel(ScapeFamily.Casual, _looks, NullLogger.Instance);

        picker.OpenCommand.Execute(null);

        picker.IsOpen.Should().BeTrue();
        picker.Cards.Select(card => card.Id).Should().Equal(_looks.ScapesFor(ScapeFamily.Casual).Select(look => look.Id));
        picker.Cards.Select(card => card.Name).Should().Equal(
            "Beach at Sunset", "Galaxy Vista", "Lazy Morning Café", "Rainy Cabin", "The Library", "Carnival Lights", "Marigold Night", "Verdant Meadow", "Glacier Peaks");
        picker.Cards.Should().OnlyContain(card => !card.Name.Contains("placeholder", StringComparison.OrdinalIgnoreCase));
        picker.Cards.Should().OnlyContain(card => card.Thumbnail != null && ReferenceEquals(card.Thumbnail, _loader.Thumbnails[card.Id]), "each card shows its scape's thumbnail");
        picker.Cards.Select(card => card.Mark).Should().Equal(string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, "Seasonal", "Seasonal", "Arcade world", "Arcade world");
        picker.Cards.Where(card => card.IsChosen).Select(card => card.Id).Should().Equal(["seasonal-marigold-night"], "the scape showing now is marked chosen");
        picker.Cards.Single(card => card.Id == "seasonal-marigold-night").AutomationName.Should().Be("Marigold Night, Seasonal, chosen");
        picker.Cards.Single(card => card.Id == "glacier-peaks").AutomationName.Should().Be("Glacier Peaks, Arcade world");
    }

    [Fact]
    public async Task PickingACard_StoresAndAppliesTheChoice_AndClosesThePicker()
    {
        await _looks.LoadAsync();
        _looks.Show(LookContext.Round(PlayStyle.Casual));
        using var picker = new ScapePickerViewModel(ScapeFamily.Casual, _looks, NullLogger.Instance);
        picker.OpenCommand.Execute(null);
        ScapeCardViewModel cabin = picker.Cards.Single(card => card.Id == "casual-cabin");

        cabin.PickCommand.Execute(null);
        await picker.LastChoice;

        _settings.Values.Should().Contain(LookService.SettingKey(ScapeFamily.Casual), "casual-cabin");
        _looks.ScapeFor(ScapeFamily.Casual)!.Id.Should().Be("casual-cabin");
        _looks.Current!.Id.Should().Be("casual-cabin", "the choice applies at once to a Casual round showing");
        picker.ButtonText.Should().Be("Scape: Rainy Cabin");
        picker.IsOpen.Should().BeFalse("picking closes the picker");
        picker.Cards.Should().BeEmpty();
        _loader.Thumbnails.Values.Should().OnlyContain(image => image.IsDisposed, "the thumbnails are freed when the picker closes");
    }

    [Fact]
    public async Task PickingAWorldsScene_StoresIt_ForCasualAndCustom()
    {
        await _looks.LoadAsync();
        using var picker = new ScapePickerViewModel(ScapeFamily.Casual, _looks, NullLogger.Instance);
        picker.OpenCommand.Execute(null);

        picker.Cards.Single(card => card.Id == "glacier-peaks").PickCommand.Execute(null);
        await picker.LastChoice;

        _settings.Values.Should().Contain(LookService.SettingKey(ScapeFamily.Casual), "glacier-peaks");
        _looks.Show(LookContext.Round(PlayStyle.Custom));
        _looks.Current!.Id.Should().Be("glacier-peaks");
    }

    [Fact]
    public async Task Closing_FreesTheThumbnails_AndChoosesNothing()
    {
        await _looks.LoadAsync();
        using var picker = new ScapePickerViewModel(ScapeFamily.Tournament, _looks, NullLogger.Instance);
        picker.OpenCommand.Execute(null);
        picker.Cards.Should().HaveCount(4);

        picker.CloseCommand.Execute(null);

        picker.IsOpen.Should().BeFalse();
        picker.Cards.Should().BeEmpty();
        _loader.Thumbnails.Values.Should().HaveCount(4).And.OnlyContain(image => image.IsDisposed);
        _settings.Values.Should().BeEmpty();
    }

    [Fact]
    public async Task AnOpenPicker_FollowsTheArcadesProgress_AndTheButtonFollowsAStoredWorld()
    {
        _settings.Values[LookService.SettingKey(ScapeFamily.Casual)] = "storm-coast";
        await _looks.LoadAsync();
        using var picker = new ScapePickerViewModel(ScapeFamily.Casual, _looks, NullLogger.Instance);
        picker.OpenCommand.Execute(null);
        picker.ButtonText.Should().Be("Scape: Marigold Night", "the stored world isn't reached yet");

        _worlds.Reach("ember-caldera", "storm-coast");

        picker.Cards.Select(card => card.Id).Should().EndWith(["verdant-meadow", "glacier-peaks", "ember-caldera", "storm-coast"], "the reached worlds join in world order");
        picker.Cards.Single(card => card.IsChosen).Id.Should().Be("storm-coast", "the stored world choice is honored once its world is reached");
        picker.ButtonText.Should().Be("Scape: Storm Coast");
    }

    [Fact]
    public async Task AnUnreadableThumbnail_LeavesItsCardWithoutAPicture_AndTheCardStillWorks()
    {
        _loader.UnreadableThumbnails.Add("tournament-study");
        await _looks.LoadAsync();
        using var picker = new ScapePickerViewModel(ScapeFamily.Tournament, _looks, NullLogger.Instance);
        picker.OpenCommand.Execute(null);
        ScapeCardViewModel study = picker.Cards.Single(card => card.Id == "tournament-study");

        study.Thumbnail.Should().BeNull();
        study.PickCommand.Execute(null);
        await picker.LastChoice;

        _looks.ScapeFor(ScapeFamily.Tournament)!.Id.Should().Be("tournament-study");
    }

    [Fact]
    public async Task AChoiceThatCannotBeSaved_IsLogged_AndNeverThrows()
    {
        var looks = new Mock<ILookService>();
        LookDefinition cafe = _catalog.Looks.Single(look => look.Id == "casual-cafe");
        looks.Setup(l => l.ScapesFor(ScapeFamily.Casual)).Returns([cafe]);
        looks.Setup(l => l.ScapeFor(ScapeFamily.Casual)).Returns(cafe);
        looks.Setup(l => l.ChooseScapeAsync(ScapeFamily.Casual, "casual-cafe")).ThrowsAsync(new IOException("The settings table is locked."));
        using var picker = new ScapePickerViewModel(ScapeFamily.Casual, looks.Object, NullLogger.Instance);
        picker.OpenCommand.Execute(null);

        picker.Cards[0].PickCommand.Execute(null);
        Func<Task> wait = () => picker.LastChoice;

        await wait.Should().NotThrowAsync();
        looks.Verify(l => l.ChooseScapeAsync(ScapeFamily.Casual, "casual-cafe"), Times.Once);
        picker.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void WithoutTheLooks_ThePickerHasNoScapes_AndDoesNotOpen()
    {
        var looks = new Mock<ILookService>();
        looks.Setup(l => l.ScapesFor(It.IsAny<ScapeFamily>())).Returns([]);
        using var picker = new ScapePickerViewModel(ScapeFamily.Casual, looks.Object, NullLogger.Instance);

        picker.OpenCommand.Execute(null);

        picker.HasScapes.Should().BeFalse("the Scape button hides when the looks couldn't be read");
        picker.IsOpen.Should().BeFalse();
    }

    [Fact]
    public async Task ADisposedPicker_StopsFollowingTheProgress_AndFreesItsCards()
    {
        await _looks.LoadAsync();
        var picker = new ScapePickerViewModel(ScapeFamily.Casual, _looks, NullLogger.Instance);
        picker.OpenCommand.Execute(null);

        picker.Dispose();
        _worlds.Reach("ember-caldera");

        picker.Cards.Should().BeEmpty();
        _loader.Thumbnails.Values.Should().OnlyContain(image => image.IsDisposed);
    }

    [Fact]
    public void Constructor_ThrowsOnNullDependencies()
    {
        ((Action)(() => _ = new ScapePickerViewModel(ScapeFamily.Casual, null!, NullLogger.Instance))).Should().Throw<ArgumentNullException>().WithParameterName("looks");
        ((Action)(() => _ = new ScapePickerViewModel(ScapeFamily.Casual, _looks, null!))).Should().Throw<ArgumentNullException>().WithParameterName("logger");
    }

    /// <inheritdoc/>
    public void Dispose() => _looks.Dispose();
}
