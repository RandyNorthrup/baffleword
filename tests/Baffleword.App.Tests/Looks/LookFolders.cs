// <copyright file="LookFolders.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Tests.Looks;

using System.Text.Json;
using System.Text.Json.Nodes;
using Baffleword.App.Looks;

/// <summary>
/// A disposable copy of some of the shipped looks, for breaking one piece at a time: the smallest catalog the game
/// accepts (the menu look and each play style's default scape), and any other look the moment a test touches it, so a
/// test copies a few looks rather than all of them.
/// </summary>
internal sealed class LookFolders : IDisposable
{
    private static readonly JsonSerializerOptions _indented = new() { WriteIndented = true };

    // The menu look and each family's default scape: the smallest catalog that loads.
    private static readonly string[] _smallestCatalog = [LookCatalog.MenuLookId, "tournament-hall", "casual-cafe", "daily-terrace"];

    private readonly HashSet<string> _copied = new(StringComparer.Ordinal);

    public LookFolders()
    {
        Root = Directory.CreateTempSubdirectory("baffleword-looks-").FullName;
        foreach (string lookId in _smallestCatalog)
        {
            Copy(lookId);
        }
    }

    /// <summary>Gets the copied looks folder.</summary>
    public string Root { get; }

    /// <summary>
    /// Copies a shipped look into the folder, if it isn't there yet.
    /// </summary>
    /// <param name="lookId">The look's folder.</param>
    public void Copy(string lookId)
    {
        if (!_copied.Add(lookId))
        {
            return;
        }

        string from = Path.Combine(LookCatalogLoader.ShippedFolder, lookId);
        foreach (string source in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            string target = Path.Combine(Root, lookId, Path.GetRelativePath(from, source));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(source, target);
        }
    }

    /// <summary>
    /// Edits one look's look.json.
    /// </summary>
    /// <param name="lookId">The look's folder.</param>
    /// <param name="edit">The change.</param>
    public void Edit(string lookId, Action<JsonObject> edit)
    {
        Copy(lookId);
        string path = Path.Combine(Root, lookId, LookCatalogLoader.FileName);
        JsonObject look = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        edit(look);
        File.WriteAllText(path, look.ToJsonString(_indented));
    }

    /// <summary>
    /// Deletes one of a look's files.
    /// </summary>
    /// <param name="lookId">The look's folder.</param>
    /// <param name="relative">The file inside it.</param>
    public void Delete(string lookId, string relative)
    {
        Copy(lookId);
        File.Delete(Path.Combine(Root, lookId, relative));
    }

    /// <summary>
    /// Replaces one of a look's files.
    /// </summary>
    /// <param name="lookId">The look's folder.</param>
    /// <param name="relative">The file inside it.</param>
    /// <param name="bytes">The new content.</param>
    public void Write(string lookId, string relative, byte[] bytes)
    {
        Copy(lookId);
        File.WriteAllBytes(Path.Combine(Root, lookId, relative), bytes);
    }

    /// <summary>
    /// Reads the copied catalog.
    /// </summary>
    /// <returns>The catalog.</returns>
    public LookCatalog Load() => new LookCatalogLoader().Load(Root);

    /// <inheritdoc/>
    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch (IOException)
        {
            // A temp folder left behind is harmless.
        }
    }
}
