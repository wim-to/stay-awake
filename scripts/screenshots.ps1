# Starts the app in light and in dark mode, uses it the way a person would (mouse clicks and
# keys), checks what it shows to screen readers, and saves a picture of the window at each step.
# Used by CI so a change to the look can be seen without a Windows PC.
param([string]$Exe, [string]$OutDir)

Add-Type -AssemblyName System.Drawing, System.Windows.Forms, UIAutomationClient, UIAutomationTypes
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class Win {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, int x, int y, uint d, IntPtr e);
  public static void Click(int x, int y) { SetCursorPos(x, y); mouse_event(2, 0, 0, 0, IntPtr.Zero); mouse_event(4, 0, 0, 0, IntPtr.Zero); }
}
"@

$AE = [System.Windows.Automation.AutomationElement]
$Scope = [System.Windows.Automation.TreeScope]
$ControlType = [System.Windows.Automation.ControlType]

$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'
if (-not (Test-Path $key)) { New-Item -Path $key -Force | Out-Null }
$settings = 'HKCU:\Software\Stay Awake'
if (-not (Test-Path $settings)) { New-Item -Path $settings -Force | Out-Null }
Set-ItemProperty -Path $settings -Name StartOnOpen -Value 0 -Type DWord

function Shot([IntPtr]$h, [string]$name) {
    [Win]::SetForegroundWindow($h) | Out-Null
    Start-Sleep -Milliseconds 600
    $r = New-Object Win+RECT
    [Win]::GetWindowRect($h, [ref]$r) | Out-Null
    $bmp = New-Object System.Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($r.L, $r.T, 0, 0, $bmp.Size)
    $bmp.Save((Join-Path $OutDir $name)); $g.Dispose(); $bmp.Dispose()
}

function Open-App([string]$what, [string[]]$arguments) {
    if ($arguments) { $p = Start-Process -FilePath $Exe -ArgumentList $arguments -PassThru }
    else { $p = Start-Process -FilePath $Exe -PassThru }
    for ($i = 0; $i -lt 40 -and $p.MainWindowHandle -eq 0; $i++) { Start-Sleep -Milliseconds 250; $p.Refresh() }
    if ($p.MainWindowHandle -eq 0) { throw "The window did not open ($what)" }
    Start-Sleep -Milliseconds 500
    return $p
}

function Close-App($p) {
    Stop-Process -Id $p.Id -Force
    Start-Sleep -Milliseconds 500
}

# When something is not found: list what a screen reader can see in the window, for the log.
function Write-Tree($root) {
    foreach ($el in $root.FindAll($Scope::Subtree, [System.Windows.Automation.Condition]::TrueCondition)) {
        $c = $el.Current
        $patterns = ($el.GetSupportedPatterns() | ForEach-Object { $_.ProgrammaticName }) -join ','
        Write-Host ("  [{0}] name='{1}' class='{2}' id='{3}' patterns={4}" -f $c.ControlType.ProgrammaticName, $c.Name, $c.ClassName, $c.AutomationId, $patterns)
    }
}

# A control in the window, by the name a screen reader says for it.
function Find-ByName($root, [string]$name, [string]$what) {
    $cond = New-Object System.Windows.Automation.PropertyCondition ($AE::NameProperty), $name
    $el = $root.FindFirst($Scope::Descendants, $cond)
    if ($el -eq $null) { Write-Tree $root; throw "'$name' not found ($what)" }
    return $el
}

# An item of an open dropdown list. The list is a window of its own, next to the app's window.
function Find-MenuItem([int]$processId, [string]$name, [string]$what) {
    $byProcess = New-Object System.Windows.Automation.PropertyCondition ($AE::ProcessIdProperty), $processId
    $byName = New-Object System.Windows.Automation.PropertyCondition ($AE::NameProperty), $name
    for ($i = 0; $i -lt 20; $i++) {
        foreach ($window in $AE::RootElement.FindAll($Scope::Children, $byProcess)) {
            $el = $window.FindFirst($Scope::Descendants, $byName)
            if ($el -ne $null) { return $el }
        }
        Start-Sleep -Milliseconds 250
    }
    throw "The choice '$name' was not found in the open list ($what)"
}

# A real mouse click, as a person would do it. The pointer then moves away, so the picture
# shows the control at rest.
function Click-Element($h, $el) {
    [Win]::SetForegroundWindow($h) | Out-Null
    $b = $el.Current.BoundingRectangle
    [Win]::Click([int]($b.X + $b.Width / 2), [int]($b.Y + $b.Height / 2))
    [Win]::SetCursorPos(0, 0) | Out-Null
    Start-Sleep -Milliseconds 500
}

function Get-Value($el) {
    $pattern = $null
    if ($el.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern, [ref]$pattern)) { return $pattern.Current.Value }
    return $null
}

function Get-Toggle($el) {
    $pattern = $null
    if ($el.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern, [ref]$pattern)) { return $pattern.Current.ToggleState.ToString() }
    return $null
}

function Expect([bool]$ok, [string]$what) {
    if (-not $ok) { throw "Check failed: $what" }
    Write-Output "ok   $what"
}

foreach ($mode in 'light', 'dark') {
    Set-ItemProperty -Path $key -Name AppsUseLightTheme -Value ([int]($mode -eq 'light')) -Type DWord

    # 1. Off, then Start (until stopped), then Stop.
    $p = Open-App $mode
    $h = $p.MainWindowHandle
    Shot $h "window-$mode-idle.png"

    $root = $AE::FromHandle($h)
    Click-Element $h (Find-ByName $root 'Start' $mode)
    Start-Sleep -Seconds 2
    Find-ByName $root 'Stop' $mode | Out-Null
    Shot $h "window-$mode-active.png"
    Click-Element $h (Find-ByName $root 'Stop' $mode)
    Find-ByName $root 'Start' $mode | Out-Null

    # 2. The "Keep awake" dropdown: a combo box that says its choice, and opens a list.
    $keep = Find-ByName $root 'Keep awake' $mode
    Expect ($keep.Current.ControlType -eq $ControlType::ComboBox) "$mode`: Keep awake is a combo box for screen readers"
    Expect ((Get-Value $keep) -eq 'Until stopped') "$mode`: Keep awake says 'Until stopped'"
    Click-Element $h $keep
    $item = Find-MenuItem $p.Id 'For a set time' $mode
    Shot $h "window-$mode-keep-awake-list.png"
    Click-Element $h $item
    Expect ((Get-Value $keep) -eq 'For a set time') "$mode`: choosing 'For a set time' from the list works"
    # The Duration row is there now.
    Find-ByName $root 'Hours' $mode | Out-Null
    Find-ByName $root 'Minutes' $mode | Out-Null

    # 3. The "Screen" dropdown, with its longest choice.
    $screen = Find-ByName $root 'Screen' $mode
    Expect ((Get-Value $screen) -eq 'Keep screen on') "$mode`: Screen says 'Keep screen on'"
    Click-Element $h $screen
    $item = Find-MenuItem $p.Id 'Turn off after normal time-out' $mode
    Shot $h "window-$mode-screen-list.png"
    Click-Element $h $item
    Expect ((Get-Value $screen) -eq 'Turn off after normal time-out') "$mode`: choosing a screen option from the list works"
    Shot $h "window-$mode-set-time.png"

    # 4. Start with a set time: the countdown.
    Click-Element $h (Find-ByName $root 'Start' $mode)
    Start-Sleep -Seconds 2
    Find-ByName $root 'Stop' $mode | Out-Null
    Shot $h "window-$mode-set-time-active.png"
    Close-App $p

    # 5. The update notice (shown for the picture; there is no real update), and the keyboard:
    #    Tab goes from Start to Restart to "Keep awake", Down and Up change the choice.
    $p = Open-App "$mode, update notice" '--show-update-notice', '1.5.0'
    $h = $p.MainWindowHandle
    $root = $AE::FromHandle($h)
    Find-ByName $root 'Restart to update' $mode | Out-Null
    [Win]::SetForegroundWindow($h) | Out-Null
    Start-Sleep -Milliseconds 300
    [System.Windows.Forms.SendKeys]::SendWait('{TAB}{TAB}')
    Start-Sleep -Milliseconds 300
    $keep = Find-ByName $root 'Keep awake' $mode
    Expect ($keep.Current.HasKeyboardFocus) "$mode`: Tab reaches the Keep awake dropdown"
    [System.Windows.Forms.SendKeys]::SendWait('{DOWN}')
    Start-Sleep -Milliseconds 300
    Expect ((Get-Value $keep) -eq 'For a set time') "$mode`: the Down key chooses 'For a set time'"
    [System.Windows.Forms.SendKeys]::SendWait('{UP}')
    Start-Sleep -Milliseconds 300
    Expect ((Get-Value $keep) -eq 'Until stopped') "$mode`: the Up key chooses 'Until stopped'"
    [System.Windows.Forms.SendKeys]::SendWait('{DOWN}')
    Start-Sleep -Milliseconds 300
    Shot $h "window-$mode-keyboard-focus.png"
    Click-Element $h (Find-ByName $root 'Start' $mode)
    Start-Sleep -Seconds 2
    Find-ByName $root 'Stop' $mode | Out-Null
    Shot $h "window-$mode-update-notice.png"
    Close-App $p
}

# "Start automatically when opened": the switch turns the setting on, and the app is then active
# right after it opens.
Set-ItemProperty -Path $key -Name AppsUseLightTheme -Value 1 -Type DWord
$p = Open-App 'switch'
$h = $p.MainWindowHandle
$root = $AE::FromHandle($h)
$switch = Find-ByName $root 'Start automatically when opened' 'switch'
Expect ($switch.Current.ControlType -eq $ControlType::CheckBox) "the switch is a check button for screen readers"
Expect ((Get-Toggle $switch) -eq 'Off') "the switch is off at first"
Click-Element $h $switch
Expect ((Get-Toggle $switch) -eq 'On') "a click turns the switch on"
Expect ((Get-ItemProperty -Path $settings -Name StartOnOpen).StartOnOpen -eq 1) "the switch saves Start automatically when opened"
Shot $h "window-light-switch-on.png"
# Space turns it off and on again.
[Win]::SetForegroundWindow($h) | Out-Null
[System.Windows.Forms.SendKeys]::SendWait(' ')
Start-Sleep -Milliseconds 300
Expect ((Get-Toggle $switch) -eq 'Off') "Space turns the switch off"
[System.Windows.Forms.SendKeys]::SendWait(' ')
Start-Sleep -Milliseconds 300
Expect ((Get-Toggle $switch) -eq 'On') "Space turns the switch on again"
Close-App $p

$p = Open-App 'start on open'
Start-Sleep -Seconds 2
$root = $AE::FromHandle($p.MainWindowHandle)
$cond = New-Object System.Windows.Automation.PropertyCondition ($AE::NameProperty), 'Stop'
if ($root.FindFirst($Scope::Descendants, $cond) -eq $null) { throw "Start automatically when opened did not start keeping awake" }
Shot $p.MainWindowHandle "window-light-start-on-open.png"
Close-App $p
Set-ItemProperty -Path $settings -Name StartOnOpen -Value 0 -Type DWord
