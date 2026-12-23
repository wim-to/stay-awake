# Starts the app in light and in dark mode, uses it the way a person would (mouse clicks and
# keys), checks what it tells screen readers, and saves a picture of the window at each step.
# Used by CI so a change to the look can be seen without a Windows PC.
param([string]$Exe, [string]$OutDir)

# Any error stops the script and fails the build.
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Drawing, System.Windows.Forms
Add-Type -ReferencedAssemblies Accessibility -TypeDefinition @"
using System; using System.Collections.Generic; using System.Runtime.InteropServices; using Accessibility;
public static class Win {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int how);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
  // What the X in the title bar sends: WM_SYSCOMMAND with SC_CLOSE.
  public static void ClickClose(IntPtr h) { PostMessage(h, 0x0112, (IntPtr)0xF060, IntPtr.Zero); }
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, int x, int y, uint d, IntPtr e);
  // The contrast theme switch of Windows, only as a flag: the colours stay as they are.
  [StructLayout(LayoutKind.Sequential)] struct HIGHCONTRAST { public int Size, Flags; public IntPtr Scheme; }
  [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)] static extern bool Spi(uint action, int size, ref HIGHCONTRAST hc, uint how);
  public static bool SetHighContrast(bool on) {
    HIGHCONTRAST hc = new HIGHCONTRAST(); hc.Size = Marshal.SizeOf(typeof(HIGHCONTRAST)); hc.Flags = on ? 1 : 0;
    return Spi(0x43, hc.Size, ref hc, 0);
  }
  public static void Click(int x, int y) { SetCursorPos(x, y); mouse_event(2, 0, 0, 0, IntPtr.Zero); mouse_event(4, 0, 0, 0, IntPtr.Zero); }
  public static void RightClick(int x, int y) { SetCursorPos(x, y); mouse_event(8, 0, 0, 0, IntPtr.Zero); mouse_event(16, 0, 0, 0, IntPtr.Zero); }
}

// What the app tells screen readers (Microsoft Active Accessibility): name, role, value and state.
public static class Acc {
  public const int RoleComboBox = 46, RoleCheckButton = 44, StateFocused = 4, StateChecked = 16;
  delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent, EnumProc cb, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr h, uint id, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object acc);
  [DllImport("oleacc.dll")] static extern int AccessibleChildren(IAccessible container, int start, int count, [Out] object[] children, out int obtained);

  static IAccessible Get(IntPtr h) {
    Guid iid = new Guid("618736E0-3C3D-11CF-810C-00AA00389B71"); object o;
    try { return AccessibleObjectFromWindow(h, 0xFFFFFFFC, ref iid, out o) == 0 ? o as IAccessible : null; } catch (Exception) { return null; }
  }
  public static string Name(IntPtr h) { try { IAccessible a = Get(h); return a == null ? null : a.get_accName(0); } catch (Exception) { return null; } }
  public static string Value(IntPtr h) { try { IAccessible a = Get(h); return a == null ? null : a.get_accValue(0); } catch (Exception) { return null; } }
  public static int Role(IntPtr h) { try { IAccessible a = Get(h); object r = a == null ? null : a.get_accRole(0); return r is int ? (int)r : -1; } catch (Exception) { return -1; } }
  public static int State(IntPtr h) { try { IAccessible a = Get(h); object s = a == null ? null : a.get_accState(0); return s is int ? (int)s : 0; } catch (Exception) { return 0; } }

  // The visible control inside a window that has this name for screen readers.
  public static IntPtr Find(IntPtr window, string name) {
    IntPtr found = IntPtr.Zero;
    EnumChildWindows(window, delegate(IntPtr h, IntPtr l) {
      if (IsWindowVisible(h) && Name(h) == name) { found = h; return false; }
      return true;
    }, IntPtr.Zero);
    return found;
  }

  // The name of the visible control inside a window that has the keyboard focus. A frame around
  // a text box comes before the text box itself, so the last match is the innermost one.
  public static string FocusedName(IntPtr window) {
    string name = null;
    EnumChildWindows(window, delegate(IntPtr h, IntPtr l) {
      if (IsWindowVisible(h) && (State(h) & StateFocused) != 0) name = Name(h);
      return true;
    }, IntPtr.Zero);
    return name;
  }

  // All controls of a window as lines of text, for the log.
  public static string[] Describe(IntPtr window) {
    List<string> lines = new List<string>();
    EnumChildWindows(window, delegate(IntPtr h, IntPtr l) {
      lines.Add(string.Format("  name='{0}' role={1} value='{2}' state={3} visible={4}", Name(h), Role(h), Value(h), State(h), IsWindowVisible(h)));
      return true;
    }, IntPtr.Zero);
    return lines.ToArray();
  }

  // An item of an open list or menu of this program, by its text: left, top, width, height on
  // the screen. The list is a window of its own, next to the app's window.
  public static int[] MenuItem(int processId, string name) {
    int[] rect = null;
    EnumWindows(delegate(IntPtr h, IntPtr l) {
      uint pid; GetWindowThreadProcessId(h, out pid);
      if (pid != (uint)processId || !IsWindowVisible(h)) return true;
      try {
        IAccessible a = Get(h); if (a == null) return true;
        int n = a.accChildCount; if (n <= 0) return true;
        object[] kids = new object[n]; int got;
        AccessibleChildren(a, 0, n, kids, out got);
        for (int i = 0; i < got; i++) {
          IAccessible child = kids[i] as IAccessible;
          int x, y, w, hh;
          if (child != null) {
            if (child.get_accName(0) != name) continue;
            child.accLocation(out x, out y, out w, out hh, 0);
          } else {
            if (a.get_accName(kids[i]) != name) continue;
            a.accLocation(out x, out y, out w, out hh, kids[i]);
          }
          rect = new int[] { x, y, w, hh };
          return false;
        }
      } catch (Exception) { }
      return true;
    }, IntPtr.Zero);
    return rect;
  }
}
"@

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

# Only one Stay Awake runs at a time, so the next one is started after this one is really gone.
function Close-App($p) {
    Stop-Process -Id $p.Id -Force
    if (-not $p.WaitForExit(10000)) { throw "The app did not end" }
    Start-Sleep -Milliseconds 500
}

# How many copies of the app are running.
function Count-Apps {
    return @(Get-Process -Name ([IO.Path]::GetFileNameWithoutExtension($Exe)) -ErrorAction SilentlyContinue).Count
}

# A control in the window, by the name a screen reader says for it. When it is not there, the
# log lists what a screen reader can find in the window.
function Find-Control([IntPtr]$h, [string]$name, [string]$what) {
    for ($i = 0; $i -lt 8; $i++) {
        $c = [Acc]::Find($h, $name)
        if ($c -ne [IntPtr]::Zero) { return $c }
        Start-Sleep -Milliseconds 250
    }
    [Acc]::Describe($h) | ForEach-Object { Write-Host $_ }
    throw "'$name' not found ($what)"
}

# A real mouse click on a point of the screen, as a person would do it. The pointer then moves
# away, so the picture shows the control at rest.
function Click-At([IntPtr]$h, [int]$x, [int]$y) {
    [Win]::SetForegroundWindow($h) | Out-Null
    [Win]::Click($x, $y)
    [Win]::SetCursorPos(0, 0) | Out-Null
    Start-Sleep -Milliseconds 500
}

# A click with the right mouse button in the middle of a control.
function RightClick-Control([IntPtr]$h, [IntPtr]$control) {
    $r = New-Object Win+RECT
    [Win]::GetWindowRect($control, [ref]$r) | Out-Null
    [Win]::SetForegroundWindow($h) | Out-Null
    [Win]::RightClick([int](($r.L + $r.R) / 2), [int](($r.T + $r.B) / 2))
    [Win]::SetCursorPos(0, 0) | Out-Null
    Start-Sleep -Milliseconds 500
}

function Click-Control([IntPtr]$h, [IntPtr]$control) {
    $r = New-Object Win+RECT
    [Win]::GetWindowRect($control, [ref]$r) | Out-Null
    Click-At $h ([int](($r.L + $r.R) / 2)) ([int](($r.T + $r.B) / 2))
}

# Clicks a choice in the list that a dropdown has opened, after taking a picture of the list.
function Click-Choice([IntPtr]$h, [int]$processId, [string]$name, [string]$what, [string]$picture) {
    $rect = $null
    for ($i = 0; $i -lt 20 -and $rect -eq $null; $i++) {
        $rect = [Acc]::MenuItem($processId, $name)
        if ($rect -eq $null) { Start-Sleep -Milliseconds 250 }
    }
    if ($rect -eq $null) { throw "The choice '$name' was not found in the open list ($what)" }
    if ($picture) { Shot $h $picture }
    Click-At $h ([int]($rect[0] + $rect[2] / 2)) ([int]($rect[1] + $rect[3] / 2))
}

function Send-Keys([IntPtr]$h, [string]$keys) {
    [Win]::SetForegroundWindow($h) | Out-Null
    [System.Windows.Forms.SendKeys]::SendWait($keys)
    Start-Sleep -Milliseconds 400
}

function Expect([bool]$ok, [string]$what) {
    if (-not $ok) { throw "Check failed: $what" }
    Write-Host "ok   $what"
}

# Whether the window shows a text like this (a label, as a screen reader reads it).
function Says([IntPtr]$h, [string]$pattern) {
    return @([Acc]::Describe($h) | Where-Object { $_ -like "*name='$pattern'*" }).Count -gt 0
}

# What the app asks of Windows right now, from Windows' own list (powercfg /requests): the
# parts of that list (DISPLAY, SYSTEM, ...) that name the app. Empty when it asks for nothing.
function Awake-Requests {
    $lines = & powercfg /requests
    if ($LASTEXITCODE -ne 0 -or @($lines | Where-Object { $_ -match '^SYSTEM:' }).Count -eq 0) {
        $lines | ForEach-Object { Write-Host $_ }
        throw "powercfg /requests did not list the requests"
    }
    $file = [IO.Path]::GetFileName($Exe)
    $part = ''
    $found = @()
    foreach ($line in $lines) {
        if ($line -match '^([A-Z]+):\s*$') { $part = $Matches[1] }
        elseif ($line -like "*$file*") { $found += $part }
    }
    return ,@($found | Sort-Object -Unique)
}

# Waits until the app asks for exactly these parts, and says what it asked for when it does not.
function Expect-Requests([string[]]$wanted, [string]$what) {
    $wanted = @($wanted | Sort-Object)
    for ($i = 0; $i -lt 12; $i++) {
        $now = Awake-Requests
        if (($now -join ',') -eq ($wanted -join ',')) { break }
        Start-Sleep -Milliseconds 250
    }
    if (($now -join ',') -ne ($wanted -join ',')) { & powercfg /requests | ForEach-Object { Write-Host $_ } }
    Expect (($now -join ',') -eq ($wanted -join ',')) "$what (Windows lists: '$($now -join ',')')"
}

# In a picture of the window: how many rows have the 1 px line of a card in exactly its own
# colour, with the window's background at its left and the card at its right.
function Count-CrispCardEdges([string]$picture, [string]$app, [string]$stroke, [string]$card) {
    $bmp = New-Object System.Drawing.Bitmap (Join-Path $OutDir $picture)
    $a = [System.Drawing.ColorTranslator]::FromHtml($app).ToArgb()
    $l = [System.Drawing.ColorTranslator]::FromHtml($stroke).ToArgb()
    $c = [System.Drawing.ColorTranslator]::FromHtml($card).ToArgb()
    $rows = 0
    for ($y = 0; $y -lt $bmp.Height; $y++) {
        for ($x = 1; $x -lt 60; $x++) {
            if ($bmp.GetPixel($x, $y).ToArgb() -eq $l -and $bmp.GetPixel($x - 1, $y).ToArgb() -eq $a -and $bmp.GetPixel($x + 1, $y).ToArgb() -eq $c) { $rows++; break }
        }
    }
    $bmp.Dispose()
    return $rows
}

# The longest unbroken horizontal run of one exact colour in a picture.
function Longest-Run([string]$picture, [string]$color) {
    $bmp = New-Object System.Drawing.Bitmap (Join-Path $OutDir $picture)
    $c = [System.Drawing.ColorTranslator]::FromHtml($color).ToArgb()
    $best = 0
    for ($y = 0; $y -lt $bmp.Height; $y++) {
        $run = 0
        for ($x = 0; $x -lt $bmp.Width; $x++) {
            if ($bmp.GetPixel($x, $y).ToArgb() -eq $c) { $run++; if ($run -gt $best) { $best = $run } } else { $run = 0 }
        }
    }
    $bmp.Dispose()
    return $best
}

function Is-Checked([IntPtr]$control) { return ([Acc]::State($control) -band [Acc]::StateChecked) -ne 0 }
function Has-Focus([IntPtr]$control) { return ([Acc]::State($control) -band [Acc]::StateFocused) -ne 0 }

foreach ($mode in 'light', 'dark') {
    Set-ItemProperty -Path $key -Name AppsUseLightTheme -Value ([int]($mode -eq 'light')) -Type DWord

    # 1. Off, then Start (until stopped), then Stop.
    $p = Open-App $mode
    $h = $p.MainWindowHandle
    Shot $h "window-$mode-idle.png"
    # The lines around the cards are 1 px in their own colour, not 2 px at half strength.
    if ($mode -eq 'light') { $edges = Count-CrispCardEdges "window-$mode-idle.png" '#F3F3F3' '#E0E0E0' '#FBFBFB' }
    else { $edges = Count-CrispCardEdges "window-$mode-idle.png" '#202020' '#3D3D3D' '#2B2B2B' }
    Expect ($edges -ge 150) "$mode`: the line around the cards is sharp ($edges rows)"
    Expect (Says $h 'Off') "$mode`: the window says Off"
    Expect-Requests @() "$mode`: while Off the app asks Windows for nothing"

    Click-Control $h (Find-Control $h 'Start' $mode)
    Start-Sleep -Seconds 2
    $stop = Find-Control $h 'Stop' $mode
    Expect (Says $h 'On for *') "$mode`: the window says how long it has been on"
    Expect-Requests 'DISPLAY', 'SYSTEM' "$mode`: Keep screen on asks Windows to keep the PC and the screen on"
    Shot $h "window-$mode-active.png"
    Click-Control $h $stop
    Find-Control $h 'Start' $mode | Out-Null
    Expect-Requests @() "$mode`: Stop gives the PC back to its normal power settings"

    # 2. The "Keep awake" dropdown: a combo box that says its choice, and opens a list.
    $keep = Find-Control $h 'Keep awake' $mode
    Expect ([Acc]::Role($keep) -eq [Acc]::RoleComboBox) "$mode`: Keep awake is a combo box for screen readers"
    Expect ([Acc]::Value($keep) -eq 'Until stopped') "$mode`: Keep awake says 'Until stopped'"
    Click-Control $h $keep
    Click-Choice $h $p.Id 'For a set time' $mode "window-$mode-keep-awake-list.png"
    Expect ([Acc]::Value($keep) -eq 'For a set time') "$mode`: choosing 'For a set time' from the list works"
    # The Duration row is there now.
    Find-Control $h 'Hours' $mode | Out-Null
    Find-Control $h 'Minutes' $mode | Out-Null

    # 3. The "Screen" dropdown, with its longest choice.
    $screen = Find-Control $h 'Screen' $mode
    Expect ([Acc]::Role($screen) -eq [Acc]::RoleComboBox) "$mode`: Screen is a combo box for screen readers"
    Expect ([Acc]::Value($screen) -eq 'Keep screen on') "$mode`: Screen says 'Keep screen on'"
    Click-Control $h $screen
    Click-Choice $h $p.Id 'Turn off after normal time-out' $mode "window-$mode-screen-list.png"
    Expect ([Acc]::Value($screen) -eq 'Turn off after normal time-out') "$mode`: choosing a screen option from the list works"
    Shot $h "window-$mode-set-time.png"
    # The line under the Hours and Minutes fields is drawn in its own, strong colour.
    $under = Longest-Run "window-$mode-set-time.png" $(if ($mode -eq 'light') { '#5C5C5C' } else { '#C8C8C8' })
    Expect ($under -ge 40) "$mode`: the line under the number fields has its full colour ($under px)"

    # 4. Start with a set time: the countdown.
    Click-Control $h (Find-Control $h 'Start' $mode)
    Start-Sleep -Seconds 2
    Find-Control $h 'Stop' $mode | Out-Null
    Expect (Says $h '* left') "$mode`: a set time counts down"
    Expect-Requests 'SYSTEM' "$mode`: with the screen on its normal time-out only the PC is kept awake"
    Shot $h "window-$mode-set-time-active.png"
    Close-App $p

    # 5. The update notice (shown for the picture; there is no real update), and the keyboard:
    #    Tab goes from Start to Restart to "Keep awake", Down and Up change the choice.
    $p = Open-App "$mode, update notice" '--show-update-notice', '1.5.0'
    $h = $p.MainWindowHandle
    Find-Control $h 'Restart to update' $mode | Out-Null
    $keep = Find-Control $h 'Keep awake' $mode
    Send-Keys $h '{TAB}{TAB}'
    Expect (Has-Focus $keep) "$mode`: Tab reaches the Keep awake dropdown"
    Send-Keys $h '{DOWN}'
    Expect ([Acc]::Value($keep) -eq 'For a set time') "$mode`: the Down key chooses 'For a set time'"
    Send-Keys $h '{UP}'
    Expect ([Acc]::Value($keep) -eq 'Until stopped') "$mode`: the Up key chooses 'Until stopped'"
    Send-Keys $h '{DOWN}'
    Shot $h "window-$mode-keyboard-focus.png"
    # Space opens the list, Up and Enter choose from it.
    Send-Keys $h ' '
    Expect ($null -ne [Acc]::MenuItem($p.Id, 'Until stopped')) "$mode`: Space opens the list"
    Send-Keys $h '{UP}{ENTER}'
    Expect ([Acc]::Value($keep) -eq 'Until stopped') "$mode`: Up and Enter choose from the open list"
    Send-Keys $h '{DOWN}'
    # Tab goes through the Hours and Minutes boxes, and Shift+Tab goes back out of them.
    Send-Keys $h '{TAB}'
    Expect ([Acc]::FocusedName($h) -eq 'Hours') "$mode`: Tab goes from Keep awake to Hours"
    Send-Keys $h '{TAB}'
    Expect ([Acc]::FocusedName($h) -eq 'Minutes') "$mode`: Tab goes from Hours to Minutes"
    Send-Keys $h '+{TAB}'
    Expect ([Acc]::FocusedName($h) -eq 'Hours') "$mode`: Shift+Tab goes from Minutes back to Hours"
    Send-Keys $h '+{TAB}'
    Expect (Has-Focus $keep) "$mode`: Shift+Tab goes from Hours back to Keep awake"
    Click-Control $h (Find-Control $h 'Start' $mode)
    Start-Sleep -Seconds 2
    Find-Control $h 'Stop' $mode | Out-Null
    Shot $h "window-$mode-update-notice.png"
    Close-App $p
}

# "Start automatically when opened": the switch turns the setting on, and the app is then active
# right after it opens.
Set-ItemProperty -Path $key -Name AppsUseLightTheme -Value 1 -Type DWord
$p = Open-App 'switch'
$h = $p.MainWindowHandle
$switch = Find-Control $h 'Start automatically when opened' 'switch'
Expect ([Acc]::Role($switch) -eq [Acc]::RoleCheckButton) "the switch is a check button for screen readers"
Expect (-not (Is-Checked $switch)) "the switch is off at first"
Click-Control $h $switch
Expect (Is-Checked $switch) "a click turns the switch on"
Expect ((Get-ItemProperty -Path $settings -Name StartOnOpen).StartOnOpen -eq 1) "the switch saves Start automatically when opened"
RightClick-Control $h $switch
Expect (Is-Checked $switch) "a click with the right mouse button leaves the switch as it is"
Expect ((Get-ItemProperty -Path $settings -Name StartOnOpen).StartOnOpen -eq 1) "a click with the right mouse button saves nothing"
Shot $h "window-light-switch-on.png"
Send-Keys $h ' '
Expect (-not (Is-Checked $switch)) "Space turns the switch off"
Expect ((Get-ItemProperty -Path $settings -Name StartOnOpen).StartOnOpen -eq 0) "the switch saves that it is off again"
Send-Keys $h ' '
Expect (Is-Checked $switch) "Space turns the switch on again"
Close-App $p

# A restart to update is not opening the app: while Off it stays Off, also with the switch on.
$p = Open-App 'restart while Off' '--restarted'
Start-Sleep -Seconds 1
Find-Control $p.MainWindowHandle 'Start' 'a restart to update turned keeping awake on by itself' | Out-Null
Close-App $p

$p = Open-App 'start on open'
Start-Sleep -Seconds 2
Find-Control $p.MainWindowHandle 'Stop' 'Start automatically when opened did not start keeping awake' | Out-Null
Shot $p.MainWindowHandle "window-light-start-on-open.png"
Close-App $p
Set-ItemProperty -Path $settings -Name StartOnOpen -Value 0 -Type DWord

# "Open when you sign in": the switch writes the entry in Windows' list of startup apps, and what
# Windows Settings says about that entry wins.
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$approved = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run'
function Run-Entry { return (Get-ItemProperty -Path $run -ErrorAction SilentlyContinue).'Stay Awake' }
$p = Open-App 'sign-in switch'
$h = $p.MainWindowHandle
$switch = Find-Control $h 'Open when you sign in' 'sign-in switch'
Expect (-not (Is-Checked $switch)) "Open when you sign in is off at first"
Click-Control $h $switch
Expect (Is-Checked $switch) "a click turns Open when you sign in on"
Expect ((Run-Entry) -eq "`"$Exe`" --tray") "Windows opens the app in the tray at sign-in"
Close-App $p
if (-not (Test-Path $approved)) { New-Item -Path $approved -Force | Out-Null }
Set-ItemProperty -Path $approved -Name 'Stay Awake' -Value ([byte[]](3,0,0,0,0,0,0,0,0,0,0,0)) -Type Binary
$p = Open-App 'turned off in Windows Settings'
$h = $p.MainWindowHandle
$switch = Find-Control $h 'Open when you sign in' 'sign-in switch'
Expect (-not (Is-Checked $switch)) "the switch is off when the app is turned off in Windows Settings"
Expect ($null -ne (Run-Entry)) "looking at the switch does not change the entry"
Click-Control $h $switch
Expect (Is-Checked $switch) "the switch turns it on again"
Click-Control $h $switch
Expect (-not (Is-Checked $switch)) "a second click turns it off"
Expect ($null -eq (Run-Entry)) "turning it off removes the entry"
Close-App $p

# Opened at sign-in: only the tray icon. Opening the app again shows the window.
$p = Start-Process -FilePath $Exe -ArgumentList '--tray' -PassThru
Start-Sleep -Seconds 3
$p.Refresh()
Expect (-not $p.HasExited) "the app runs after it is opened in the tray"
Expect ($p.MainWindowHandle -eq 0) "opened in the tray it shows no window"
$second = Start-Process -FilePath $Exe -PassThru
Expect ($second.WaitForExit(15000)) "a second copy ends by itself while the first one is in the tray"
for ($i = 0; $i -lt 40 -and $p.MainWindowHandle -eq 0; $i++) { Start-Sleep -Milliseconds 250; $p.Refresh() }
Expect ($p.MainWindowHandle -ne 0) "opening the app again shows the window of the one in the tray"
Shot $p.MainWindowHandle "window-light-from-tray.png"
Close-App $p

# A Windows contrast theme: the window takes the colours of the theme.
Expect ([Win]::SetHighContrast($true)) "the contrast theme is switched on for the test"
try {
    $p = Open-App 'contrast theme'
    Shot $p.MainWindowHandle "window-contrast.png"
    $picture = New-Object System.Drawing.Bitmap (Join-Path $OutDir 'window-contrast.png')
    # A point in the margin at the left, halfway down: the background of the window.
    $margin = $picture.GetPixel(12, [int]($picture.Height / 2)).ToArgb()
    $picture.Dispose()
    Expect ($margin -eq [System.Drawing.SystemColors]::Window.ToArgb()) "with a contrast theme the window has the theme's background"
    Close-App $p
}
finally { [Win]::SetHighContrast($false) | Out-Null }

# Only one Stay Awake runs at a time. Starting it again while it sits in the tray brings the
# window of the running one back, and the second copy ends by itself.
$p = Open-App 'first copy'
$h = $p.MainWindowHandle
[Win]::ShowWindow($h, 6) | Out-Null   # minimize: the window goes to the tray
Start-Sleep -Milliseconds 1000
Expect (-not [Win]::IsWindowVisible($h)) "a minimized window is hidden in the tray"
$second = Start-Process -FilePath $Exe -PassThru
Expect ($second.WaitForExit(15000)) "a second copy ends by itself"
Expect ((Count-Apps) -eq 1) "starting the app a second time leaves exactly one Stay Awake running"
$p.Refresh()
Expect (-not $p.HasExited) "the first copy keeps running"
for ($i = 0; $i -lt 20 -and -not [Win]::IsWindowVisible($h); $i++) { Start-Sleep -Milliseconds 250 }
Expect ([Win]::IsWindowVisible($h)) "starting the app a second time shows the window of the running one"
Shot $h "window-light-second-start.png"

# After "Restart to update" the new version starts while the old one is still closing: it waits
# for the old one instead of giving up, and then opens.
$next = Start-Process -FilePath $Exe -ArgumentList '--restarted' -PassThru
Start-Sleep -Seconds 2
$next.Refresh()
Expect (-not $next.HasExited) "a copy started by Restart to update waits for the old one"
Expect ($next.MainWindowHandle -eq 0) "it opens no window while the old one is still there"
Close-App $p
for ($i = 0; $i -lt 60 -and $next.MainWindowHandle -eq 0; $i++) { Start-Sleep -Milliseconds 250; $next.Refresh() }
Expect ($next.MainWindowHandle -ne 0) "it opens once the old one is gone"
Expect ((Count-Apps) -eq 1) "after the restart exactly one Stay Awake is running"
Close-App $next

# "Restart to update" hands the running session to the new version: a set time of 1 hour and 30
# minutes that started half an hour ago is carried on, with the set time back in its fields.
$started = [DateTime]::UtcNow.AddMinutes(-30)
$ends = $started.AddMinutes(90)
$p = Open-App 'carry on after Restart' '--restarted', '--resume', "$($ends.Ticks)", '2', "$($started.Ticks)"
$h = $p.MainWindowHandle
Find-Control $h 'Stop' 'a session handed on by Restart was not carried on' | Out-Null
$said = [Acc]::Describe($h)
if (@($said | Where-Object { $_ -like "*name='Hours'*value='1'*" }).Count -eq 0 -or @($said | Where-Object { $_ -like "*name='Minutes'*value='30'*" }).Count -eq 0) { $said | ForEach-Object { Write-Host $_ } }
Expect (@($said | Where-Object { $_ -like "*name='Hours'*value='1'*" }).Count -gt 0) "after Restart the Hours field shows the set time again"
Expect (@($said | Where-Object { $_ -like "*name='Minutes'*value='30'*" }).Count -gt 0) "after Restart the Minutes field shows the set time again"
Shot $h "window-light-carried-on.png"
Close-App $p

# A set time ends by itself: the session stops and the PC goes back to its normal power settings.
$started = [DateTime]::UtcNow.AddMinutes(-1)
$ends = [DateTime]::UtcNow.AddSeconds(12)
$p = Open-App 'the end of a set time' '--restarted', '--resume', "$($ends.Ticks)", '2', "$($started.Ticks)"
$h = $p.MainWindowHandle
Find-Control $h 'Stop' 'a set time that has 12 seconds left is not running' | Out-Null
Expect-Requests 'DISPLAY', 'SYSTEM' "a set time keeps the PC awake until its end"
$ended = $false
for ($i = 0; $i -lt 80 -and -not $ended; $i++) { Start-Sleep -Milliseconds 250; $ended = ([Acc]::Find($h, 'Start') -ne [IntPtr]::Zero) }
Expect $ended "a set time stops by itself at its end"
Expect (Says $h 'Off') "after the end of a set time the window says Off"
Expect-Requests @() "after the end of a set time the app asks Windows for nothing"
Close-App $p

# The X of the window: while Off the app exits, while on it keeps running in the tray.
$p = Open-App 'close while Off'
[Win]::ClickClose($p.MainWindowHandle)
Expect ($p.WaitForExit(10000)) "closing the window while Off exits the app"
Start-Sleep -Milliseconds 500

$p = Open-App 'close while on'
$h = $p.MainWindowHandle
Click-Control $h (Find-Control $h 'Start' 'close while on')
Find-Control $h 'Stop' 'close while on' | Out-Null
[Win]::ClickClose($h)
Start-Sleep -Seconds 2
$p.Refresh()
Expect (-not $p.HasExited) "closing the window while on keeps the app running"
Expect (-not [Win]::IsWindowVisible($h)) "the closed window is hidden in the tray"
Expect-Requests 'DISPLAY', 'SYSTEM' "in the tray the PC is still kept awake"
$second = Start-Process -FilePath $Exe -PassThru
Expect ($second.WaitForExit(15000)) "opening the app again ends by itself while the first one is in the tray"
for ($i = 0; $i -lt 20 -and -not [Win]::IsWindowVisible($h); $i++) { Start-Sleep -Milliseconds 250 }
Expect ([Win]::IsWindowVisible($h)) "opening the app again brings the window back from the tray"
Find-Control $h 'Stop' 'the session was lost while the window was in the tray' | Out-Null
Close-App $p

# Alt+F4 closes the window, also while a dropdown has the keyboard focus (F4 alone opens its list).
$p = Open-App 'Alt+F4'
$h = $p.MainWindowHandle
$keep = Find-Control $h 'Keep awake' 'Alt+F4'
Send-Keys $h '{TAB}'
Expect (Has-Focus $keep) "Tab goes from Start to the Keep awake dropdown"
Send-Keys $h '%{F4}'
Expect ($p.WaitForExit(10000)) "Alt+F4 on a dropdown closes the window"
