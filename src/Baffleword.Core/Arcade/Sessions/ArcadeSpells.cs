// <copyright file="ArcadeSpells.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>Elemental counterwords and their effects on an active Arcade board.</summary>
internal sealed class ArcadeSpells
{
    private readonly HashSet<string> _used = new(StringComparer.Ordinal);
    private bool _frozeClock;

    /// <summary>Applies a word's elemental effect to the board or clock.</summary>
    /// <param name="word">The accepted word.</param>
    /// <param name="path">The word's squares.</param>
    /// <param name="board">Current board.</param>
    /// <param name="weather">Scheduled weather.</param>
    /// <param name="timer">Active clock.</param>
    /// <param name="random">Round's seeded effect stream.</param>
    /// <param name="changes">Changes for the session to apply.</param>
    /// <returns>The cast or null for ordinary words.</returns>
    public SpellCast? Cast(string word, IReadOnlyList<TilePosition> path, ArcadeBoard board, WeatherDirector weather, ArcadeTimer timer, Core.Random.IRandomSource random, List<ModifierEffect> changes)
    {
        string? element = Element(word);
        if (element is null)
        {
            return null;
        }

        bool countered = false;
        string message = element;
        IEnumerable<TilePosition> nearby = path.SelectMany(board.NeighborsOf).Distinct().Except(path);
        switch (element)
        {
            case "Fire":
                Clear(word == "BLAZE" ? board.Positions : nearby, FrozenModifier.ModifierId);
                break;
            case "Water":
                Clear(nearby, LavaModifier.ModifierId, BurningModifier.ModifierId, FlamingModifier.ModifierId, BombModifier.ModifierId);
                break;
            case "Nature":
                Clear(nearby, VineModifier.ModifierId, "thorn-vine");
                break;
            case "Blast":
                TilePosition? bomb = board.Positions.Where(p => board.TileAt(p).Has(BombModifier.ModifierId) && !path.Contains(p))
                    .OrderBy(p => path.Min(tile => Math.Abs(tile.Row - p.Row) + Math.Abs(tile.Column - p.Column))).Cast<TilePosition?>().FirstOrDefault();
                if (bomb is { } square)
                {
                    changes.Add(new ClearModifierEffect(square));
                    changes.Add(new ScoreBonusEffect(150));
                }

                break;
            case "Drain":
                if (board.WaterRows > 0)
                {
                    changes.Add(new WaterChangedEffect(board.WaterRows, board.WaterRows - 1, board.Rows - 1));
                }

                break;
            case "Cool":
                countered = weather.CancelNext(WeatherKind.Heatwave, activeOnly: true);
                break;
            case "Brace":
                countered = weather.CancelNext(WeatherKind.Earthquake);
                break;
            case "Air":
                bool tornadoStopped = weather.CancelNext(WeatherKind.Tornado);
                countered = weather.CancelNext(WeatherKind.WindGust) || tornadoStopped;
                message = countered ? "Gust canceled" : "Calm";
                break;
            case "Light":
                bool powerRestored = weather.CancelNext(WeatherKind.PowerSurge, activeOnly: true);
                countered = weather.CancelNext(WeatherKind.Eclipse, activeOnly: true) || powerRestored;
                Clear(board.Positions, "curse", "ink", "canopy", "fog");
                break;
            case "Frost" when !_frozeClock:
                timer.Freeze(TimeSpan.FromSeconds(3));
                _frozeClock = true;
                message = "Clock frozen";
                break;
            case "Gold":
                TilePosition[] plain = [.. board.Positions.Where(p => !path.Contains(p) && TileFaces.IsPlain(board.TileAt(p)))];
                if (plain.Length > 0)
                {
                    changes.Add(new PlaceModifierEffect(plain[random.NextInt(plain.Length)], GoldModifier.ModifierId));
                }

                break;
            default:
                break;
        }

        return new SpellCast(word, element, message, _used.Add(word), countered);

        void Clear(IEnumerable<TilePosition> positions, params string[] ids)
        {
            foreach (TilePosition p in positions.Where(p => ids.Contains(board.TileAt(p).Modifier?.Id, StringComparer.Ordinal)))
            {
                changes.Add(new ClearModifierEffect(p));
            }
        }
    }

    private static string? Element(string word) => word switch
    {
        "FIRE" or "BURN" or "BLAZE" or "HEAT" => "Fire",
        "WATER" or "DOUSE" or "RAIN" => "Water",
        "PRUNE" or "CHOP" or "SHEAR" => "Nature",
        "BOOM" or "BLAST" => "Blast",
        "DRAIN" or "DRY" => "Drain",
        "COOL" => "Cool",
        "BRACE" => "Brace",
        "CALM" or "STILL" => "Air",
        "LIGHT" or "GLOW" or "SUN" or "POWER" => "Light",
        "FREEZE" or "FROST" => "Frost",
        "GOLD" or "RICH" => "Gold",
        _ => null,
    };
}
