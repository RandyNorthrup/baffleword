// <copyright file="ReadabilityGateFixture.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.RenderTests;

using System.Globalization;
using System.Text;
using Baffleword.App.Looks;

/// <summary>
/// Shared by the readability gate's cases (one per screen, size and theme). It gathers every reading, and once all the
/// cases have run it puts the menu look back (the scape cases leave their scape on for the next) and writes the margin
/// reports: the lowest readings of each size and theme, so the margin above 4.5:1 is on record next to the captures.
/// </summary>
public sealed class ReadabilityGateFixture : IAsyncDisposable
{
    private const int ReportedReadings = 12;

    private readonly Lock _gate = new();
    private readonly Dictionary<string, Report> _reports = new(StringComparer.Ordinal);

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await RenderHost.Session.Dispatch(() => HeadlessTestApp.Looks.Show(LookContext.Menus), CancellationToken.None);
        List<(string File, Report Report)> reports;
        lock (_gate)
        {
            reports = [.. _reports.Select(pair => (pair.Key, pair.Value))];
        }

        foreach ((string file, Report report) in reports)
        {
            var text = new StringBuilder();
            text.AppendLine(CultureInfo.InvariantCulture, $"The {ReportedReadings} lowest contrast readings of {report.What} ({report.Readings.Count} texts measured; each must reach 4.5:1):");
            foreach ((string screen, TextContrastReading reading) in report.Readings.OrderBy(r => r.Reading.Ratio).Take(ReportedReadings))
            {
                text.AppendLine(CultureInfo.InvariantCulture, $"  {screen}: {reading}");
            }

            string path = Path.Combine(RenderHost.CaptureDirectory, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, text.ToString().ReplaceLineEndings("\n"), CancellationToken.None);
        }
    }

    /// <summary>
    /// Adds one case's readings to a margin report.
    /// </summary>
    /// <param name="file">The report, relative to the capture folder.</param>
    /// <param name="what">What the report covers, for its heading.</param>
    /// <param name="screen">The screen, size and theme the readings were taken on.</param>
    /// <param name="readings">The readings.</param>
    internal void Record(string file, string what, string screen, IEnumerable<TextContrastReading> readings)
    {
        lock (_gate)
        {
            if (!_reports.TryGetValue(file, out Report? report))
            {
                report = new Report(what, []);
                _reports.Add(file, report);
            }

            report.Readings.AddRange(readings.Select(reading => (screen, reading)));
        }
    }

    private sealed record Report(string What, List<(string Screen, TextContrastReading Reading)> Readings);
}
