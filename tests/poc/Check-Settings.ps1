# Settings window: first run, new and duplicated zones, undo, keyboard and failed saves. Starts and stops the app itself.
# Types keys and shows the desktop. Assumes 100% scale. Exit 1 on failure, 2 if skipped. -Shots <folder> saves pictures of the window.
param($Shots)
. "$PSScriptRoot\Common.ps1"
$data = "$env:TEMP\DeskCells-poc\zones.json"; [void](New-Item -ItemType Directory -Force (Split-Path $data))
[IO.File]::WriteAllText($data, '{"version":1,"zones":[]}')
& "$PSScriptRoot\Start-App.ps1" -Settings -KeepData; if ($LASTEXITCODE) { exit 1 }
$app = Get-Process DeskCells; $h = $app.MainWindowHandle
Start-Check
function Zones { @((Get-Content $data -Raw -Encoding UTF8 | ConvertFrom-Json).zones | Where-Object { $_ }) }
function Shape($z) { ($z.corners | ForEach-Object { "$($_.column),$($_.row)" }) -join ' ' }
function Pattern($id, $type) { (Find $id).GetCurrentPattern((Invoke-Expression "[Windows.Automation.${type}Pattern]::Pattern")) }
function Shot($name) { if ($Shots) { $b = [Poc]::Picture($h); $b.Save("$Shots\$name.png"); $b.Dispose() } }
# Only types while the settings window is in front, so that no key ends up in another program.
function Keys($keys, $id) { if ([Poc]::GetForegroundWindow() -ne $h) { $A::FromHandle($h).SetFocus(); Start-Sleep -Milliseconds 200 }; if ($id) { (Find $id).SetFocus() }
    if ([Poc]::GetForegroundWindow() -ne $h) { throw 'the settings window is not in front' }
    [Windows.Forms.SendKeys]::SendWait($keys); Start-Sleep -Milliseconds 400 }
function Focus { $A::FocusedElement.Current.AutomationId }
function Seen($id) { try { -not (Find $id).Current.IsOffscreen } catch { $false } }
try {
    Check 'first run explains what to do' ((Seen 'NoZones') -and -not (Find 'EditButton').Current.IsEnabled) ''; Shot 'empty'
    $r = $A::FromHandle($h).Current.BoundingRectangle; $place = "$($r.X) $($r.Y) $($r.Width) $($r.Height)"
    Press 'AddButton'; Start-Sleep -Milliseconds 1200; $z = @(Zones); $made = Shape $z[0]
    Check 'new zone: desktop shown, editing, name selected' ((Exposed) -eq $false -and [Poc]::At(1200, 900) -like 'HwndWrapper*' -and (Focus) -eq 'NameBox' -and $z.Count -eq 1) "focus=$(Focus) at=$([Poc]::At(1200, 900))"
    Keys 'Mail'; Check 'typing names it' (@(Zones)[0].name -eq 'Mail') @(Zones)[0].name; Shot 'editing'
    Keys '^z'; Check 'undo takes back the typing at once' (@(Zones)[0].name -eq 'Zone 1' -and (Pattern 'NameBox' 'Value').Current.Value -eq 'Zone 1') @(Zones)[0].name
    Keys '^y'; Check 'redo' (@(Zones)[0].name -eq 'Mail') @(Zones)[0].name

    Keys '{RIGHT}{DOWN}' 'ShapeKeys'; $moved = Shape @(Zones)[0]
    $want = (($made -split ' ') | ForEach-Object { $c, $r = $_ -split ','; "$([int]$c + 1),$([int]$r + 1)" }) -join ' '
    Check 'arrow keys move the zone' ($moved -eq $want) "$made -> $moved"
    Keys ' {LEFT}'; $corner = Shape @(Zones)[0]
    Check 'Space picks a corner, arrows move only that' (@(Compare-Object ($moved -split ' ') ($corner -split ' ')).Count -eq 2) "$moved -> $corner"
    Keys '{INSERT}'; $more = @(@(Zones)[0].corners).Count; Shot 'corner'
    Keys '{DELETE}'; Check 'Insert and Delete change the corners' ($more -eq 5 -and (Shape @(Zones)[0]) -eq $corner) "$more $(Shape @(Zones)[0])"

    Keys '^d'; $z = @(Zones); Check 'duplicate: same look, one cell further, name selected' ($z.Count -eq 2 -and $z[1].name -eq 'Mail copy' -and $z[1].color -eq $z[0].color -and (Shape $z[1]) -ne (Shape $z[0]) -and (Focus) -eq 'NameBox') "$($z.name -join ', ')"
    (Pattern 'ThicknessSlider' 'RangeValue').SetValue(9); Start-Sleep -Milliseconds 400
    $list = (Find 'ZoneList').FindAll('Children', [Windows.Automation.Condition]::TrueCondition)
    $list | Where-Object { $_.Current.Name -eq 'Mail' } | ForEach-Object { $_.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select() }; Start-Sleep -Milliseconds 200
    Keys '^z'; $z = @(Zones); Check 'undo works on the zone that was changed' ($z[1].thickness -eq 4 -and $z.Count -eq 2) "$($z.thickness -join ',')"
    Keys '^z'; Check 'undo takes back the duplicate, still editing' (@(Zones).Count -eq 1 -and (Seen 'ShapeKeys')) "$(@(Zones).Count)"
    Keys '{ESC}'; Start-Sleep -Milliseconds 1200
    Check 'Esc ends editing and brings the windows back' (-not (Seen 'ShapeKeys') -and -not (Exposed) -and [Poc]::At(600, 200) -notlike 'HwndWrapper*') ([Poc]::At(600, 200))

    $r = $A::FromHandle($h).Current.BoundingRectangle; Check 'same window size and place as before' ("$($r.X) $($r.Y) $($r.Width) $($r.Height)" -eq $place) "$r was $place"
    Keys '{F2}'; Check 'F2 goes to the name' ((Focus) -eq 'NameBox') (Focus)
    (Find 'ZoneList').FindFirst('Children', [Windows.Automation.Condition]::TrueCondition).SetFocus()
    $order = foreach ($i in 1..32) { $e = $A::FocusedElement.Current; if ($e.AutomationId) { $e.AutomationId } else { 'item' }; [Windows.Forms.SendKeys]::SendWait('{TAB}'); Start-Sleep -Milliseconds 60 }; $o = $order -join ' '
    Check 'Tab: list, settings, footer, title bar' ($o -match '^item AddButton DuplicateButton DeleteButton EditButton NameBox .*ThemeBox ExitButton .*MinimizeButton MaximizeButton CloseButton') $o

    # The first color field is the border's. No # typed.
    Keys '12' 'ColorBox'; $hint = Seen 'ProblemText'; Shot 'color'
    Keys '3456'; Check 'color typed without #, with help on the way' ($hint -and @(Zones)[0].color -eq '#123456' -and -not (Seen 'ProblemText')) "$hint $(@(Zones)[0].color)"

    $lock = [IO.File]::Open($data, 'Open', 'Read', 'Read')
    try { (Pattern 'ThicknessSlider' 'RangeValue').SetValue(7); Start-Sleep -Milliseconds 700; $said = Seen 'SaveProblem'; $said = Seen 'SaveProblemText'; Shot 'save-failed' } finally { $lock.Close() }
    Check 'failed save is reported, the app goes on' ($said -and -not $app.HasExited -and @(Zones)[0].thickness -eq 4) ''
    Press 'SaveAgainButton'; Check 'saved on the next try' (@(Zones)[0].thickness -eq 7 -and -not (Seen 'SaveProblemText')) @(Zones)[0].thickness
} catch { Check 'run completed' $false "$_ $($_.InvocationInfo.ScriptLineNumber)" }
finally {
    Get-Process DeskCells -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep -Milliseconds 300
    if (Exposed) { [Poc]::WinD(); Start-Sleep -Milliseconds 800 }
    Stop-Check
}
exit [int]($script:failed -gt 0)
