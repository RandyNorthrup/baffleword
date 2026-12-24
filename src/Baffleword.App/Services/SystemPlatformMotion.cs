// <copyright file="SystemPlatformMotion.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.App.Services;

using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;

/// <summary>
/// Reads the operating system's motion setting: Windows' "Animation effects" (SPI_GETCLIENTAREAANIMATION), macOS's
/// Reduce motion (<c>com.apple.universalaccess reduceMotion</c>) and GNOME's <c>enable-animations</c>. Anything it
/// can't read counts as no preference.
/// </summary>
/// <param name="logger">The logger.</param>
public sealed class SystemPlatformMotion(ILogger<SystemPlatformMotion> logger) : IPlatformMotion
{
    private static readonly TimeSpan _commandTimeout = TimeSpan.FromSeconds(2);

    private readonly ILogger<SystemPlatformMotion> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <inheritdoc/>
    public bool PrefersReducedMotion()
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                return NativeMethods.SystemParametersInfo(NativeMethods.GetClientAreaAnimation, 0, out int animations, 0) && animations == 0;
            }

            if (OperatingSystem.IsMacOS())
            {
                return Read("defaults", "read com.apple.universalaccess reduceMotion") is "1" or "true";
            }

            if (OperatingSystem.IsLinux())
            {
                return Read("gsettings", "get org.gnome.desktop.interface enable-animations") is "false";
            }
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException or DllNotFoundException or EntryPointNotFoundException)
        {
            _logger.LogInformation(ex, "Couldn't read the platform's motion setting; following none");
        }

        return false;
    }

    private static string? Read(string command, string arguments)
    {
        var start = new ProcessStartInfo(command, arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        using Process? process = Process.Start(start);
        if (process is null)
        {
            return null;
        }

        if (!process.WaitForExit(_commandTimeout))
        {
            process.Kill();
            return null;
        }

        return process.ExitCode == 0 ? process.StandardOutput.ReadToEnd().Trim() : null;
    }

    private static class NativeMethods
    {
        /// <summary>SPI_GETCLIENTAREAANIMATION: whether Windows' animation effects are on.</summary>
        public const uint GetClientAreaAnimation = 0x1042;

        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SystemParametersInfo(uint action, uint parameter, out int value, uint update);
    }
}
