// <copyright file="GuideDie.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

/// <summary>One face in a field-guide demonstration.</summary>
public sealed class GuideDie : ViewModelBase
{
    private string _face = string.Empty;
    private bool _lit;

    /// <summary>Gets the current face of the demonstration die.</summary>
    public string Face { get => _face; internal set => SetProperty(ref _face, value); }

    /// <summary>Gets a value indicating whether this die is being traced or changed.</summary>
    public bool Lit { get => _lit; internal set => SetProperty(ref _lit, value); }
}
