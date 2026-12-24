// <copyright file="SpritePool.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using SkiaSharp;

/// <summary>
/// The sprite sheets playing in the world, in the order they started (later ones draw on top). Each step it launches
/// the coins of one-shots that crossed their release marker, lands flights that arrived (with a sparkle at both ends)
/// and drops what finished. Fixed capacity, so it never allocates; an instance past capacity is dropped.
/// </summary>
internal sealed class SpritePool
{
    /// <summary>The gap between coins launched together, in seconds.</summary>
    public const double LaunchStagger = CoinsFlownCommand.LaunchStagger;

    /// <summary>How long a coin's flight lasts, in seconds.</summary>
    public const double FlightSeconds = CoinsFlownCommand.FlightSeconds;

    /// <summary>The most coins one collection draws flying.</summary>
    public const int MaximumFlights = CoinsFlownCommand.MaximumFlights;

    // A flight's arc rises above the straight line by this share of its length.
    private const float ArcLift = 0.35f;

    // A sparkle is sized from this share of the tile.
    private const float SparkleUnit = 0.6f;

    private readonly SpriteInstance[] _items;
    private int _count;

    /// <summary>
    /// Initializes a new instance of the <see cref="SpritePool"/> class.
    /// </summary>
    /// <param name="capacity">The most instances at once.</param>
    public SpritePool(int capacity)
    {
        _items = new SpriteInstance[capacity];
    }

    /// <summary>Gets the number of playing instances.</summary>
    public int Count => _count;

    /// <summary>Gets the playing instances, in start order.</summary>
    public ReadOnlySpan<SpriteInstance> Active => _items.AsSpan(0, _count);

    /// <summary>
    /// Gets where a flight is at a moment along its arc.
    /// </summary>
    /// <param name="flight">The flight.</param>
    /// <param name="progress">How far through it, from 0 to 1 (already eased).</param>
    /// <returns>The coin's center.</returns>
    public static SKPoint FlightPoint(in SpriteInstance flight, float progress)
    {
        float t = Math.Clamp(progress, 0f, 1f);
        float u = 1f - t;
        return new SKPoint(
            (u * u * flight.From.X) + (2f * u * t * flight.Control.X) + (t * t * flight.Target.X),
            (u * u * flight.From.Y) + (2f * u * t * flight.Control.Y) + (t * t * flight.Target.Y));
    }

    /// <summary>
    /// Gets the arc control point of a flight between two points: above the middle of the straight line, but never so
    /// high that the arc leaves the top of the layer (y = 0) when both ends are on it.
    /// </summary>
    /// <param name="from">The start.</param>
    /// <param name="to">The end.</param>
    /// <returns>The control point.</returns>
    public static SKPoint ArcControl(SKPoint from, SKPoint to)
    {
        float length = SKPoint.Distance(from, to);
        float lift = Math.Min(from.Y, to.Y) - (length * ArcLift);
        if (from.Y >= 0f && to.Y >= 0f)
        {
            // A quadratic from y0 through control c to y2 peaks at (y0·y2 − c²) / (y0 − 2c + y2); it peaks exactly on
            // y = 0 when c = −√(y0·y2), so a control no higher than that keeps the whole arc on the layer.
            lift = Math.Max(lift, -MathF.Sqrt(from.Y * to.Y));
        }

        return new SKPoint((from.X + to.X) / 2f, lift);
    }

    /// <summary>
    /// Starts an instance.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <returns><see langword="false"/> when the pool is full and the instance was dropped.</returns>
    public bool Add(in SpriteInstance instance)
    {
        if (_count == _items.Length)
        {
            return false;
        }

        _items[_count++] = instance;
        return true;
    }

    /// <summary>
    /// Advances every instance to a world time: launches, landings and finished one-shots.
    /// </summary>
    /// <param name="world">The world, for the sparkles.</param>
    /// <param name="time">The world time.</param>
    public void Update(FxWorld world, double time)
    {
        int alive = _count;
        for (int i = 0; i < alive; i++)
        {
            ref SpriteInstance item = ref _items[i];
            double elapsed = time - item.Start;
            if (item.IsFlight)
            {
                continue;
            }

            if (item.Launches > 0 && item.FlightSheet is not null && item.FlightTimeline is not null
                && (item.Timeline.Crossed(item.Previous < 0 ? null : TimeSpan.FromSeconds(item.Previous), TimeSpan.FromSeconds(Math.Max(0, elapsed))) & SpriteMarkers.Release) != 0)
            {
                Launch(world, ref item, time);
            }

            item.Previous = Math.Max(0, elapsed);
        }

        int kept = 0;
        for (int i = 0; i < _count; i++)
        {
            ref SpriteInstance item = ref _items[i];
            double elapsed = time - item.Start;
            bool done = item.IsFlight ? elapsed >= item.Duration : elapsed >= 0 && item.Timeline.IsFinished(TimeSpan.FromSeconds(elapsed));
            if (done && item.IsFlight && item.Sparkle is not null)
            {
                world.PlayAtPoint(item.Sparkle, new FxPoint(item.Target.X, item.Target.Y), item.Unit * SparkleUnit);
            }

            if (!done)
            {
                _items[kept++] = item;
            }
        }

        Array.Clear(_items, kept, _count - kept);
        _count = kept;
    }

    /// <summary>
    /// Stops every instance.
    /// </summary>
    public void Clear()
    {
        Array.Clear(_items, 0, _count);
        _count = 0;
    }

    /// <summary>
    /// Launches coins from a point: a sparkle there, then up to <see cref="MaximumFlights"/> coins one after another
    /// along an arc to the target, the last one sparkling where it lands.
    /// </summary>
    /// <param name="world">The world, for the sparkle.</param>
    /// <param name="flight">How the coins fly: the sheet, its clip and where in it they start, the start, target, tile
    /// unit, scale and sparkle.</param>
    /// <param name="coins">How many coins.</param>
    /// <param name="time">The world time they launch.</param>
    public void Launch(FxWorld world, in SpriteInstance flight, int coins, double time)
    {
        if (flight.Sparkle is not null)
        {
            world.PlayAtPoint(flight.Sparkle, new FxPoint(flight.From.X, flight.From.Y), flight.Unit * SparkleUnit);
        }

        int flights = Math.Min(coins, MaximumFlights);
        for (int i = 0; i < flights; i++)
        {
            var coin = new SpriteInstance
            {
                Sheet = flight.Sheet,
                Timeline = flight.Timeline,
                Start = time + (i * LaunchStagger),
                Previous = -1,
                IsFlight = true,
                From = flight.From,
                Control = ArcControl(flight.From, flight.Target),
                Target = flight.Target,
                Duration = FlightSeconds,
                Unit = flight.Unit,
                Scale = flight.Scale,
                ClipOffset = flight.ClipOffset,
                Sparkle = i == flights - 1 ? flight.Sparkle : null,
            };
            Add(in coin);
        }
    }

    private void Launch(FxWorld world, ref SpriteInstance source, double time)
    {
        int coins = source.Launches;
        source.Launches = 0;
        var flight = new SpriteInstance
        {
            Sheet = source.FlightSheet!,
            Timeline = source.FlightTimeline!,
            From = source.From,
            Target = source.Target,
            Unit = source.Unit,
            Scale = source.Scale,
            ClipOffset = source.ClipOffset,
            Sparkle = source.Sparkle,
        };
        Launch(world, in flight, coins, time);
    }
}
