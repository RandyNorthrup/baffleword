// <copyright file="RenderLogSink.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Collections.Concurrent;
using System.Globalization;
using Avalonia.Logging;

/// <summary>
/// Collects every Avalonia warning and error (binding failures, missing resources, style and
/// animation errors) so render tests can assert that a screen rendered cleanly.
/// </summary>
internal sealed class RenderLogSink : ILogSink
{
    private readonly ConcurrentQueue<string> _entries = new();

    private RenderLogSink()
    {
    }

    /// <summary>
    /// Gets the process-wide sink installed by <see cref="HeadlessTestApp"/>.
    /// </summary>
    public static RenderLogSink Instance { get; } = new();

    /// <summary>
    /// Removes and returns every collected entry.
    /// </summary>
    /// <returns>The entries collected since the last drain.</returns>
    public IReadOnlyList<string> Drain()
    {
        List<string> drained = [];
        while (_entries.TryDequeue(out string? entry))
        {
            drained.Add(entry);
        }

        return drained;
    }

    /// <inheritdoc/>
    public bool IsEnabled(LogEventLevel level, string area) => level >= LogEventLevel.Warning;

    /// <inheritdoc/>
    public void Log(LogEventLevel level, string area, object? source, string messageTemplate) =>
        _entries.Enqueue(string.Create(CultureInfo.InvariantCulture, $"[{level} {area}] {messageTemplate} (source: {source?.GetType().Name})"));

    /// <inheritdoc/>
    public void Log(LogEventLevel level, string area, object? source, string messageTemplate, params object?[] propertyValues) =>
        _entries.Enqueue(string.Create(
            CultureInfo.InvariantCulture,
            $"[{level} {area}] {messageTemplate} | {string.Join(" | ", propertyValues)} (source: {source?.GetType().Name})"));
}
