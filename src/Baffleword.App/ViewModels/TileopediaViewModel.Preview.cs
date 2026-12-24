// <copyright file="TileopediaViewModel.Preview.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using Avalonia.Threading;
using Baffleword.App.Effects;
using Baffleword.App.Services;
using Baffleword.Core.Arcade;
using Baffleword.Fx.Engine;

/// <summary>Short, replayable field-guide previews. Only the open page owns a sprite pack.</summary>
public sealed partial class TileopediaViewModel
{
    private readonly DispatcherTimer _previewClock = new() { Interval = TimeSpan.FromSeconds(1.1) };
    private readonly SpriteLibrary? _previewSprites;
    private readonly IEffectsSettings? _motion;
    private readonly SpritePackSlot _previewPacks;
    private bool _showPreview;
    private int _frame;
    private int _actionNumber;

    /// <summary>Gets the current authored animation, when the page has a sheet.</summary>
    public BossAct? PreviewAct { get; private set; }

    /// <summary>Gets a value indicating whether automatic motion is reduced.</summary>
    public bool ReducedPreview => _motion?.ReducedMotion == true;

    /// <summary>Gets the sample dice for a tile, word or weather action.</summary>
    public IReadOnlyList<GuideDie> ExampleDice { get; private set; } = [];

    /// <summary>Gets the action represented by this frame.</summary>
    public string ExampleAction { get; private set; } = string.Empty;

    /// <summary>Gets the atmosphere shown by a weather preview.</summary>
    public WeatherKind? ExampleSky { get; private set; }

    /// <summary>Gets the manual step control, including under reduced motion.</summary>
    public RelayCommand StepPreviewCommand { get; }

    /// <summary>Starts the visible page or releases its timers and pictures when it leaves the window.</summary>
    /// <param name="show">Whether the guide is visible.</param>
    public void SetPreviewVisible(bool show)
    {
        _showPreview = show;
        ResetPreview();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _showPreview = false;
        _previewClock.Stop();
        _previewClock.Tick -= NextPreview;
        _previewPacks.Dispose();
    }

    private static (string[] Faces, string[] Actions) TileExample(string id, int step) => id switch
    {
        "golden-word" => (step == 2 ? ["S", "H", "I", "N", "E"] : ["S", "?", "?", "?", "?"], ["Starts with S · five letters", "Trace the hidden word", "SHINE · +750"]),
        "light-board" => (["L", "I", "T"], ["Unlit spaces", "A word lights its spaces", "All spaces lit · +1,000"]),
        "retro-tv" => (["T", step == 0 ? "V" : "A", "P"], ["Channel changing", "LIVE word scores double", "Tuned for ten seconds"]),
        "fog" or "curse" or "ink" or "fading" or "canopy" or "pixel" or "mirage" or "mirror" => (["C", step == 0 ? "?" : "A", "T"], ["Face obscured", "Reveal the letter", "Read the path"]),
        "egg" or "pinata" => (["C", step switch { 0 => "3", 1 => "1", _ => "+" }, "T"], ["Three charges", "Two hits", id == "egg" ? "A Gem hatches" : "Candy coins released"]),
        "echo" => (step == 0 ? ["P", "O"] : ["P", "O", "P"], ["Echo space", "Return through the P", "POP scores"]),
        "stone" or "buried-sand" or "web" or "thorn-vine" or "tentacle" or "locked" => (["A", step == 2 ? "R" : "×", "T"], ["Obstruction", "Use the counterplay", "Space is free"]),
        "magnet" => (["C", "A", "T"], ["Take the magnet", "Trace the next word", "Coins and Gems drawn in"]),
        "seed" or "blossom" => (["B", "U", "D"], ["Seed", "Neighboring spaces bloom", "Flowers score a bonus"]),
        "chest" or "mimic" => (["T", "R", "A", "C", "E", "S"], ["Closed chest", "Trace six letters through it", "Treasure released"]),
        "gear" or "conveyor" or "carousel" or "river-current" or "quicksand" => (step == 0 ? ["A", "R", "T"] : ["T", "A", "R"], ["Original positions", "The dice move", "Find a new word"]),
        _ => (["C", "A", "T"], ["Spot the special tile", "Trace through or beside it", "Resolve its effect"]),
    };

    private void NextPreview(object? sender, EventArgs e)
    {
        _frame = (_frame + 1) % 3;
        DrawPreview();
        if (_frame == 2)
        {
            _previewClock.Stop();
        }
    }

    private void ResetPreview()
    {
        _previewClock.Stop();
        _frame = 0;
        if (!_showPreview || Selected is not { } card)
        {
            _previewPacks.Clear();
            PreviewAct = null;
            ExampleDice = [];
            ExampleAction = string.Empty;
            ExampleSky = null;
            OnPropertyChanged(nameof(PreviewAct));
            OnPropertyChanged(nameof(ExampleDice));
            OnPropertyChanged(nameof(ExampleAction));
            OnPropertyChanged(nameof(ExampleSky));
            return;
        }

        _ = PlayPreviewAsync(card);
    }

    // Plays the page once its artwork is here: a boss decodes on a worker thread, so turning pages never stalls, and a
    // page turned meanwhile takes the preview's place.
    private async Task PlayPreviewAsync(IntroCard card)
    {
        IReadOnlyList<string> sheets = BossArt.For(card.Id) is { } boss ? [boss.Idle, boss.Telegraph, boss.Attack] : [];
        if (card.Id.StartsWith("visit-", StringComparison.Ordinal) && RoamingCreature.Find(card.Id[6..]) is { } creature)
        {
            sheets = VisitorArt.For(creature).Sheets(creature.Id);
        }
        else if (sheets.Count == 0 && !card.Preview.Contains(':', StringComparison.Ordinal))
        {
            sheets = [card.Preview];
        }

        Task load = _previewPacks.TakeAsync(sheets);
        DrawPreview();
        await load.ConfigureAwait(true);
        if (!_showPreview || Selected?.Id != card.Id)
        {
            return;
        }

        DrawPreview();
        if (_motion?.ReducedMotion != true && !IsHiddenSpell)
        {
            _previewClock.Start();
        }
    }

    private void DrawPreview()
    {
        if (!_showPreview || Selected is not { } page)
        {
            return;
        }

        string? sheet = null;
        SpriteClip clip = SpriteClip.Loop;
        string[] faces = ["C", "A", "T"];
        string[] actions = ["On the board", "Trace a word", "The board responds"];
        ExampleSky = null;
        if (page.Id.StartsWith("visit-", StringComparison.Ordinal) && RoamingCreature.Find(page.Id[6..]) is { } visitor)
        {
            (sheet, clip) = VisitorArt.For(visitor).Pose(_frame switch { 0 => VisitPhase.Approach, 1 => VisitPhase.Active, _ => VisitPhase.Strike });
            actions = ["Approach", "Counterplay window", "Visitor action"];
        }
        else if (BossArt.For(page.Id) is { } boss)
        {
            sheet = _frame switch { 0 => boss.Idle, 1 => boss.Telegraph, _ => boss.Attack };
            actions = ["Idle", "Attack warning", "Attack"];
        }
        else if (WeatherKinds.TryParse(page.Id, out WeatherKind sky))
        {
            ExampleSky = _frame == 1 ? sky : null;
            actions = ["Forecast", page.Name, "Sky clears"];
            if (_frame == 1 && sky is WeatherKind.Eclipse or WeatherKind.PowerSurge)
            {
                faces = ["?", "A", "?"];
            }
        }
        else if (page.Id.StartsWith("spell-", StringComparison.Ordinal))
        {
            faces = IsHiddenSpell ? [.. Enumerable.Repeat("?", page.Id["spell-".Length..].Length)] : [.. page.Name.Select(letter => letter.ToString())];
            actions = ["Find the first letter", "Trace the spelling", "Spell cast"];
        }
        else if (!page.Preview.Contains(':', StringComparison.Ordinal))
        {
            sheet = page.Preview;
            actions = [page.Name, "In play", "Resolved"];
        }
        else
        {
            (faces, actions) = TileExample(page.Id, _frame);
        }

        PreviewAct = _previewSprites?.TryGet(sheet, out _) == true
            ? new BossAct(BossActKind.Idle, sheet!, clip, ++_actionNumber, 0) : null;

        // Example dice stand in for a page with no sheet, never for one whose sheet is on its way.
        bool isComing = sheet is not null && _previewPacks.IsLoading;
        int count = PreviewAct is null && !isComing ? faces.Length : 0;
        bool resized = ExampleDice.Count != count;
        if (resized)
        {
            ExampleDice = [.. Enumerable.Range(0, count).Select(_ => new GuideDie())];
        }

        for (int i = 0; i < count; i++)
        {
            ExampleDice[i].Face = faces[i];
            ExampleDice[i].Lit = _frame == 2 || (_frame == 1 && i <= faces.Length / 2);
        }

        ExampleAction = IsHiddenSpell ? string.Empty : actions[_frame];
        OnPropertyChanged(nameof(PreviewAct));
        if (resized)
        {
            OnPropertyChanged(nameof(ExampleDice));
        }

        OnPropertyChanged(nameof(ExampleAction));
        OnPropertyChanged(nameof(ExampleSky));
    }
}
