// <copyright file="FxBroadcaster.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Effects;

using Baffleword.Fx;

/// <summary>
/// The single sink of the app's shared <see cref="FxService"/>. It fans every command out to the effect consumers
/// currently on screen (the board's effect layers, the board juice, the toast layer), each of which declares the
/// effect events it wants. Preference and control commands reach every consumer, and the latest quality, reduced-motion
/// and trail-colour preferences are replayed to each consumer that joins, so a layer created mid-session starts with
/// the player's settings and the showing look's trail. UI thread only.
/// </summary>
public sealed class FxBroadcaster : IFxCommandSink
{
    private readonly List<Member> _members = [];
    private SetQualityCommand _quality = new(FxQualityMode.Auto);
    private SetReducedMotionCommand _reducedMotion = new(false);
    private SetTrailColorsCommand _trailColors = new(null);

    /// <summary>
    /// Initializes a new instance of the <see cref="FxBroadcaster"/> class and attaches it to the shared service,
    /// which replays its current preferences to it.
    /// </summary>
    /// <param name="service">The shared effects service view models raise events on.</param>
    public FxBroadcaster(FxService service)
    {
        ArgumentNullException.ThrowIfNull(service);
        service.Attach(this);
    }

    /// <summary>Gets the latest quality preference.</summary>
    public FxQualityMode QualityMode => _quality.Mode;

    /// <summary>Gets a value indicating whether reduced motion is on.</summary>
    public bool ReducedMotion => _reducedMotion.IsEnabled;

    /// <summary>Gets the colors the word trail is drawn in, or <see langword="null"/> for its preset's.</summary>
    public Fx.Engine.FxTrailColors? TrailColors => _trailColors.Colors;

    /// <summary>Gets the number of consumers currently joined.</summary>
    public int MemberCount => _members.Count;

    /// <summary>
    /// Adds a consumer. It immediately receives the current quality, reduced-motion and trail-colour preferences.
    /// </summary>
    /// <param name="sink">The consumer.</param>
    /// <param name="effects">The effect events it receives; preference and control commands always reach it.</param>
    /// <returns>A handle that removes the consumer when disposed.</returns>
    public IDisposable Join(IFxCommandSink sink, IReadOnlySet<FxCommandKind> effects)
    {
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(effects);
        var member = new Member(this, sink, effects);
        _members.Add(member);
        sink.Post(_quality);
        sink.Post(_reducedMotion);
        sink.Post(_trailColors);
        return member;
    }

    /// <summary>
    /// Adds an effects layer in a role.
    /// </summary>
    /// <param name="sink">The layer.</param>
    /// <param name="role">The layer's role, which names the effect events it receives.</param>
    /// <returns>A handle that removes the layer when disposed.</returns>
    public IDisposable Join(IFxCommandSink sink, FxLayerRole role)
    {
        ArgumentNullException.ThrowIfNull(role);
        return Join(sink, role.Effects);
    }

    /// <inheritdoc/>
    public void Post(FxCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        switch (command)
        {
            case SetQualityCommand quality:
                _quality = quality;
                break;
            case SetReducedMotionCommand reducedMotion:
                _reducedMotion = reducedMotion;
                break;
            case SetTrailColorsCommand trailColors:
                _trailColors = trailColors;
                break;
            default:
                break;
        }

        // A consumer may leave (or a new one join) while handling a command, so deliver to a snapshot.
        foreach (Member member in _members.ToArray())
        {
            if (!command.IsEffect || member.Effects.Contains(command.Kind))
            {
                member.Sink.Post(command);
            }
        }
    }

    private sealed class Member : IDisposable
    {
        private FxBroadcaster? _owner;

        public Member(FxBroadcaster owner, IFxCommandSink sink, IReadOnlySet<FxCommandKind> effects)
        {
            _owner = owner;
            Sink = sink;
            Effects = effects;
        }

        public IFxCommandSink Sink { get; }

        public IReadOnlySet<FxCommandKind> Effects { get; }

        public void Dispose()
        {
            _owner?._members.Remove(this);
            _owner = null;
        }
    }
}
