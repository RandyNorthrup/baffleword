// <copyright file="AboutViewModelTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using System.Reflection;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Baffleword.App.Credits;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.ViewModels;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The About screen lists every credit with its exact attribution, groups credits by
/// category, marks AI-generated assets, shows the version, and survives bad credits files.
/// It names no technology (no Libraries group), and the full license notices of everything
/// that ships are one button away, read from the shipped notices file: every package in the lock file, the .NET runtime
/// by the major version the game is built for. The legal line has the 2025-2026 copyright.
/// </summary>
public sealed class AboutViewModelTests
{
    private const string ArtJson = """
        [
          {
            "category": "Art",
            "title": "Achievement badges",
            "author": "Randy Northrup",
            "source": "OpenAI ChatGPT image generation",
            "license": "Owned",
            "licenseUrl": "https://openai.com/policies/terms-of-use/",
            "attribution": "",
            "aiGenerated": true,
            "notes": "Post-processed with Pillow."
          },
          {
            "category": "Font",
            "title": "Lilita One 1.002",
            "author": "Juan Montoreano",
            "source": "https://github.com/google/fonts/tree/main/ofl/lilitaone",
            "license": "SIL Open Font License 1.1",
            "licenseUrl": "https://openfontlicense.org",
            "attribution": "Copyright (c) 2011 Juan Montoreano",
            "aiGenerated": false,
            "notes": ""
          }
        ]
        """;

    private const string AudioJson = """
        [
          {
            "category": "Sound",
            "title": "Tile click",
            "author": "Kenney",
            "source": "https://kenney.nl/assets/interface-sounds",
            "license": "CC0 1.0",
            "licenseUrl": "https://creativecommons.org/publicdomain/zero/1.0/",
            "attribution": "",
            "aiGenerated": false,
            "notes": ""
          },
          {
            "category": "Music",
            "title": "Menu theme",
            "author": "Jane Composer",
            "source": "https://example.org/menu",
            "license": "CC BY 4.0",
            "licenseUrl": "https://creativecommons.org/licenses/by/4.0/",
            "attribution": "\"Menu theme\" by Jane Composer (https://example.org/menu), licensed under CC BY 4.0 — trimmed and looped.",
            "aiGenerated": false,
            "notes": ""
          },
          {
            "category": "Art",
            "title": "Toast burst",
            "author": "Randy Northrup",
            "source": "",
            "license": "",
            "licenseUrl": "",
            "attribution": "",
            "aiGenerated": true,
            "notes": ""
          }
        ]
        """;

    private readonly Mock<INavigationService> _navigation = new();
    private readonly ListLogger _logger = new();
    private readonly Mock<ILinkLauncher> _links = new();

    [Fact]
    public void Constructor_ThrowsOnNullDependencies()
    {
        ICreditsSource source = Source(("a.json", ArtJson));
        var notices = new CountingNotices(null);
        ((Action)(() => _ = new AboutViewModel(null!, source, notices, _links.Object, _logger))).Should().Throw<ArgumentNullException>().WithParameterName("navigation");
        ((Action)(() => _ = new AboutViewModel(_navigation.Object, null!, notices, _links.Object, _logger))).Should().Throw<ArgumentNullException>().WithParameterName("creditsSource");
        ((Action)(() => _ = new AboutViewModel(_navigation.Object, source, null!, _links.Object, _logger))).Should().Throw<ArgumentNullException>().WithParameterName("notices");
        ((Action)(() => _ = new AboutViewModel(_navigation.Object, source, notices, null!, _logger))).Should().Throw<ArgumentNullException>().WithParameterName("links");
        ((Action)(() => _ = new AboutViewModel(_navigation.Object, source, notices, _links.Object, null!))).Should().Throw<ArgumentNullException>().WithParameterName("logger");
    }

    [Fact]
    public void Credits_FromEveryFile_AreListed()
    {
        AboutViewModel sut = CreateSut(("art-and-libraries.json", ArtJson), ("audio.json", AudioJson));

        AllEntries(sut).Select(e => e.Title).Should().BeEquivalentTo(
            "Achievement badges", "Lilita One 1.002", "Tile click", "Menu theme", "Toast burst");
        sut.HasCredits.Should().BeTrue();
        sut.ShowCreditsUnavailable.Should().BeFalse();
        _logger.Messages.Should().BeEmpty();
    }

    [Fact]
    public void Credits_AreGroupedByCategory_InCategoryOrder_KeepingFileOrderWithinAGroup()
    {
        AboutViewModel sut = CreateSut(("art-and-libraries.json", ArtJson), ("audio.json", AudioJson));

        sut.CreditGroups.Select(g => g.Category).Should().Equal(CreditCategory.Music, CreditCategory.Sound, CreditCategory.Art, CreditCategory.Font);
        sut.CreditGroups.Select(g => g.Title).Should().Equal("Music", "Sound Effects", "Art", "Fonts");
        sut.CreditGroups.Single(g => g.Category == CreditCategory.Art).Entries.Select(e => e.Title)
            .Should().Equal("Achievement badges", "Toast burst");
    }

    [Fact]
    public void Attribution_IsShownExactly()
    {
        AboutViewModel sut = CreateSut(("audio.json", AudioJson));

        CreditEntryViewModel music = AllEntries(sut).Single(e => e.Title == "Menu theme");
        music.Attribution.Should().Be("\"Menu theme\" by Jane Composer (https://example.org/menu), licensed under CC BY 4.0 — trimmed and looped.");
        music.HasAttribution.Should().BeTrue();
        music.AuthorText.Should().Be("by Jane Composer");
        music.LicenseLinkText.Should().Be("License: CC BY 4.0");
        music.SourceLinkText.Should().Be("Source: example.org");
    }

    /// <summary>
    /// A credit's license and source show once each, as links named by the license and the site, not
    /// as the addresses the attribution already spells out; each opens its page.
    /// </summary>
    [Fact]
    public void ACreditsLicenseAndSource_AreNamedLinks_ThatOpenTheirPages()
    {
        AboutViewModel sut = CreateSut(("audio.json", AudioJson));
        CreditEntryViewModel music = AllEntries(sut).Single(e => e.Title == "Menu theme");

        music.OpenLicenseCommand.Execute(null);
        music.OpenSourceCommand.Execute(null);

        music.HasLicenseLink.Should().BeTrue();
        music.HasLicenseText.Should().BeFalse();
        music.LicenseUri.Should().Be(new Uri("https://creativecommons.org/licenses/by/4.0/"));
        music.HasSourceLink.Should().BeTrue();
        music.SourceUri.Should().Be(new Uri("https://example.org/menu"));
        new[] { music.LicenseLinkText, music.SourceLinkText }.Should().NotContain(text => text.Contains("://", StringComparison.Ordinal), "the addresses are behind the links");
        _links.Verify(l => l.OpenAsync(new Uri("https://creativecommons.org/licenses/by/4.0/")), Times.Once);
        _links.Verify(l => l.OpenAsync(new Uri("https://example.org/menu")), Times.Once);
    }

    /// <summary>
    /// The shipped notices that Third-party licenses shows open with a word to players, and name no
    /// file of the game's source code and no installer.
    /// </summary>
    [Fact]
    public void TheShippedNotices_OpenForPlayers_WithoutSourcePathsOrAnInstaller()
    {
        AboutViewModel sut = CreateSut(new ShippedNoticesSource(NullLogger<ShippedNoticesSource>.Instance), ("audio.json", AudioJson));

        sut.ToggleLicensesCommand.Execute(null);

        sut.NoticeBlocks.Should().HaveCountGreaterThan(100);
        sut.NoticeBlocks[0].Text.Should().Be("Third-party notices");
        sut.NoticeBlocks[1].Text.Should().StartWith("Baffleword is made with the help of others' work. The About screen credits the art, music, sound effects and fonts");
        List<string> text = [.. sut.NoticeBlocks.Select(block => block.Text).Concat(sut.NoticeBlocks.SelectMany(block => block.Cells))];
        text.Should().NotContain(line => line.Contains("src/Baffleword", StringComparison.Ordinal) || line.Contains("tools/wordlist", StringComparison.Ordinal), "no path into the game's source code");
        text.Should().NotContain(line => line.Contains("installer", StringComparison.OrdinalIgnoreCase) || line.Contains("Velopack", StringComparison.Ordinal), "the game is installed by Steam");
    }

    [Fact]
    public void AiGeneratedEntries_AreMarked_AndOthersAreNot()
    {
        AboutViewModel sut = CreateSut(("art-and-libraries.json", ArtJson), ("audio.json", AudioJson));

        List<CreditEntryViewModel> entries = AllEntries(sut);
        entries.Where(e => e.IsAiGenerated).Select(e => e.Title).Should().BeEquivalentTo("Achievement badges", "Toast burst");
        entries.Where(e => e.IsAiGenerated).Should().OnlyContain(e => e.AiDisclosureText == "AI-generated, disclosed");
        entries.Where(e => !e.IsAiGenerated).Should().OnlyContain(e => e.AiDisclosureText.Length == 0);
        sut.HasAiGeneratedCredits.Should().BeTrue();
    }

    [Fact]
    public void NoAiGeneratedEntries_HidesTheDisclosureNote()
    {
        AboutViewModel sut = CreateSut(("fonts.json", """[{ "category": "Font", "title": "Fira Mono", "license": "SIL Open Font License 1.1" }]"""));

        sut.HasAiGeneratedCredits.Should().BeFalse();
        CreditEntryViewModel font = AllEntries(sut).Single();
        font.LicenseLinkText.Should().Be("License: SIL Open Font License 1.1");
        font.HasLicenseText.Should().BeTrue("a license without a page shows as text");
        font.HasLicenseLink.Should().BeFalse();
    }

    [Fact]
    public void MalformedFile_IsLoggedAndSkipped_OtherFilesStillLoad()
    {
        AboutViewModel sut = CreateSut(("a-broken.json", "[ { \"category\": \"Art\", \"title\": "), ("audio.json", AudioJson));

        AllEntries(sut).Should().HaveCount(3);
        _logger.Messages.Should().ContainSingle(m => m.Level == LogLevel.Error && m.Text.Contains("a-broken.json", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("{ \"category\": \"Art\", \"title\": \"Not an array\" }")]
    [InlineData("\"just a string\"")]
    [InlineData("")]
    public void FileWhoseRootIsNotAnArray_IsLoggedAndSkipped(string json)
    {
        AboutViewModel sut = CreateSut(("bad.json", json), ("art.json", ArtJson));

        AllEntries(sut).Should().HaveCount(2);
        _logger.Messages.Should().ContainSingle(m => m.Level == LogLevel.Error && m.Text.Contains("bad.json", StringComparison.Ordinal));
    }

    // Escape closes the third-party licenses first, then goes back.
    [Fact]
    public void Escape_ClosesTheLicensesFirst_ThenGoesBack()
    {
        var source = new Mock<ICreditsSource>();
        source.Setup(s => s.GetFiles()).Returns([]);
        var sut = new AboutViewModel(_navigation.Object, source.Object, new CountingNotices("# Notices"), _links.Object, _logger);
        sut.ToggleLicensesCommand.Execute(null);
        sut.IsShowingLicenses.Should().BeTrue();

        sut.HandleEscape().Should().BeTrue();
        sut.IsShowingLicenses.Should().BeFalse();
        _navigation.Verify(n => n.NavigateTo<MainMenuViewModel>(), Times.Never);

        sut.HandleEscape().Should().BeTrue();
        _navigation.Verify(n => n.NavigateTo<MainMenuViewModel>(), Times.Once);
    }

    [Fact]
    public void MissingFile_IsLoggedAndSkipped()
    {
        var source = new Mock<ICreditsSource>();
        source.Setup(s => s.GetFiles()).Returns(
        [
            new CreditsFile("missing.json", () => throw new FileNotFoundException("gone", "missing.json")),
            new CreditsFile("art.json", () => new MemoryStream(Encoding.UTF8.GetBytes(ArtJson))),
        ]);

        var sut = new AboutViewModel(_navigation.Object, source.Object, new CountingNotices(null), _links.Object, _logger);

        AllEntries(sut).Should().HaveCount(2);
        _logger.Messages.Should().ContainSingle(m => m.Level == LogLevel.Error && m.Text.Contains("missing.json", StringComparison.Ordinal));
    }

    [Fact]
    public void InvalidEntries_AreLoggedAndSkipped_ValidEntriesInTheSameFileAreKept()
    {
        const string Json = """
            [
              { "category": "Art", "title": "Kept" },
              { "category": "Painting", "title": "Unknown category" },
              { "category": "2", "title": "Numeric category" },
              { "title": "No category" },
              { "category": "Art", "title": "" },
              { "category": "Art", "title": "AI flag as text", "aiGenerated": "true" },
              { "category": "Art", "title": "Relative license link", "licenseUrl": "licenses/mit.txt" },
              { "category": "Art", "title": 7 },
              42,
              { "category": "font", "title": "Case-insensitive category" }
            ]
            """;

        AboutViewModel sut = CreateSut(("mixed.json", Json));

        AllEntries(sut).Select(e => e.Title).Should().Equal("Kept", "Case-insensitive category");
        _logger.Messages.Where(m => m.Level == LogLevel.Warning).Should().HaveCount(8);
    }

    [Fact]
    public void SourceThatCannotListFiles_ShowsTheUnavailableState()
    {
        var source = new Mock<ICreditsSource>();
        source.Setup(s => s.GetFiles()).Throws(new InvalidOperationException("no assets"));

        var sut = new AboutViewModel(_navigation.Object, source.Object, new CountingNotices(null), _links.Object, _logger);

        sut.CreditGroups.Should().BeEmpty();
        sut.HasCredits.Should().BeFalse();
        sut.ShowCreditsUnavailable.Should().BeTrue();
        _logger.Messages.Should().ContainSingle(m => m.Level == LogLevel.Error);
    }

    [Fact]
    public void VersionText_MatchesTheMainMenuVersion()
    {
        Assembly app = typeof(App).Assembly;
        string expected = MainMenuViewModel.FormatVersionText(
            app.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
            app.GetName().Version);

        AboutViewModel sut = CreateSut(("art.json", ArtJson));

        sut.VersionText.Should().Be(expected).And.StartWith("v").And.NotContain("+");
    }

    [Fact]
    public void LegalText_CarriesTheAssemblyCopyright()
    {
        string copyright = typeof(App).Assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()!.Copyright;

        AboutViewModel sut = CreateSut(("art.json", ArtJson));

        sut.LegalText.Should().StartWith(copyright.TrimEnd('.') + ".").And.Contain("Third-Party Licenses");
        AboutViewModel.BuildLegalText(null).Should().StartWith("© 2025–2026 Randy Northrup.");
    }

    /// <summary>
    /// About's legal line reads "© 2025–2026 Randy Northrup".
    /// </summary>
    [Fact]
    public void LegalText_ReadsTheCopyrightThroughThisYear()
    {
        AboutViewModel sut = CreateSut(("art.json", ArtJson));

        sut.LegalText.Should().StartWith("© 2025–2026 Randy Northrup. ");
    }

    [Fact]
    public void BackCommand_NavigatesToMainMenu()
    {
        AboutViewModel sut = CreateSut(("art.json", ArtJson));

        sut.BackCommand.Execute(null);

        _navigation.Verify(n => n.NavigateTo<MainMenuViewModel>(), Times.Once);
    }

    [Fact]
    public void ALibraryCredit_IsSkipped_SoAboutNamesNoTechnology()
    {
        const string Json = """
            [
              { "category": "Library", "title": "Some framework 1.0", "license": "MIT" },
              { "category": "Art", "title": "Kept" }
            ]
            """;

        AboutViewModel sut = CreateSut(("art.json", Json));

        AllEntries(sut).Select(e => e.Title).Should().Equal("Kept");
        sut.CreditGroups.Select(g => g.Title).Should().Equal("Art");
        _logger.Messages.Should().ContainSingle(m => m.Level == LogLevel.Warning && m.Text.Contains("Library", StringComparison.Ordinal));
    }

    [Fact]
    public void TheLicensesButton_ShowsTheShippedNotices_AndGoesBackToTheCredits()
    {
        var notices = new CountingNotices("""
            # Third-party notices

            ## Libraries

            | Component | License |
            |---|---|
            | Example | MIT |

            ```text
            Copyright (c) Example Authors
            ```
            """);
        AboutViewModel sut = CreateSut(notices, ("art.json", ArtJson));

        sut.IsShowingLicenses.Should().BeFalse();
        sut.HeadingText.Should().Be("About");
        sut.LicensesButtonText.Should().Be("Third-Party Licenses");
        sut.NoticeBlocks.Should().BeEmpty();
        sut.ShowNotices.Should().BeFalse();
        notices.Reads.Should().Be(0, "the notices are read only when asked for");

        sut.ToggleLicensesCommand.Execute(null);

        sut.IsShowingLicenses.Should().BeTrue();
        sut.IsShowingCredits.Should().BeFalse();
        sut.HeadingText.Should().Be("Third-Party Licenses");
        sut.LicensesButtonText.Should().Be("Credits");
        sut.NoticeBlocks.Select(b => b.Kind).Should().Equal(
            NoticeBlockKind.Title, NoticeBlockKind.Section, NoticeBlockKind.TableHeader, NoticeBlockKind.TableRow, NoticeBlockKind.Code);
        sut.NoticeBlocks[^1].Text.Should().Be("Copyright (c) Example Authors");
        sut.ShowNotices.Should().BeTrue();
        sut.ShowNoticesUnavailable.Should().BeFalse();

        sut.ToggleLicensesCommand.Execute(null);
        sut.ShowNotices.Should().BeFalse("the credits show again");
        sut.ToggleLicensesCommand.Execute(null);

        sut.IsShowingLicenses.Should().BeTrue();
        notices.Reads.Should().Be(1, "the notices are read once");
        sut.ToggleLicensesCommand.Execute(null);
        sut.IsShowingCredits.Should().BeTrue();
        sut.HeadingText.Should().Be("About");
    }

    [Fact]
    public void MissingNotices_SayTheyAreMissing_WithoutAnEmptyNoticesCard()
    {
        AboutViewModel sut = CreateSut(new CountingNotices(null), ("art.json", ArtJson));

        sut.ToggleLicensesCommand.Execute(null);

        sut.IsShowingLicenses.Should().BeTrue();
        sut.NoticeBlocks.Should().BeEmpty();
        sut.ShowNoticesUnavailable.Should().BeTrue();
        sut.ShowNotices.Should().BeFalse("the message shows alone, without an empty notices card under it");
    }

    [Fact]
    public void ShippedCreditsFiles_AreValid_AndCreditTheArtFontsAndData_ButNoLibraries()
    {
        string creditsFolder = Path.Combine(RepositoryRoot(), "src", "Baffleword.App", "Assets", "Credits");
        List<(string Name, string Json)> files = Directory.EnumerateFiles(creditsFolder, "*.json")
            .Order(StringComparer.Ordinal)
            .Select(path => (Path.GetFileName(path), File.ReadAllText(path)))
            .ToList();

        AboutViewModel sut = CreateSut([.. files]);

        _logger.Messages.Should().BeEmpty("every shipped credits entry must be valid");
        List<CreditEntryViewModel> entries = AllEntries(sut);
        entries.Should().OnlyContain(e => e.HasAuthor && e.LicenseLinkText.Length > 0, "every credit names its author and license");

        List<CreditEntryViewModel> art = sut.CreditGroups.Single(g => g.Category == CreditCategory.Art).Entries.ToList();
        art.Should().Contain(e => e.Title.Contains("badge", StringComparison.OrdinalIgnoreCase) && e.IsAiGenerated);
        art.Should().Contain(e => e.Title.Contains("burst", StringComparison.OrdinalIgnoreCase) && e.IsAiGenerated);
        art.Should().Contain(e => e.Title.Contains("rooms", StringComparison.Ordinal) && e.IsAiGenerated, "the production menu, title and room art is AI-generated and disclosed");
        art.Should().Contain(e => e.Title.Contains("worlds and scapes", StringComparison.Ordinal) && e.IsAiGenerated, "every world's and scape's art is AI-generated and disclosed");
        art.Should().ContainSingle(e => e.Title.StartsWith("Arcade sprite sheets", StringComparison.Ordinal)).Which.Should().Match<CreditEntryViewModel>(
            e => e.IsAiGenerated && e.Title.Contains("ice and vine", StringComparison.Ordinal) && e.Entry.Notes.Contains("lossless WebP", StringComparison.Ordinal),
            "the Arcade's tile effects are the game's own AI-assisted art, credited with how they ship");
        art.Should().NotContain(e => e.Title.Contains("placeholder", StringComparison.OrdinalIgnoreCase), "no placeholder art ships");

        // About names no technology: the libraries' notices ship in THIRD-PARTY-NOTICES.md instead.
        sut.CreditGroups.Select(g => g.Title).Should().NotContain("Libraries");

        sut.CreditGroups.Single(g => g.Category == CreditCategory.Font).Entries.Should().Contain(e => e.Title.StartsWith("Inter", StringComparison.Ordinal) && e.LicenseLinkText.Contains("Open Font License", StringComparison.Ordinal));

        List<CreditEntryViewModel> data = sut.CreditGroups.Single(g => g.Category == CreditCategory.Data).Entries.ToList();
        data.Should().ContainSingle().Which.Title.Should().Contain("NWL2023", "the credits name the tournament list the dictionary follows");
    }

    [Fact]
    public void ThirdPartyNotices_ShipNextToTheGame()
    {
        string shipped = Path.Combine(AppContext.BaseDirectory, "THIRD-PARTY-NOTICES.md");

        File.Exists(shipped).Should().BeTrue("the full notices must ship next to the executable");
        File.ReadAllBytes(shipped).Should().Equal(File.ReadAllBytes(Path.Combine(RepositoryRoot(), "THIRD-PARTY-NOTICES.md")), "the shipped notices are the repository's notices");
    }

    [Fact]
    public void ThirdPartyNotices_NameEveryPackageThatShips()
    {
        // Every runtime package in the game's lock file ships in at least one published build, so its license notice must
        // be in the shipped notices. Left out: the analyzers (Directory.Build.props, PrivateAssets all), Avalonia's build
        // tasks, and the WebAssembly native assets, which no desktop build carries.
        string[] buildOnly = ["StyleCop.Analyzers", "StyleCop.Analyzers.Unstable", "SonarAnalyzer.CSharp", "Avalonia.BuildServices"];
        string notices = File.ReadAllText(Path.Combine(RepositoryRoot(), "THIRD-PARTY-NOTICES.md"));
        using JsonDocument lockFile = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Baffleword.App", "packages.lock.json")));
        List<string> shipped = [
            .. lockFile.RootElement.GetProperty("dependencies").EnumerateObject()
                .SelectMany(target => target.Value.EnumerateObject())
                .Where(package => package.Value.GetProperty("type").GetString() != "Project")
                .Select(package => package.Name)
                .Where(name => !buildOnly.Contains(name, StringComparer.Ordinal) && !name.EndsWith(".NativeAssets.WebAssembly", StringComparison.Ordinal))
                .Distinct(StringComparer.Ordinal)
        ];

        shipped.Should().HaveCountGreaterThan(30, "the game ships the user interface, graphics, audio, database and logging libraries");
        shipped.Where(name => !Regex.IsMatch(notices, $@"(?<![\w.]){Regex.Escape(name)}(?![\w])", RegexOptions.CultureInvariant))
            .Should().BeEmpty("every package that ships has its license notice in THIRD-PARTY-NOTICES.md");
        notices.Should().Contain("## Libraries").And.Contain("## Fonts").And.Contain("## Word list");
    }

    [Fact]
    public void ThirdPartyNotices_NameTheRuntimeTheGameIsBuiltFor_ByItsMajorVersion()
    {
        // The self-contained builds carry the .NET runtime of whichever patch release the build machine has, so the
        // notices name it by the major version the game targets, read from the game's own assembly.
        string framework = typeof(AboutViewModel).Assembly.GetCustomAttribute<TargetFrameworkAttribute>()!.FrameworkName;
        string major = Regex.Match(framework, @"Version=v(\d+)\.", RegexOptions.CultureInvariant).Groups[1].Value;
        string notices = File.ReadAllText(Path.Combine(RepositoryRoot(), "THIRD-PARTY-NOTICES.md"));

        System.Text.RegularExpressions.Match row = Regex.Match(notices, @"^\| \.NET (\d+) runtime \| ([^|]+) \|", RegexOptions.Multiline | RegexOptions.CultureInvariant);

        major.Should().NotBeEmpty();
        row.Success.Should().BeTrue("the runtime has a row of its own in the table");
        row.Groups[1].Value.Should().Be(major, "the notices name the runtime the game is built for");
        row.Groups[2].Value.Should().NotMatchRegex(@"\d+\.\d+\.\d+", "a patch release goes stale with the next runtime update");
        notices.Should().Contain($"The .NET {major} runtime, which the self-contained builds carry");
    }

    private static List<CreditEntryViewModel> AllEntries(AboutViewModel sut) => sut.CreditGroups.SelectMany(g => g.Entries).ToList();

    private static ICreditsSource Source(params (string Name, string Json)[] files)
    {
        var source = new Mock<ICreditsSource>();
        source.Setup(s => s.GetFiles()).Returns(
            files.Select(f => new CreditsFile(f.Name, () => new MemoryStream(Encoding.UTF8.GetBytes(f.Json)))).ToList());
        return source.Object;
    }

    private static string RepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Baffleword.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Baffleword.sln not found");
    }

    private AboutViewModel CreateSut(params (string Name, string Json)[] files) => CreateSut(new CountingNotices("# Notices"), files);

    private AboutViewModel CreateSut(INoticesSource notices, params (string Name, string Json)[] files) => new(_navigation.Object, Source(files), notices, _links.Object, _logger);

    // Notices that count how often they are read; null text stands for a missing file.
    private sealed class CountingNotices(string? text) : INoticesSource
    {
        public int Reads { get; private set; }

        public string? Read()
        {
            Reads++;
            return text;
        }
    }

    private sealed class ListLogger : ILogger<AboutViewModel>
    {
        public List<(LogLevel Level, string Text)> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Add((logLevel, formatter(state, exception)));
    }
}
