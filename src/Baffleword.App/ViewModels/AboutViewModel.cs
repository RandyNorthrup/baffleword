// <copyright file="AboutViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Reflection;
using System.Windows.Input;
using Baffleword.App.Credits;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Microsoft.Extensions.Logging;

/// <summary>
/// ViewModel for the About screen: version, legal line and the credits for the game's art, music, sound, fonts and word
/// lists. The full license notices of everything that ships with the game are one button away: the shipped notices
/// file, shown in the game.
/// </summary>
public sealed class AboutViewModel : ViewModelBase, IEscapeHandler
{
    private const string DefaultCopyright = "© 2025–2026 Randy Northrup";
    private const string AboutTitle = "About";
    private const string LicensesTitle = "Third-Party Licenses";
    private const string CreditsButton = "Credits";

    private readonly INavigationService _navigation;
    private readonly INoticesSource _notices;
    private IReadOnlyList<NoticeBlock>? _noticeBlocks;
    private bool _isShowingLicenses;

    /// <summary>
    /// Initializes a new instance of the <see cref="AboutViewModel"/> class.
    /// </summary>
    /// <param name="navigation">The navigation service.</param>
    /// <param name="creditsSource">The credits data files.</param>
    /// <param name="notices">The shipped third-party notices.</param>
    /// <param name="links">Opens a credit's license and source pages.</param>
    /// <param name="logger">The logger instance; receives a message for every skipped credits file or entry.</param>
    public AboutViewModel(INavigationService navigation, ICreditsSource creditsSource, INoticesSource notices, ILinkLauncher links, ILogger<AboutViewModel> logger)
    {
        ArgumentNullException.ThrowIfNull(links);
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        ArgumentNullException.ThrowIfNull(creditsSource);
        _notices = notices ?? throw new ArgumentNullException(nameof(notices));
        ArgumentNullException.ThrowIfNull(logger);

        Assembly assembly = typeof(App).Assembly;
        VersionText = MainMenuViewModel.BuildVersionText(assembly);
        LegalText = BuildLegalText(assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright);
        CreditGroups = GroupCredits(CreditsLoader.Load(creditsSource, logger), links);
        BackCommand = new RelayCommand(OnBack);
        ToggleLicensesCommand = new RelayCommand(OnToggleLicenses);
    }

    /// <summary>
    /// Gets the application version for display, for example "v1.5.7".
    /// </summary>
    public string VersionText { get; }

    /// <summary>
    /// Gets the copyright and licensing line.
    /// </summary>
    public string LegalText { get; }

    /// <summary>
    /// Gets the credits grouped by category, in category order.
    /// </summary>
    public IReadOnlyList<CreditGroupViewModel> CreditGroups { get; }

    /// <summary>
    /// Gets a value indicating whether any credits were loaded.
    /// </summary>
    public bool HasCredits => CreditGroups.Count > 0;

    /// <summary>
    /// Gets a value indicating whether no credits could be loaded.
    /// </summary>
    public bool ShowCreditsUnavailable => !HasCredits && !IsShowingLicenses;

    /// <summary>
    /// Gets a value indicating whether any credited asset is AI-generated.
    /// </summary>
    public bool HasAiGeneratedCredits => CreditGroups.Any(g => g.Entries.Any(e => e.IsAiGenerated));

    /// <summary>
    /// Gets a value indicating whether the screen shows the full license notices instead of the credits.
    /// </summary>
    public bool IsShowingLicenses
    {
        get
        {
            return _isShowingLicenses;
        }

        private set
        {
            if (SetProperty(ref _isShowingLicenses, value))
            {
                OnPropertyChanged(nameof(IsShowingCredits));
                OnPropertyChanged(nameof(ShowCreditsUnavailable));
                OnPropertyChanged(nameof(HeadingText));
                OnPropertyChanged(nameof(LicensesButtonText));
                OnPropertyChanged(nameof(NoticeBlocks));
                OnPropertyChanged(nameof(ShowNotices));
                OnPropertyChanged(nameof(ShowNoticesUnavailable));
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether the screen shows the credits.
    /// </summary>
    public bool IsShowingCredits => !IsShowingLicenses;

    /// <summary>
    /// Gets the screen's heading: "About", or "Third-Party Licenses" while the notices show.
    /// </summary>
    public string HeadingText => IsShowingLicenses ? LicensesTitle : AboutTitle;

    /// <summary>
    /// Gets the label of the button that switches between the credits and the license notices.
    /// </summary>
    public string LicensesButtonText => IsShowingLicenses ? CreditsButton : LicensesTitle;

    /// <summary>
    /// Gets the license notices, read from the shipped file the first time they are shown (empty until then, and when the
    /// file is missing).
    /// </summary>
    public IReadOnlyList<NoticeBlock> NoticeBlocks => _noticeBlocks ?? [];

    /// <summary>
    /// Gets a value indicating whether the notices show: they were asked for and the shipped file was read.
    /// </summary>
    public bool ShowNotices => IsShowingLicenses && _noticeBlocks is { Count: > 0 };

    /// <summary>
    /// Gets a value indicating whether the notices were asked for but the shipped file could not be read.
    /// </summary>
    public bool ShowNoticesUnavailable => IsShowingLicenses && _noticeBlocks is { Count: 0 };

    /// <summary>
    /// Gets the command to go back to the main menu.
    /// </summary>
    public ICommand BackCommand { get; }

    /// <summary>
    /// Gets the command that switches between the credits and the full license notices.
    /// </summary>
    public ICommand ToggleLicensesCommand { get; }

    /// <summary>
    /// Answers Escape: closes the third-party licenses when they show, otherwise goes back.
    /// </summary>
    /// <returns><see langword="true"/> when the screen did either.</returns>
    public bool HandleEscape() => IEscapeHandler.Run(IsShowingLicenses ? ToggleLicensesCommand : BackCommand);

    /// <summary>
    /// Groups entries by category in <see cref="CreditCategory"/> order, keeping the original order
    /// within each category and omitting empty categories.
    /// </summary>
    /// <param name="entries">The entries in load order.</param>
    /// <param name="links">Opens a credit's license and source pages.</param>
    /// <returns>The non-empty groups.</returns>
    internal static IReadOnlyList<CreditGroupViewModel> GroupCredits(IEnumerable<CreditEntry> entries, ILinkLauncher links)
    {
        ArgumentNullException.ThrowIfNull(entries);
        List<CreditEntry> all = [.. entries];
        return Enum.GetValues<CreditCategory>()
            .Select(category => new CreditGroupViewModel(
                category,
                all.Where(e => e.Category == category).Select(e => new CreditEntryViewModel(e, links)).ToList()))
            .Where(group => group.Entries.Count > 0)
            .ToList();
    }

    /// <summary>
    /// Builds the legal line from the assembly copyright.
    /// </summary>
    /// <param name="copyright">The assembly copyright, if any.</param>
    /// <returns>The legal line.</returns>
    internal static string BuildLegalText(string? copyright)
    {
        string holder = string.IsNullOrWhiteSpace(copyright) ? DefaultCopyright : copyright.Trim().TrimEnd('.');
        return holder + ". Baffleword is free, and its source code is open under the MIT License. The art, music, sound, fonts and word lists by others are credited below, and the full license notices of everything that ships with the game are under Third-Party Licenses.";
    }

    private void OnBack()
    {
        _navigation.NavigateTo<MainMenuViewModel>();
    }

    private void OnToggleLicenses()
    {
        if (!IsShowingLicenses && _noticeBlocks is null)
        {
            string? text = _notices.Read();
            _noticeBlocks = text is null ? [] : NoticesDocument.Parse(text);
        }

        IsShowingLicenses = !IsShowingLicenses;
    }
}
