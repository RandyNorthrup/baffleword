// <copyright file="OnlineLobbyView.axaml.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Views;

using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Baffleword.App.ViewModels;

/// <summary>Opt-in ranked and social play.</summary>
public partial class OnlineLobbyView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="OnlineLobbyView"/> class.</summary>
    public OnlineLobbyView()
    {
        InitializeComponent();
    }

    private async void OnExport(object? sender, RoutedEventArgs args)
    {
        if (DataContext is not OnlineLobbyViewModel model || TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
        {
            return;
        }

        var options = new FilePickerSaveOptions
        {
            Title = "Save online profile",
            SuggestedFileName = "Baffleword online profile.json",
            DefaultExtension = "json",
            FileTypeChoices = [new FilePickerFileType("JSON") { Patterns = ["*.json"] }],
        };
        using IStorageFile? file = await storage.SaveFilePickerAsync(options).ConfigureAwait(true);
        if (file is null)
        {
            return;
        }

        await model.SaveExportAsync(async data =>
        {
            if (file.TryGetLocalPath() is { } path && Path.GetDirectoryName(path) is { } directory)
            {
                string temporary = Path.Combine(directory, Path.GetRandomFileName());
                try
                {
                    var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
                    await using (output.ConfigureAwait(false))
                    {
                        await data.CopyToAsync(output).ConfigureAwait(false);
                    }

                    File.Move(temporary, path, overwrite: true);
                }
                finally
                {
                    File.Delete(temporary);
                }
            }
            else
            {
                Stream output = await file.OpenWriteAsync().ConfigureAwait(true);
                await using (output.ConfigureAwait(true))
                {
                    if (output.CanSeek)
                    {
                        output.SetLength(0);
                    }

                    await data.CopyToAsync(output).ConfigureAwait(true);
                }
            }
        }).ConfigureAwait(true);
    }
}
