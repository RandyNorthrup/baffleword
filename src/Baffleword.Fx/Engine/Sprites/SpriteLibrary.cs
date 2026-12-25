// <copyright file="SpriteLibrary.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Engine;

using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

/// <summary>
/// The sprite sheets the game ships, by name, shared by every effects layer and sprite player. A sheet lives in a folder
/// of its own name: <c>&lt;root&gt;/gold_burst/gold_burst.json</c> and the image or pages its manifest names.
/// </summary>
/// <remarks>
/// <para>
/// <b>Loading by need.</b> A sheet whose manifest names no pack is decoded as the library loads and stays loaded. A
/// sheet in a pack (a world's weather, a boss) is decoded only while a lease holds its pack (<see cref="Acquire"/>):
/// a level takes its packs before its first frame and gives them back as it ends, and the last lease's release frees
/// the pack's images. The decoded images never take more than <see cref="BudgetBytes"/>: a pack that would go past it
/// is refused with the reason, which costs its effects, never the game.
/// </para>
/// <para>
/// <b>Threads.</b> Packs may be taken and given back on any thread. Decoding a boss takes about a second, so a screen
/// that is already up takes its packs with <see cref="AcquireAsync"/>, which decodes on a worker thread. The render
/// thread may look sheets up at any time: the loaded set is swapped whole, and a sheet released while a frame draws from
/// it draws nothing.
/// </para>
/// </remarks>
public sealed class SpriteLibrary : IDisposable
{
    /// <summary>The default budget for decoded sprite images: 384 MiB, the busiest level's trimmed need with room.</summary>
    public const long DefaultBudgetBytes = 384L * 1024 * 1024;

    private readonly Lock _gate = new();
    private readonly Lock _decoding = new();
    private readonly ConcurrentDictionary<(string Name, SpriteClip Clip, bool ReducedMotion), SpriteTimeline> _timelines = new();
    private readonly Dictionary<string, (string ManifestPath, SpriteSheetManifest Manifest)> _packed;
    private readonly Dictionary<string, int> _leases = new(StringComparer.Ordinal);
    private ImmutableDictionary<string, SpriteSheet> _sheets;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="SpriteLibrary"/> class with sheets that are always loaded.
    /// </summary>
    /// <param name="sheets">The sheets by name; the library takes ownership and disposes them.</param>
    public SpriteLibrary(IReadOnlyDictionary<string, SpriteSheet> sheets)
        : this(sheets, new Dictionary<string, (string, SpriteSheetManifest)>(StringComparer.Ordinal), DefaultBudgetBytes)
    {
    }

    private SpriteLibrary(
        IReadOnlyDictionary<string, SpriteSheet> sheets,
        Dictionary<string, (string ManifestPath, SpriteSheetManifest Manifest)> packed,
        long budgetBytes)
    {
        ArgumentNullException.ThrowIfNull(sheets);
        _sheets = sheets.ToImmutableDictionary(StringComparer.Ordinal);
        _packed = packed;
        Packs = [.. packed.Values.Select(entry => entry.Manifest.Pack!).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        BudgetBytes = budgetBytes;
    }

    /// <summary>Gets a library with no sheets.</summary>
    public static SpriteLibrary Empty { get; } = new(new Dictionary<string, SpriteSheet>());

    /// <summary>Gets the packs the library knows, loaded or not.</summary>
    public IReadOnlyCollection<string> Packs { get; }

    /// <summary>Gets the most memory the decoded images may take.</summary>
    public long BudgetBytes { get; }

    /// <summary>Gets the memory the loaded sheets' decoded images take now.</summary>
    public long DecodedBytes => Volatile.Read(ref _sheets).Values.Sum(sheet => sheet.DecodedBytes);

    /// <summary>
    /// Loads a folder of sheets: each sub-folder holding a manifest of its own name. Sheets in no pack are decoded now;
    /// sheets in a pack are read (their manifests checked) and wait for <see cref="Acquire"/>.
    /// </summary>
    /// <param name="root">The folder.</param>
    /// <param name="problems">Receives every sheet that could not be loaded and why; those sheets are left out.</param>
    /// <param name="budgetBytes">The most memory the decoded images may take.</param>
    /// <returns>The library; empty when the folder does not exist.</returns>
    /// <remarks>Should anything else go wrong, the sheets already loaded are disposed before the exception leaves.</remarks>
    public static SpriteLibrary LoadFolder(string root, out IReadOnlyList<string> problems, long budgetBytes = DefaultBudgetBytes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(budgetBytes);
        string[] folders = Directory.Exists(root) ? [.. Directory.EnumerateDirectories(root).Order(StringComparer.Ordinal)] : [];
        var read = new (SpriteSheetManifest? Packed, SpriteSheet? Sheet, string? Problem)[folders.Length];
        try
        {
            // Decoding is the slow part of start-up, and every sheet stands alone: one per core, at once.
            Parallel.For(0, folders.Length, i => read[i] = ReadFolder(folders[i]));
        }
        catch
        {
            foreach ((_, SpriteSheet? sheet, _) in read)
            {
                sheet?.Dispose();
            }

            throw;
        }

        var found = new List<string>();
        var sheets = new Dictionary<string, SpriteSheet>(StringComparer.Ordinal);
        var packed = new Dictionary<string, (string, SpriteSheetManifest)>(StringComparer.Ordinal);
        for (int i = 0; i < folders.Length; i++)
        {
            string name = Path.GetFileName(folders[i]);
            if (read[i].Sheet is { } sheet)
            {
                sheets[name] = sheet;
            }
            else if (read[i].Packed is { } manifest)
            {
                packed[name] = (ManifestPath(folders[i]), manifest);
            }
            else if (read[i].Problem is { } problem)
            {
                found.Add(problem);
            }
        }

        problems = found;
        return new SpriteLibrary(sheets, packed, budgetBytes);
    }

    /// <summary>Lists the sheets loaded now.</summary>
    /// <returns>Their names.</returns>
    public IReadOnlyCollection<string> LoadedNames() => [.. Volatile.Read(ref _sheets).Keys];

    /// <summary>
    /// Gets the packs that hold any of some sheets: what a level must acquire before it plays them.
    /// </summary>
    /// <param name="sheetNames">The sheets' names.</param>
    /// <returns>The packs, each once, in order; none when every sheet is always loaded.</returns>
    public IReadOnlyList<string> PacksFor(IEnumerable<string> sheetNames)
    {
        ArgumentNullException.ThrowIfNull(sheetNames);
        return [
            .. sheetNames
                .Where(name => _packed.ContainsKey(name))
                .Select(name => _packed[name].Manifest.Pack!)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
        ];
    }

    /// <summary>
    /// Takes a lease on packs, decoding each one not already held. A pack the library doesn't know, one whose sheets
    /// would take the decoded images past <see cref="BudgetBytes"/>, and a sheet that can't be read are left out with
    /// the reason; the rest load.
    /// </summary>
    /// <param name="packs">The packs.</param>
    /// <param name="problems">Receives what couldn't be loaded and why.</param>
    /// <returns>The lease; dispose it as the level ends to give the packs back.</returns>
    public SpritePackLease Acquire(IEnumerable<string> packs, out IReadOnlyList<string> problems)
    {
        ArgumentNullException.ThrowIfNull(packs);
        var found = new List<string>();
        SpritePackLease lease = Take(packs.Distinct(StringComparer.Ordinal), found, CancellationToken.None);
        problems = found;
        return lease;
    }

    /// <summary>
    /// Takes a lease on packs as <see cref="Acquire"/> does, decoding on a worker thread, one caller at a time. When every
    /// pack is already held the lease comes at once.
    /// </summary>
    /// <param name="packs">The packs.</param>
    /// <param name="noLongerWanted">Canceled when the caller no longer wants the packs: decoding stops at the next sheet
    /// and the lease gives back whatever it holds, whether or not the caller ever sees it.</param>
    /// <returns>The lease, and what couldn't be loaded and why.</returns>
    public Task<(SpritePackLease Lease, IReadOnlyList<string> Problems)> AcquireAsync(IEnumerable<string> packs, CancellationToken noLongerWanted = default)
    {
        ArgumentNullException.ThrowIfNull(packs);
        string[] wanted = [.. packs.Distinct(StringComparer.Ordinal)];
        lock (_gate)
        {
            if (wanted.All(_leases.ContainsKey))
            {
                foreach (string pack in wanted)
                {
                    TryHold(pack);
                }

                return Task.FromResult<(SpritePackLease, IReadOnlyList<string>)>((Until(new SpritePackLease(this, wanted), noLongerWanted), []));
            }
        }

        // The token stops the decoding, never the task: a caller always gets a lease, empty when it changed its mind.
        return Task.Run<(SpritePackLease, IReadOnlyList<string>)>(
            () =>
            {
                var found = new List<string>();
                lock (_decoding)
                {
                    return (Until(Take(wanted, found, noLongerWanted), noLongerWanted), found);
                }
            },
            CancellationToken.None);
    }

    /// <summary>
    /// Finds a loaded sheet.
    /// </summary>
    /// <param name="name">The sheet's name, such as <c>gold_burst</c>.</param>
    /// <param name="sheet">The sheet, when it is loaded.</param>
    /// <returns><see langword="true"/> when found.</returns>
    public bool TryGet(string? name, [NotNullWhen(true)] out SpriteSheet? sheet)
    {
        if (name is not null && Volatile.Read(ref _sheets).TryGetValue(name, out SpriteSheet? found))
        {
            sheet = found;
            return true;
        }

        sheet = null;
        return false;
    }

    /// <summary>
    /// Gets a clip's timeline on a sheet, built once.
    /// </summary>
    /// <param name="name">The sheet's name.</param>
    /// <param name="clip">The clip.</param>
    /// <param name="reducedMotion">Whether reduced motion is on.</param>
    /// <returns>The timeline.</returns>
    /// <exception cref="KeyNotFoundException">No sheet of that name is loaded, or it has no such segment.</exception>
    public SpriteTimeline Timeline(string name, SpriteClip clip, bool reducedMotion)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (!TryGet(name, out SpriteSheet? sheet))
        {
            throw new KeyNotFoundException($"No sprite sheet is named '{name}'.");
        }

        return _timelines.GetOrAdd((name, clip, reducedMotion), key => SpriteTimeline.For(sheet.Manifest, key.Clip, key.ReducedMotion));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            foreach (SpriteSheet sheet in _sheets.Values)
            {
                sheet.Dispose();
            }

            Volatile.Write(ref _sheets, ImmutableDictionary<string, SpriteSheet>.Empty.WithComparers(StringComparer.Ordinal));
            _leases.Clear();
        }
    }

    /// <summary>
    /// Gives packs back (<see cref="SpritePackLease.Dispose"/>): a pack whose last lease is given back frees its images.
    /// </summary>
    /// <param name="packs">The packs the lease held.</param>
    internal void Release(IReadOnlyList<string> packs)
    {
        lock (_gate)
        {
            foreach (string pack in packs)
            {
                if (!_leases.TryGetValue(pack, out int count))
                {
                    continue;
                }

                if (count > 1)
                {
                    _leases[pack] = count - 1;
                    continue;
                }

                _leases.Remove(pack);
                string[] names = [.. _packed.Where(entry => string.Equals(entry.Value.Manifest.Pack, pack, StringComparison.Ordinal)).Select(entry => entry.Key)];
                ImmutableDictionary<string, SpriteSheet> before = _sheets;
                Volatile.Write(ref _sheets, before.RemoveRange(names));
                foreach (string name in names)
                {
                    if (before.TryGetValue(name, out SpriteSheet? sheet))
                    {
                        sheet.Dispose();
                    }
                }
            }
        }
    }

    private static string ManifestPath(string folder) => Path.Join(folder, Path.GetFileName(folder) + ".json");

    // Reads one sheet's folder: a sheet in a pack gives its manifest, any other its decoded sheet, and one that can't be
    // read the reason. A folder with no manifest of its own name gives nothing.
    private static (SpriteSheetManifest? Packed, SpriteSheet? Sheet, string? Problem) ReadFolder(string folder)
    {
        string manifestPath = ManifestPath(folder);
        if (!File.Exists(manifestPath))
        {
            return default;
        }

        try
        {
            SpriteSheetManifest manifest = SpriteSheetManifest.Parse(File.ReadAllText(manifestPath));
            return manifest.Pack is not null ? (manifest, null, null) : (null, SpriteSheet.Load(manifestPath), null);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            return (null, null, $"Sprite sheet '{Path.GetFileName(folder)}' was left out: {ex.Message}");
        }
    }

    // Gives a lease back as soon as its token is canceled: now, if it already is.
    private static SpritePackLease Until(SpritePackLease lease, CancellationToken noLongerWanted)
    {
        noLongerWanted.UnsafeRegister(static held => ((SpritePackLease)held!).Dispose(), lease);
        return lease;
    }

    // Decodes a pack's sheets; one that can't be read is left out, and the rest are once nobody wants them.
    private static Dictionary<string, SpriteSheet> Decode(IEnumerable<PackMember> members, List<string> problems, CancellationToken noLongerWanted)
    {
        var decoded = new Dictionary<string, SpriteSheet>(StringComparer.Ordinal);
        foreach (PackMember member in members.TakeWhile(_ => !noLongerWanted.IsCancellationRequested))
        {
            try
            {
                decoded[member.Name] = SpriteSheet.Load(member.Path);
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                problems.Add($"Sprite sheet '{member.Name}' was left out: {ex.Message}");
            }
        }

        return decoded;
    }

    // Takes a lease on each pack, decoding the ones not held. Decoding happens outside the gate, so a pack decoded on a
    // worker thread never holds up the UI thread; only the hand-over takes the gate.
    private SpritePackLease Take(IEnumerable<string> packs, List<string> problems, CancellationToken noLongerWanted)
    {
        var held = new List<string>();
        foreach (string pack in packs.TakeWhile(_ => !noLongerWanted.IsCancellationRequested))
        {
            PackMember[]? members;
            lock (_gate)
            {
                if (TryHold(pack))
                {
                    held.Add(pack);
                    continue;
                }

                members = MembersWithinBudget(pack, problems);
            }

            if (members is not null && Publish(pack, Decode(members, problems, noLongerWanted), problems, noLongerWanted))
            {
                held.Add(pack);
            }
        }

        return new SpritePackLease(this, held);
    }

    // Adds a hold on a pack already decoded; under the gate.
    private bool TryHold(string pack)
    {
        if (!_leases.TryGetValue(pack, out int count))
        {
            return false;
        }

        _leases[pack] = count + 1;
        return true;
    }

    // Gets a pack's sheets when the budget allows them all; under the gate.
    private PackMember[]? MembersWithinBudget(string pack, List<string> problems)
    {
        PackMember[] members =
            [
                .. _packed.Where(entry => string.Equals(entry.Value.Manifest.Pack, pack, StringComparison.Ordinal))
                    .OrderBy(entry => entry.Key, StringComparer.Ordinal)
                    .Select(entry => new PackMember(entry.Key, entry.Value.ManifestPath, entry.Value.Manifest.DecodedBytes))
            ];
        if (members.Length == 0)
        {
            problems.Add($"Sprite pack '{pack}' was left out: no sheet is in it.");
            return null;
        }

        return FitsBudget(pack, members.Sum(member => member.Bytes), problems) ? members : null;
    }

    private bool FitsBudget(string pack, long needed, List<string> problems)
    {
        long loaded = _sheets.Values.Sum(sheet => sheet.DecodedBytes);
        if (loaded + needed <= BudgetBytes)
        {
            return true;
        }

        problems.Add(string.Create(
            CultureInfo.InvariantCulture,
            $"Sprite pack '{pack}' was left out: it needs {needed} bytes decoded, and {loaded} of the {BudgetBytes}-byte budget are taken."));
        return false;
    }

    // Adds a decoded pack to the loaded set and holds it. A pack another caller brought meanwhile, one the budget no
    // longer allows, one nobody wants by now (it may be half decoded) and one that comes after the library closed free
    // their images here.
    private bool Publish(string pack, Dictionary<string, SpriteSheet> decoded, List<string> problems, CancellationToken noLongerWanted)
    {
        bool isHeld = false;
        lock (_gate)
        {
            bool isWanted = !_disposed && !noLongerWanted.IsCancellationRequested;
            isHeld = isWanted && TryHold(pack);
            if (isWanted && !isHeld && FitsBudget(pack, decoded.Values.Sum(sheet => sheet.DecodedBytes), problems))
            {
                Volatile.Write(ref _sheets, _sheets.SetItems(decoded));
                _leases[pack] = 1;
                return true;
            }
        }

        foreach (SpriteSheet sheet in decoded.Values)
        {
            sheet.Dispose();
        }

        return isHeld;
    }

    private sealed record PackMember(string Name, string Path, long Bytes);
}
