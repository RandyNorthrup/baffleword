// <copyright file="OnlineLobbyViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Globalization;
using System.Text.Json;
using Baffleword.App.Navigation;
using Baffleword.App.Services;
using Baffleword.App.Services.Online;
using Baffleword.Core.Models;
using Baffleword.Core.Random;

/// <summary>Opt-in public standings, ranked boards, friends and device-account controls.</summary>
public sealed partial class OnlineLobbyViewModel : ViewModelBase, IEscapeHandler, IDisposable
{
    private const int SmallestBoard = 4;
    private static readonly string[] _sections = ["Ranked Boards", "Friends", "Head-to-Head", "Word Cup", "Account"];

    // The section numbers the rest of the lobby uses, in the order the chips show them.
    private static readonly int[] _sectionTabs = [0, 1, 3, 4, 2];
    private readonly OnlineService _service;
    private readonly IGameSession _session;
    private readonly INavigationService _navigation;
    private readonly IClipboardService _clipboard;
    private readonly ArcadeLaunch? _arcade;
    private int _tab;
    private string _handle = string.Empty;
    private string _recovery = string.Empty;
    private string _person = string.Empty;
    private string _code = string.Empty;
    private string _status = string.Empty;
    private string _deleteConfirmation = string.Empty;
    private OnlineContactChoice? _selectedContact;
    private bool _consent;
    private bool _busy;
    private bool _disposed;
    private int _size = SmallestBoard;
    private int _style;
    private int _scope;
    private int _period;

    /// <summary>Initializes a new instance of the <see cref="OnlineLobbyViewModel"/> class.</summary>
    /// <param name="service">Opt-in game service.</param>
    /// <param name="session">Normal desktop round handoff.</param>
    /// <param name="navigation">Game screens.</param>
    /// <param name="clipboard">Explicit copy and backup actions.</param>
    /// <param name="arcade">Normal Arcade launcher.</param>
    public OnlineLobbyViewModel(OnlineService service, IGameSession session, INavigationService navigation, IClipboardService clipboard, ArcadeLaunch? arcade = null)
    {
        _arcade = arcade;
        _service = service;
        CompetitionAction = RelayCommand.WithText(action => _ = WorkAsync(() => CompeteAsync(action)));
        _session = session;
        _navigation = navigation;
        _clipboard = clipboard;
        Join = new RelayCommand(() => _ = WorkAsync(JoinAsync));
        Play = new RelayCommand(() => _ = WorkAsync(StartAsync));
        Refresh = new RelayCommand(() => _ = WorkAsync(RefreshAsync));
        FriendAction = RelayCommand.WithText(action => _ = WorkAsync(() => ChangeContactAsync(action)));
        AccountAction = RelayCommand.WithText(action => _ = WorkAsync(() => ManageAccountAsync(action)));
        Back = new RelayCommand(() =>
        {
            if (!_navigation.GoBack())
            {
                _navigation.NavigateTo<PlayViewModel>();
            }
        });
        Sections = [.. _sections.Select((name, index) => new SetupChoiceViewModel(_sectionTabs[index], name, name, section => Tab = section.Value))];
        ShowSection();
        AllowText = _service.TextEnabled;
        ConfirmAge = AllowText;
        Status = _service.Result;
    }

    /// <summary>Gets selectable boards, smallest first.</summary>
    public static IReadOnlyList<string> Sizes { get; } = ["Standard · 4 × 4", "Big Board · 5 × 5", "Super Board · 6 × 6"];

    /// <summary>Gets ranked game types.</summary>
    public static IReadOnlyList<string> Styles { get; } = ["Tournament", "Daily", "Board Code", "Arcade Endless", "Weekly Gauntlet"];

    /// <summary>Gets the standings filters.</summary>
    public static IReadOnlyList<string> Scopes { get; } = ["Everyone", "Friends", "Around Me"];

    /// <summary>Gets the time ranges for records.</summary>
    public static IReadOnlyList<string> Periods { get; } = ["All Time", "This Month", "This Week"];

    /// <summary>Gets the lobby's sections, one chosen at a time.</summary>
    public IReadOnlyList<SetupChoiceViewModel> Sections { get; }

    /// <summary>Gets the action to join or reconnect.</summary>
    public RelayCommand Join { get; }

    /// <summary>Gets the action to start the selected ranked board.</summary>
    public RelayCommand Play { get; }

    /// <summary>Gets the action to read a table or social list.</summary>
    public RelayCommand Refresh { get; }

    /// <summary>Gets the selected social action.</summary>
    public RelayCommand FriendAction { get; }

    /// <summary>Gets the selected account action.</summary>
    public RelayCommand AccountAction { get; }

    /// <summary>Gets the return action.</summary>
    public RelayCommand Back { get; }

    /// <summary>Gets or sets the open section.</summary>
    public int Tab
    {
        get
        {
            return _tab;
        }

        set
        {
            if (value >= 0 && SetProperty(ref _tab, value))
            {
                Status = string.Empty;
                ShowSection();
                Changed();
            }
        }
    }

    /// <summary>Gets a value indicating whether the records are open.</summary>
    public bool IsBoards => Tab == 0;

    /// <summary>Gets a value indicating whether the friends page is open.</summary>
    public bool IsFriends => Tab == 1 && SignedIn;

    /// <summary>Gets a value indicating whether account settings are open.</summary>
    public bool IsAccount => Tab == 2 && SignedIn;

    /// <summary>Gets a value indicating whether a device recovery key can be copied.</summary>
    public bool HasDeviceRecovery => SignedIn && _service.RecoveryKey().Length > 0;

    /// <summary>Gets a value indicating whether this device is signed in.</summary>
    public bool SignedIn => _service.Player is not null;

    /// <summary>Gets the current public identity.</summary>
    public string Identity => _service.Player?.Handle ?? "Playing locally";

    /// <summary>Gets or sets the public name entry.</summary>
    public string Handle { get => _handle; set => SetProperty(ref _handle, value ?? string.Empty); }

    /// <summary>Gets or sets the optional recovery key entered by its owner.</summary>
    public string Recovery { get => _recovery; set => SetProperty(ref _recovery, value ?? string.Empty); }

    /// <summary>Gets or sets a contact name or an account confirmation.</summary>
    public string Person { get => _person; set => SetProperty(ref _person, value ?? string.Empty); }

    /// <summary>Gets or sets the selected social contact.</summary>
    public OnlineContactChoice? SelectedContact
    {
        get
        {
            return _selectedContact;
        }

        set
        {
            if (SetProperty(ref _selectedContact, value))
            {
                Conversation = [];
                CanReportChat = false;
                OnPropertyChanged(nameof(CanReportChat));
                Message = string.Empty;
                OnPropertyChanged(nameof(Conversation));
                OnPropertyChanged(nameof(HasContact));
                OnPropertyChanged(nameof(CanChat));
                OnPropertyChanged(nameof(Incoming));
                OnPropertyChanged(nameof(Blocked));
                OnPropertyChanged(nameof(CanManage));
                OnPropertyChanged(nameof(ConversationTitle));
            }
        }
    }

    /// <summary>Gets a value indicating whether a contact is selected.</summary>
    public bool HasContact => SelectedContact is not null;

    /// <summary>Gets a value indicating whether the selected person is a mutual friend.</summary>
    public bool CanChat => SelectedContact?.Accepted == true;

    /// <summary>Gets a value indicating whether a selected request can be accepted.</summary>
    public bool Incoming => SelectedContact?.Incoming == true;

    /// <summary>Gets a value indicating whether the selected player is blocked.</summary>
    public bool Blocked => SelectedContact?.Blocked == true;

    /// <summary>Gets a value indicating whether the selected relationship can be removed.</summary>
    public bool CanManage => SelectedContact is { Blocked: false };

    /// <summary>Gets the private conversation title.</summary>
    public string ConversationTitle => SelectedContact is { } person ? $"Conversation with {person.Handle}" : string.Empty;

    /// <summary>Gets or sets the deliberate account-deletion confirmation.</summary>
    public string DeleteConfirmation
    {
        get
        {
            return _deleteConfirmation;
        }

        set
        {
            if (SetProperty(ref _deleteConfirmation, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(CanDelete));
            }
        }
    }

    /// <summary>Gets a value indicating whether the local user typed their own handle.</summary>
    public bool CanDelete => SignedIn && string.Equals(DeleteConfirmation, Identity, StringComparison.Ordinal);

    /// <summary>Gets or sets a shared board code.</summary>
    public string Code { get => _code; set => SetProperty(ref _code, value ?? string.Empty); }

    /// <summary>Gets or sets a value indicating whether the player accepts online data use.</summary>
    public bool Consent { get => _consent; set => SetProperty(ref _consent, value); }

    /// <summary>Gets a value indicating whether an online action is in progress.</summary>
    public bool Busy { get => _busy; private set => SetProperty(ref _busy, value); }

    /// <summary>Gets or sets the width of a ranked board.</summary>
    public int Size
    {
        get
        {
            return _size;
        }

        set
        {
            if (SetProperty(ref _size, value))
            {
                OnPropertyChanged(nameof(SizeIndex));
            }
        }
    }

    /// <summary>Gets or sets the chosen board's place in <see cref="Sizes"/>.</summary>
    public int SizeIndex
    {
        get
        {
            return Size - SmallestBoard;
        }

        set
        {
            if (value >= 0 && value < Sizes.Count)
            {
                Size = value + SmallestBoard;
            }
        }
    }

    /// <summary>Gets or sets the game type.</summary>
    public int Style
    {
        get
        {
            return _style;
        }

        set
        {
            if (value >= 0 && SetProperty(ref _style, value))
            {
                OnPropertyChanged(nameof(UsesCode));
                OnPropertyChanged(nameof(UsesWidth));
                OnPropertyChanged(nameof(BoardInstructions));
            }
        }
    }

    /// <summary>Gets the rules of the selected online game.</summary>
    public string BoardInstructions => Style switch
    {
        1 => "One ranked attempt per UTC day and board size. Starting reserves your attempt.",
        2 => "Everyone using the same code gets the same board. The code also selects its letter, Numbers or Cipher display.",
        3 => "Start with 60 seconds. Words add time and each wave raises the pace. The server replays your run when time expires.",
        4 => "Play three shared stages for this week’s standings. All players use an empty loadout.",
        _ => "Trace as many words as you can on a fresh board. The online clock continues while paused.",
    };

    /// <summary>Gets a value indicating whether the board size can be chosen.</summary>
    public bool UsesWidth => Style < 3;

    /// <summary>Gets a value indicating whether a code is needed.</summary>
    public bool UsesCode => Style == 2;

    /// <summary>Gets or sets the standings audience.</summary>
    public int Scope { get => _scope; set => SetProperty(ref _scope, value); }

    /// <summary>Gets or sets the standings period.</summary>
    public int Period { get => _period; set => SetProperty(ref _period, value); }

    /// <summary>Gets the returned ranks.</summary>
    public IReadOnlyList<RankedEntry> Entries { get; private set; } = [];

    /// <summary>Gets a value indicating whether the friends list contains entries.</summary>
    public bool HasContacts => Contacts.Count > 0;

    /// <summary>Gets the social standing of each contact.</summary>
    public IReadOnlyList<OnlineContactChoice> Contacts { get; private set; } = [];

    /// <summary>Gets the outcome of the most recent action.</summary>
    public string Status { get => _status; private set => SetProperty(ref _status, value); }

    /// <inheritdoc/>
    public bool HandleEscape() => IEscapeHandler.Run(Back);

    /// <inheritdoc/>
    public void Dispose()
    {
        _disposed = true;
        StopPolling();
        if (_match?.State is "waiting" or "countdown")
        {
            _ = CancelSearchOnExitAsync();
        }
    }

    /// <summary>Restores the competition the player just finished, including its board and current results.</summary>
    /// <param name="kind">Ranked ticket's competition identifier.</param>
    /// <param name="size">Word board width.</param>
    /// <param name="code">Shared code when returning to a board-code challenge.</param>
    internal void ReturnToCompetition(string kind, int size = 4, string code = "")
    {
        Size = size;
        Code = code;
        if (kind == "Word Cup")
        {
            Tab = 4;
            _ = ShowAfterDeliveryAsync(() => CompetitionAction.Execute("cup"));
        }
        else if (kind is "Claim" or "Race")
        {
            Tab = 3;
            Format = kind == "Claim" ? 1 : 0;
            Status = _service.Result;
        }
        else
        {
            Style = kind switch { "daily" => 1, "seeded" => 2, "endless" => 3, "weekly" => 4, _ => 0 };
            _ = ShowAfterDeliveryAsync(() => Refresh.Execute(null));
        }
    }

    // Shows standings now, and again once a score still on its way has reached them.
    private async Task ShowAfterDeliveryAsync(Action show)
    {
        show();
        if (!_service.IsDelivering)
        {
            return;
        }

        await _service.SettleAsync(_receiptLimit).ConfigureAwait(true);
        if (!_disposed && !Busy)
        {
            show();
        }
    }

    private void Changed() => OnPropertyChanged(string.Empty);

    private void ShowSection()
    {
        foreach (SetupChoiceViewModel section in Sections)
        {
            section.IsSelected = section.Value == Tab;
        }
    }

    private async Task WorkAsync(Func<Task> action)
    {
        if (Busy || _disposed)
        {
            return;
        }

        Busy = true;
        Status = "Connecting…";
        try
        {
            await action().ConfigureAwait(true);
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or IOException or UnauthorizedAccessException or JsonException or ArgumentException or InvalidOperationException)
        {
            Status = error is HttpRequestException { StatusCode: null } or OperationCanceledException
                ? "Online play can't be reached right now. Everything else works offline."
                : error.Message;
        }
        finally
        {
            Busy = false;
            Changed();
        }
    }

    private async Task JoinAsync()
    {
        if (!Consent)
        {
            Status = "Accept the online play notice to continue.";
            return;
        }

        await _service.JoinAsync(Handle, Recovery).ConfigureAwait(true);
        Recovery = string.Empty;
        await _service.ReadOptionsAsync().ConfigureAwait(true);
        AllowText = _service.TextEnabled;
        ConfirmAge = AllowText;
        Status = _service.Persistent
            ? $"Signed in as {Identity}."
            : "Signed in for this session. Copy your recovery key in Account before closing.";
    }

    private (string Kind, int Width, string? Seed, string Variant) Selection()
    {
        if (!UsesCode)
        {
            return (Style == 1 ? "daily" : "tournament", Size, null, "letters");
        }

        BoardCodeCheck checkedCode = BoardCode.Check(Code);
        if (checkedCode.Code is not { } shared)
        {
            throw new ArgumentException("Enter a valid Baffleword board code.");
        }

        string variant = shared.Variant switch { Core.Setup.GameVariants.Numbers => "numbers", Core.Setup.GameVariants.Cipher => "cipher", _ => "letters" };
        return ("seeded", GameModeConfig.ForMode(shared.Board).GridSize, shared.Seed.Value.ToString("x16", CultureInfo.InvariantCulture), variant);
    }

    private async Task StartAsync()
    {
        if (!UsesWidth && _arcade is not null)
        {
            ArcadeLaunchRequest ranked = await _service.StartArcadeAsync(Style == 3 ? "endless" : "weekly").ConfigureAwait(true);
            if (!_disposed)
            {
                _arcade.Request(ranked);
                _navigation.NavigateTo<ArcadeGameViewModel>();
            }

            return;
        }

        var selection = Selection();
        var setup = await _service.StartAsync(selection.Kind, selection.Width, selection.Seed, selection.Variant).ConfigureAwait(true);
        if (!_disposed)
        {
            await _session.SelectAsync(setup).ConfigureAwait(true);
            if (!_disposed)
            {
                _navigation.NavigateTo<GameViewModel>();
            }
        }
    }

    private async Task RefreshAsync()
    {
        if (IsFriends)
        {
            Present(await _service.GetAsync<FriendList>("friends").ConfigureAwait(true));
            return;
        }

        var board = Selection();
        string scope = Scope switch { 1 => "friends", 2 => "around", _ => "global" };
        string period = Period switch { 1 => "month", 2 => "week", _ => "all" };
        string key = UsesCode ? "&code=" + Uri.EscapeDataString(Code) : string.Empty;
        string query = $"size={board.Width}&style={board.Kind}&scope={scope}&period={period}{key}";
        string arcadeKind = Style == 3 ? "endless" : "weekly";
        Entries = UsesWidth
            ? (await _service.StandingsAsync(query).ConfigureAwait(true)).Entries
            : (await _service.ArcadeTableAsync($"kind={arcadeKind}&scope={scope}&period={period}").ConfigureAwait(true)).Entries;
        Status = Entries.Count == 0 ? "No verified scores in this table yet." : string.Empty;
    }

    private async Task ChangeContactAsync(string action)
    {
        string target = action == "request" ? Person.Trim() : SelectedContact?.Handle ?? Person.Trim();
        if (action is "report" or "report-chat")
        {
            await _service.PostAsync<JsonElement>("reports", new { handle = target, reason = action == "report-chat" ? "chat" : "play" }).ConfigureAwait(true);
            Status = "Report received.";
            return;
        }

        if (action is "request" or "accept" or "remove" or "block" or "unblock")
        {
            Present(await _service.PostAsync<FriendList>("friends/" + action, new { handle = target }).ConfigureAwait(true));
        }
    }

    private void Present(FriendList social)
    {
        string? previous = SelectedContact?.Handle;
        Contacts = [
            .. social.Friends.Select(contact =>
            {
                bool incoming = contact.Accepted == 0 && contact.Requester != _service.Player?.Id;
                string status = (contact.Accepted, contact.Online) switch
                {
                    (1, 1) => "Online",
                    (1, _) => "Offline",
                    _ when incoming => "Friend request",
                    _ => "Request sent",
                };
                return new OnlineContactChoice(contact.Handle, status, contact.Accepted == 1, incoming, false);
            }), .. social.Blocked.Select(contact => new OnlineContactChoice(contact.Handle, "Blocked", false, false, true))
        ];
        SelectedContact = Contacts.FirstOrDefault(contact => contact.Handle == previous) ?? (Contacts.Count == 0 ? null : Contacts[0]);
        Status = Contacts.Count == 0 ? "Your friends list is empty." : string.Empty;
    }

    private async Task ManageAccountAsync(string action)
    {
        switch (action)
        {
            case "recovery":
            case "email":
            case "verify-email":
                await AccountOptionsAsync(action).ConfigureAwait(true);
                break;
            case "streaks":
                Entries = (await _service.StreaksAsync(Size).ConfigureAwait(true)).Entries;
                Status = Entries.Count == 0 ? "No current Daily streaks yet." : "Daily streak standings";
                break;
            case "web-code":
                JsonElement web = await _service.PostAsync<JsonElement>("me/web-code", new { }).ConfigureAwait(true);
                string code = web.GetProperty("code").GetString() ?? string.Empty;
                Status = await _clipboard.SetTextAsync(code).ConfigureAwait(true) ? "Code copied. Paste it at baffleword.com/account within five minutes." : "The clipboard is unavailable.";
                break;
            case "backup":
                Status = await _clipboard.SetTextAsync(_service.RecoveryKey()).ConfigureAwait(true)
                    ? "Device recovery key copied. Keep it private."
                    : "The clipboard is unavailable.";
                break;
            case "replace-key":
                await _service.ReplaceKeyAsync().ConfigureAwait(true);
                Status = await _clipboard.SetTextAsync(_service.RecoveryKey()).ConfigureAwait(true)
                    ? "New recovery key copied. The old one no longer works."
                    : "Recovery key replaced. Back up the new one; the old one no longer works.";
                break;
            case "rename":
                await _service.RenameAsync(Handle).ConfigureAwait(true);
                Status = $"Public handle changed to {Identity}.";
                break;
            case "signout":
                await _service.SignOutAsync().ConfigureAwait(true);
                Entries = [];
                Contacts = [];
                Status = "Signed out.";
                break;
            case "delete":
                await _service.DeleteAsync(DeleteConfirmation).ConfigureAwait(true);
                Entries = [];
                Contacts = [];
                DeleteConfirmation = string.Empty;
                SelectedContact = null;
                Status = "Online profile deleted.";
                break;
        }
    }
}
