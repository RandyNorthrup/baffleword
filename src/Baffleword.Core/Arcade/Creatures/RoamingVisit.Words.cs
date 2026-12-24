// <copyright file="RoamingVisit.Words.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

using Baffleword.Core.Achievements;

/// <summary>Word-native counterplay for announced creature actions.</summary>
public sealed partial class RoamingVisit
{
    private static readonly HashSet<string> _slothFoods = new(StringComparer.Ordinal)
    {
        "LEAF", "LEAVES", "FIG", "FIGS", "MANGO", "MANGOES", "BERRY", "BERRIES", "GUAVA", "APPLE", "APPLES", "PEAR", "PEARS", "BANANA", "BUD", "BUDS",
    };

    private int _creditedSeconds;

    /// <summary>Accounts for time spent with a sloth, including a stage ending during its visit.</summary>
    /// <returns>New seconds and the longest uninterrupted visit so far.</returns>
    public IReadOnlyList<ArcadeCounterEvent> CollectSlothTime()
    {
        if (!IsSlowing)
        {
            return [];
        }

        int duration = Math.Max(0, (int)(_time - _arrived - 2));
        int delta = duration - _creditedSeconds;
        _creditedSeconds = duration;
        return delta > 0 ? [Total("sloth.seconds-on-board", delta), new("sloth.longest-visit-seconds", CounterKind.Best, duration)] : [];
    }

    /// <summary>Resolves the counterplay of an accepted word.</summary>
    /// <param name="word">Accepted spelling.</param>
    /// <param name="path">The traced squares.</param>
    /// <param name="board">The live board.</param>
    /// <param name="timer">The stage timer.</param>
    /// <returns>Rewards and feedback.</returns>
    internal IReadOnlyList<VisitNotice> Accept(string word, IReadOnlyList<TilePosition> path, ArcadeBoard board, ArcadeTimer timer)
    {
        var notices = new List<VisitNotice>();
        int flames = path.Count(square => _flames.Remove(board.TileAt(square).Id));
        if (flames > 0)
        {
            notices.Add(new VisitNotice(RoamingCreature.Find("dragon")!, Phase, "Flame word!") { Number = ++_number, Points = 100 * flames });
        }

        if (word is "WATER" or "DOUSE")
        {
            _flames.Clear();
        }

        if (Creature is null || Phase == VisitPhase.Leaving || (Creature.Family != "dragon" && Phase is not (VisitPhase.Active or VisitPhase.Approach)))
        {
            return notices;
        }

        if ((Creature.Family, word) is ("dragon", "DRAGON") or ("sloth", "SLOTH"))
        {
            notices.Add(Notice($"The {Creature.Family} heard its name") with { Counters = [Total(Creature.Family + ".word-spelled")] });
        }

        bool through = path.Contains(Position);
        switch (Creature.Family)
        {
            case "dragon":
                _health -= word.Length >= 6 ? 2 : 1;
                if (Phase == VisitPhase.Active && word.Length >= 7)
                {
                    _attacks++;
                    Phase = VisitPhase.Staggered;
                    _due = _time + 2;
                    _marks.Clear();
                    Revision++;
                    _health -= 2;
                    notices.Add(Notice("Breath interrupted!") with { Hit = true, Points = 250, Counters = [Total("dragon.breaths-interrupted")] });
                }
                else if (_health > 0)
                {
                    notices.Add(Notice("Dragon hit") with { Hit = true });
                }

                if (_health <= 0)
                {
                    Reward(board, notices, "Dragon driven off", 400, 8, [Total("dragon.driven-off"), Total("dragon.scales-collected")]);
                }

                break;
            case "panther" when through:
                Reward(board, notices, "Panther spotted", 220, 4, [Total("panther.spotted"), Total("panther.driven-off")]);
                break;
            case "panther" when word == "LIGHT":
                Reveal(notices);
                break;
            case "mole" when Phase == VisitPhase.Active && path.Any(p => p.IsAdjacentTo(Position)):
                Reward(board, notices, "Mole bonked · letter returned", 180, 6, [Total("mole.bonked")]);
                break;
            case "spider" when board.Bridge is { } bridge && Crossed(path, bridge):
                Reward(board, notices, "Silk bridge crossed", 220, 3, [Total("spider.bridges-used")]);
                break;
            case "spider" when path.Any(square => board.TileAt(square).Has("web")):
                notices.Add(Notice("Silk loosened") with { Hit = true });
                break;
            case "sloth" when IsSlowing && _slothFoods.Contains(word):
                _due += 5;
                notices.Add(Notice("Sloth fed · five more seconds") with { Points = 100, Coins = 3, Relics = 1, Counters = [Total("sloth.fed")] });
                break;
            case "monkey" when through:
                Reward(board, notices, "Monkey caught", 140, 5, [Total("monkey.caught")]);
                break;
            case "snake" when Phase == VisitPhase.Active:
            case "toucan" when Phase == VisitPhase.Active:
                int used = _marks.RemoveAll(path.Contains);
                if (used > 0)
                {
                    bool fruit = Creature.Family == "toucan";
                    if (fruit)
                    {
                        timer.Add(TimeSpan.FromSeconds(3 * used));
                    }

                    notices.Add(Notice(fruit ? "Fruit collected · extra time" : "Coils loosened") with
                    {
                        Points = 80 * used,
                        Relics = fruit ? used : 0,
                        Counters = [Total(fruit ? "toucan.fruit-used" : "snake.tiles-freed", used)],
                    });
                    if (_marks.Count == 0)
                    {
                        Reward(board, notices, fruit ? "Orchard cleared" : "Snake released", 150, 3, []);
                    }
                }

                break;
            case "ants" when through:
                Reward(board, notices, "March blocked", 150, 4, [Total("ants.marches-stopped")]);
                break;
            case "raccoon" when through:
                Reward(board, notices, "Thief tripped", 160, 2 * (2 + _loot), [Total("thief.tripped")]);
                notices[^1] = notices[^1] with { ReturnedGems = 2 * _stolenGems };
                break;
            case "yeti" when word.Length >= 5:
                Reward(board, notices, "Yeti stumbled", 180, 2, [], charge: true);
                break;
            case "sandworm" when word == "QUAKE" || (Phase == VisitPhase.Active && path.Count(_marks.Contains) >= 2):
                Reward(board, notices, "Sandworm turned back", 220, 4, []);
                break;
            case "golem":
                _health -= word.Length >= 5 ? 2 : 1;
                if (_health <= 0)
                {
                    Reward(board, notices, "Golem disarmed", 240, 5, []);
                }

                break;
            case "bats" when word == "LIGHT":
                Reward(board, notices, "Bats dispersed", 180, 3, [Total("spells.counters")]);
                break;
            case "ufo" when through:
                Reward(board, notices, "Tractor beam interrupted", 200, 4, []);
                break;
            case "phoenix" when Phase == VisitPhase.Active && path.Any(_marks.Contains):
                Reward(board, notices, "Reborn gold collected", 160, 3, []);
                break;
            case "fairy" when through:
                Reward(board, notices, "Wish granted", 170, 2, [Total("fairy.caught")], charge: true);
                break;
            case "owl" when Phase == VisitPhase.Active && through:
                Reward(board, notices, "Owl plume collected", 130, 2, []);
                break;
        }

        return notices;
    }

    /// <summary>Applies a consumable to a visitor.</summary>
    /// <param name="id">Consumable id.</param>
    /// <param name="board">The live board.</param>
    /// <returns>Encounter feedback.</returns>
    internal IReadOnlyList<VisitNotice> UseTool(string id, ArcadeBoard board)
    {
        var notices = new List<VisitNotice>();
        if (id == "lantern" && Creature?.Family == "bats")
        {
            Reward(board, notices, "The lantern scattered the bats", 150, 2, []);
        }
        else if (id is "torch" or "lantern" && Creature?.Family == "panther")
        {
            Reveal(notices);
        }

        return notices;
    }

    /// <summary>Ends a sloth visit when an adjacent bomb explodes.</summary>
    /// <param name="board">The live board.</param>
    /// <param name="effects">Applied tile effects.</param>
    /// <param name="notices">Receives exit feedback.</param>
    internal void FrightenSloth(ArcadeBoard board, IReadOnlyList<AppliedModifierEffect> effects, List<VisitNotice> notices)
    {
        if (IsSlowing && effects.Any(effect => effect.Applied && effect.Effect is BombExplodedEffect && (effect.Source == Position || effect.Source.IsAdjacentTo(Position))))
        {
            Leave(board, notices, "The startled sloth climbed away.");
        }
    }

    /// <summary>A nearby dragon breath startles a visiting sloth.</summary>
    /// <param name="board">Live board.</param>
    /// <param name="fire">Actual flame squares.</param>
    /// <param name="notices">Receives exit feedback.</param>
    internal void FrightenWithFire(ArcadeBoard board, IReadOnlyList<TilePosition> fire, List<VisitNotice> notices)
    {
        if (IsSlowing && fire.Any(square => square == Position || square.IsAdjacentTo(Position)))
        {
            Leave(board, notices, "The sloth climbed away from the fire.");
        }
    }

    private static bool Crossed(IReadOnlyList<TilePosition> path, (TilePosition First, TilePosition Second) bridge)
    {
        for (int i = 1; i < path.Count; i++)
        {
            if ((path[i - 1] == bridge.First && path[i] == bridge.Second) || (path[i - 1] == bridge.Second && path[i] == bridge.First))
            {
                return true;
            }
        }

        return false;
    }

    private void Reveal(List<VisitNotice> notices)
    {
        if (!_revealed)
        {
            _revealed = true;
            _due += 3;
            notices.Add(Notice("Panther revealed · trace its space"));
        }
    }

    private void Reward(ArcadeBoard board, List<VisitNotice> notices, string message, int points, int coins, IReadOnlyList<ArcadeCounterEvent> counters, bool charge = false)
    {
        Leave(board, notices, message);
        VisitNotice last = notices[^1];
        notices[^1] = last with { Points = points, Coins = coins, Relics = Creature!.Relic is null ? 0 : 1, Charge = charge, Counters = [.. last.Counters, .. counters] };
    }

    private void Leave(ArcadeBoard board, List<VisitNotice> notices, string message)
    {
        foreach (TilePosition square in _occupied)
        {
            board.SetCover(square, false);
        }

        _occupied.Clear();
        if (Creature?.Family == "spider")
        {
            board.Bridge = null;
        }

        var counters = new List<ArcadeCounterEvent>(CollectSlothTime());
        _marks.Clear();
        Phase = VisitPhase.Leaving;
        _due = _time + 1.25;
        if (Creature!.Family == "dragon" && _burned == 0)
        {
            counters.Add(Total("dragon.fireproof-survivals"));
        }

        notices.Add(Notice(message) with { Counters = counters });
    }
}
