# Starts the app in light and in dark mode, presses Start, and saves a picture of the window
# each time. Used by CI so a change to the look can be seen without a Windows PC.
param([string]$Exe, [string]$OutDir)

Add-Type -AssemblyName System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class Win {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
}
"@

$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'
if (-not (Test-Path $key)) { New-Item -Path $key -Force | Out-Null }

function Shot([IntPtr]$h, [string]$path) {
    [Win]::SetForegroundWindow($h) | Out-Null
    Start-Sleep -Milliseconds 600
    $r = New-Object Win+RECT
    [Win]::GetWindowRect($h, [ref]$r) | Out-Null
    $bmp = New-Object System.Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($r.L, $r.T, 0, 0, $bmp.Size)
    $bmp.Save($path); $g.Dispose(); $bmp.Dispose()
}

foreach ($mode in 'light', 'dark') {
    Set-ItemProperty -Path $key -Name AppsUseLightTheme -Value ([int]($mode -eq 'light')) -Type DWord
    $p = Start-Process -FilePath $Exe -PassThru
    for ($i = 0; $i -lt 40 -and $p.MainWindowHandle -eq 0; $i++) { Start-Sleep -Milliseconds 250; $p.Refresh() }
    if ($p.MainWindowHandle -eq 0) { throw "The window did not open ($mode)" }
    Shot $p.MainWindowHandle (Join-Path $OutDir "window-$mode-idle.png")

    $root = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
    $cond = New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::NameProperty), 'Start'
    $btn = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
    if ($btn -eq $null) { throw "Start button not found ($mode)" }
    $btn.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep -Seconds 2
    Shot $p.MainWindowHandle (Join-Path $OutDir "window-$mode-active.png")

    Stop-Process -Id $p.Id -Force
    Start-Sleep -Milliseconds 500
}
