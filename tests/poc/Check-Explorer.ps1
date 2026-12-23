# PoC 3: Explorer restart and forced exit of DesktopZones. Exit 1 on failure, 2 if skipped.
. "$PSScriptRoot\Common.ps1"
if (@((New-Object -ComObject Shell.Application).Windows()).Count -gt 0) { 'SKIPPED: a folder window is open'; exit 2 }
$app = Get-Process DesktopZones -ErrorAction Stop
$ex = [Poc]::GetWindowLong([Poc]::Overlay(), -20)
Check 'no taskbar button (TOOLWINDOW, not APPWINDOW)' (($ex -band 0x40080) -eq 0x80) ('ex={0:X}' -f $ex)
Start-Check
try {
    $icons = [Explorer]::Icons(); $old = [Poc]::GetShellWindow()
    if ($icons.Count -eq 0) { throw 'could not read icon positions' }
    $e = Get-Process explorer | Where-Object { $_.SessionId -eq $app.SessionId } | Sort-Object StartTime | Select-Object -First 1
    $total = [Diagnostics.Stopwatch]::StartNew(); [Explorer]::Restart($e.Id, $e.StartTime.ToFileTime())
    $w = [Diagnostics.Stopwatch]::StartNew(); $launched = $false
    while ([Poc]::GetShellWindow() -in [IntPtr]::Zero, $old -and $w.ElapsedMilliseconds -lt 20000) {
        if ($w.ElapsedMilliseconds -gt 8000 -and -not $launched -and -not (Get-Process explorer -ErrorAction SilentlyContinue)) { Start-Process explorer.exe; $launched = $true }
        Start-Sleep -Milliseconds 20
    }
    $new = [Poc]::GetShellWindow()
    Check 'Explorer restarted' ($new -ne [IntPtr]::Zero -and $new -ne $old) "fallback launch used=$launched"
    $w.Restart(); while (-not (AboveDesktop) -and $w.ElapsedMilliseconds -lt 10000) { Start-Sleep -Milliseconds 20 }
    Check 'overlay back above desktop within 5s of the restart request' ($total.ElapsedMilliseconds -lt 5000) "$($total.ElapsedMilliseconds) ms including Explorer shutdown"
    while ([Poc]::FindWindowEx([IntPtr]::Zero, [IntPtr]::Zero, 'Shell_TrayWnd', [NullString]::Value) -eq [IntPtr]::Zero -and $w.ElapsedMilliseconds -lt 20000) { Start-Sleep -Milliseconds 100 }
    Start-Sleep 4
    $diff = @(Compare-Object $icons ([Explorer]::Icons())).Count
    Check 'icon positions unchanged' ($diff -eq 0) "icons=$($icons.Count) differences=$diff"
    Check 'same DesktopZones process' (-not $app.HasExited) ''
    Toggle $true; Start-Sleep -Milliseconds 800
    Check 'border visible after restart' ([Poc]::Pixel(600, 200) -eq $border -and (AboveDesktop)) ([Poc]::Pixel(600, 200))
    $size = [Explorer]::IconSize()
    try {
        [void][Explorer]::SetIconSize($(if ($size -eq 32) { 48 } else { 32 })); Start-Sleep 2; $g = [Explorer]::Spacing()
        Check 'zone follows the grid after restart (100% scale)' ([Poc]::Pixel([int](8.5 * $g.X), 2 * $g.Y) -eq $border) "cell $($g.X)x$($g.Y)"
    } finally { [void][Explorer]::SetIconSize($size); Start-Sleep 2 }
    Check 'icon positions unchanged after resize' (-not (Compare-Object $icons ([Explorer]::Icons()))) ''
    Toggle $false; Start-Sleep -Milliseconds 500; Toggle $true; Start-Sleep -Milliseconds 500
    Stop-Process -Id $app.Id -Force; Start-Sleep -Milliseconds 700
    Check 'desktop clean after forced exit' ([Poc]::Pixel(600, 200) -ne $border -and (Exposed)) ([Poc]::Pixel(600, 200))
    Toggle $false
} catch { Check 'run completed' $false $_ }
finally { Stop-Check; "explorer processes: $(@(Get-Process explorer -ErrorAction SilentlyContinue).Count)" }
exit [int]($script:failed -gt 0)
