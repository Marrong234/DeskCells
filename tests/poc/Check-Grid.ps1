# PoC 4: does the zone follow the real icon grid? Exit 1 on failure, 2 if skipped.
# Changes icon size (and display scale with -Steps 1,2), then restores both from a backup.
# -Steps assumes the current scale is the recommended one (step 0).
param([int[]]$Steps = @(0), [int[]]$Sizes = @(32, 48, 96))
. "$PSScriptRoot\Common.ps1"
[void](Get-Process DesktopZones -ErrorAction Stop)
Start-Check
$dpi0 = [Poc]::MonitorDpi(); $size0 = [Explorer]::IconSize(); $saved = [Explorer]::Backup()
if ($saved.Count -eq 0) { 'no icons read, stopping'; exit 1 }
$file = "$env:LOCALAPPDATA\DesktopZones-icon-backup-$(Get-Date -Format yyyyMMdd-HHmmss).txt"
@("size=$size0") + $saved | Out-File $file -Encoding utf8
"backup: $($saved.Count) icons, size $size0, dpi $dpi0"
function Positions { [Explorer]::Backup() | ForEach-Object { $a = $_.Split('|'); , @([int]$a[0], [int]$a[1]) } }
# Real cell size from icon positions only, independent of the app: the pitch that explains every icon.
function Pitch($values, $about) {
    $min = ($values | Measure-Object -Minimum).Minimum
    ($about - 2)..($about + 2) | Sort-Object { $p = $_; ($values | ForEach-Object { $r = ($_ - $min) % $p; [math]::Min($r, $p - $r) } | Measure-Object -Sum).Sum } | Select-Object -First 1
}
try {
    Toggle $true
    foreach ($step in $Steps) {
        if ($step -ne 0) { [void][Poc]::SetScaleSteps($step); Start-Sleep 5 }
        $scale = [Poc]::MonitorDpi() / 96
        foreach ($s in $Sizes) {
            # Windows keeps placing icons for a while after a resize, at slightly different positions.
            # Judge at the 2 s limit against settled positions, and again later to catch drift.
            [void][Explorer]::SetIconSize($s); Start-Sleep -Milliseconds 2000
            $g = [Explorer]::Spacing(); $pos = Positions
            $px = Pitch ($pos | ForEach-Object { $_[0] }) ([int]($g.X * $scale)); $py = Pitch ($pos | ForEach-Object { $_[1] }) ([int]($g.Y * $scale))
            # Zone edges: right x=11 cells between rows 2-5, top y=2 cells between columns 6-11. Sampled away from icons.
            $ex = 11 * $px; $ey = 2 * $py; $sx = [int](8.5 * $px); $sy = [int](2.5 * $py)
            $want = 'False False True True True True False False'
            foreach ($when in '2 s', '3.5 s') {
                $x = -4..3 | ForEach-Object { [Poc]::Pixel($ex + $_, $sy) -eq $border }; $y = -4..3 | ForEach-Object { [Poc]::Pixel($sx, $ey + $_) -eq $border }
                $ok = "$x" -eq $want -and "$y" -eq $want
                Check "scale $($scale * 100)% size $s cell ${px}x$py at $when" $ok $(if (-not $ok) { "x=[$x] y=[$y]" })
                if ($when -eq '2 s') { Start-Sleep -Milliseconds 1500 }
            }
            $misfit = @($pos | Where-Object { [math]::Abs($_[0] % $px - $pos[0][0] % $px) -gt 1 -or [math]::Abs($_[1] % $py - $pos[0][1] % $py) -gt 1 }).Count
            Check '  every icon within 1px of the grid' ($misfit -eq 0) "misfits=$misfit"
            # Every icon image must stay clear of every grid line (2px on each side of the line).
            $icon = $s * $scale
            $hit = @($pos | Where-Object { $l = $_[0] % $px; $t = $_[1] % $py; $l -lt 2 -or $t -lt 2 -or $l + $icon -gt $px - 2 -or $t + $icon -gt $py - 2 }).Count
            Check "  icon images clear of grid lines" ($hit -eq 0) "overlapping=$hit; first icon offset $($pos[0][0] % $px),$($pos[0][1] % $py), image $icon, cell ${px}x$py"
        }
    }
} catch { Check 'run completed' $false $_ }
finally {
    if ([Poc]::MonitorDpi() -ne $dpi0) { [void][Poc]::SetScaleSteps(0); Start-Sleep 5 }
    [void][Explorer]::SetIconSize($size0); Start-Sleep -Milliseconds 1500
    if (@(Compare-Object $saved ([Explorer]::Backup())).Count) { [void][Explorer]::RestorePositions($saved); Start-Sleep -Milliseconds 800 }
    Check 'scale, icon size and positions restored' ([Poc]::MonitorDpi() -eq $dpi0 -and [Explorer]::IconSize() -eq $size0 -and -not (Compare-Object $saved ([Explorer]::Backup()))) "backup: $file"
    if (Exposed) { [Poc]::WinD(); Start-Sleep -Milliseconds 700 }
    Stop-Check
}
exit [int]($script:failed -gt 0)
