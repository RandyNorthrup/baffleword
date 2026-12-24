// <copyright file="StartupErrorViewModelTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.ViewModels;

using AwesomeAssertions;
using Baffleword.App.Startup;
using Baffleword.App.ViewModels;
using Baffleword.Data.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

/// <summary>
/// The start-up error screen: a database from a newer Baffleword or a failed migration is explained in plain words,
/// with the reassurance that the player's data is untouched and the way to the logs, instead of a silent exit.
/// </summary>
public sealed class StartupErrorViewModelTests
{
    private const string LogDirectory = "C:/Users/Player/AppData/Local/Baffleword/Logs";
    private const string DatabasePath = "C:/Users/Player/AppData/Local/Baffleword/baffleword.db";

    private readonly FakeActions _actions = new();

    [Fact]
    public void NewerDatabase_SaysSoAndThatTheDataIsUntouched()
    {
        StartupErrorViewModel sut = Screen(new UnsupportedDatabaseVersionException(databaseVersion: 3, supportedVersion: 2));

        sut.Kind.Should().Be(StartupErrorKind.NewerDatabase);
        sut.Title.Should().Be("Your saved data is from a newer Baffleword");
        sut.Explanation.Should().Contain("newer version of Baffleword");
        sut.DataSafety.Should().StartWith("Your data is untouched.");
        sut.NextStep.Should().Contain("Download the latest version from baffleword.com", "a newer save means an older copy of the game was started");
        sut.Details.Should().Contain("schema version 3").And.Contain("up to version 2");
        sut.LogDirectory.Should().Be(LogDirectory);
    }

    [Fact]
    public void UnrecognisedDatabaseVersion_IsNotBlamedOnAnUpdate()
    {
        StartupErrorViewModel sut = Screen(new UnsupportedDatabaseVersionException(databaseVersion: -1, supportedVersion: 2));

        sut.Kind.Should().Be(StartupErrorKind.UnreadableDatabase);
        sut.Title.Should().Be("Baffleword can't read your saved data");
        sut.DataSafety.Should().StartWith("Your data is untouched.");
        sut.NextStep.Should().NotContain("latest version");
    }

    [Fact]
    public void FailedMigration_SaysTheStepWasUndoneAndTheDataIsUntouched()
    {
        var migration = new Mock<IMigration>();
        migration.SetupGet(m => m.Version).Returns(2);
        migration.SetupGet(m => m.Description).Returns("setup groundwork");
        var failure = new DatabaseMigrationException(migration.Object, schemaVersion: 1, new InvalidOperationException("disk I/O error"));

        StartupErrorViewModel sut = Screen(failure);

        sut.Kind.Should().Be(StartupErrorKind.MigrationFailed);
        sut.Title.Should().Be("Baffleword couldn't update your saved data");
        sut.DataSafety.Should().StartWith("Your data is untouched.").And.Contain("undone");
        sut.NextStep.Should().Contain("Start Baffleword again");
        sut.Details.Should().Contain("migration 2").And.Contain("rolled back");
    }

    [Fact]
    public void DatabaseErrorWrappedInAnother_IsStillRecognised()
    {
        var wrapped = new InvalidOperationException("Start-up failed", new UnsupportedDatabaseVersionException(5, 2));

        Screen(wrapped).Kind.Should().Be(StartupErrorKind.NewerDatabase);
    }

    [Fact]
    public void AnyOtherFailure_GetsAGenericScreenThatPromisesNothingWasDeleted()
    {
        StartupErrorViewModel sut = Screen(new FileNotFoundException("english.txt is missing"));

        sut.Kind.Should().Be(StartupErrorKind.Unexpected);
        sut.Title.Should().Be("Baffleword couldn't start");
        sut.DataSafety.Should().Be("Your scores, achievements and settings have not been deleted.");
        sut.Details.Should().Be("FileNotFoundException: english.txt is missing");
    }

    /// <summary>
    /// The start-up error says where to get a fresh copy and points to the support page, which Get Help opens; the raw
    /// exception is only in what Copy Details copies.
    /// </summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task AnUnexpectedFailure_OffersAFreshCopy_PointsToSupport_AndKeepsTheExceptionForCopyDetails()
    {
        StartupErrorViewModel sut = Screen(new InvalidOperationException("The trie is empty."));

        sut.NextStep.Should().Contain("Download the latest version from baffleword.com")
            .And.Contain("baffleword.com/support");
        new[] { sut.Title, sut.Explanation, sut.DataSafety, sut.NextStep }.Should().NotContain(text => text.Contains("trie", StringComparison.OrdinalIgnoreCase) || text.Contains("Exception", StringComparison.Ordinal), "the exception is not for the screen");

        sut.GetHelpCommand.Execute(null);
        await sut.CopyDetailsAsync();

        _actions.OpenedPages.Should().Equal(new Uri("https://baffleword.com/support"));
        _actions.Copied.Should().ContainSingle().Which.Should().Contain("InvalidOperationException: The trie is empty.");
    }

    [Fact]
    public void Report_HasEverythingASupportRequestNeeds()
    {
        StartupErrorViewModel sut = Screen(new UnsupportedDatabaseVersionException(3, 2));

        sut.Report.Should().Contain(sut.VersionText)
            .And.Contain(sut.Title)
            .And.Contain(sut.Details)
            .And.Contain(DatabasePath)
            .And.Contain(LogDirectory)
            .And.NotContain("\r");
    }

    [Fact]
    public async Task OpenLogFolder_OpensTheLogDirectory()
    {
        StartupErrorViewModel sut = Screen(new UnsupportedDatabaseVersionException(3, 2));

        await sut.OpenLogFolderAsync();

        _actions.OpenedFolders.Should().Equal(LogDirectory);
        sut.StatusText.Should().BeEmpty();
    }

    [Fact]
    public async Task OpenLogFolder_WhenItCannotOpen_SaysWhereTheFolderIs()
    {
        _actions.CanOpen = false;
        StartupErrorViewModel sut = Screen(new UnsupportedDatabaseVersionException(3, 2));

        await sut.OpenLogFolderAsync();

        sut.StatusText.Should().Be("The log folder could not be opened. Its location is shown above.");
    }

    [Fact]
    public async Task OpenLogFolder_WhenTheLauncherThrows_DoesNotCrashTheErrorScreen()
    {
        _actions.ThrowOnOpen = true;
        StartupErrorViewModel sut = Screen(new UnsupportedDatabaseVersionException(3, 2));

        Func<Task> act = sut.OpenLogFolderAsync;

        await act.Should().NotThrowAsync();
        sut.StatusText.Should().NotBeEmpty();
    }

    [Fact]
    public async Task CopyDetails_CopiesTheReport()
    {
        StartupErrorViewModel sut = Screen(new UnsupportedDatabaseVersionException(3, 2));

        await sut.CopyDetailsAsync();

        _actions.Copied.Should().Equal(sut.Report);
        sut.StatusText.Should().Be("Details copied.");
    }

    [Fact]
    public void QuitCommand_Quits()
    {
        StartupErrorViewModel sut = Screen(new UnsupportedDatabaseVersionException(3, 2));

        sut.QuitCommand.Execute(null);

        _actions.QuitCount.Should().Be(1);
    }

    [Fact]
    public void Commands_AreWiredToTheActions()
    {
        StartupErrorViewModel sut = Screen(new UnsupportedDatabaseVersionException(3, 2));

        sut.OpenLogFolderCommand.Execute(null);
        sut.CopyDetailsCommand.Execute(null);

        _actions.OpenedFolders.Should().ContainSingle();
        _actions.Copied.Should().ContainSingle();
    }

    [Fact]
    public void FromException_ValidatesItsArguments()
    {
        ((Action)(() => StartupError.FromException(null!, LogDirectory, DatabasePath))).Should().Throw<ArgumentNullException>();
        ((Action)(() => StartupError.FromException(new IOException(), " ", DatabasePath))).Should().Throw<ArgumentException>();
        ((Action)(() => StartupError.FromException(new IOException(), LogDirectory, string.Empty))).Should().Throw<ArgumentException>();
    }

    private StartupErrorViewModel Screen(Exception failure) =>
        new(StartupError.FromException(failure, LogDirectory, DatabasePath), _actions, NullLogger<StartupErrorViewModel>.Instance);

    private sealed class FakeActions : IStartupErrorActions
    {
        public bool CanOpen { get; set; } = true;

        public bool ThrowOnOpen { get; set; }

        public List<string> OpenedFolders { get; } = [];

        public List<string> Copied { get; } = [];

        public List<Uri> OpenedPages { get; } = [];

        public int QuitCount { get; private set; }

        public Task<bool> OpenFolderAsync(string path)
        {
            if (ThrowOnOpen)
            {
                throw new InvalidOperationException("No file manager.");
            }

            OpenedFolders.Add(path);
            return Task.FromResult(CanOpen);
        }

        public Task<bool> CopyTextAsync(string text)
        {
            Copied.Add(text);
            return Task.FromResult(true);
        }

        public Task<bool> OpenWebPageAsync(Uri uri)
        {
            OpenedPages.Add(uri);
            return Task.FromResult(true);
        }

        public void Quit() => QuitCount++;
    }
}
