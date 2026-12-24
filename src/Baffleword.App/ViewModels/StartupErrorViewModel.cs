// <copyright file="StartupErrorViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Text;
using System.Windows.Input;
using Baffleword.App.Startup;
using Microsoft.Extensions.Logging;

/// <summary>
/// ViewModel for the screen shown when Baffleword cannot start: what happened, that the player's data is safe,
/// what to do next, and where the logs are.
/// </summary>
public sealed class StartupErrorViewModel : ViewModelBase
{
    private const string DataUntouched = "Your data is untouched. Baffleword stopped before changing anything in it.";
    private const string ReportAdvice = "If it keeps happening, get help at baffleword.com/support and include the details (Copy Details).";
    private const string FreshCopy = "Download the latest version from baffleword.com and start that copy.";

    private readonly IStartupErrorActions _actions;
    private readonly ILogger<StartupErrorViewModel> _logger;
    private string _statusText = string.Empty;

    /// <summary>
    /// Initializes a new instance of the <see cref="StartupErrorViewModel"/> class.
    /// </summary>
    /// <param name="error">The failure to explain.</param>
    /// <param name="actions">Opens the log folder, copies the details and quits.</param>
    /// <param name="logger">The logger instance.</param>
    public StartupErrorViewModel(StartupError error, IStartupErrorActions actions, ILogger<StartupErrorViewModel> logger)
    {
        ArgumentNullException.ThrowIfNull(error);
        _actions = actions ?? throw new ArgumentNullException(nameof(actions));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        Kind = error.Kind;
        Details = error.Details;
        LogDirectory = error.LogDirectory;
        DatabasePath = error.DatabasePath;
        (Title, Explanation, DataSafety, NextStep) = Describe(error.Kind);
        VersionText = MainMenuViewModel.BuildVersionText(typeof(App).Assembly);

        OpenLogFolderCommand = new RelayCommand(() => _ = OpenLogFolderAsync());
        CopyDetailsCommand = new RelayCommand(() => _ = CopyDetailsAsync());
        QuitCommand = new RelayCommand(_actions.Quit);
        GetHelpCommand = new RelayCommand(() => _ = GetHelpAsync());
    }

    /// <summary>
    /// Gets the support page.
    /// </summary>
    public static Uri SupportPage { get; } = new("https://baffleword.com/support");

    /// <summary>
    /// Gets what went wrong.
    /// </summary>
    public StartupErrorKind Kind { get; }

    /// <summary>
    /// Gets the screen heading.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// Gets what happened, in plain words.
    /// </summary>
    public string Explanation { get; }

    /// <summary>
    /// Gets what became of the player's saved data.
    /// </summary>
    public string DataSafety { get; }

    /// <summary>
    /// Gets what the player can do next.
    /// </summary>
    public string NextStep { get; }

    /// <summary>
    /// Gets the folder that holds the log files.
    /// </summary>
    public string LogDirectory { get; }

    /// <summary>
    /// Gets the saved-data file.
    /// </summary>
    public string DatabasePath { get; }

    /// <summary>
    /// Gets the technical detail: the error's own message.
    /// </summary>
    public string Details { get; }

    /// <summary>
    /// Gets the running version, for example "v1.5.7".
    /// </summary>
    public string VersionText { get; }

    /// <summary>
    /// Gets everything a support request needs, as copied by <see cref="CopyDetailsCommand"/>.
    /// </summary>
    public string Report
    {
        get
        {
            var report = new StringBuilder();
            report.Append("Baffleword ").Append(VersionText).Append(" could not start: ").Append(Title).Append('\n');
            report.Append("Details: ").Append(Details).Append('\n');
            report.Append("Saved data: ").Append(DatabasePath).Append('\n');
            report.Append("Logs: ").Append(LogDirectory).Append('\n');
            return report.ToString();
        }
    }

    /// <summary>
    /// Gets the result of the last action, for example "Details copied.".
    /// </summary>
    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    /// <summary>
    /// Gets the command that opens the log folder.
    /// </summary>
    public ICommand OpenLogFolderCommand { get; }

    /// <summary>
    /// Gets the command that copies <see cref="Report"/> to the clipboard.
    /// </summary>
    public ICommand CopyDetailsCommand { get; }

    /// <summary>
    /// Gets the command that quits Baffleword.
    /// </summary>
    public ICommand QuitCommand { get; }

    /// <summary>
    /// Gets the command that opens the support page.
    /// </summary>
    public ICommand GetHelpCommand { get; }

    /// <summary>
    /// Opens the log folder and reports whether it opened.
    /// </summary>
    /// <returns>A task that completes when the folder has opened or failed to.</returns>
    internal async Task OpenLogFolderAsync()
    {
        bool opened;
        try
        {
            opened = await _actions.OpenFolderAsync(LogDirectory).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "Could not open the log folder {Folder}", LogDirectory);
            opened = false;
        }

        StatusText = opened ? string.Empty : "The log folder could not be opened. Its location is shown above.";
    }

    /// <summary>
    /// Copies <see cref="Report"/> to the clipboard and reports whether it was copied.
    /// </summary>
    /// <returns>A task that completes when the text has been copied or failed to.</returns>
    internal async Task CopyDetailsAsync()
    {
        bool copied;
        try
        {
            copied = await _actions.CopyTextAsync(Report).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "Could not copy the start-up error details");
            copied = false;
        }

        StatusText = copied ? "Details copied." : "The details could not be copied.";
    }

    private static (string Title, string Explanation, string DataSafety, string NextStep) Describe(StartupErrorKind kind) => kind switch
    {
        StartupErrorKind.NewerDatabase => (
            "Your saved data is from a newer Baffleword",
            "Your scores, achievements and settings were saved by a newer version of Baffleword than this one, so this version can't open them.",
            DataUntouched,
            FreshCopy),
        StartupErrorKind.UnreadableDatabase => (
            "Baffleword can't read your saved data",
            "The saved-data file reports a version that no release of Baffleword uses, so the game stopped before opening it.",
            DataUntouched,
            "Restore the saved-data file from a backup if you have one. " + ReportAdvice),
        StartupErrorKind.MigrationFailed => (
            "Baffleword couldn't update your saved data",
            "This version needs to upgrade your saved data, and one of the upgrade steps failed.",
            "Your data is untouched. The failed step was undone, so your scores, achievements and settings are just as they were.",
            "Start Baffleword again to retry the upgrade. " + ReportAdvice),
        _ => (
            "Baffleword couldn't start",
            "Something went wrong while the game was starting.",
            "Your scores, achievements and settings have not been deleted.",
            FreshCopy + " " + ReportAdvice),
    };

    private async Task GetHelpAsync()
    {
        bool opened;
        try
        {
            opened = await _actions.OpenWebPageAsync(SupportPage).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "Could not open the support page");
            opened = false;
        }

        StatusText = opened ? string.Empty : "The support page could not be opened. It is at baffleword.com/support.";
    }
}
