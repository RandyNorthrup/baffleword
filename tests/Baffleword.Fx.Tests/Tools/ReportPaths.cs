// <copyright file="ReportPaths.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Fx.Tests.Tools;

/// <summary>
/// Where the explicit tools write their evidence: <c>BAFFLEWORD_FX_REPORT_DIR</c>, or
/// <c>artifacts/fx</c> in the repository that contains the test binaries.
/// </summary>
internal static class ReportPaths
{
    public static string ReportDirectory()
    {
        string? overridden = Environment.GetEnvironmentVariable("BAFFLEWORD_FX_REPORT_DIR");
        if (!string.IsNullOrWhiteSpace(overridden))
        {
            return Directory.CreateDirectory(overridden).FullName;
        }

        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Baffleword.sln")))
        {
            folder = folder.Parent;
        }

        if (folder is null)
        {
            throw new InvalidOperationException("Could not find the repository root (Baffleword.sln).");
        }

        return Directory.CreateDirectory(Path.Combine(folder.FullName, "artifacts", "fx")).FullName;
    }
}
