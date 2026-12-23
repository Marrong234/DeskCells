# PoC 1-3: border pixels, click-through and Win+D. Exit 1 on failure, 2 if skipped.
# Takes over mouse and keyboard, and minimizes and restores all windows.
param([int]$Cycles = 20, [switch]$InputOnly)
. "$PSScriptRoot\Common.ps1"
Start-Check
try {
    Toggle $true; Start-Sleep -Milliseconds 1000
    if (-not $InputOnly) {
        # Stroke is 4px centred on the edge: x=836 covers 834..837, y=200 covers 198..201.
        $row = 832..839 | ForEach-Object { [Poc]::Pixel($_, 300) -eq $border }
        $col = 196..203 | ForEach-Object { [Poc]::Pixel(600, $_) -eq $border }
        $want = 'False False True True True True False False'
        Check 'vertical edge at physical px' ("$row" -eq $want) "$row"
        Check 'horizontal edge at physical px' ("$col" -eq $want) "$col"
    }
    $points = (456, 300), (600, 200), (836, 300), (760, 500), (684, 450), (560, 400), (640, 300)
    $hit = $points | ForEach-Object { [Poc]::At($_[0], $_[1]) } | Select-Object -Unique
    Check 'hit test on 6 edges and inside' ("$hit" -eq 'SysListView32') "$hit"

    # Real input. The RESULT lines must match a run without the overlay.
    [Mouse]::Click(600, 200, $false); "RESULT click: desktop focused=$(Focused) selected=$([Mouse]::Selected())"
    [Mouse]::Down(836, 450); [Mouse]::DragTo(836, 450, 100, 20); $sel = [Mouse]::Selected(); [Mouse]::Up()
    "RESULT marquee from border: selected=$sel"
    [Mouse]::Click(640, 300, $false); "RESULT click inside: selected=$([Mouse]::Selected())"
    $before = [Poc]::ZOrder(); [Mouse]::Click(836, 300, $true); $w = [Diagnostics.Stopwatch]::StartNew()
    do { Start-Sleep -Milliseconds 50; $new = @([Poc]::ZOrder() | Where-Object { $_ -notin $before -and $_ -notmatch "OVERLAY|Progman|Shell_TrayWnd|minimized" }) } while (-not $new -and $w.ElapsedMilliseconds -lt 3000)
    "RESULT context menu on border: opened=$($new.Count -gt 0)"; "  menu after $($w.ElapsedMilliseconds) ms: $($new -join "; ")"; [Mouse]::Escape(); [Mouse]::Escape()

    if (-not $InputOnly) {
        Toggle $false; Start-Sleep -Milliseconds 600
        $bad = 0; $lat = @()
        for ($i = 0; $i -lt $Cycles; $i++) {
            Toggle $true; $w = [Diagnostics.Stopwatch]::StartNew()
            while ([Poc]::Pixel(600, 200) -ne $border -and $w.ElapsedMilliseconds -lt 1500) { }
            $lat += $w.ElapsedMilliseconds; Start-Sleep -Milliseconds 500
            if ([Poc]::Pixel(600, 200) -ne $border -or -not (AboveDesktop)) { $bad++ }
            Toggle $false; Start-Sleep -Milliseconds 600
            if (-not (AboveDesktop) -or [Poc]::ZOrder()[-1] -notlike '* Progman *') { $bad++ }
        }
        Check "$Cycles Win+D round trips" ($bad -eq 0) "failures=$bad, ms until border visible: max=$(($lat | Measure-Object -Maximum).Maximum) avg=$([int]($lat | Measure-Object -Average).Average)"

        # Last, because opening a window here can end Windows' own show-desktop state.
        Toggle $true; $f = New-TestWindow
        Check 'window covers border' ([Poc]::Pixel(600, 200) -eq 'FFFF0000') ([Poc]::Pixel(600, 200))
        [Mouse]::Click(1200, 600, $false); Wait-Ui 200
        Check 'still covered after desktop click' ([Poc]::Pixel(600, 200) -eq 'FFFF0000') "desktop focused=$(Focused)"
        [Poc]::WinD(); Wait-Ui 1200
        Check 'Win+D while desktop already focused' ([Poc]::Pixel(600, 200) -eq $border) ([Poc]::Pixel(600, 200))
        $f.Close(); Wait-Ui 300
    }
} catch { Check 'run completed' $false $_ }
finally { Stop-Check }
exit [int]($script:failed -gt 0)
