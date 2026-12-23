# Looks of the settings window: switches through all of them. Starts and stops the app itself; uses no mouse or keyboard.
# Assumes 100% scale. Exit 1 on failure. -Shots <folder> saves a picture of each.
param($Shots)
. "$PSScriptRoot\Common.ps1"
$data = "$env:TEMP\DesktopZones-poc\zones.json"; [void](New-Item -ItemType Directory -Force (Split-Path $data))
[IO.File]::WriteAllText($data, '{"version":1,"zones":[{"name":"Zone1","color":"#FFC107","thickness":4,"rounded":true,"fontFamily":"Tw Cen MT","fontSize":22,"fontColor":"#FF8585","corners":[{"column":6,"row":2},{"column":9,"row":2},{"column":9,"row":4},{"column":6,"row":4}]},{"name":"Zone 2","color":"#00BDA2","corners":[{"column":10,"row":2},{"column":13,"row":2},{"column":13,"row":3},{"column":11,"row":3},{"column":11,"row":5},{"column":10,"row":5}]}]}')
& "$PSScriptRoot\Start-App.ps1" -Settings -KeepData; if ($LASTEXITCODE) { exit 1 }
$app = Get-Process DesktopZones
function Pattern($e, $type) { $e.GetCurrentPattern((Invoke-Expression "[Windows.Automation.${type}Pattern]::Pattern")) }
function Pick($id, $text) {
    $box = Find $id; (Pattern $box 'ExpandCollapse').Expand(); Start-Sleep -Milliseconds 300
    (Pattern ($box.FindAll('Descendants', (New-Object Windows.Automation.PropertyCondition $A::ControlTypeProperty, ([Windows.Automation.ControlType]::ListItem))) | Where-Object { $_.Current.Name -like "*$text*" } | Select-Object -First 1) 'SelectionItem').Select()
    (Pattern $box 'ExpandCollapse').Collapse(); Start-Sleep -Milliseconds 500
}
function Theme { (Get-Content $data -Raw -Encoding UTF8 | ConvertFrom-Json).theme }
$want = [ordered]@{ Dock = '784x650 F3F6FC'; Orbit = '544x782 101720'; Paper = '424x908 F7F3EB'; Grove = '764x712 EDF5F1'; Iris = '724x694 F4F1FE' }
try {
    $h = $app.MainWindowHandle; $dark = (Get-ItemProperty HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize).AppsUseLightTheme -eq 0
    function Look { $b = [Poc]::Picture($h); "$($b.Width)x$($b.Height) " + $b.GetPixel(10, 100).Name.Substring(2).ToUpper(); if ($args[0] -and $Shots) { $b.Save("$Shots\$($args[0]).png") }; $b.Dispose() }
    $s = Look; Check 'automatic follows Windows' ($s -eq $want[$(if ($dark) { 'Orbit' } else { 'Dock' })]) "dark=$dark $s"
    foreach ($name in $want.Keys) {
        Pick 'ThemeBox' $name; $s = Look $name
        Check "$name shown and saved" ($s -eq $want[$name] -and (Theme) -eq $name) $s
        $all = foreach ($id in 'ZoneList', 'AddButton', 'DeleteButton', 'NameBox', 'ColorBox', 'ThicknessSlider', 'BorderTransparencySlider', 'FillTransparencySlider', 'RoundBox', 'FontBox', 'FontSizeBox', 'ResetLabelButton', 'EditButton', 'AutostartBox', 'ThemeBox', 'ExitButton', 'MinimizeButton', 'CloseButton') { if ((Find $id).Current.IsOffscreen) { $id } }
        Check "$name shows every control" (-not $all) "$all"
    }
    foreach ($e in (Find 'ZoneList').FindAll('Children', [Windows.Automation.Condition]::TrueCondition)) { if ($e.Current.Name -eq 'Zone 2') { (Pattern $e 'SelectionItem').Select() } }
    Start-Sleep -Milliseconds 300
    Check 'choosing another zone fills in its values' ((Pattern (Find 'NameBox') 'Value').Current.Value -eq 'Zone 2' -and (Pattern (Find 'ColorBox') 'Value').Current.Value -eq '#00BDA2') ''
    [void](Look 'Iris-zone2')
    Stop-Process -Id $app.Id -Force; Start-Sleep -Milliseconds 500
    & "$PSScriptRoot\Start-App.ps1" -Settings -KeepData; $app = Get-Process DesktopZones; $h = $app.MainWindowHandle
    $s = Look; Check 'kept after a restart' ($s -eq $want.Iris) $s
    Pick 'ThemeBox' '자동'; Check 'back to automatic' (-not (Theme)) (Look)
} catch { Check 'run completed' $false "$_ $($_.InvocationInfo.ScriptLineNumber)" }
finally { Get-Process DesktopZones -ErrorAction SilentlyContinue | Stop-Process -Force }
exit [int]($script:failed -gt 0)
