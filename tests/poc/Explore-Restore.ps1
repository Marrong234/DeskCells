# Does Win+D still restore windows after a window was opened and closed on the shown desktop?
. "$PSScriptRoot\Common.ps1"
Start-Check
"overlay running: $([Poc]::Overlay() -ne [IntPtr]::Zero)"
try {
    [Poc]::WinD(); Wait-Ui 1200; "1 show desktop: exposed=$(Exposed)"
    $f = New-TestWindow; "2 window opened: exposed=$(Exposed)"
    [Mouse]::Click(1200, 600, $false); [Poc]::WinD(); Wait-Ui 1200; "3 Win+D: exposed=$(Exposed)"
    $f.Close(); Wait-Ui 500
    foreach ($i in 4..5) { [Poc]::WinD(); Wait-Ui 1500; "$i Win+D: exposed=$(Exposed)" }
} finally { Stop-Check }
