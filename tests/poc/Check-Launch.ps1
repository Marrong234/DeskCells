# PoC 6: starts the app through a real shortcut, launched by Explorer. Starts and stops the app itself.
# Exit 1 on failure, 2 if skipped.
. "$PSScriptRoot\Common.ps1"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$A = [Windows.Automation.AutomationElement]
# Writes the fixture zone, then the shortcut takes over.
& "$PSScriptRoot\Start-App.ps1"; if ($LASTEXITCODE) { exit 1 }
$first = Get-Process DesktopZones; $exe = $first.Path; $data = "$env:TEMP\DesktopZones-poc\zones.json"
Start-Check
$lnk = "$env:TEMP\DesktopZones-poc\Desktop Zones.lnk"
$s = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk); $s.TargetPath = $exe; $s.Arguments = "--data `"$data`""; $s.Save()

function Apps { @(Get-Process DesktopZones -ErrorAction SilentlyContinue) }
function Settings($id) {
    $byPid = New-Object Windows.Automation.PropertyCondition $A::ProcessIdProperty, $id
    $byId = New-Object Windows.Automation.PropertyCondition $A::AutomationIdProperty, 'ExitButton'
    foreach ($w in $A::RootElement.FindAll('Children', $byPid)) { if ($w.FindFirst('Descendants', $byId)) { $w } }
}
function InFront { $h = [Poc]::GetForegroundWindow(); $h -ne [Poc]::Overlay() -and [Poc]::Pid($h) -in (Apps).Id -and -not [Poc]::IsIconic($h) }
# Gives Explorer the foreground, as the user's own click would, then opens the shortcut.
function Launch { [Mouse]::Click(1200, 900, $false); if (InFront) { return -1 }
    $w = [Diagnostics.Stopwatch]::StartNew(); [Explorer]::Open($lnk)
    while (-not (InFront) -and $w.ElapsedMilliseconds -lt 5000) { Start-Sleep -Milliseconds 10 }; $w.ElapsedMilliseconds }
function Press($w, $id) { $w.FindFirst('Descendants', (New-Object Windows.Automation.PropertyCondition $A::AutomationIdProperty, $id)).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }
function Alone { $w = [Diagnostics.Stopwatch]::StartNew(); while ((Apps).Count -ne 1 -and $w.ElapsedMilliseconds -lt 5000) { Start-Sleep -Milliseconds 50 }; (Apps).Count -eq 1 }

try {
    Toggle $true
    Check '--background shows no settings' (@(Settings $first.Id).Count -eq 0) ''
    $times = @{}; $bad = @()
    foreach ($i in 0..19) {
        $state = ('closed', 'minimized', 'unfocused', 'Win+D')[$i % 4]; $w = @(Settings $first.Id)[0]
        if ($w) { $p = $w.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern)
            if ($state -eq 'closed') { $p.Close() } elseif ($state -eq 'minimized') { $p.SetWindowVisualState('Minimized') } elseif ($state -eq 'Win+D') { [Poc]::WinD() }
            Start-Sleep -Milliseconds 600 }
        $ms = Launch; $times[$state] += @($ms)
        if ($ms -lt 0 -or $ms -ge 1000 -or -not (Alone) -or (Apps)[0].Id -ne $first.Id -or @(Settings $first.Id).Count -ne 1) { $bad += "$i/$state/$ms" }
    }
    Check '20 launches: one process, one settings window, in front within 1 s' (-not $bad) "bad=[$bad]"
    $times.Keys | Sort-Object | ForEach-Object { "     $_ : $($times[$_] -join ', ') ms" }

    (Settings $first.Id).GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern).Close(); Start-Sleep -Milliseconds 500
    Check 'border stays after closing settings' (-not $first.HasExited -and [Poc]::Pixel(500, 200) -eq $border) ([Poc]::Pixel(500, 200))

    [void](Launch); Press (Settings $first.Id) 'EditButton'; Start-Sleep -Milliseconds 1200; $edit = [Poc]::At(1200, 900)
    (Settings $first.Id).GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern).Close(); Start-Sleep -Milliseconds 1200
    if (-not (Exposed)) { Toggle $true }
    Check 'closing settings while editing restores click-through' ($edit -like 'HwndWrapper*' -and [Poc]::At(1200, 900) -eq 'SysListView32') "$edit -> $([Poc]::At(1200, 900))"

    [void](Launch); Press (Settings $first.Id) 'ExitButton'; [void]$first.WaitForExit(3000)
    Check 'exit button ends the program' ($first.HasExited -and (Apps).Count -eq 0 -and [Poc]::Pixel(500, 200) -ne $border) "processes=$((Apps).Count)"

    $cold = foreach ($i in 1..3) { Launch; (Apps) | Stop-Process -Force; Start-Sleep -Milliseconds 500 }
    Check 'first start opens settings in front' (($cold | Measure-Object -Maximum).Maximum -lt 5000 -and $cold -notcontains -1) "$($cold -join ', ') ms"

    foreach ($i in 1..5) { [Explorer]::Open($lnk) }; Start-Sleep -Milliseconds 1500; $one = Alone
    Check '5 launches at once: one process, one settings window' ($one -and @(Settings (Apps)[0].Id).Count -eq 1) "processes=$((Apps).Count)"
} catch { Check 'run completed' $false "$_ $($_.InvocationInfo.ScriptLineNumber)" }
finally {
    Get-Process DesktopZones -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep -Milliseconds 300
    Remove-Item $lnk
    if (Exposed) { [Poc]::WinD(); Start-Sleep -Milliseconds 800 }
    Stop-Check
}
exit [int]($script:failed -gt 0)
