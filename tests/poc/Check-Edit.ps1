# PoC 5: edits a zone with real mouse input and checks the saved file. Starts and stops the app itself.
# Assumes 100% scale and icon size 48. Exit 1 on failure, 2 if skipped.
. "$PSScriptRoot\Common.ps1"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$A = [Windows.Automation.AutomationElement]
& "$PSScriptRoot\Start-App.ps1" -Settings; if ($LASTEXITCODE) { exit 1 }
$data = "$env:TEMP\DesktopZones-poc\zones.json"; $app = Get-Process DesktopZones
Start-Check
$icons = [Explorer]::Icons()
function Find($id) {
    $byPid = New-Object Windows.Automation.PropertyCondition $A::ProcessIdProperty, $app.Id
    $byId = New-Object Windows.Automation.PropertyCondition $A::AutomationIdProperty, $id
    foreach ($w in $A::RootElement.FindAll('Children', $byPid)) { $e = $w.FindFirst('Descendants', $byId); if ($e) { return $e } }
    throw "control $id not found"
}
function Press($id) { (Find $id).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 300 }
function Zone { (Get-Content $data -Raw -Encoding UTF8 | ConvertFrom-Json).zones[0] }
function Shape { ((Zone).corners | ForEach-Object { "$($_.column),$($_.row)" }) -join ' ' }
function Drag($x0, $y0, $x, $y) { [Mouse]::Down($x0, $y0); [Mouse]::DragTo($x0, $y0, $x, $y); [Mouse]::Up() }
function Want($name, $shape) { $s = Shape; Check $name ($s -eq $shape) "[$s]" }
try {
    Press 'EditButton'; Start-Sleep -Milliseconds 1200
    $under = [Poc]::At(1200, 900)
    Check 'desktop shown and overlay takes the mouse' ($under -like 'HwndWrapper*') $under
    Check 'settings window still visible' (-not (Find 'EditButton').Current.IsOffscreen) ''

    Drag 836 200 925 110;  Want 'move a corner, snapped' '6,2 12,1 11,5 9,5 9,4 6,4'
    Drag 760 500 765 610;  Want 'add a corner from an edge' '6,2 12,1 11,5 10,6 9,5 9,4 6,4'
    [Mouse]::Click(760, 600, $true); Want 'right click removes a corner' '6,2 12,1 11,5 9,5 9,4 6,4'
    Drag 600 300 680 400;  Want 'move the whole zone' '7,3 13,2 12,6 10,6 10,5 7,5'
    Drag 532 300 1000 560; $s = Shape
    Check 'crossing shape refused' (($s -split ' ')[0] -ne '13,6' -and ($s -split ' ').Count -eq 6) "[$s]"
    foreach ($i in 1..8) { $c = (Zone).corners[-1]; [Mouse]::Click($c.column * 76, $c.row * 100, $true) }
    Check 'never fewer than 3 corners' (@((Zone).corners).Count -ge 3) "[$(Shape)]"

    # Style. Read a pixel on the middle of the first edge if it is horizontal or vertical, else skip to the file.
    (Find 'NameBox').GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('작업 폴더')
    (Find 'ColorBox').GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('#FF572')
    $partial = (Zone).color
    (Find 'ColorBox').GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('#FF5722')
    (Find 'ThicknessSlider').GetCurrentPattern([Windows.Automation.RangeValuePattern]::Pattern).SetValue(8); Start-Sleep -Milliseconds 300
    $z = Zone
    Check 'name, color and thickness saved' ($z.name -eq '작업 폴더' -and $z.color -eq '#FF5722' -and $z.thickness -eq 8) "$($z.name) $($z.color) $($z.thickness)"
    Check 'unfinished color ignored' ($partial -eq '#00C8FF') $partial

    Press 'AddButton'; $n = @((Get-Content $data -Raw -Encoding UTF8 | ConvertFrom-Json).zones)
    Check 'new zone added' ($n.Count -eq 2) "zones=$($n.Count) corners=$((($n[1].corners) | ForEach-Object { "$($_.column),$($_.row)" }) -join ' ')"
    $l = $n[1].corners[0].column * 76; $t = $n[1].corners[0].row * 100

    Press 'EditButton'; Start-Sleep -Milliseconds 1500
    Check 'other windows restored after editing' (-not (Exposed)) ([Poc]::At(600, 200))
    $before = Get-Content $data -Raw -Encoding UTF8
    if (-not (Exposed)) { [Poc]::WinD(); Start-Sleep -Milliseconds 1200 }
    $under = ($t, ($t + 100)) | ForEach-Object { [Poc]::At($l + 100, $_) } | Select-Object -Unique
    Check 'click-through is back' ("$under" -eq 'SysListView32') "$under"
    $p1 = [Poc]::Pixel($l + 100, $t)

    Stop-Process -Id $app.Id -Force; Start-Sleep -Milliseconds 500; $gone = [Poc]::Pixel($l + 100, $t)
    & "$PSScriptRoot\Start-App.ps1" -KeepData; $app = Get-Process DesktopZones; Start-Sleep 1
    if (-not (Exposed)) { [Poc]::WinD(); Start-Sleep -Milliseconds 1200 }
    $p2 = [Poc]::Pixel($l + 100, $t)
    Check 'same border after restart' ($p1 -eq $p2 -and $p1 -ne $gone) "before=$p1 closed=$gone after=$p2"
    Check 'file unchanged by restart' ($before -eq (Get-Content $data -Raw -Encoding UTF8)) ''
    Check 'icons did not move' (-not (Compare-Object $icons ([Explorer]::Icons()))) "icons=$($icons.Count)"
} catch { Check 'run completed' $false "$_ $($_.InvocationInfo.ScriptLineNumber)" }
finally {
    Get-Process DesktopZones -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep -Milliseconds 300
    if (Exposed) { [Poc]::WinD(); Start-Sleep -Milliseconds 800 }
    Stop-Check
}
exit [int]($script:failed -gt 0)
