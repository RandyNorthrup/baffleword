# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
<#
.SYNOPSIS
Checks that the Windows installer, or every program in the zip or in the folder of an installed game, has a valid
signature, and that the game's own are signed by its maker.

.EXAMPLE
pwsh build/check-signatures.ps1 Baffleword-windows-x64-setup.exe
#>
param([Parameter(Mandatory)][string]$Path)

$ErrorActionPreference = 'Stop'
$unpacked = Join-Path ([IO.Path]::GetTempPath()) ([IO.Path]::GetRandomFileName())
try {
    if ([IO.Path]::GetExtension($Path) -eq '.zip') {
        Expand-Archive -LiteralPath $Path -DestinationPath $unpacked
        $programs = Get-ChildItem $unpacked -Recurse -File -Include *.exe, *.dll
    }
    else {
        $programs = Get-ChildItem $Path -Recurse -File -Include *.exe, *.dll
    }
    $problems = foreach ($program in $programs) {
        $signature = Get-AuthenticodeSignature -LiteralPath $program.FullName
        if ($signature.Status -ne 'Valid') {
            "$($program.Name): $($signature.Status)"
        }
        elseif ($program.Name -match '^(Baffleword|unins)' -and $signature.SignerCertificate.Subject -notmatch '^CN=Randy Northrup(,|$)') {
            "$($program.Name): signed by $($signature.SignerCertificate.Subject)"
        }
        elseif (-not $signature.TimeStamperCertificate) {
            "$($program.Name): the signature has no time stamp, so it would end with the certificate"
        }
    }

    if (-not ($programs.Name -match '^Baffleword.*\.exe$')) { throw "$Path has no Baffleword program." }
    if ($problems) {
        Write-Output $problems
        throw "$(@($problems).Count) of $(@($programs).Count) programs fail."
    }

    Write-Output "$(@($programs).Count) checked: every signature is valid and has a time stamp."
}
finally {
    Remove-Item -LiteralPath $unpacked -Recurse -Force -ErrorAction SilentlyContinue
}
