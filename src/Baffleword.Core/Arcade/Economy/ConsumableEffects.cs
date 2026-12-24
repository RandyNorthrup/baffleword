// <copyright file="ConsumableEffects.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Core.Arcade;

/// <summary>
/// Applies a consumable to a session in play: Slow-mo slows the clock, Clock Freeze stops it, +15 s
/// adds time (Endless keeps its maximum), Shake rolls every plain tile again and Hint lights the best word left. Nothing
/// applies once the session is over, a Hint with no word left applies nothing, and neither does +15 s on a clock at its
/// maximum, Slow-mo while a slow is on, Clock Freeze while the clock is frozen, or a Hint while the last one is still lit
/// (<see cref="ArcadeSession.LitHint"/>); then the caller keeps the consumable.
/// </summary>
public static class ConsumableEffects
{
    /// <summary>
    /// Uses a consumable.
    /// </summary>
    /// <param name="session">The session in play.</param>
    /// <param name="consumable">The consumable.</param>
    /// <returns>What it did.</returns>
    public static ConsumableUse Apply(ArcadeSession session, ConsumableDefinition consumable) => Apply(session, consumable, []);

    /// <summary>
    /// Uses a consumable on a session, with the tiles picked for a targeted one (<see cref="ConsumableTarget"/>). A
    /// targeted consumable without picks is refused when it has nothing to take, and otherwise asks for them
    /// (<see cref="ConsumableUseStatus.NeedsTargets"/>); with picks it checks them again, since play went on while the
    /// player picked, and is refused (<see cref="ConsumableUseStatus.TargetGone"/>) when one can no longer be taken.
    /// </summary>
    /// <param name="session">The session.</param>
    /// <param name="consumable">The consumable.</param>
    /// <param name="picks">The squares picked, in order; none for a consumable that takes none.</param>
    /// <returns>What happened; a consumable is spent only when it was used.</returns>
    public static ConsumableUse Apply(ArcadeSession session, ConsumableDefinition consumable, IReadOnlyList<TilePosition> picks)
    {
        ConsumableUse use = Use(session, consumable, picks);
        if (use.Status == ConsumableUseStatus.Used)
        {
            session.CountConsumableUsed();
        }

        return use;
    }

    private static ConsumableUse Use(ArcadeSession session, ConsumableDefinition consumable, IReadOnlyList<TilePosition> picks)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(consumable);
        ArgumentNullException.ThrowIfNull(picks);
        if (session.IsOver)
        {
            return Refused(consumable, ConsumableUseStatus.SessionOver);
        }

        if (consumable.Kind == ConsumableKind.ExtraLife)
        {
            return Refused(consumable, ConsumableUseStatus.NotInPlay);
        }

        if (ConsumableTarget.IsTargeted(consumable.Kind))
        {
            return ApplyTargeted(session, consumable, picks);
        }

        switch (consumable.Kind)
        {
            case ConsumableKind.SlowMo:
                if (session.Timer.SlowRemaining > TimeSpan.Zero)
                {
                    return Refused(consumable, ConsumableUseStatus.AlreadyRunning);
                }

                session.Timer.Slow(consumable.Duration);
                break;
            case ConsumableKind.ClockFreeze:
                if (session.Timer.IsFrozen)
                {
                    return Refused(consumable, ConsumableUseStatus.AlreadyRunning);
                }

                session.Timer.Freeze(consumable.Duration);
                break;
            case ConsumableKind.AddTime:
                return session.Timer.MaximumTime is { } maximum && session.Timer.Remaining >= maximum
                    ? Refused(consumable, ConsumableUseStatus.ClockFull)
                    : new ConsumableUse { Consumable = consumable, Status = ConsumableUseStatus.Used, TimeAdded = session.Timer.Add(consumable.Duration) };
            case ConsumableKind.Shake:
                return new ConsumableUse { Consumable = consumable, Status = ConsumableUseStatus.Used, Shake = session.Shake() };
            case ConsumableKind.Hint:
                if (session.LitHint is not null)
                {
                    return Refused(consumable, ConsumableUseStatus.HintStillLit);
                }

                return session.LightHint() is { } hint
                    ? new ConsumableUse { Consumable = consumable, Status = ConsumableUseStatus.Used, Hint = hint }
                    : Refused(consumable, ConsumableUseStatus.NothingToHint);
            case ConsumableKind.MeltIce:
                ConsumableUse melt = Clear(session, consumable, FrozenModifier.ModifierId);
                IReadOnlyList<VisitNotice> reveal = session.VisitTool("torch");
                return reveal.Count == 0 ? melt : melt with { Status = ConsumableUseStatus.Used, Visits = reveal };
            case ConsumableKind.Lantern:
                if (session.LanternLit)
                {
                    return Refused(consumable, ConsumableUseStatus.AlreadyRunning);
                }

                return new ConsumableUse { Consumable = consumable, Status = ConsumableUseStatus.Used, Visits = session.LightLantern() };
            case ConsumableKind.Brace:
                if (!session.BraceForQuake())
                {
                    return Refused(consumable, ConsumableUseStatus.NothingToClear);
                }

                break;
            case ConsumableKind.Vacuum:
                if (!session.VacuumSand())
                {
                    return Refused(consumable, ConsumableUseStatus.NothingToClear);
                }

                break;
            case ConsumableKind.Remote:
                return session.TuneTelevisions() > 0 ? new ConsumableUse { Consumable = consumable, Status = ConsumableUseStatus.Used } : Refused(consumable, ConsumableUseStatus.NothingToClear);
            case ConsumableKind.Shield:
                if (!session.ArmShield())
                {
                    return Refused(consumable, session.ShieldReady ? ConsumableUseStatus.AlreadyRunning : ConsumableUseStatus.NothingToClear);
                }

                break;
            case ConsumableKind.CutVines:
                return Clear(session, consumable, VineModifier.ModifierId, "thorn-vine");
            case ConsumableKind.DefuseBombs:
                return Clear(session, consumable, BombModifier.ModifierId);
            case ConsumableKind.DrainWater:
                return session.DrainWater() is { } drained
                    ? new ConsumableUse { Consumable = consumable, Status = ConsumableUseStatus.Used, Drained = drained }
                    : Refused(consumable, ConsumableUseStatus.NothingToClear);
            case ConsumableKind.Anchor:
                if (!session.Anchor(consumable.Duration))
                {
                    return Refused(consumable, ConsumableUseStatus.AlreadyRunning);
                }

                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(consumable), consumable.Kind, "Unknown consumable effect.");
        }

        return new ConsumableUse { Consumable = consumable, Status = ConsumableUseStatus.Used };
    }

    private static ConsumableUse ApplyTargeted(ArcadeSession session, ConsumableDefinition consumable, IReadOnlyList<TilePosition> picks)
    {
        if (consumable.Kind == ConsumableKind.LightningRod && session.LightningRod is not null)
        {
            return Refused(consumable, ConsumableUseStatus.AlreadyRunning);
        }

        IReadOnlyList<TilePosition> candidates = ConsumableTarget.Candidates(session, consumable.Kind);
        if (picks.Count == 0)
        {
            return Refused(consumable, candidates.Count == 0 ? ConsumableUseStatus.NothingToPick : ConsumableUseStatus.NeedsTargets);
        }

        (int fewest, int most) = ConsumableTarget.PicksOf(consumable.Kind);
        if (picks.Count < fewest || picks.Count > most || picks.Distinct().Count() != picks.Count || !picks.All(candidates.Contains))
        {
            return Refused(consumable, ConsumableUseStatus.TargetGone);
        }

        var used = new ConsumableUse { Consumable = consumable, Status = ConsumableUseStatus.Used, Picked = [.. picks] };
        switch (consumable.Kind)
        {
            case ConsumableKind.Wild:
                session.MakeWild(picks[0]);
                return used;
            case ConsumableKind.Swap:
                return used with { Moves = session.SwapTiles(picks[0], picks[1]) };
            case ConsumableKind.Hammer:
                return used with { Cascade = session.Smash(picks[0]) };
            default:
                session.SetLightningRod(picks);
                return used;
        }
    }

    private static ConsumableUse Clear(ArcadeSession session, ConsumableDefinition consumable, params string[] modifierIds)
    {
        ClearedTiles cleared = session.ClearModifiers(modifierIds);
        return cleared.IsEmpty
            ? Refused(consumable, ConsumableUseStatus.NothingToClear)
            : new ConsumableUse { Consumable = consumable, Status = ConsumableUseStatus.Used, Cleared = cleared };
    }

    private static ConsumableUse Refused(ConsumableDefinition consumable, ConsumableUseStatus status) => new() { Consumable = consumable, Status = status };
}
