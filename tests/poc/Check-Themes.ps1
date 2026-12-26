# Looks of the settings window: switches through all of them. Starts and stops the app itself; uses no mouse or keyboard.
# Assumes 100% scale. Exit 1 on failure. -Shots <folder> saves a picture of each.
param($Shots)
. "$PSScriptRoot\Common.ps1"
$data = "$env:TEMP\DeskCells-poc\zones.json"; [void](New-Item -ItemType Directory -Force (Split-Path $data))
[IO.File]::WriteAllText($data, '{"version":1,"language":"en","zones":[{"name":"Zone1","color":"#FFC107","thickness":4,"rounded":true,"fontFamily":"Tw Cen MT","fontSize":22,"fontColor":"#FF8585","labelColor":"#202943","corners":[{"column":6,"row":2},{"column":9,"row":2},{"column":9,"row":4},{"column":6,"row":4}]},{"name":"Zone 2","color":"#00BDA2","corners":[{"column":10,"row":2},{"column":13,"row":2},{"column":13,"row":3},{"column":11,"row":3},{"column":11,"row":5},{"column":10,"row":5}]}]}')
& "$PSScriptRoot\Start-App.ps1" -Settings -KeepData; if ($LASTEXITCODE) { exit 1 }
$app = Get-Process DeskCells
function Pattern($e, $type) { $e.GetCurrentPattern((Invoke-Expression "[Windows.Automation.${type}Pattern]::Pattern")) }
function Pick($id, $text) {
    $box = Find $id; (Pattern $box 'ExpandCollapse').Expand(); $w = [Diagnostics.Stopwatch]::StartNew()
    $isItem = New-Object Windows.Automation.PropertyCondition $A::ControlTypeProperty, ([Windows.Automation.ControlType]::ListItem)
    do { Start-Sleep -Milliseconds 100; $names = $box.FindAll('Descendants', $isItem); $item = $names | Where-Object { $_.Current.Name -like "*$text*" } | Select-Object -First 1 } while (-not $item -and $w.ElapsedMilliseconds -lt 3000)
    if (-not $item) { throw "$text not offered: $(($names | ForEach-Object { $_.Current.Name }) -join '; ') state=$((Pattern $box 'ExpandCollapse').Current.ExpandCollapseState)" }
    (Pattern $item 'SelectionItem').Select(); (Pattern $box 'ExpandCollapse').Collapse(); Start-Sleep -Milliseconds 500
}
function Theme { (Get-Content $data -Raw -Encoding UTF8 | ConvertFrom-Json).theme }
$want = [ordered]@{ Dock = '784x614 F3F6FC'; Orbit = '784x614 101720'; Paper = '784x614 F7F3EB'; Grove = '784x614 EDF5F1'; Iris = '784x614 F4F1FE' }
try {
    $h = $app.MainWindowHandle; $dark = (Get-ItemProperty HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize).AppsUseLightTheme -eq 0
    function Look { $b = [Poc]::Picture($h); "$($b.Width)x$($b.Height) " + $b.GetPixel(10, 100).Name.Substring(2).ToUpper(); if ($args[0] -and $Shots) { $b.Save("$Shots\$($args[0]).png") }; $b.Dispose() }
    $s = Look; Check 'automatic follows Windows' ($s -eq $want[$(if ($dark) { 'Orbit' } else { 'Dock' })]) "dark=$dark $s"
    foreach ($name in $want.Keys) {
        Pick 'ThemeBox' $name; $s = Look $name
        Check "$name shown and saved" ($s -eq $want[$name] -and (Theme) -eq $name) $s
        $all = foreach ($id in 'ZoneList', 'AddButton', 'DuplicateButton', 'DeleteButton', 'UndoButton', 'RedoButton', 'NameBox', 'StyleBox', 'ColorBox', 'ThicknessSlider', 'BorderTransparencySlider', 'FillTransparencySlider', 'RoundBox', 'FontBox', 'FontSizeBox', 'LabelColor', 'ResetLabelButton', 'EditButton', 'AutostartBox', 'ThemeBox', 'ExitButton', 'MinimizeButton', 'MaximizeButton', 'CloseButton') { if ((Find $id).Current.IsOffscreen) { $id } }
        Check "$name shows every control" (-not $all) "$all"
    }
    foreach ($name in 'Minimal', 'Dashed', 'Zigzag', 'Neon', 'Journal', 'Block', 'Cyber', 'Stitch', 'Spring', 'Summer', 'Autumn', 'Winter', 'Art Deco', 'Circuit', 'Contour', 'Memphis', 'Fret', 'Glass', 'Ridge') { Pick 'StyleBox' $name; $s = (Get-Content $data -Raw -Encoding UTF8 | ConvertFrom-Json).zones[0].style; Check "border style $name saved" ($s -eq $name) $s }
    foreach ($e in (Find 'ZoneList').FindAll('Children', [Windows.Automation.Condition]::TrueCondition)) { if ($e.Current.Name -eq 'Zone 2') { (Pattern $e 'SelectionItem').Select() } }
    Start-Sleep -Milliseconds 300
    Check 'choosing another zone fills in its values' ((Pattern (Find 'NameBox') 'Value').Current.Value -eq 'Zone 2' -and (Pattern (Find 'ColorBox') 'Value').Current.Value -eq '#00BDA2') ''
    [void](Look 'Iris-zone2')
    $w = $A::FromHandle($h); $move = Pattern $w 'Transform'; $state = Pattern $w 'Window'; $wa = [Windows.Forms.Screen]::PrimaryScreen.WorkingArea
    function Box($id) { (Find $id).Current.BoundingRectangle }
    $shape = (Box 'ThicknessSlider').Width; $edit = (Box 'EditButton').Width
    $move.Move(100, 60); $move.Resize(1300, 900); Start-Sleep -Milliseconds 400; $s = Look 'large'
    Check 'larger window: both columns grow, footer stays at the bottom' ($s -like '1300x900*' -and (Box 'ThicknessSlider').Width -gt $shape + 200 -and (Box 'EditButton').Width -gt $edit + 80 -and 960 - (Box 'ExitButton').Bottom -lt 30) $s
    $move.Resize(300, 300); Start-Sleep -Milliseconds 400; $s = Look 'small'
    Check 'stops at the minimum size' ($s -like '660x400*' -and -not (Find 'ExitButton').Current.IsOffscreen) $s
    $move.Resize(660, 614); Start-Sleep -Milliseconds 400; [void](Look 'compact')
    Check 'everything visible at 660x614' (-not (Find 'EditButton').Current.IsOffscreen -and -not (Find 'RoundBox').Current.IsOffscreen -and (Box 'LabelColor').Bottom -lt (Box 'EditButton').Bottom) ''
    (Pattern (Find 'MaximizeButton') 'Invoke').Invoke(); Start-Sleep -Milliseconds 700; $c = Box 'CloseButton'; $x = Box 'ExitButton'; [void](Look 'maximized')
    Check 'maximize fills the screen without cutting anything off' ($state.Current.WindowVisualState -eq 'Maximized' -and $c.Right -eq $wa.Right -and $c.Top -eq $wa.Top -and $x.Bottom -lt $wa.Bottom -and (Find 'MaximizeButton').Current.Name -eq 'Restore') "close=$c work=$wa"
    (Pattern (Find 'MaximizeButton') 'Invoke').Invoke(); Start-Sleep -Milliseconds 700
    Check 'restore returns to the earlier size' ($state.Current.WindowVisualState -eq 'Normal' -and (Look) -like '660x614*') (Look)
    (Pattern (Find 'MinimizeButton') 'Invoke').Invoke(); Start-Sleep -Milliseconds 500; Check 'minimize' ([Poc]::IsIconic($h)) ''

    Stop-Process -Id $app.Id -Force; Start-Sleep -Milliseconds 500
    & "$PSScriptRoot\Start-App.ps1" -Settings -KeepData; $app = Get-Process DeskCells; $h = $app.MainWindowHandle
    $s = Look; Check 'kept after a restart' ($s -eq $want.Iris) $s
    Pick 'ThemeBox' 'Auto'; Check 'back to automatic' (-not (Theme)) (Look)
} catch { Check 'run completed' $false "$_ $($_.InvocationInfo.ScriptLineNumber)" }
finally { Get-Process DeskCells -ErrorAction SilentlyContinue | Stop-Process -Force }
exit [int]($script:failed -gt 0)
