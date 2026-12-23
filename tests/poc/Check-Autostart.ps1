# Autostart: toggles the checkbox, checks the registry, and runs the registered command. Uses no mouse or keyboard.
# Does not sign out, so the real start at sign-in is a manual check. Exit 1 on failure, 2 if skipped.
. "$PSScriptRoot\Common.ps1"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$A = [Windows.Automation.AutomationElement]
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$approved = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run'
function Value($key) { (Get-ItemProperty $key -ErrorAction SilentlyContinue).DesktopZones }
if ((Value $run) -or (Value $approved)) { 'SKIPPED: autostart is already set up on this PC'; exit 2 }
function Box {
    $byPid = New-Object Windows.Automation.PropertyCondition $A::ProcessIdProperty, (Get-Process DesktopZones).Id
    $byId = New-Object Windows.Automation.PropertyCondition $A::AutomationIdProperty, 'AutostartBox'
    foreach ($w in $A::RootElement.FindAll('Children', $byPid)) { $e = $w.FindFirst('Descendants', $byId); if ($e) { return $e.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern) } }
}
function State { "$((Box).Current.ToggleState)" }
function Flip { (Box).Toggle(); Start-Sleep -Milliseconds 300 }
function Stop-App { Get-Process DesktopZones -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep -Milliseconds 500 }
function Restart-App { Stop-App; & "$PSScriptRoot\Start-App.ps1" -Settings }
$others = (Get-Item $run).Property -join '|'
try {
    Restart-App; $exe = (Get-Process DesktopZones).Path
    Check 'off by default' ((State) -eq 'Off' -and -not (Value $run)) (State)
    Flip; $command = Value $run
    Check 'on: registered with the full path' ($command -eq "`"$exe`" --background") ''
    Restart-App; Check 'still on after a restart' ((State) -eq 'On') (State)

    Set-ItemProperty $approved DesktopZones ([byte[]](3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0)) -Type Binary
    Restart-App; Check 'shown as off when switched off in Task Manager' ((State) -eq 'Off') (State)
    Flip; Check 'turning it on again clears that switch' ((State) -eq 'On' -and -not (Value $approved) -and (Value $run)) (State)

    Stop-App
    $started = ([wmiclass]'Win32_Process').Create($command, 'C:\Windows\System32').ReturnValue; Start-Sleep 3
    Check 'the registered command shows borders only' ($started -eq 0 -and @(Get-Process DesktopZones).Count -eq 1 -and [Poc]::IsWindowVisible([Poc]::Overlay()) -and -not (Box)) "start=$started"

    Restart-App; Flip
    Check 'off: registration removed, others untouched' ((State) -eq 'Off' -and -not (Value $run) -and ((Get-Item $run).Property -join '|') -eq $others) (State)
} catch { Check 'run completed' $false "$_ $($_.InvocationInfo.ScriptLineNumber)" }
finally {
    Stop-App
    foreach ($k in $run, $approved) { if (Value $k) { Remove-ItemProperty $k DesktopZones } }
}
exit [int]($script:failed -gt 0)
