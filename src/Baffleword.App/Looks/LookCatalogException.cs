// <copyright file="LookCatalogException.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Looks;

/// <summary>
/// The look catalog is broken: a look is missing a piece or a file, has bad 9-slice insets or a missing variant, or
/// the catalog as a whole lacks the menu look or a play style's default scape. The message lists every problem.
/// </summary>
public sealed class LookCatalogException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="LookCatalogException"/> class.
    /// </summary>
    public LookCatalogException()
        : this([])
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LookCatalogException"/> class.
    /// </summary>
    /// <param name="message">The message.</param>
    public LookCatalogException(string message)
        : this([message])
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LookCatalogException"/> class.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public LookCatalogException(string message, Exception innerException)
        : base(message, innerException)
    {
        Problems = [message];
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LookCatalogException"/> class.
    /// </summary>
    /// <param name="problems">Every problem found, one sentence each.</param>
    public LookCatalogException(IReadOnlyList<string> problems)
        : base(Describe(problems))
    {
        Problems = problems ?? [];
    }

    /// <summary>Gets every problem found, one sentence each.</summary>
    public IReadOnlyList<string> Problems { get; }

    private static string Describe(IReadOnlyList<string>? problems)
    {
        if (problems is null || problems.Count == 0)
        {
            return "The look catalog is broken.";
        }

        return problems.Count == 1
            ? $"The look catalog has a problem: {problems[0]}"
            : $"The look catalog has {problems.Count} problems:{Environment.NewLine}- {string.Join(Environment.NewLine + "- ", problems)}";
    }
}
