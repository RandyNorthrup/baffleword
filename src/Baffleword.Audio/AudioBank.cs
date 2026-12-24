// <copyright file="AudioBank.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio;

using System.Collections.Frozen;
using System.Reflection;

/// <summary>
/// The game's sounds and music, packed inside an assembly and found by cue: the cue manifest names each sound effect
/// and music track with its files and settings, and the bank opens those files from the assembly's resources. Nothing
/// is read from loose files, which the sounds' licenses forbid shipping.
/// </summary>
/// <remarks>
/// The game packs <c>Assets/Sounds</c>, <c>Assets/Music</c> and the manifest <c>Assets/audio-cues.json</c> into its
/// assembly at build time, under <see cref="ResourcePrefix"/>; a new cue is a file dropped into one of the folders and a
/// row in the manifest.
/// </remarks>
public sealed class AudioBank
{
    /// <summary>The prefix of every packed audio resource's name: <c>Audio/Sounds/tile_click_01.ogg</c>.</summary>
    public const string ResourcePrefix = "Audio/";

    /// <summary>The packed cue manifest's resource name.</summary>
    public const string ManifestResourceName = ResourcePrefix + "audio-cues.json";

    /// <summary>The resource name of the pack that holds the audio its license keeps in one file (<see cref="AudioPack"/>).</summary>
    public const string PackResourceName = ResourcePrefix + "generated.pack";

    private readonly Func<string, Stream?> _open;

    /// <summary>
    /// Initializes a new instance of the <see cref="AudioBank"/> class.
    /// </summary>
    /// <param name="effects">Each sound effect's settings and files.</param>
    /// <param name="music">Each music track's settings and file.</param>
    /// <param name="open">Opens a file by its name in the bank, or returns <see langword="null"/> when it is missing.</param>
    internal AudioBank(
        IReadOnlyDictionary<SoundEffect, SoundEffectDefinition> effects,
        IReadOnlyDictionary<MusicTrack, MusicTrackDefinition> music,
        Func<string, Stream?> open)
    {
        Effects = effects ?? throw new ArgumentNullException(nameof(effects));
        Music = music ?? throw new ArgumentNullException(nameof(music));
        _open = open ?? throw new ArgumentNullException(nameof(open));
        Files = [.. effects.Values.SelectMany(d => d.Files).Concat(music.Values.Select(d => d.File)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
    }

    /// <summary>
    /// Gets every file the cues name, such as <c>Sounds/tile_click_01.ogg</c>, once each, in ordinal order.
    /// </summary>
    public IReadOnlyList<string> Files { get; }

    /// <summary>
    /// Gets each sound effect's settings and files.
    /// </summary>
    internal IReadOnlyDictionary<SoundEffect, SoundEffectDefinition> Effects { get; }

    /// <summary>
    /// Gets each music track's settings and file.
    /// </summary>
    internal IReadOnlyDictionary<MusicTrack, MusicTrackDefinition> Music { get; }

    /// <summary>
    /// Loads the bank packed into an assembly: its cue manifest and the files it names.
    /// </summary>
    /// <param name="assembly">The assembly the audio is packed into.</param>
    /// <returns>The bank.</returns>
    /// <exception cref="InvalidDataException">The assembly has no cue manifest, or it can't be read.</exception>
    public static AudioBank FromAssembly(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);

        using Stream manifest = assembly.GetManifestResourceStream(ManifestResourceName)
            ?? throw new InvalidDataException($"The assembly {assembly.GetName().Name} packs no audio cue manifest ({ManifestResourceName}).");
        using Stream? packed = assembly.GetManifestResourceStream(PackResourceName);
        AudioPack? pack = packed is null ? null : AudioPack.Read(packed);
        return Load(manifest, file => assembly.GetManifestResourceStream(ResourcePrefix + file) ?? pack?.Open(file));
    }

    /// <summary>
    /// Loads a bank from a cue manifest and a way to open the files it names.
    /// </summary>
    /// <param name="manifest">The cue manifest, as JSON.</param>
    /// <param name="open">Opens a file by its name in the manifest, or returns <see langword="null"/> when it is missing.</param>
    /// <returns>The bank.</returns>
    /// <exception cref="InvalidDataException">The manifest can't be read, names an unknown cue or names a cue twice.</exception>
    public static AudioBank Load(Stream manifest, Func<string, Stream?> open)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(open);

        (IReadOnlyDictionary<SoundEffect, SoundEffectDefinition> effects, IReadOnlyDictionary<MusicTrack, MusicTrackDefinition> music) = AudioCueManifest.Parse(manifest);
        return new AudioBank(effects, music, open);
    }

    /// <summary>
    /// Opens a file of the bank.
    /// </summary>
    /// <param name="file">The file's name, as the manifest gives it.</param>
    /// <returns>The file's bytes, from the start, or <see langword="null"/> when the bank doesn't have it.</returns>
    public Stream? Open(string file)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(file);
        return _open(file);
    }

    /// <summary>
    /// A bank over a folder of loose files, for the engine's own tests: the given tables, their files opened from the folder.
    /// </summary>
    /// <param name="directory">The folder the tables' file names are relative to.</param>
    /// <param name="effects">The sound effects' table.</param>
    /// <param name="music">The music tracks' table.</param>
    /// <returns>The bank.</returns>
    internal static AudioBank FromDirectory(
        string directory,
        IReadOnlyDictionary<SoundEffect, SoundEffectDefinition> effects,
        IReadOnlyDictionary<MusicTrack, MusicTrackDefinition> music)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        return new AudioBank(effects, music, file =>
        {
            string path = Path.Combine(directory, file);
            return File.Exists(path) ? File.OpenRead(path) : null;
        });
    }

    /// <summary>
    /// An empty table of sound effects.
    /// </summary>
    /// <returns>The table.</returns>
    internal static IReadOnlyDictionary<SoundEffect, SoundEffectDefinition> NoEffects() => FrozenDictionary<SoundEffect, SoundEffectDefinition>.Empty;

    /// <summary>
    /// An empty table of music tracks.
    /// </summary>
    /// <returns>The table.</returns>
    internal static IReadOnlyDictionary<MusicTrack, MusicTrackDefinition> NoMusic() => FrozenDictionary<MusicTrack, MusicTrackDefinition>.Empty;

    /// <summary>
    /// Tells whether the bank has a file.
    /// </summary>
    /// <param name="file">The file's name, as the manifest gives it.</param>
    /// <returns><see langword="true"/> when <see cref="Open(string)"/> finds it.</returns>
    internal bool Has(string file)
    {
        using Stream? stream = Open(file);
        return stream is not null;
    }
}
