# Zone style and name label: real mouse input plus the settings window. Starts and stops the app itself.
# Assumes 100% scale and icon size 48. Exit 1 on failure, 2 if skipped. -Shots <folder> saves pictures (they show the desktop).
param($Shots)
. "$PSScriptRoot\Common.ps1"
$data = "$env:TEMP\DeskCells-poc\zones.json"; [void](New-Item -ItemType Directory -Force (Split-Path $data))
# Lines: top y=200, bottom y=500, left x=456, right x=836. The label is 80x20 on the top line.
[IO.File]::WriteAllText($data, '{"version":1,"language":"en","zones":[{"name":"Work","color":"#00C8FF","thickness":4,"labelWidth":80,"labelHeight":20,"corners":[{"column":6,"row":2},{"column":11,"row":2},{"column":11,"row":5},{"column":6,"row":5}]}]}')
& "$PSScriptRoot\Start-App.ps1" -Settings -KeepData; if ($LASTEXITCODE) { exit 1 }
$app = Get-Process DeskCells
Start-Check
$icons = [Explorer]::Icons()
function At { $l = (Zone).labelAt; if ($l) { '{0:N2},{1:N2}' -f $l.column, $l.row } else { 'default' } }
function Shot($name) { if (-not $Shots) { return }
    $b = New-Object Drawing.Bitmap 1920, 1080; $g = [Drawing.Graphics]::FromImage($b); $g.CopyFromScreen(0, 0, 0, 0, $b.Size); $b.Save("$Shots\$name.png"); $g.Dispose(); $b.Dispose() }
function Pattern($id, $type) { (Find $id).GetCurrentPattern((Invoke-Expression "[Windows.Automation.${type}Pattern]::Pattern")) }
function Dialog { $byPid = New-Object Windows.Automation.PropertyCondition $A::ProcessIdProperty, $app.Id
    $byClass = New-Object Windows.Automation.PropertyCondition $A::ClassNameProperty, '#32770'
    foreach ($w in $A::RootElement.FindAll('Children', $byPid)) { if ($w.Current.ClassName -eq '#32770') { return $w }; $d = $w.FindFirst('Children', $byClass); if ($d) { return $d } } }
try {
    Press 'EditButton'; Start-Sleep -Milliseconds 1200
    Drag 480 188 680 120
    Check 'label slides along the top line' ((At) -eq '9.13,2.00') (At)
    Drag 696 188 380 350; $l = (Zone).labelAt
    Check 'label sticks to the left line' ($l.column -eq 6 -and $l.row -gt 2.4 -and $l.row -lt 4.6) (At)
    $y = [int]($l.row * 100); $ends = ($y - 30), ($y + 33) | ForEach-Object { [Poc]::Pixel(438, $_) }
    Check 'drawn turned, outside the line' ("$ends" -eq 'FF00C8FF FF00C8FF') "$ends"
    Shot 'edit-left'

    # Reads upwards, so the text ends at the top: the resize handle is up and to the left.
    Drag 434 ($y - 40) 424 ($y - 80); $z = Zone
    Check 'label resized' ([Math]::Abs($z.labelWidth - 120) -le 1 -and [Math]::Abs($z.labelHeight - 30) -le 1) "$($z.labelWidth)x$($z.labelHeight) at $(At)"
    $row = $z.labelAt.row
    Drag 600 300 676 400; $z = Zone
    Check 'label moves with the zone' ($z.labelAt.column -eq 7 -and [Math]::Abs($z.labelAt.row - $row - 1) -lt 0.001) (At)
    Drag 532 300 608 300; $y = [int]($z.labelAt.row * 100)
    Drag 532 600 608 600
    Check 'label sticks when the line moves' ([Poc]::Pixel(580, $y + 55) -eq 'FF00C8FF' -and [Poc]::Pixel(504, $y + 55) -ne 'FF00C8FF') "$([Poc]::Pixel(580, $y + 55)) corners=$(((Zone).corners | ForEach-Object { "$($_.column),$($_.row)" }) -join ' ')"

    [Mouse]::Down(590, $y); [Mouse]::Up(); Start-Sleep -Milliseconds 50; [Mouse]::Down(590, $y); [Mouse]::Up(); Start-Sleep -Milliseconds 300
    Check 'double click on the label goes to the name box' ((Find 'NameBox').Current.HasKeyboardFocus) ''
    (Pattern 'NameBox' 'Value').SetValue('작업 폴더')

    Press 'ResetLabelButton'; $z = Zone
    Check 'label size and place reset' ($null -eq $z.labelAt -and $null -eq $z.labelWidth -and $null -eq $z.labelHeight) (At)

    # On the bottom line, 10 px from the corner: clear of the drag handle, but where the arc has left the line.
    $tip = [Poc]::Pixel(902, 601)
    (Pattern 'RoundBox' 'SelectionItem').Select(); Start-Sleep -Milliseconds 300
    $tipRound = [Poc]::Pixel(902, 601)
    Check 'round corners' ((Zone).rounded -eq $true -and $tip -ne $tipRound) "tip $tip -> $tipRound"

    (Pattern 'OpenButton' 'Toggle').Toggle(); Start-Sleep -Milliseconds 400; Shot 'palette'
    Press '#7030A0' $A::NameProperty
    Check 'zone color from the palette' ((Zone).color -eq '#7030A0' -and (Pattern 'ColorBox' 'Value').Current.Value -eq '#7030A0') (Zone).color

    # (700,450) is inside the zone; (800,301) is on its top line, clear of the label.
    (Pattern 'FillTransparencySlider' 'RangeValue').SetValue(0); Start-Sleep -Milliseconds 300; $solid = [Poc]::Pixel(700, 450)
    (Pattern 'FillTransparencySlider' 'RangeValue').SetValue(100); Start-Sleep -Milliseconds 300; $clear = [Poc]::Pixel(700, 450)
    (Pattern 'FillTransparencySlider' 'RangeValue').SetValue(60)
    $line = [Poc]::Pixel(800, 301); (Pattern 'BorderTransparencySlider' 'RangeValue').SetValue(50); Start-Sleep -Milliseconds 300
    $half = 299, 300 | ForEach-Object { [Poc]::Pixel(800, $_) }; Shot 'transparent'; $z = Zone
    Check 'inside from solid to clear' ($solid -eq 'FF7030A0' -and $clear -ne $solid -and $z.fillTransparency -eq 60) "$solid -> $clear"
    Check 'border half transparent' ($line -eq 'FF7030A0' -and $half -notcontains $line -and $z.borderTransparency -eq 50) "$line -> $half"
    (Pattern 'BorderTransparencySlider' 'RangeValue').SetValue(0)

    (Find 'FontColor').FindFirst('Descendants', (New-Object Windows.Automation.PropertyCondition $A::AutomationIdProperty, 'OpenButton')).GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle(); Start-Sleep -Milliseconds 400
    Press '#FFFF00' $A::NameProperty
    Check 'text color from the palette' ((Zone).fontColor -eq '#FFFF00') (Zone).fontColor

    # Four units of padding keep the text off (631,290).
    (Find 'LabelColor').FindFirst('Descendants', (New-Object Windows.Automation.PropertyCondition $A::AutomationIdProperty, 'OpenButton')).GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle(); Start-Sleep -Milliseconds 400
    Press '#002060' $A::NameProperty
    Check 'label background from the palette' ((Zone).labelColor -eq '#002060' -and [Poc]::Pixel(631, 290) -eq 'FF002060') "$((Zone).labelColor) $([Poc]::Pixel(631, 290))"

    # The label spans x from 628, y 283-298.
    Check 'label rounded too, but joined to the border' ([Poc]::Pixel(628, 283) -ne 'FF002060' -and [Poc]::Pixel(629, 296) -eq 'FF002060') "$([Poc]::Pixel(628, 283)) $([Poc]::Pixel(629, 296))"

    (Pattern 'FontSizeBox' 'ExpandCollapse').Expand(); Start-Sleep -Milliseconds 300; [Windows.Forms.SendKeys]::SendWait('{HOME}{DOWN 10}{ENTER}'); Start-Sleep -Milliseconds 300
    (Pattern 'FontBox' 'ExpandCollapse').Expand(); Start-Sleep -Milliseconds 300; Shot 'fonts'
    [Windows.Forms.SendKeys]::SendWait('{HOME}{ENTER}'); Start-Sleep -Milliseconds 300; $z = Zone
    Check 'font and size saved' ($z.fontSize -eq 18 -and $z.fontFamily -ne 'Segoe UI') "$($z.fontFamily) $($z.fontSize)"

    (Pattern 'OpenButton' 'Toggle').Toggle(); Start-Sleep -Milliseconds 400
    $more = Find 'MoreButton'; $r = $more.Current.BoundingRectangle; [Mouse]::Click([int]($r.X + $r.Width / 2), [int]($r.Y + $r.Height / 2), $false); Start-Sleep -Milliseconds 700
    $open = Dialog; Shot 'dialog'; [Mouse]::Escape()
    Check 'more colors opens the Windows dialog; cancel keeps the color' ($open -and -not (Dialog) -and (Zone).color -eq '#7030A0') (Zone).color
    Shot 'final'

    (Pattern 'StyleBox' 'ExpandCollapse').Expand(); Start-Sleep -Milliseconds 400; Shot 'styles'
    [Windows.Forms.SendKeys]::SendWait('{HOME}{DOWN 4}{ENTER}'); Start-Sleep -Milliseconds 400; Shot 'neon'
    # The border has moved off the grid line into the zone; the glow is what is left near it.
    $far = [Poc]::Pixel(607, 420); $near = [Poc]::Pixel(615, 420)
    Check 'neon: saved, and drawn inside the grid line' ((Zone).style -eq 'Neon' -and $far -ne 'FF7030A0' -and $near -ne $far) "$far $near"
    (Pattern 'StyleBox' 'ExpandCollapse').Expand(); Start-Sleep -Milliseconds 300; [Windows.Forms.SendKeys]::SendWait('{HOME}{ENTER}'); Start-Sleep -Milliseconds 300
    Check 'solid again' ((Zone).style -eq 'Solid' -and [Poc]::Pixel(607, 420) -eq 'FF7030A0') ([Poc]::Pixel(607, 420))

    $before = Get-Content $data -Raw -Encoding UTF8
    Stop-Process -Id $app.Id -Force; Start-Sleep -Milliseconds 500
    & "$PSScriptRoot\Start-App.ps1" -KeepData; $app = Get-Process DeskCells; Start-Sleep 1
    if (-not (Exposed)) { [Poc]::WinD(); Start-Sleep -Milliseconds 1200 }; Shot 'restart'
    Check 'drawn again after a restart, file unchanged' ([Poc]::Pixel(700, 300) -eq 'FF7030A0' -and $before -eq (Get-Content $data -Raw -Encoding UTF8)) ([Poc]::Pixel(700, 300))
    Check 'icons did not move' (-not (Compare-Object $icons ([Explorer]::Icons()))) "icons=$($icons.Count)"
} catch { Check 'run completed' $false "$_ $($_.InvocationInfo.ScriptLineNumber)" }
finally {
    Get-Process DeskCells -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep -Milliseconds 300
    if (Exposed) { [Poc]::WinD(); Start-Sleep -Milliseconds 800 }
    Stop-Check
}
exit [int]($script:failed -gt 0)
