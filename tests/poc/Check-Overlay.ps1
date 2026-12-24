# The overlay must find its way back over the whole monitor. After a sign-in it once stayed at the default place and size
# of a new window, which shifted all zones. Starts and stops the app itself; no mouse or keyboard. Exit 1 on failure.
. "$PSScriptRoot\Common.ps1"
& "$PSScriptRoot\Start-App.ps1"; if ($LASTEXITCODE) { exit 1 }
$o = [Poc]::Overlay(); $screen = [Windows.Forms.Screen]::PrimaryScreen.Bounds; $want = "0,0 $($screen.Width),$($screen.Height)"
function Place { $r = New-Object Poc+RECT; [void][Poc]::GetWindowRect($o, [ref]$r); "$($r.L),$($r.T) $($r.R),$($r.B)" }
try {
    Check 'covers the monitor' ((Place) -eq $want) (Place)
    [void][Poc]::SetWindowPos($o, [IntPtr]::Zero, 208, 208, 1440, 753, 0x14); $moved = Place; Start-Sleep -Milliseconds 2500
    Check 'comes back within 2.5 s after being moved' ($moved -ne $want -and (Place) -eq $want) "$moved -> $(Place)"
    Check 'still directly above the desktop' (AboveDesktop) ''
} finally { Get-Process DeskCells -ErrorAction SilentlyContinue | Stop-Process -Force }
exit [int]($script:failed -gt 0)
