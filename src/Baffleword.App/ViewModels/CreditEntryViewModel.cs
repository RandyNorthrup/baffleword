// <copyright file="CreditEntryViewModel.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

using System.Windows.Input;
using Baffleword.App.Credits;
using Baffleword.App.Services;

/// <summary>
/// Display model for one credited asset on the About screen: its title, author and attribution as written, and its
/// license and source once each, as links named rather than spelled out. The credit file's provenance notes stay in the
/// file for the record and are never shown.
/// </summary>
public sealed class CreditEntryViewModel
{
    /// <summary>
    /// The label shown on every AI-generated asset.
    /// </summary>
    public const string AiDisclosureLabel = "AI-generated, disclosed";

    private readonly ILinkLauncher? _links;

    /// <summary>
    /// Initializes a new instance of the <see cref="CreditEntryViewModel"/> class.
    /// </summary>
    /// <param name="entry">The credit entry.</param>
    /// <param name="links">Opens the license and source pages; without one the links do nothing.</param>
    public CreditEntryViewModel(CreditEntry entry, ILinkLauncher? links = null)
    {
        ArgumentNullException.ThrowIfNull(entry);
        Entry = entry;
        _links = links;
        LicenseUri = AvaloniaLinkLauncher.IsWebPage(entry.LicenseUrl) ? entry.LicenseUrl : null;
        SourceUri = Uri.TryCreate(entry.Source?.Trim(), UriKind.Absolute, out Uri? source) && AvaloniaLinkLauncher.IsWebPage(source) ? source : null;
        OpenLicenseCommand = new RelayCommand(() => Open(LicenseUri), () => LicenseUri is not null);
        OpenSourceCommand = new RelayCommand(() => Open(SourceUri), () => SourceUri is not null);
    }

    /// <summary>
    /// Gets the underlying credit entry.
    /// </summary>
    public CreditEntry Entry { get; }

    /// <summary>
    /// Gets the asset's title.
    /// </summary>
    public string Title => Entry.Title;

    /// <summary>
    /// Gets the author line ("by …"), or empty when there is no author.
    /// </summary>
    public string AuthorText => string.IsNullOrWhiteSpace(Entry.Author) ? string.Empty : "by " + Entry.Author;

    /// <summary>
    /// Gets a value indicating whether an author line is shown.
    /// </summary>
    public bool HasAuthor => AuthorText.Length > 0;

    /// <summary>
    /// Gets the attribution exactly as the license asks for it.
    /// </summary>
    public string Attribution => Entry.Attribution;

    /// <summary>
    /// Gets a value indicating whether an attribution is shown.
    /// </summary>
    public bool HasAttribution => !string.IsNullOrWhiteSpace(Entry.Attribution);

    /// <summary>
    /// Gets the license by name, such as "License: CC BY 4.0"; the address is behind the link.
    /// </summary>
    public string LicenseLinkText
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Entry.License))
            {
                return "License: " + Entry.License.Trim();
            }

            return LicenseUri is null ? string.Empty : "License";
        }
    }

    /// <summary>
    /// Gets the license's page, or <see langword="null"/> when the credit names none.
    /// </summary>
    public Uri? LicenseUri { get; }

    /// <summary>
    /// Gets a value indicating whether the license shows as a link.
    /// </summary>
    public bool HasLicenseLink => LicenseUri is not null;

    /// <summary>
    /// Gets a value indicating whether the license shows as plain text, having no page.
    /// </summary>
    public bool HasLicenseText => LicenseUri is null && LicenseLinkText.Length > 0;

    /// <summary>
    /// Gets the source by its site, such as "Source: freesound.org", or the source as written when it isn't a web page.
    /// </summary>
    public string SourceLinkText
    {
        get
        {
            if (SourceUri is { } uri)
            {
                string host = uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.Host[4..] : uri.Host;
                return "Source: " + host;
            }

            return string.IsNullOrWhiteSpace(Entry.Source) ? string.Empty : "Source: " + Entry.Source.Trim();
        }
    }

    /// <summary>
    /// Gets the source's page, or <see langword="null"/> when the source isn't a web page.
    /// </summary>
    public Uri? SourceUri { get; }

    /// <summary>
    /// Gets a value indicating whether the source shows as a link.
    /// </summary>
    public bool HasSourceLink => SourceUri is not null;

    /// <summary>
    /// Gets a value indicating whether the source shows as plain text, not being a web page.
    /// </summary>
    public bool HasSourceText => SourceUri is null && SourceLinkText.Length > 0;

    /// <summary>
    /// Gets the command that opens the license's page.
    /// </summary>
    public ICommand OpenLicenseCommand { get; }

    /// <summary>
    /// Gets the command that opens the source's page.
    /// </summary>
    public ICommand OpenSourceCommand { get; }

    /// <summary>
    /// Gets a value indicating whether the asset is AI-generated.
    /// </summary>
    public bool IsAiGenerated => Entry.AiGenerated;

    /// <summary>
    /// Gets the AI disclosure label, or empty when the asset is not AI-generated.
    /// </summary>
    public string AiDisclosureText => IsAiGenerated ? AiDisclosureLabel : string.Empty;

    private void Open(Uri? uri)
    {
        if (uri is not null && _links is not null)
        {
            _ = _links.OpenAsync(uri);
        }
    }
}
