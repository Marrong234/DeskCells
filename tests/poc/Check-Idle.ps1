# PoC 1: window styles, idle CPU and memory. Needs a running DesktopZones.exe.
Add-Type -Path "$PSScriptRoot\Native.cs" -ReferencedAssemblies System.Drawing
$p = Get-Process DesktopZones -ErrorAction Stop
$h = [Poc]::Overlay(); $ex = [Poc]::GetWindowLong($h, -20)
foreach ($s in @{ LAYERED = 0x80000; TRANSPARENT = 0x20; NOACTIVATE = 0x8000000; TOOLWINDOW = 0x80 }.GetEnumerator()) { "$($s.Key): $(($ex -band $s.Value) -ne 0)" }
"APPWINDOW: $(($ex -band 0x40000) -ne 0)  TOPMOST: $(($ex -band 8) -ne 0)"
$n = 0; [void][Poc]::SHQueryUserNotificationState([ref]$n); "notification state (5 = normal): $n"
$shell = Get-Process explorer | Sort-Object StartTime | Select-Object -First 1; $sc = $shell.TotalProcessorTime
$c = $p.TotalProcessorTime; $m0 = $p.PrivateMemorySize64; $t = Get-Date; Start-Sleep 60; $p.Refresh(); $shell.Refresh()
$ms = ($p.TotalProcessorTime - $c).TotalMilliseconds; $wall = ((Get-Date) - $t).TotalMilliseconds
"CPU over $([int]($wall/1000))s: {0:N3}% of one core" -f (100 * $ms / $wall)
"private {0:N0} MB, working set {1:N0} MB, handles {2}" -f ($p.PrivateMemorySize64/1MB), ($p.WorkingSet64/1MB), $p.HandleCount
"private memory change: {0:N1} MB; Explorer CPU over the same time: {1:N3}% of one core" -f (($p.PrivateMemorySize64 - $m0)/1MB), (100 * ($shell.TotalProcessorTime - $sc).TotalMilliseconds / $wall)
