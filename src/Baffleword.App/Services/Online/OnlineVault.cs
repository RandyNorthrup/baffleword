// <copyright file="OnlineVault.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services.Online;

using System.ComponentModel;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

/// <summary>Stores the device proof with DPAPI, Keychain or Secret Service. The normal game save contains no credential.</summary>
public sealed class OnlineVault
{
    private readonly string _service;
    private readonly string _file;

    /// <summary>Initializes a new instance of the <see cref="OnlineVault"/> class.</summary>
    /// <param name="endpoint">Service receiving this proof. Local test accounts have their own identity.</param>
    /// <param name="directory">Private per-user data directory.</param>
    public OnlineVault(Uri endpoint, string directory)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        string tag = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(endpoint.AbsoluteUri + "\n" + Path.GetFullPath(directory))))[..16];
        _service = "Baffleword.Online." + tag;
        _file = Path.Combine(directory, "online-device-" + tag + ".bin");
    }

    /// <summary>Opens the device proof for this server.</summary>
    /// <returns>The saved proof, or null when none is available.</returns>
    public async Task<string?> ReadAsync()
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                if (!File.Exists(_file))
                {
                    return null;
                }

                byte[] cipher = await File.ReadAllBytesAsync(_file).ConfigureAwait(false);
                return Encoding.UTF8.GetString(ProtectedData.Unprotect(cipher, null, DataProtectionScope.CurrentUser));
            }

            return OperatingSystem.IsMacOS()
                ? await CommandAsync("/usr/bin/security", ["find-generic-password", "-a", "device", "-s", _service, "-w"], null).ConfigureAwait(false)
                : await CommandAsync("secret-tool", ["lookup", "application", _service, "account", "device"], null).ConfigureAwait(false);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or CryptographicException)
        {
            return null;
        }
    }

    /// <summary>Writes a new proof to the operating system's credential store.</summary>
    /// <param name="proof">Random base64url device key.</param>
    /// <returns>Whether the credential is durable.</returns>
    public async Task<bool> WriteAsync(string proof)
    {
        if (proof is null || proof.Length != 43 || proof.Any(ch => !char.IsAsciiLetterOrDigit(ch) && ch is not ('-' or '_')))
        {
            throw new ArgumentException("Invalid device credential.", nameof(proof));
        }

        try
        {
            if (OperatingSystem.IsWindows())
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
                byte[] cipher = ProtectedData.Protect(Encoding.UTF8.GetBytes(proof), null, DataProtectionScope.CurrentUser);
                string temporary = _file + "." + Guid.NewGuid().ToString("N");
                try
                {
                    await File.WriteAllBytesAsync(temporary, cipher).ConfigureAwait(false);
                    File.Move(temporary, _file, true);
                }
                finally
                {
                    File.Delete(temporary);
                }

                return true;
            }

            if (OperatingSystem.IsMacOS())
            {
                // The key goes through stdin, where it is never exposed in the process arguments.
                await CommandAsync("/usr/bin/security", ["-i"], $"add-generic-password -U -a device -s {_service} -w {proof}\nquit\n").ConfigureAwait(false);
            }
            else
            {
                await CommandAsync("secret-tool", ["store", "--label=Baffleword online device", "application", _service, "account", "device"], proof).ConfigureAwait(false);
            }

            return string.Equals(proof, await ReadAsync().ConfigureAwait(false), StringComparison.Ordinal);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or CryptographicException)
        {
            return false;
        }
    }

    /// <summary>Removes this profile's device key after the online profile is deleted.</summary>
    /// <returns>A task completing once the credential store has been asked to forget it.</returns>
    public async Task ForgetAsync()
    {
        if (OperatingSystem.IsWindows())
        {
            File.Delete(_file);
        }
        else if (OperatingSystem.IsMacOS())
        {
            await CommandAsync("/usr/bin/security", ["delete-generic-password", "-a", "device", "-s", _service], null).ConfigureAwait(false);
        }
        else
        {
            await CommandAsync("secret-tool", ["clear", "application", _service, "account", "device"], null).ConfigureAwait(false);
        }
    }

    private static async Task<string?> CommandAsync(string program, string[] arguments, string? input)
    {
        using var child = new Process();
        child.StartInfo = new ProcessStartInfo(program) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string argument in arguments)
        {
            child.StartInfo.ArgumentList.Add(argument);
        }

        try
        {
            child.Start();
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            Task<string> output = child.StandardOutput.ReadToEndAsync(deadline.Token);
            Task<string> errors = child.StandardError.ReadToEndAsync(deadline.Token);
            if (input is not null)
            {
                await child.StandardInput.WriteAsync(input.AsMemory(), deadline.Token).ConfigureAwait(false);
            }

            child.StandardInput.Close();
            await child.WaitForExitAsync(deadline.Token).ConfigureAwait(false);
            await errors.ConfigureAwait(false);
            string value = (await output.ConfigureAwait(false)).Trim();
            return child.ExitCode == 0 && value.Length > 0 ? value : null;
        }
        catch (OperationCanceledException)
        {
            if (!child.HasExited)
            {
                child.Kill();
            }

            return null;
        }
        catch (Exception error) when (error is Win32Exception or IOException)
        {
            return null;
        }
    }
}
