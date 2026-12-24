// <copyright file="FxEngine.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using System.Collections.Immutable;
using System.Diagnostics;
using SkiaSharp;

/// <summary>
/// The effects engine: commands in, frames out. It simulates in fixed 1/60 s steps with a seeded generator, so the
/// same seed and the same commands at the same steps render identical pixels; after warm-up its frame loop does not
/// allocate. Single-threaded: create and use it on one thread (the Avalonia render thread, or a test thread).
/// </summary>
public sealed class FxEngine : IDisposable
{
    /// <summary>The label used to warm the glyph cache and label rasters.</summary>
    public const string WarmupSampleText = "+0123456789";

    private const uint WarmupSeed = 0x57A2_7EEDu;
    private const int MinWordLength = 3;
    private const float WordLengthRange = 5f;

    private readonly FxEngineOptions _options;
    private readonly FxWorld _world;
    private readonly FxSceneRenderer _renderer;
    private FxWorld? _scratch;
    private FxEffectPreset? _equippedBurst;
    private FxQualityMode _qualityMode;
    private bool _reducedMotion;
    private bool _hasGpu;
    private bool _warmupRequested;
    private float _lastUnit;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="FxEngine"/> class with default options.
    /// </summary>
    public FxEngine()
        : this(new FxEngineOptions())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="FxEngine"/> class.
    /// </summary>
    /// <param name="options">The options.</param>
    public FxEngine(FxEngineOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
        Presets = options.Presets ?? ClassicPresets.CreateLibrary();
        Shaders = FxShaderLibrary.CreateDefault();
        _world = new FxWorld(options.Seed, options.ParticleCapacity);
        _renderer = new FxSceneRenderer(Shaders, options.ParticleCapacity, FxFonts.Display, options.Sprites, options.ParticleSheet);
        _qualityMode = options.Quality;
        _reducedMotion = options.ReducedMotion;
        _warmupRequested = options.WarmupOnFirstFrame;
        _lastUnit = options.DefaultUnitSize;
        RefreshPolicy();
    }

    /// <summary>Gets the registered presets.</summary>
    public FxPresetLibrary Presets { get; }

    /// <summary>Gets the registered shader effects; register more before rendering starts.</summary>
    public FxShaderLibrary Shaders { get; }

    /// <summary>Gets the fixed-step clock; set <see cref="FxClock.TimeScale"/> for slow motion.</summary>
    public FxClock Clock => _world.Clock;

    /// <summary>Gets the quality preference.</summary>
    public FxQualityMode QualityMode => _qualityMode;

    /// <summary>Gets the policy effects are played and drawn with.</summary>
    public FxRenderPolicy Policy => _world.Policy;

    /// <summary>Gets the number of live particles.</summary>
    public int ParticleCount => _world.Particles.Count;

    /// <summary>Gets the number of particles spawned since creation.</summary>
    public long ParticlesSpawned => _world.Particles.TotalSpawned;

    /// <summary>Gets the number of flash-layer particles spawned since creation.</summary>
    public long FlashParticlesSpawned => _world.FlashParticlesSpawned;

    /// <summary>Gets the number of running overlays, labels, sprites and trails.</summary>
    public int ActiveEffectCount => _world.Overlays.Count + _world.Texts.Count + _world.Sprites.Count + (_world.Trail.IsIdle ? 0 : 1)
        + (_world.GhostTrail.IsIdle ? 0 : 1);

    /// <summary>Gets the number of sprite sheets playing: one-shots over tiles and coins in flight.</summary>
    public int SpriteCount => _world.Sprites.Count;

    /// <summary>Gets the number of coins in flight (some may be waiting their turn to leave).</summary>
    public int FlyingCoinCount
    {
        get
        {
            int flying = 0;
            foreach (ref readonly SpriteInstance sprite in _world.Sprites.Active)
            {
                flying += sprite.IsFlight ? 1 : 0;
            }

            return flying;
        }
    }

    /// <summary>Gets the strongest hint glow at the current world time.</summary>
    public float CurrentHintGlow => _world.Overlays.MaxHintGlow(_world.Time);

    /// <summary>Gets the number of path points the hint ghost trail shows now; zero when it is not running.</summary>
    public int GhostTrailPointCount => _world.GhostTrail.IsIdle ? 0 : _world.GhostTrail.Count;

    /// <summary>Gets the hint ghost trail's opacity at the current world time.</summary>
    public float GhostTrailOpacity => _world.GhostTrail.Opacity(_world.Time);

    /// <summary>Gets the number of path points the selection trail shows now; zero when it is not running.</summary>
    public int TrailPointCount => _world.Trail.IsIdle ? 0 : _world.Trail.Count;

    /// <summary>Gets the screen-shake offset at the current world time.</summary>
    public ShakeSample CurrentShake => _world.Shake.Sample(_world.Time);

    /// <summary>Gets the largest tile head-shake offset at the current world time.</summary>
    public float CurrentWiggle => _world.Overlays.MaxWiggle(_world.Time);

    /// <summary>Gets the strongest flash opacity at the current world time.</summary>
    public float CurrentFlashAlpha => _world.Overlays.MaxFlashAlpha(_world.Time);

    /// <summary>Gets the flash scheduler, for diagnostics and tests.</summary>
    public FlashLimiter Flashes => _world.Flashes;

    /// <summary>Gets the effective world time scale (slow motion times hit-stop).</summary>
    public float CurrentTimeScale => _world.Clock.TimeScale * _world.HitStop.TimeScale;

    /// <summary>Gets the state of the seeded generator, which identifies the simulation's random history.</summary>
    public uint RandomState => _world.Random.State;

    /// <summary>Gets the number of cached shader instances.</summary>
    public int CachedShaderCount => _renderer.CachedShaders;

    /// <summary>Gets the report of the last warm-up, if any.</summary>
    public FxWarmupReport? LastWarmup { get; private set; }

    /// <summary>Gets a value indicating whether nothing is running or pending, so the host can stop ticking.</summary>
    public bool IsIdle => _world.IsIdle && !_warmupRequested;

    /// <summary>Gets the running ambience's first layer, or <see langword="null"/> when no ambience is set.</summary>
    public FxAmbientSpec? Ambient => _world.Ambient.Spec;

    /// <summary>Gets every running ambient layer; empty when no ambience is set.</summary>
    public ImmutableArray<FxAmbientSpec> AmbientLayers => _world.Ambient.Layers;

    /// <summary>Gets the colors the word trail is drawn in, or <see langword="null"/> for its preset's.</summary>
    public FxTrailColors? TrailColors => _world.TrailColors;

    /// <summary>Gets the sprite sheets playing, in start order, for tests to inspect.</summary>
    internal ReadOnlySpan<SpriteInstance> Sprites => _world.Sprites.Active;

    /// <summary>Gets the live particles, for tests and diagnostics.</summary>
    internal ReadOnlySpan<Particle> Particles => _world.Particles.Alive;

    /// <summary>
    /// Maps a word length to an effect intensity: 3 letters is 0, 8 or more is 1.
    /// </summary>
    /// <param name="wordLength">The number of letters.</param>
    /// <returns>The intensity in [0, 1].</returns>
    public static float IntensityForWordLength(int wordLength) => Ease.Clamp01((wordLength - MinWordLength) / WordLengthRange);

    /// <summary>
    /// Applies one command from the UI thread.
    /// </summary>
    /// <param name="command">The command.</param>
    public void Apply(FxCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        switch (command)
        {
            case TileSelectedCommand selected:
                PlayOnTile(_options.Bindings.TileSelected, selected.Tile);
                break;
            case PathUpdatedCommand path:
                UpdatePath(path);
                break;
            case WordAcceptedCommand accepted:
                PlayWord(_options.Bindings.WordAccepted, accepted.Tiles, IntensityForWordLength(accepted.WordLength), accepted: true);
                break;
            case WordRejectedCommand rejected:
                PlayWord(_options.Bindings.WordRejected, rejected.Tiles, 0f, accepted: false);
                break;
            case ScorePoppedCommand score:
                PopScore(score);
                break;
            case AchievementSparkleCommand sparkle:
                PlayAtPoint(_options.Bindings.AchievementSparkle, sparkle.Position, sparkle.UnitSize);
                break;
            case HintPulseCommand hint:
                // The glow pulse plays in the existing select-pop style: the pop first, the breathing glow over it.
                PlayOnTile(_options.Bindings.TileSelected, hint.Tile);
                PlayOnTile(_options.Bindings.HintPulse, hint.Tile);
                break;
            case HintTrailCommand trail:
                ShowGhostPath(trail);
                break;
            case TilesRevealedCommand revealed:
                PlayOnTiles(_options.Bindings.TilesRevealed, revealed.Tiles);
                break;
            case PresetPlayedCommand played:
                PlayOnTile(played.PresetId, played.Target);
                break;
            case SpritePlayedCommand sprite:
                PlaySprite(sprite);
                break;
            case CoinsFlownCommand coins:
                FlyCoins(coins);
                break;
            case SetAmbientCommand ambient:
                SetAmbient(ambient);
                break;
            case SetTrailColorsCommand trail:
                _world.TrailColors = trail.Colors;
                _equippedBurst = trail.Colors is { Finish: not TrailFinish.World } colors && Presets.TryGet(_options.Bindings.WordAccepted, out FxEffectPreset? burst)
                    ? StyleBurst(burst, colors)
                    : null;
                break;
            case SetQualityCommand quality:
                _qualityMode = quality.Mode;
                RefreshPolicy();
                break;
            case SetReducedMotionCommand motion:
                _reducedMotion = motion.IsEnabled;
                RefreshPolicy();
                break;
            case WarmupCommand:
                _warmupRequested = true;
                break;
            case ClearEffectsCommand:
                _world.Clear();
                break;
            default:
                break;
        }
    }

    /// <summary>
    /// Tells the engine whether the host canvas is GPU-backed; resolves <see cref="FxQualityMode.Auto"/>.
    /// <see cref="Render"/> calls this from its context, so hosts rarely need it.
    /// </summary>
    /// <param name="hasGpu">Whether a GPU context is available.</param>
    public void SetBackend(bool hasGpu)
    {
        if (hasGpu != _hasGpu)
        {
            _hasGpu = hasGpu;
            RefreshPolicy();
        }
    }

    /// <summary>
    /// Adds real elapsed time and runs the fixed steps that are due.
    /// </summary>
    /// <param name="realSeconds">Real time since the previous call.</param>
    /// <returns>The number of steps run.</returns>
    public int Advance(double realSeconds)
    {
        int steps = _world.Clock.Accumulate(realSeconds);
        for (int i = 0; i < steps; i++)
        {
            _world.Step();
        }

        return steps;
    }

    /// <summary>
    /// Runs exactly one fixed step, for deterministic tests and captures.
    /// </summary>
    public void Step() => _world.Step();

    /// <summary>
    /// Gets a box that holds every particle as it is drawn now, so a host that shows only particles can redraw just
    /// where they were and where they are.
    /// </summary>
    /// <param name="bounds">The box, in layer coordinates.</param>
    /// <returns><see langword="true"/> when any particle is drawn.</returns>
    public bool TryGetParticleBounds(out FxRect bounds) => _world.Particles.TryGetBounds(out bounds);

    /// <summary>
    /// Copies the box of every particle as it is drawn now, one per particle.
    /// </summary>
    /// <param name="destination">Receives the boxes, in layer coordinates.</param>
    /// <param name="count">The number of boxes copied.</param>
    /// <returns><see langword="false"/> when more particles are drawn than <paramref name="destination"/> holds.</returns>
    public bool TryCopyParticleBounds(Span<FxRect> destination, out int count) => _world.Particles.TryCopyBounds(destination, out count);

    /// <summary>
    /// Draws the current frame. Runs a pending warm-up first.
    /// </summary>
    /// <param name="canvas">The target canvas, in layer coordinates.</param>
    /// <param name="context">The render context of this frame.</param>
    public void Render(SKCanvas canvas, FxRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(context);
        ObjectDisposedException.ThrowIf(_disposed, this);
        SetBackend(context.HasGpu);
        if (_warmupRequested && context.Width >= 1f && context.Height >= 1f)
        {
            _warmupRequested = false;
            Warmup(context);
        }

        _renderer.Draw(canvas, _world, context);
    }

    /// <summary>
    /// Renders every registered preset once, offscreen at the target size on the host's backend, so that first use
    /// of an effect does not stall on shader compilation, pipeline creation, texture upload or glyph rasterization.
    /// It runs in a scratch world: the simulation (and therefore determinism) is untouched.
    /// </summary>
    /// <param name="context">The render context whose backend and size to warm.</param>
    /// <returns>The report.</returns>
    public FxWarmupReport Warmup(FxRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        ObjectDisposedException.ThrowIf(_disposed, this);
        var stopwatch = Stopwatch.StartNew();
        SetBackend(context.HasGpu);
        float scale = context.PixelScale;
        int width = Math.Max(1, (int)MathF.Ceiling(context.Width * scale));
        int height = Math.Max(1, (int)MathF.Ceiling(context.Height * scale));
        FxWorld scratch = _scratch ??= new FxWorld(WarmupSeed, _options.ParticleCapacity);
        scratch.SetPolicy(_world.Policy);
        ImmutableArray<FxEffectPreset> presets = Presets.All;
        ImmutableArray<string>.Builder ids = ImmutableArray.CreateBuilder<string>(presets.Length);
        ImmutableArray<string> sheets;
        int frames = 0;
        using (SKSurface surface = context.CreateOffscreen(width, height))
        {
            SKCanvas canvas = surface.Canvas;
            var center = new FxPoint(context.Width / 2f, context.Height / 2f);
            for (int i = 0; i < presets.Length; i++)
            {
                scratch.Clear();
                PlayForWarmup(scratch, presets[i], center);
                for (int step = 0; step < _options.WarmupSteps; step++)
                {
                    scratch.Step();
                }

                canvas.Clear(SKColors.Transparent);
                int save = canvas.Save();
                canvas.Scale(scale);
                _renderer.Draw(canvas, scratch, context);
                canvas.RestoreToCount(save);
                ids.Add(presets[i].Id);
                frames++;
            }

            sheets = WarmSprites(canvas, context);
            (context.Gpu as GRContext)?.Flush();
        }

        scratch.Clear();
        LastWarmup = new FxWarmupReport(ids.DrainToImmutable(), width, height, context.HasGpu, frames, stopwatch.Elapsed) { SpriteSheets = sheets };
        return LastWarmup;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _renderer.Dispose();
        Shaders.Dispose();
    }

    private static SKRect ToSkia(FxRect rect) => new(rect.X, rect.Y, rect.Right, rect.Bottom);

    private static FxEffectPreset StyleBurst(FxEffectPreset preset, FxTrailColors colors)
    {
        var ramp = new ColorRamp(new FxColorStop(0, colors.Core), new FxColorStop(0.35f, colors.Glow), new FxColorStop(0.7f, colors.Body), new FxColorStop(1, colors.Body.WithAlpha(0)));
        ParticleSprite fleck = colors.Finish switch
        {
            TrailFinish.Frost or TrailFinish.Starlight => ParticleSprite.Twinkle,
            TrailFinish.Storm or TrailFinish.Claws => ParticleSprite.Streak,
            TrailFinish.Leaves or TrailFinish.Scales => ParticleSprite.Confetti,
            TrailFinish.Silk => ParticleSprite.Ring,
            TrailFinish.Prism => ParticleSprite.Star,
            _ => ParticleSprite.Glow,
        };
        return preset with
        {
            Overlay = preset.Overlay with { Color = colors.Body, AccentColor = colors.Glow, FlashColor = colors.Core },
            Emitters = [.. preset.Emitters.Select(e => e with { Sprite = fleck, Ramp = ramp, RampVariants = [] })],
        };
    }

    private void PlayForWarmup(FxWorld world, FxEffectPreset preset, FxPoint center)
    {
        float unit = _lastUnit;
        float half = unit / 2f;
        if (preset.Ambient is not null)
        {
            // The scratch world is cleared after each preset, which stops the ambience again.
            world.Ambient.Start(preset.Ambient, new FxRect(0f, 0f, center.X * 2f, center.Y * 2f));
            return;
        }

        if (preset.Trail is not null)
        {
            world.UpdatePath(preset, [new FxPoint(center.X - unit, center.Y), center, new FxPoint(center.X, center.Y + unit)], unit);
            return;
        }

        switch (preset.Overlay.Kind)
        {
            case FxOverlayKind.ScoreText:
                world.PopScore(preset, center, WarmupSampleText, unit);
                break;
            case FxOverlayKind.AchievementGlow:
                world.PlayAtPoint(preset, center, unit);
                break;
            default:
                world.PlayOnTiles(
                    preset,
                    [new FxRect(center.X - unit - half, center.Y - half, unit, unit), new FxRect(center.X + half, center.Y - half, unit, unit)],
                    1f);
                break;
        }
    }

    private void PlayOnTile(string presetId, FxRect tile)
    {
        if (Presets.TryGet(presetId, out FxEffectPreset? preset))
        {
            RememberUnit(Math.Min(tile.Width, tile.Height));
            _world.PlayOnTile(preset, tile);
        }
    }

    private void PlayOnTiles(string presetId, ImmutableArray<FxRect> tiles)
    {
        if (!tiles.IsDefaultOrEmpty && Presets.TryGet(presetId, out FxEffectPreset? preset))
        {
            RememberUnit(Math.Min(tiles[0].Width, tiles[0].Height));
            _world.PlayOnTiles(preset, tiles, 0f);
        }
    }

    private void PlayAtPoint(string presetId, FxPoint center, float unit)
    {
        if (Presets.TryGet(presetId, out FxEffectPreset? preset))
        {
            RememberUnit(unit);
            _world.PlayAtPoint(preset, center, unit);
        }
    }

    private void PlayWord(string presetId, ImmutableArray<FxRect> tiles, float intensity, bool accepted)
    {
        if (Presets.TryGet(_options.Bindings.PathUpdated, out FxEffectPreset? trailPreset) && trailPreset.Trail is not null)
        {
            _world.Trail.Release(accepted ? trailPreset.Trail.AcceptColor : trailPreset.Trail.RejectColor, _world.Time);
        }

        if (Presets.TryGet(presetId, out FxEffectPreset? preset) && !tiles.IsDefaultOrEmpty)
        {
            RememberUnit(Math.Min(tiles[0].Width, tiles[0].Height));
            _world.PlayOnTiles(accepted ? _equippedBurst ?? preset : preset, tiles, intensity);
        }
    }

    private void PopScore(ScorePoppedCommand score)
    {
        if (!string.IsNullOrEmpty(score.Text) && Presets.TryGet(_options.Bindings.ScorePopped, out FxEffectPreset? preset))
        {
            RememberUnit(score.UnitSize);
            _world.PopScore(preset, score.Position, score.Text, score.UnitSize, score.Ceiling);
        }
    }

    private void ShowGhostPath(HintTrailCommand trail)
    {
        if (!trail.Points.IsDefaultOrEmpty && Presets.TryGet(_options.Bindings.HintTrail, out FxEffectPreset? preset))
        {
            RememberUnit(trail.UnitSize);
            _world.ShowGhostPath(preset, trail.Points, trail.UnitSize);
        }
    }

    private void UpdatePath(PathUpdatedCommand path)
    {
        if (Presets.TryGet(_options.Bindings.PathUpdated, out FxEffectPreset? preset))
        {
            RememberUnit(path.UnitSize);
            _world.UpdatePath(preset, path.Points, path.UnitSize);
        }
    }

    private void SetAmbient(SetAmbientCommand command)
    {
        ImmutableArray<FxAmbientSpec> layers = command.Layers;
        if (layers.IsDefaultOrEmpty)
        {
            layers = command.PresetId is { } id && Presets.TryGet(id, out FxEffectPreset? preset) && preset.Ambient is { } spec ? [spec] : [];
        }

        if (layers.IsDefaultOrEmpty)
        {
            _world.Ambient.Stop();
            return;
        }

        bool fresh = !_world.Ambient.IsSame(layers);
        _world.Ambient.Start(layers, command.Area);
        if (fresh)
        {
            // Open on a scene that is already alive: simulate the longest warm-up any layer asks for.
            float prewarm = 0f;
            foreach (FxAmbientSpec layer in layers)
            {
                prewarm = MathF.Max(prewarm, layer.PrewarmSeconds);
            }

            int steps = (int)MathF.Ceiling(prewarm / FxClock.FixedDelta);
            for (int i = 0; i < steps; i++)
            {
                _world.Step();
            }
        }
    }

    private void RememberUnit(float unit)
    {
        if (unit >= 1f)
        {
            _lastUnit = unit;
        }
    }

    // Uploads every sheet to the backend and draws its first frame once, so a sheet's first use never stalls; returns
    // the sheets warmed, in name order.
    private ImmutableArray<string> WarmSprites(SKCanvas canvas, FxRenderContext context)
    {
        if (_options.Sprites is not { } sprites)
        {
            return [];
        }

        var box = new SKRect(0f, 0f, _lastUnit, _lastUnit);
        ImmutableArray<string>.Builder warmed = ImmutableArray.CreateBuilder<string>();
        foreach (string name in sprites.LoadedNames().Order(StringComparer.Ordinal))
        {
            if (sprites.TryGet(name, out SpriteSheet? sheet))
            {
                sheet.PrepareFor(context.Gpu);
                canvas.Clear(SKColors.Transparent);
                sheet.Draw(canvas, SpriteFrame.Of(0), sheet.PlacementOnTile(box));
                warmed.Add(name);
            }
        }

        return warmed.DrainToImmutable();
    }

    private void PlaySprite(SpritePlayedCommand command)
    {
        // A still sheet (an icon atlas) never finishes, so it is never played as a one-shot; a looping sheet drawn under a
        // tile's letter (a tile skin) belongs to the tile, never above the board. A skin's own one-shot (the Fire Opal's
        // shatter, the Pearl's opening), drawn under the letter in its art, plays here as its tile bursts with the word.
        if (_options.Sprites is not { } sprites || command.Tile.IsEmpty || !sprites.TryGet(command.Sheet, out SpriteSheet? sheet)
            || sheet.Manifest.IsStill || (sheet.Manifest.IsUnderLetter && sheet.Manifest.IsLooping))
        {
            return;
        }

        SpriteClip clip = SpriteClip.Once;
        if (command.Segment is { } segment)
        {
            if (sheet.Manifest.Segments?.ContainsKey(segment) != true)
            {
                return;
            }

            clip = SpriteClip.Play(segment);
        }
        else if (sheet.Manifest.Segments?.ContainsKey(FlashLimiter.CalmSegment) == true && !_world.Policy.ReducedMotion
            && !_world.Flashes.TryFlash(_world.Time))
        {
            // A sheet whose frames flash asks the scheduler; refused, it plays its calm segment, the flash left out.
            // Under reduced motion it crossfades, so it never flashes and needn't ask.
            clip = SpriteClip.Play(FlashLimiter.CalmSegment);
        }

        RememberUnit(Math.Min(command.Tile.Width, command.Tile.Height));
        bool sweeps = command.SweptTo is { IsEmpty: false } && !_world.Policy.ReducedMotion;
        var instance = new SpriteInstance
        {
            Sheet = command.Sheet,
            Timeline = sprites.Timeline(command.Sheet, clip, _world.Policy.ReducedMotion),

            // A sweep under reduced motion plays where it ends, without moving.
            Tile = ToSkia(command.SweptTo is { IsEmpty: false } to && !sweeps ? to : command.Tile),
            SweptTo = sweeps ? ToSkia(command.SweptTo!.Value) : default,
            IsSweep = sweeps,
            Start = _world.Time,
            Previous = -1,
        };
        _world.Sprites.Add(in instance);
    }

    private void FlyCoins(CoinsFlownCommand command)
    {
        if (_options.Sprites is not { } sprites || command.From.IsEmpty || command.Coins <= 0)
        {
            return;
        }

        float unit = Math.Min(command.From.Width, command.From.Height);
        RememberUnit(unit);
        bool reduced = _world.Policy.ReducedMotion;
        FxEffectPreset? sparkle = Presets.TryGet(_options.Bindings.CoinSparkle, out FxEffectPreset? found) ? found : null;
        SKRect tile = ToSkia(command.From);
        var target = new SKPoint(command.To.X, command.To.Y);
        bool flies = !reduced && sprites.TryGet(FxSpriteNames.CoinSpin, out SpriteSheet? spin) && !spin.Manifest.IsStill;
        SpriteTimeline? flight = flies ? sprites.Timeline(FxSpriteNames.CoinSpin, SpriteClip.Loop, reducedMotion: false) : null;
        if (!sprites.TryGet(FxSpriteNames.CoinCollect, out SpriteSheet? collect) || collect.Manifest.IsStill)
        {
            // Without the collect sheet the coins leave from the tile's center at once.
            if (flight is not null)
            {
                var straight = new SpriteInstance
                {
                    Sheet = FxSpriteNames.CoinSpin,
                    Timeline = flight,
                    From = new SKPoint(tile.MidX, tile.MidY),
                    Target = target,
                    Unit = unit,
                    Scale = SpritePainter.FlightScale,
                    Sparkle = sparkle,
                };
                _world.Sprites.Launch(_world, in straight, command.Coins, _world.Time);
            }

            return;
        }

        // The collect sheet hands its coin over as its release frame ends: where it is then (the anchor plus the release
        // offset), at the size it has grown to and on the spin frame it shows, so the flight carries on without a jump,
        // and the sheet's next frame shows only the sparkle, so the coin is never drawn twice.
        SpriteSheetManifest art = collect.Manifest;
        SKRect placed = collect.PlacementOnTile(tile);
        float scale = placed.Width / art.FrameWidth;
        SKPoint coin = art.PlacementPoint + art.ReleaseOffset;
        TimeSpan? spinStart = flight is not null && art.ReleaseSpinFrame > 0 ? flight.StartOf(art.ReleaseSpinFrame - 1) : null;
        var instance = new SpriteInstance
        {
            Sheet = FxSpriteNames.CoinCollect,
            Timeline = sprites.Timeline(FxSpriteNames.CoinCollect, SpriteClip.Once, reduced),
            Tile = tile,
            Start = _world.Time,
            Previous = -1,
            From = new SKPoint(placed.Left + (coin.X * scale), placed.Top + (coin.Y * scale)),
            Target = target,
            Unit = unit,
            Scale = art.ReleaseScale > 0f ? art.ReleaseScale : SpritePainter.FlightScale,
            ClipOffset = spinStart?.TotalSeconds ?? 0,
            Launches = flies ? command.Coins : 0,
            FlightSheet = flies ? FxSpriteNames.CoinSpin : null,
            FlightTimeline = flight,
            Sparkle = sparkle,
        };
        _world.Sprites.Add(in instance);
    }

    private void RefreshPolicy() => _world.SetPolicy(new FxRenderPolicy(
        FxRenderPolicy.ResolveTier(_qualityMode, _hasGpu),
        _reducedMotion,
        _hasGpu || _options.AllowShadersOnRaster));
}
