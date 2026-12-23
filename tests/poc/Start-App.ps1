# Starts the debug build with the fixed zone the check scripts expect, in a temporary file instead of the user's own.
param([switch]$Settings, [switch]$KeepData)
if (Get-Process DesktopZones -ErrorAction SilentlyContinue) { 'DesktopZones is already running; close it first'; exit 1 }
$data = "$env:TEMP\DesktopZones-poc\zones.json"
if (-not $KeepData) {
    [void](New-Item -ItemType Directory -Force (Split-Path $data))
    $corners = (6, 2), (11, 2), (11, 5), (9, 5), (9, 4), (6, 4) | ForEach-Object { @{ column = $_[0]; row = $_[1] } }
    $json = @{ version = 1; zones = @(@{ name = ''; color = '#00C8FF'; thickness = 4; corners = $corners }) } | ConvertTo-Json -Depth 5
    [IO.File]::WriteAllText($data, $json)
}
$exe = "$PSScriptRoot\..\..\src\DesktopZones\bin\Debug\net10.0-windows10.0.22000.0\DesktopZones.exe"
$arguments = "--data `"$data`""; if (-not $Settings) { $arguments += ' --background' }
$p = Start-Process $exe $arguments -PassThru; Start-Sleep 3
if ($p.HasExited) { "DesktopZones exited with $($p.ExitCode)"; exit 1 }
