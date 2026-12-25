# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
<#
.SYNOPSIS
Installs, starts, updates and removes the game, the way a player would.

It uses the real folders of whoever runs it, so it only runs on GitHub's machines.

.PARAMETER Signed
Also checks the signature of the installer and of everything it installs.
#>
param([Parameter(Mandatory)][string]$Setup, [switch]$Signed)

$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true') { throw 'This removes an installed game. Run it in a GitHub workflow.' }

$silent = '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART'
$game = "$env:LOCALAPPDATA\Programs\Baffleword"
$data = "$env:LOCALAPPDATA\Baffleword"
$apps = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall'
$shortcuts = "$([Environment]::GetFolderPath('Programs'))\Baffleword.lnk", "$([Environment]::GetFolderPath('Desktop'))\Baffleword.lnk"

function Confirm-That([string]$What, [bool]$Holds) {
    if (-not $Holds) { throw "Not so: $What." }
    Write-Output "ok: $What"
}

function Install-Game {
    $log = Join-Path $env:RUNNER_TEMP 'setup.log'
    $code = (Start-Process $Setup -ArgumentList ($silent + "/LOG=`"$log`"") -Wait -PassThru).ExitCode
    if ($code) { Get-Content $log | Select-Object -Last 40 | Out-Host }
    $code
}

# What versions 1.0.0 to 1.5.7 left on a computer, with a saved game among it.
New-Item -ItemType Directory "$data\current", "$data\packages" | Out-Null
foreach ($file in 'Update.exe', 'Baffleword.exe', 'current\Baffleword.exe', 'packages\Baffleword-1.5.7-full.nupkg', 'baffleword.db') {
    Set-Content "$data\$file" 'old'
}
New-Item "$apps\Baffleword" -Force | Out-Null
foreach ($shortcut in $shortcuts) { Set-Content $shortcut 'old' }

Confirm-That 'the installer finishes' ((Install-Game) -eq 0)
Confirm-That 'the old game is gone' ((Get-ChildItem $data -Name) -join ' ' -eq 'baffleword.db')
Confirm-That 'the old entry in the list of apps is gone' (-not (Test-Path "$apps\Baffleword"))

$entry = Get-ItemProperty "$apps\Baffleword_is1"
$version = (Get-Item "$game\Baffleword.exe").VersionInfo.ProductVersion -replace '\+.*'
Confirm-That "the list of apps shows Baffleword $version by Randy Northrup" (
    "$($entry.DisplayName) $($entry.DisplayVersion) $($entry.Publisher)" -eq "Baffleword $version Randy Northrup")
$shell = New-Object -ComObject WScript.Shell
foreach ($shortcut in $shortcuts) {
    Confirm-That "$shortcut starts the game" ($shell.CreateShortcut($shortcut).TargetPath -eq "$game\Baffleword.exe")
}
if ($Signed) {
    & "$PSScriptRoot\check-signatures.ps1" $Setup
    & "$PSScriptRoot\check-signatures.ps1" $game
}
python "$PSScriptRoot\smoke.py" $game
if ($LASTEXITCODE) { throw 'The installed game does not start.' }

$env:BAFFLEWORD_PROFILE_DIR = Join-Path $env:RUNNER_TEMP 'profile'
$running = Start-Process "$game\Baffleword.exe" -PassThru
Start-Sleep 15
Confirm-That 'the installer leaves a running game alone' (((Install-Game) -ne 0) -and -not $running.HasExited)
Start-Process "$game\unins000.exe" -ArgumentList $silent -Wait
Start-Sleep 5
Confirm-That 'the uninstaller leaves a running game alone' ((Test-Path "$game\Baffleword.exe") -and -not $running.HasExited)
$running.Kill()
$running.WaitForExit()

Set-Content "$game\Assets\left-over.json" '{}'
Confirm-That 'the installer updates the game' ((Install-Game) -eq 0)
Confirm-That 'an update leaves no old art behind' (-not (Test-Path "$game\Assets\left-over.json"))

Start-Process "$game\unins000.exe" -ArgumentList $silent -Wait
for ($second = 0; (Test-Path $game) -and $second -lt 60; $second++) { Start-Sleep 1 }
Confirm-That 'nothing of the game is left' (-not (Test-Path $game) -and -not (Test-Path "$apps\Baffleword_is1") -and -not ($shortcuts | Where-Object { Test-Path $_ }))
Confirm-That 'the saved game is still there' (Test-Path "$data\baffleword.db")
