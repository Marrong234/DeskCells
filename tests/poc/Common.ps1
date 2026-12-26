Add-Type -Path "$PSScriptRoot\Native.cs", "$PSScriptRoot\Input.cs", "$PSScriptRoot\Explorer.cs" -ReferencedAssemblies System.Drawing, System.Core, Microsoft.CSharp
Add-Type -AssemblyName System.Windows.Forms
[void][Poc]::SetProcessDpiAwarenessContext([IntPtr](-4))
[void][Poc]::SetThreadDpiAwarenessContext([IntPtr](-4))
$border = 'FF00C8FF'; $script:failed = 0
function Check($name, $ok, $info) { if (-not $ok) { $script:failed++ }; "{0} {1} {2}" -f $(if ($ok) { 'PASS' } else { 'FAIL' }), $name, $info }
# Focus can stay on the desktop after a restore, so test whether the desktop is exposed instead.
function Exposed { [Poc]::At(600, 200) -eq 'SysListView32' }
function Focused { [Poc]::Class([Poc]::GetForegroundWindow()) -in 'Progman', 'WorkerW' }
function Wait-Ui($ms) { $w = [Diagnostics.Stopwatch]::StartNew(); while ($w.ElapsedMilliseconds -lt $ms) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 20 } }
function Toggle($want) {
    [Poc]::WinD(); $w = [Diagnostics.Stopwatch]::StartNew()
    while ((Exposed) -ne $want -and $w.ElapsedMilliseconds -lt 3000) { Start-Sleep -Milliseconds 5 }
    if ((Exposed) -ne $want) { throw "Win+D did not switch to exposed=$want" }
}
function AboveDesktop { $z = @([Poc]::ZOrder()); $i = [array]::FindIndex($z, [Predicate[object]] { param($s) $s -like '*OVERLAY*' }); $i -ge 0 -and $z[$i + 1] -like '* Progman *' }
function New-TestWindow { $f = New-Object Windows.Forms.Form -Property @{ StartPosition = 'Manual'; Left = 500; Top = 100; Width = 250; Height = 250; BackColor = 'Red'; Text = 'PoC check' }; $f.Show(); $f.Activate(); Wait-Ui 600; $f }
function Start-Check {
    if (-not [Poc]::WaitForIdle(3000, 60000)) { 'SKIPPED: the PC is in use'; exit 2 }
    if (Exposed) { 'SKIPPED: a normal window must cover (600,200)'; exit 2 }
    [Poc]::RememberOpenWindows()
    $script:cursor = New-Object Poc+POINT; [void][Mouse]::GetCursorPos([ref]$script:cursor)
}
function Stop-Check { if ([Mouse]::Interference) { "NOTE: the mouse was moved by someone else $([Mouse]::Interference) times; results may be wrong" }; [void][Mouse]::SetCursorPos($script:cursor.X, $script:cursor.Y); "windows reopened by the script: $([Poc]::ReopenWindows())" }
# UI Automation helpers for scripts that set $app and $data.
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$A = [Windows.Automation.AutomationElement]
function Find($id, $by = $A::AutomationIdProperty) {
    $byPid = New-Object Windows.Automation.PropertyCondition $A::ProcessIdProperty, $app.Id
    $byId = New-Object Windows.Automation.PropertyCondition $by, $id
    foreach ($w in $A::RootElement.FindAll('Children', $byPid)) { $e = $w.FindFirst('Descendants', $byId); if ($e) { return $e } }
    throw "control $id not found"
}
function Press($id, $by = $A::AutomationIdProperty) { (Find $id $by).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 300 }
# Without drawing it: puts the new zone in the middle of the screen.
function Add-Zone { Press 'AddButton'; Start-Sleep -Milliseconds 1200; Press 'ShapeKeys' }
function Zone { (Get-Content $data -Raw -Encoding UTF8 | ConvertFrom-Json).zones[0] }
function Drag($x0, $y0, $x, $y) { [Mouse]::Down($x0, $y0); [Mouse]::DragTo($x0, $y0, $x, $y); [Mouse]::Up() }
