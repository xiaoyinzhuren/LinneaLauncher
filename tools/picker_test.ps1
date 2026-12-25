$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class PickerWin32 {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L,T,R,B; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X,Y; }
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool IsWindowEnabled(IntPtr h);
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr p, EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern int GetDlgCtrlID(IntPtr h);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr SendMessage(IntPtr h, uint msg, IntPtr w, string l);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    public static IntPtr FindChild(IntPtr parent, string cls, int id) {
        IntPtr found = IntPtr.Zero;
        EnumChildWindows(parent, (h, l) => {
            var sb = new StringBuilder(256);
            GetClassName(h, sb, 256);
            if (sb.ToString() == cls && GetDlgCtrlID(h) == id) { found = h; return false; }
            return true;
        }, IntPtr.Zero);
        return found;
    }
    public static void SetEditText(IntPtr edit, string text) {
        SendMessage(edit, 0x000C, IntPtr.Zero, text);
    }
    public static void ClickButton(IntPtr button) {
        PostMessage(button, 0x00F5, IntPtr.Zero, IntPtr.Zero);
    }
}
"@
$fails = 0
function Check([bool]$ok, [string]$msg) { if ($ok) { Write-Output "PASS  $msg" } else { Write-Output "FAIL  $msg"; $script:fails++ } }
function Describe-Window([IntPtr]$h) {
    if ($h -eq [IntPtr]::Zero) { return 'none' }
    $sb = New-Object System.Text.StringBuilder 256; [PickerWin32]::GetWindowText($h, $sb, 256) | Out-Null
    $cb = New-Object System.Text.StringBuilder 256; [PickerWin32]::GetClassName($h, $cb, 256) | Out-Null
    $wpid = 0; [PickerWin32]::GetWindowThreadProcessId($h, [ref]$wpid) | Out-Null
    $pn = (Get-Process -Id $wpid -ErrorAction SilentlyContinue).ProcessName
    return ("hwnd={0} class={1} title=[{2}] proc={3}({4})" -f $h, $cb.ToString(), $sb.ToString(), $pn, $wpid)
}
$proc = Get-Process LinneaLauncher | Sort-Object StartTime -Descending | Select-Object -First 1
$hwnd = $proc.MainWindowHandle
$root = [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
$origCursor = New-Object PickerWin32+POINT
[PickerWin32]::GetCursorPos([ref]$origCursor) | Out-Null

[PickerWin32]::ShowWindow($hwnd, 9) | Out-Null
[PickerWin32]::SetWindowPos($hwnd, [IntPtr](-1), 1100, 80, 0, 0, 0x41) | Out-Null
[PickerWin32]::keybd_event(0x12, 0, 0, [UIntPtr]::Zero)
[PickerWin32]::SetForegroundWindow($hwnd) | Out-Null
[PickerWin32]::keybd_event(0x12, 0, 2, [UIntPtr]::Zero)
Start-Sleep -Milliseconds 500

$c1 = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button)
$c2 = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, '浏览...')
$browse = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.AndCondition($c1, $c2)))
Check ($null -ne $browse) 'browse button found'
if ($browse) {
    $r = $browse.Current.BoundingRectangle
    $bx = [int]($r.X + $r.Width / 2); $by = [int]($r.Y + $r.Height / 2)
    [PickerWin32]::SetCursorPos($bx, $by) | Out-Null
    Start-Sleep -Milliseconds 80
    [PickerWin32]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 40
    [PickerWin32]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 1800
    $fg = [PickerWin32]::GetForegroundWindow()
    Write-Output ("after click: our=" + (Describe-Window $hwnd))
    Write-Output ("after click: fg=" + (Describe-Window $fg))
    Write-Output ("our window enabled=" + [PickerWin32]::IsWindowEnabled($hwnd))
    $opened = ($fg -ne [IntPtr]::Zero -and $fg -ne $hwnd)
    Check $opened 'clicking browse opens a separate picker window'
    # screenshot the picker foreground region (clip to screen)
    if ($opened) {
        $wr = New-Object PickerWin32+RECT
        [PickerWin32]::GetWindowRect($fg, [ref]$wr) | Out-Null
        $screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
        $x0 = [Math]::Max($screen.Left, $wr.L); $y0 = [Math]::Max($screen.Top, $wr.T)
        $x1 = [Math]::Min($screen.Right, $wr.R); $y1 = [Math]::Min($screen.Bottom, $wr.B)
        if ($x1 -gt $x0 -and $y1 -gt $y0) {
            $bmp = New-Object System.Drawing.Bitmap ($x1 - $x0), ($y1 - $y0)
            $g = [System.Drawing.Graphics]::FromImage($bmp)
            $g.CopyFromScreen($x0, $y0, 0, 0, (New-Object System.Drawing.Size ($x1 - $x0), ($y1 - $y0)))
            $g.Dispose()
            $bmp.Save('D:\GameStudy\yuans\artifacts\screens\picker-open.png', [System.Drawing.Imaging.ImageFormat]::Png)
            $bmp.Dispose()
        }
        [System.Windows.Forms.SendKeys]::SendWait('{ESC}')
        Start-Sleep -Milliseconds 1000
        $fg2 = [PickerWin32]::GetForegroundWindow()
        Write-Output ("after ESC: fg=" + (Describe-Window $fg2))
        $ourForeground = ($fg2 -eq $hwnd)
        if (-not $ourForeground -and $fg2 -ne [IntPtr]::Zero) {
            # one more escape in case focus landed in a child edit
            [System.Windows.Forms.SendKeys]::SendWait('{ESC}')
            Start-Sleep -Milliseconds 700
            $fg2 = [PickerWin32]::GetForegroundWindow()
            $ourForeground = ($fg2 -eq $hwnd)
        }
        Check $ourForeground 'ESC closes the picker and returns focus to launcher'
        Check ([PickerWin32]::IsWindowEnabled($hwnd)) 'launcher window is enabled after picker closes'
        $browse2 = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.AndCondition($c1, $c2)))
        Check ($null -ne $browse2) 'launcher UI remains accessible after picker closes'

        # Open the picker again and actually choose a real executable.
        if ($browse2) {
            $r2 = $browse2.Current.BoundingRectangle
            [PickerWin32]::SetCursorPos([int]($r2.X + $r2.Width / 2), [int]($r2.Y + $r2.Height / 2)) | Out-Null
            Start-Sleep -Milliseconds 100
            [PickerWin32]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
            Start-Sleep -Milliseconds 40
            [PickerWin32]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
            Start-Sleep -Milliseconds 1600
            $fg3 = [PickerWin32]::GetForegroundWindow()
            Write-Output ("after second click: fg=" + (Describe-Window $fg3))
            if ($fg3 -ne $hwnd) {
                $target = 'C:\Windows\System32\notepad.exe'
                Start-Sleep -Milliseconds 500
                # Standard Open dialog child controls: filename edit id=1148, Open button id=1.
                $editH = [PickerWin32]::FindChild($fg3, 'Edit', 1148)
                $openH = [PickerWin32]::FindChild($fg3, 'Button', 1)
                Check ($editH -ne [IntPtr]::Zero -and $openH -ne [IntPtr]::Zero) 'picker filename edit and Open button found'
                if ($editH -ne [IntPtr]::Zero -and $openH -ne [IntPtr]::Zero) {
                    [PickerWin32]::SetEditText($editH, $target)
                    Start-Sleep -Milliseconds 200
                    [PickerWin32]::ClickButton($openH)
                    Start-Sleep -Milliseconds 1700
                }
                $condEdit = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Edit)
                $editList = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $condEdit)
                $firstValue = ''
                if ($editList.Count -gt 0) {
                    $vp = [System.Windows.Automation.ValuePattern]$editList[0].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
                    $firstValue = [string]$vp.Current.Value
                }
                Check ($firstValue -eq $target) "picking a file writes its path into the game path field ($firstValue)"
                Check ([PickerWin32]::GetForegroundWindow() -eq $hwnd) 'focus returns to launcher after selecting a file'
            } else {
                Check $false 'second browse click reopened the picker'
            }
        }
    }
}
[PickerWin32]::SetCursorPos($origCursor.X, $origCursor.Y) | Out-Null
Write-Output "RESULT failures=$fails"
if ($fails -gt 0) { exit 1 }
