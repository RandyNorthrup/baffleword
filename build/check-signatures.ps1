# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
<#
.SYNOPSIS
Checks that every program in the Windows download has a valid signature, and that the game's own are signed by its maker.

.EXAMPLE
pwsh build/check-signatures.ps1 Baffleword-windows-x64.zip
#>
param([Parameter(Mandatory)][string]$Archive)

$ErrorActionPreference = 'Stop'
$folder = Join-Path ([IO.Path]::GetTempPath()) ([IO.Path]::GetRandomFileName())
try {
    Expand-Archive -LiteralPath $Archive -DestinationPath $folder
    $programs = Get-ChildItem $folder -Recurse -File -Include *.exe, *.dll
    $problems = foreach ($program in $programs) {
        $signature = Get-AuthenticodeSignature -LiteralPath $program.FullName
        if ($signature.Status -ne 'Valid') {
            "$($program.Name): $($signature.Status)"
        }
        elseif ($program.Name -like 'Baffleword*' -and $signature.SignerCertificate.Subject -notmatch '^CN=Randy Northrup(,|$)') {
            "$($program.Name): signed by $($signature.SignerCertificate.Subject)"
        }
        elseif (-not $signature.TimeStamperCertificate) {
            "$($program.Name): the signature has no time stamp, so it would end with the certificate"
        }
    }

    if ($programs.Name -notcontains 'Baffleword.exe') { throw 'The download has no Baffleword.exe.' }
    if ($problems) {
        Write-Output $problems
        throw "$(@($problems).Count) of $($programs.Count) programs fail."
    }

    Write-Output "All $($programs.Count) programs have a valid signature with a time stamp."
}
finally {
    Remove-Item -LiteralPath $folder -Recurse -Force -ErrorAction SilentlyContinue
}
