// <copyright file="OnlineLobbyViewModel.Account.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.ViewModels;

/// <summary>Account recovery and data options offered by this server.</summary>
public sealed partial class OnlineLobbyViewModel
{
    private bool _recoveryOpen;
    private string _email = string.Empty;
    private string _emailCode = string.Empty;

    /// <summary>Gets a value indicating whether account recovery is open.</summary>
    public bool RecoveryOpen { get => _recoveryOpen; private set => SetProperty(ref _recoveryOpen, value); }

    /// <summary>Gets a value indicating whether recovery email is available.</summary>
    public bool EmailAvailable => _service.EmailAvailable;

    /// <summary>Gets a value indicating whether the service supports moderated friend text.</summary>
    public bool TextAvailable => _service.TextAvailable;

    /// <summary>Gets or sets the address for an explicitly requested recovery message.</summary>
    public string Email { get => _email; set => SetProperty(ref _email, value ?? string.Empty); }

    /// <summary>Gets or sets a single-use code entered from email.</summary>
    public string EmailCode { get => _emailCode; set => SetProperty(ref _emailCode, value ?? string.Empty); }

    /// <summary>Completes the download before writing to the file selected by the player.</summary>
    /// <param name="save">Writes the completed export to the selected destination.</param>
    /// <returns>A task completing after the save.</returns>
    public Task SaveExportAsync(Func<Stream, Task> save) => WorkAsync(async () =>
    {
        var options = new FileStreamOptions { Access = FileAccess.ReadWrite, Mode = FileMode.CreateNew, Share = FileShare.None, Options = FileOptions.Asynchronous | FileOptions.DeleteOnClose };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        var temporary = new FileStream(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()), options);
        await using (temporary.ConfigureAwait(true))
        {
            await _service.ExportAsync(temporary).ConfigureAwait(true);
            temporary.Position = 0;
            await save(temporary).ConfigureAwait(true);
        }

        Status = "Online profile exported.";
    });

    private async Task AccountOptionsAsync(string action)
    {
        switch (action)
        {
            case "recovery":
                RecoveryOpen = !RecoveryOpen;
                if (RecoveryOpen)
                {
                    await _service.ReadOptionsAsync().ConfigureAwait(true);
                }

                Status = string.Empty;
                break;
            case "email":
                Status = await _service.EmailAsync(Email.Trim()).ConfigureAwait(true);
                break;
            case "verify-email":
                if (!SignedIn && !Consent)
                {
                    Status = "Accept the online play notice before recovering a device.";
                    return;
                }

                await _service.VerifyEmailAsync(EmailCode.Trim()).ConfigureAwait(true);
                EmailCode = string.Empty;
                Email = string.Empty;
                AllowText = _service.TextEnabled;
                Status = SignedIn ? $"Account confirmed · {Identity}" : "Recovery address confirmed.";
                break;
        }
    }
}
