// <copyright file="HowToPlayViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Windows.Input;
using Baffleword.App.Navigation;
using Baffleword.App.Services;

/// <summary>
/// The How to Play guide, organized into sections for word and math puzzles, Arcade and scoring.
/// </summary>
public sealed class HowToPlayViewModel : ViewModelBase, IEscapeHandler
{
    private readonly INavigationService _navigation;
    private readonly IOnboarding? _onboarding;
    private HowToPlaySectionViewModel _selected;

    /// <summary>
    /// Initializes a new instance of the <see cref="HowToPlayViewModel"/> class.
    /// </summary>
    /// <param name="navigation">The navigation service.</param>
    /// <param name="onboarding">The tracing tutorial, which "Replay the tutorial" opens.</param>
    public HowToPlayViewModel(INavigationService navigation, IOnboarding? onboarding = null)
    {
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _onboarding = onboarding;
        BackCommand = new RelayCommand(OnBack);
        ReplayTutorialCommand = new RelayCommand(ReplayTutorial, () => _onboarding is not null);
        Sections =
        [
            new("Basics", Basics(), Select),
            new("Play Styles", PlayStyles(), Select),
            new("Daily", Daily(), Select),
            new("Variants", Variants(), Select),
            new("Arcade", Arcade(), Select),
            new("Math", MathGames(), Select),
            new("Scoring", Scoring(), Select),
        ];
        _selected = Sections[0];
        _selected.IsSelected = true;
    }

    /// <summary>
    /// Gets the guide's sections, in tab order.
    /// </summary>
    public IReadOnlyList<HowToPlaySectionViewModel> Sections { get; }

    /// <summary>
    /// Gets the section shown.
    /// </summary>
    public HowToPlaySectionViewModel Selected
    {
        get => _selected;
        private set => SetProperty(ref _selected, value);
    }

    /// <summary>
    /// Gets the command that navigates back to the main menu.
    /// </summary>
    public ICommand BackCommand { get; }

    /// <summary>
    /// Gets the command that plays the tracing tutorial again, coming back here at its end.
    /// </summary>
    public ICommand ReplayTutorialCommand { get; }

    /// <summary>
    /// Answers Escape as Back.
    /// </summary>
    /// <returns><see langword="true"/> when the screen went back.</returns>
    public bool HandleEscape() => IEscapeHandler.Run(BackCommand);

    private static HowToPlayBlock[] MathGames() =>
    [
        HowToPlayBlock.Heading("Trace a Puzzle"),
        HowToPlayBlock.Paragraph("Open Math in Play. Drag across touching tiles, including diagonals, then release. Use each tile once. With a keyboard, move between tiles with the arrows, select with Space, submit with Enter and clear with Backspace."),
        HowToPlayBlock.Bullets(
            "Sum Hunt · Add two or more tiles to reach each listed sum. Longer paths earn more points.",
            "Equation Path · Trace both sides of a true equation in up to seven tiles. Multiply and divide before adding or subtracting. Division must be exact.",
            "Make the Target · Trace different expressions for a single number. Exact hits advance the goal. Within five earns one point.",
            "Word Sums · Trace dictionary words. Each letter contributes its alphabet position. Match a fresh sum to double the word’s points."),
        HowToPlayBlock.Heading("Daily Math"),
        HowToPlayBlock.Paragraph("Your first start each day opens a three-minute ranked Make the Target board. Find an exact hit and finish to continue your streak. Later starts replay the same board as practice. Copy your result and board code after the round."),
        HowToPlayBlock.Heading("Kids and Practice"),
        HowToPlayBlock.Paragraph("Choose Kids or Add to 20 for small sums, Make 10 for six different ways to add to ten, or Times Tables for multiplication. These local 4 × 4 games have hints and an open clock. Select Pause and Finish Round whenever you are ready."),
    ];

    private static HowToPlayBlock[] Basics() =>
    [
        HowToPlayBlock.Paragraph("Find as many words as you can on the letter board before the time runs out (or, in an untimed round, before you finish). Trace a word through letters that touch, across, up and down or diagonally, and let go to play it."),
        HowToPlayBlock.Paragraph("With a keyboard, Tab to the board. Move to a tile with the arrows, press Space to add it, then Enter to submit. Backspace clears an unfinished trace. The same controls work in Arcade."),
        HowToPlayBlock.Heading("The Boards"),
        HowToPlayBlock.Bullets(
            "Standard: a 4 × 4 board, words of 3 letters or more, a 3-minute timer.",
            "Big Board: a 5 × 5 board, words of 4 letters or more, a 3-minute timer.",
            "Super Board: a 6 × 6 board, words of 4 letters or more, a 4-minute timer, with two-letter tiles and blocked squares."),
        HowToPlayBlock.Heading("Rules"),
        HowToPlayBlock.Bullets(
            "Each tile can be used once in a word.",
            "Each letter must touch the one before it, diagonals included.",
            "Words must be in the dictionary: no names, abbreviations or hyphenated words.",
            "The QU tile is one tile, but Q and U both count toward a word's length: QUIT is a 4-letter word.",
            "Super Board's two-letter tiles (TH, IN, ER, HE, AN, QU) work the same way: one tile, both letters counted.",
            "Blocked squares (gray, with a red crossed circle) can't be used in any word."),
        HowToPlayBlock.Heading("Rotate"),
        HowToPlayBlock.Paragraph("Rotate turns the board a quarter turn clockwise, like turning a real tray, in every play style. The letters stay upright and keep the same neighbors, so the words never change: a fresh angle just helps you spot them. Rotate 10 times in one round for Fresh Perspective."),
        HowToPlayBlock.Heading("Hints"),
        HowToPlayBlock.Paragraph("Casual and Custom (with hints on) have a Hint button. It picks a word you haven't found, and each press shows more of that same word:"),
        HowToPlayBlock.Bullets(
            "The first press lights the tile the word starts on.",
            "The second shows its length and a trail through its first two tiles.",
            "The third shows a ghost trail along the whole word; you still trace it yourself."),
        HowToPlayBlock.Paragraph("Finding the word resets the hint. The results show how many hints you used, and finishing a Casual board without any earns Unassisted. Tournament never has hints."),
        HowToPlayBlock.Heading("Tips"),
        HowToPlayBlock.Bullets(
            "Look for common beginnings and endings: UN, RE, ING, ED.",
            "Longer words score far more points.",
            "Bigger boards hide more words; follow the diagonals.",
            "The results list the words you missed."),
    ];

    private static HowToPlayBlock[] PlayStyles() =>
    [
        HowToPlayBlock.Bullets(
            "Tournament: the classic game, with each board's own timer and shortest word. Ranked: scores go on the high-score tables.",
            "Casual: no timer. Find every word at your own pace; a panel counts the words left of each length and ticks each length off. Press Finish when you're done, or find every word and the board finishes itself.",
            "Custom: your rules. Pick the board, a timer of 1 to 10 minutes or none, the shortest word that counts (3 to 5 letters), whether hints are allowed, and the Numbers or Cipher variant. The game remembers your last rules.",
            "Daily: three boards a day, the same for everyone, under Tournament rules, one try each (see Daily)."),
        HowToPlayBlock.Paragraph("Casual and Custom are unranked: they count toward your statistics and their own achievements, but never the high-score tables. Per-round feats such as Centurion or Speed Demon count in Tournament only."),
        HowToPlayBlock.Heading("Online Competition"),
        HowToPlayBlock.Bullets(
            "Open Online Play from Play or High Scores. Choose a public handle to join. In a ranked word round, the clock continues while paused. Use Submit Online Score to finish early.",
            "Race gives both players their own scoring words. In Claim, the first valid trace owns the word. The Word Cup adds your scores across three fixed boards.",
            "Ranked Arcade uses an empty loadout. The service replays your inputs to verify Endless and Weekly Gauntlet scores."),
        HowToPlayBlock.Heading("Board Codes"),
        HowToPlayBlock.Paragraph("The results show the board's code, like 4-0K3M-9X2Q-HT7B-1K; the first digit is the board's size. Copy it and send it to a friend. A Daily and its Practice never show a code, so nobody can play today's Daily ahead of their try."),
        HowToPlayBlock.Bullets(
            "Type or paste a code under Board Code on the Play hub to play that exact board under Tournament rules. Capitals, dashes and spaces don't matter, and O and 0, or I, L and 1, read the same.",
            "The last character is a check: one mistyped character, or two swapped ones, is caught before you play. Code rounds have their own Seeded high-score table.",
            "A Numbers or Cipher code starts with N or C, like C4-0K3M-9X2Q-HT7B-13, and plays the board in that variant, with the same symbols and starting letters."),
    ];

    private static HowToPlayBlock[] Daily() =>
    [
        HowToPlayBlock.Paragraph("Every day brings three new boards, one of each size, at the top of the Play hub. Everyone playing on the same date gets the same boards under Tournament rules: the official timer and shortest word, and no hints. New boards arrive at midnight on your clock; the hub counts down to them."),
        HowToPlayBlock.Bullets(
            "One try each: a Daily waits on Ready? and its clock starts when you press it. Quitting keeps your score so far, and that Daily can't be played again today.",
            "Streak: play at least one Daily to the end of its timer on consecutive days. Miss a day and it starts again; your best streak is kept. A Daily started just before midnight counts for the day it started.",
            "Share copies a summary to paste anywhere: the date and board, your score, the words found, how much of the board you found (as squares), your longest word's length and your streak. It never shows a word or a letter.",
            "Practice replays a Daily's board after your try, unranked: it never changes your Daily results or your streak."),
    ];

    private static HowToPlayBlock[] Variants() =>
    [
        HowToPlayBlock.Paragraph("Numbers and Cipher change how the letters look, and nothing else: the board, the timer, the words and the scoring stay the same, and you still trace every word. Play them from the Variants row on the Play hub, under Tournament rules with a high-score table of their own, or turn one on in Custom. A round uses one variant at most."),
        HowToPlayBlock.Heading("Numbers"),
        HowToPlayBlock.Bullets(
            "Every letter shows as its place in the alphabet: A is 1, B is 2 and so on to Z, 26. A two-letter tile shows both numbers with a dot between them: TH is 20·8 and QU is 17·21.",
            "The word you trace shows in numbers too. Once you find a word, the list shows it in letters with its numbers beside it, so you learn the code as you play.",
            "By the Numbers: finish a Numbers round. Number Cruncher: find a word of 7 or more letters in Numbers without a hint."),
        HowToPlayBlock.Heading("Cipher"),
        HowToPlayBlock.Bullets(
            "Every letter hides behind a symbol from a key drawn for the round. A few start revealed: 4 on 4 × 4, 5 on 5 × 5 and 6 on 6 × 6, at least two of them vowels.",
            "Find a word and every letter in it is revealed everywhere on the board. A trace that isn't a word reveals nothing.",
            "The Cipher key beside the board lists what you know, the symbols still hidden and how many letters are revealed. Hints point at a word but never reveal a letter. The results show the whole key.",
            "A Cipher round's board code starts with C, like C4-0K3M-9X2Q-HT7B-13, and brings back the same symbols and starting letters.",
            "Codebreaker: reveal every letter in one round. Enigma: find a word of 7 or more letters while fewer than 10 letters are revealed, without a hint."),
    ];

    private static HowToPlayBlock[] Arcade() =>
    [
        HowToPlayBlock.Paragraph("The Arcade is a world tour on a board that comes alive: the tiles a word uses burst, the tiles above fall, and new letters drop in from the top. Open it from the Arcade card or the shortcut at the top of the Play hub."),
        HowToPlayBlock.Heading("Levels and Stars"),
        HowToPlayBlock.Bullets(
            "Level Run plays a world's levels in a row. Beat a regular level's target before time runs out for one star, and score higher for two or three stars.",
            "If a level fails, spend an Extra Life to continue once per run. You keep your board and score and get 30 more seconds.",
            "There are twelve worlds. Each has ten score stages and a boss. Stars open the later worlds, and clearing all 132 levels completes the campaign."),
        HowToPlayBlock.Heading("Boss Fights"),
        HowToPlayBlock.Bullets(
            "A boss guards the end of each world. The points from each word damage the boss. Watch its attack countdown. Below half health, it attacks faster.",
            "Beat the boss before time runs out to clear the world. Your remaining time determines your stars. Your first win against that boss also earns coins and an Extra Life."),
        HowToPlayBlock.Heading("Visitors and Bonus Goals"),
        HowToPlayBlock.Bullets(
            "A roaming creature marks its space before it acts. Its name, next action and counterplay appear in the left rail. Read its Tileopedia page to review the encounter and your keepsakes.",
            "Golden Word gives you the first letter and length of a reachable bonus word. Light the Board rewards using every space. Both pay once per stage. After reaching the main target, choose Finish Level to bank your stars or keep playing for more."),
        HowToPlayBlock.Heading("Player Progress and Board Styles"),
        HowToPlayBlock.Bullets(
            "Use Loadout in the shop or Arcade hub to assign stocked tools to keys 1, 2 and 3. Moving an equipped tool swaps its slot. Scoring in Words, Math or Arcade earns experience. Open Player Progress to see your level and claim three daily quests for coins and Gem charges.",
            "Choose Tile Skins or Word Trails in Board Styles. Reach worlds or earn player levels for finishes, trade creature keepsakes for trails with matching word bursts, and earn every star in a world for its gold dice."),
        HowToPlayBlock.Heading("Endless"),
        HowToPlayBlock.Paragraph("Endless is one board and a clock that words add time to, with every wave running it faster. Play until the clock runs out; the Arcade hub keeps your best score and your longest run."),
        HowToPlayBlock.Heading("Boss Rush and Weekly Gauntlet"),
        HowToPlayBlock.Paragraph("Clear a world to add its boss to Boss Rush. Fight the bosses back to back with your loadout. The Weekly Gauntlet offers the same three seeded stages to everyone for one week, starting Monday UTC. Consumables stay in the bank. The Arcade hub keeps your local weekly standings, and you can copy your result."),
        HowToPlayBlock.Heading("Spell-Words and Tileopedia"),
        HowToPlayBlock.Paragraph("A spell is a normal word with an extra effect. BLAZE thaws ice, PRUNE cuts vines, DRAIN lowers floodwater and FROST freezes the clock once per board. Open Spellbook beside the board to see which spells you have cast in this world. Open Tileopedia from the hub or pause menu to look up every spell, tile, weather event or boss. Replaying the introductory cards preserves your discovery record."),
        HowToPlayBlock.Heading("Combo and Fever"),
        HowToPlayBlock.Bullets(
            "Quick words fill the combo meter, which multiplies their points up to ×3. It cools while you pause between words, and a trace that isn't a word costs two steps.",
            "A word of 7 letters or more, or a full combo meter, starts Fever: double points for 10 seconds."),
        HowToPlayBlock.Heading("Special Tiles"),
        HowToPlayBlock.Bullets(
            "Gold tiles double the points of a word that uses them.",
            "Wildcards stand for whichever letter makes your best word, and show it as they burst.",
            "Clocks and Pearls add time. Coins add to your winnings, Gems charge a consumable and Fire Opals triple a word's points.",
            "Trace words beside ice and vines to clear them. Use bombs in a word before they explode. Keep an eye on spinners, fading letters, chains and the board-turn warning.",
            "Weather can change which tiles are available. Words of five letters or more drain a row during a flood, and a charged lightning tile strikes other tiles with its letter.",
            "The first time you meet a new mechanic, its intro card explains how to handle it."),
        HowToPlayBlock.Heading("Coins and the Shop"),
        HowToPlayBlock.Bullets(
            "Three stars on a level earn 30 coins, and Endless earns a coin for every 500 points. A new player starts with 100 coins.",
            "Between levels, the shop sells consumables, one of them at a discount each time. Your bank holds up to five of each."),
        HowToPlayBlock.Heading("Consumables"),
        HowToPlayBlock.Paragraph("A level takes three consumables from your bank into its slots. Use one with a click, or with the keys 1, 2 and 3: one use for each press. A consumable that would do nothing isn't used up."),
        HowToPlayBlock.Bullets(
            "Slow-mo: the clock runs at half speed for 15 seconds.",
            "Clock Freeze: the clock stops for 10 seconds.",
            "+15 s: adds 15 seconds to the clock.",
            "Shake: rolls every plain tile again.",
            "Hint: lights the path of the best word left.",
            "Torch melts ice. Shears cut vines. Defuse disarms bombs. Pump drains a flood.",
            "Anchor holds the board against a turn or gust. Wild, Swap, Hammer and Lightning Rod ask you to pick their targets on the board. Press Escape to cancel without spending one."),
    ];

    private static HowToPlayBlock[] Scoring() =>
    [
        HowToPlayBlock.Heading("Standard and Big Board"),
        HowToPlayBlock.Bullets(
            "3 or 4 letters: 1 point (Big Board's shortest word is 4 letters).",
            "5 letters: 2 points.",
            "6 letters: 3 points.",
            "7 letters: 5 points.",
            "8 letters or more: 11 points."),
        HowToPlayBlock.Heading("Super Board"),
        HowToPlayBlock.Bullets(
            "4 letters: 1 point.",
            "5 letters: 2 points.",
            "6 letters: 3 points.",
            "7 letters: 5 points.",
            "8 letters: 11 points.",
            "9 letters or more: 2 points a letter."),
        HowToPlayBlock.Paragraph("In the Arcade, a word's points are multiplied by the combo meter and by Fever, and doubled when it uses a gold tile."),
    ];

    private void Select(HowToPlaySectionViewModel section)
    {
        foreach (HowToPlaySectionViewModel each in Sections)
        {
            each.IsSelected = ReferenceEquals(each, section);
        }

        Selected = section;
    }

    private void ReplayTutorial()
    {
        _onboarding?.Request(null, TutorialReturn.HowToPlay);
        _navigation.NavigateTo<TutorialViewModel>();
    }

    private void OnBack()
    {
        _navigation.NavigateTo<MainMenuViewModel>();
    }
}
