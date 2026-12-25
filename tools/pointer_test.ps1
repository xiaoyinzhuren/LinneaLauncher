$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class PtrWin32 {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L,T,R,B; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X,Y; }
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
}
"@

$script:failures = 0
function Check([bool]$condition, [string]$message) {
    if ($condition) { Write-Output "PASS  $message" }
    else { Write-Output "FAIL  $message"; $script:failures++ }
}

$proc = Get-Process -Name 'LinneaLauncher' -ErrorAction SilentlyContinue | Sort-Object StartTime -Descending | Select-Object -First 1
if (-not $proc) { throw 'LinneaLauncher is not running.' }
$hwnd = $proc.MainWindowHandle
$root = [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)

function Get-All { $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition) }
function Get-TextValues {
    $list = New-Object System.Collections.Generic.List[string]
    foreach ($el in (Get-All)) { try { if ($el.Current.ControlType -eq [System.Windows.Automation.ControlType]::Text) { $list.Add([string]$el.Current.Name) } } catch {} }
    return $list
}
function Find-By([string]$name, $controlType, [string]$id = '') {
    $conds = New-Object System.Collections.Generic.List[System.Windows.Automation.Condition]
    if ($name) { $conds.Add((New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name))) }
    if ($controlType) { $conds.Add((New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, $controlType))) }
    if ($id) { $conds.Add((New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id))) }
    $cond = if ($conds.Count -eq 1) { $conds[0] } else { New-Object System.Windows.Automation.AndCondition($conds.ToArray()) }
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}
function Toggle-State($el) { return [string]([System.Windows.Automation.TogglePattern]$el.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)).Current.ToggleState }
function Read-Edit($el) { return [string]([System.Windows.Automation.ValuePattern]$el.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)).Current.Value }
function Get-ClientOrigin {
    $p = New-Object PtrWin32+POINT
    $p.X = 0; $p.Y = 0
    [PtrWin32]::ClientToScreen($hwnd, [ref]$p) | Out-Null
    return $p
}

$originalCursor = New-Object PtrWin32+POINT
[PtrWin32]::GetCursorPos([ref]$originalCursor) | Out-Null

function Focus-Parked {
    [PtrWin32]::ShowWindow($hwnd, 9) | Out-Null
    [PtrWin32]::SetWindowPos($hwnd, [IntPtr](-1), 1100, 80, 0, 0, 0x41) | Out-Null
    [PtrWin32]::keybd_event(0x12, 0, 0, [UIntPtr]::Zero)
    [PtrWin32]::SetForegroundWindow($hwnd) | Out-Null
    [PtrWin32]::keybd_event(0x12, 0, 2, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 500
}

Focus-Parked
$origin = Get-ClientOrigin
Write-Output ("client origin for pointer test: {0},{1}" -f $origin.X, $origin.Y)
Write-Output ("foreground hwnd: {0} (ours: {1})" -f [PtrWin32]::GetForegroundWindow(), $hwnd)

function Click-Client([int]$clientX, [int]$clientY) {
    [PtrWin32]::SetCursorPos($origin.X + $clientX, $origin.Y + $clientY) | Out-Null
    Start-Sleep -Milliseconds 70
    [PtrWin32]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 40
    [PtrWin32]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 280
}

# 1. Pill toggle via real pointer (including two rapid clicks in a row)
$vsync = Find-By '禁用垂直同步' ([System.Windows.Automation.ControlType]::CheckBox)
Click-Client 1221 619
Check ((Toggle-State $vsync) -eq 'Off') '真实点击「禁用垂直同步」开关后变为关'
Click-Client 1221 619
Check ((Toggle-State $vsync) -eq 'On') '快速连续第二次点击后恢复为开'

# 2. Preset chip via real pointer
$chip1280 = Find-By '' $null 'Chip1280'
$chipFull = Find-By '' $null 'ChipFullscreen'
$edits = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Edit)))
$argsEdit = $null
foreach ($e in $edits) { if ($e.Current.AutomationId -ne 'FpsBox' -and (Read-Edit $e) -like '-*') { $argsEdit = $e; break } }
Click-Client 1137 264
Check ((Toggle-State $chip1280) -eq 'On' -and (Read-Edit $argsEdit) -eq '-screen-fullscreen 0 -screen-width 1280 -screen-height 720') '真实点击「1280×720」胶囊后选中并回填参数'
Click-Client 881 264
Check ((Toggle-State $chipFull) -eq 'On' -and (Read-Edit $argsEdit) -eq '-screen-fullscreen 1') '真实点击「全屏」胶囊后恢复全屏参数'

# 3. Real typing into FPS box
$fps = Find-By '' ([System.Windows.Automation.ControlType]::Edit) 'FpsBox'
Click-Client 1130 566
Start-Sleep -Milliseconds 150
[System.Windows.Forms.SendKeys]::SendWait('^a')
Start-Sleep -Milliseconds 60
[System.Windows.Forms.SendKeys]::SendWait('144')
Start-Sleep -Milliseconds 120
Click-Client 800 500
Start-Sleep -Milliseconds 250
Check ((Read-Edit $fps) -eq '144') '真实键入 144 并在失焦后保留'
Click-Client 1130 566
Start-Sleep -Milliseconds 150
[System.Windows.Forms.SendKeys]::SendWait('^a')
Start-Sleep -Milliseconds 60
[System.Windows.Forms.SendKeys]::SendWait('1a2b')
Start-Sleep -Milliseconds 150
Click-Client 800 500
Start-Sleep -Milliseconds 250
$filtered = Read-Edit $fps
Check ($filtered -match '^\d{1,3}$') "真实键入 1a2b 被过滤为纯数字（$filtered）"
Click-Client 1130 566
Start-Sleep -Milliseconds 150
[System.Windows.Forms.SendKeys]::SendWait('^a')
Start-Sleep -Milliseconds 60
[System.Windows.Forms.SendKeys]::SendWait('120')
Start-Sleep -Milliseconds 120
Click-Client 800 500
Start-Sleep -Milliseconds 250
Check ((Read-Edit $fps) -eq '120') '目标帧率恢复为 120'

# 4. Navigation via real pointer
Click-Client 150 377
Check ((Get-TextValues) -contains '全部插件功能都在这一页，改动即时写回 config.ini。') '真实点击导航「插件」后切换到插件页'
Click-Client 150 315
Check ((Get-TextValues) -contains '开始游戏') '真实点击导航「启动」后切回启动页'

# 5. Drag from custom title bar region
$beforeDrag = New-Object PtrWin32+RECT
[PtrWin32]::GetWindowRect($hwnd, [ref]$beforeDrag) | Out-Null
$sx = $origin.X + 700
$sy = $origin.Y + 18
[PtrWin32]::SetCursorPos($sx, $sy) | Out-Null
Start-Sleep -Milliseconds 100
[PtrWin32]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
Start-Sleep -Milliseconds 120
for ($i = 1; $i -le 10; $i++) {
    [PtrWin32]::SetCursorPos($sx + 8 * $i, $sy + 4 * $i) | Out-Null
    Start-Sleep -Milliseconds 25
}
Start-Sleep -Milliseconds 100
[PtrWin32]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
Start-Sleep -Milliseconds 350
$afterDrag = New-Object PtrWin32+RECT
[PtrWin32]::GetWindowRect($hwnd, [ref]$afterDrag) | Out-Null
$ddx = $afterDrag.L - $beforeDrag.L
$ddy = $afterDrag.T - $beforeDrag.T
Check ([Math]::Abs($ddx - 80) -le 6 -and [Math]::Abs($ddy - 40) -le 6) "真实拖动自绘标题栏移动窗口（dx=$ddx, dy=$ddy）"

# 7. Custom caption buttons via real pointer, after parking the window again
Focus-Parked
$origin = Get-ClientOrigin
Click-Client 1221 17
Start-Sleep -Milliseconds 700
Check ([PtrWin32]::IsIconic($hwnd)) '真实点击自绘最小化按钮后窗口最小化'
[PtrWin32]::ShowWindow($hwnd, 9) | Out-Null
Start-Sleep -Milliseconds 500
Focus-Parked
$origin = Get-ClientOrigin

Click-Client 1277 17
Start-Sleep -Milliseconds 900
$still = Get-Process -Name 'LinneaLauncher' -ErrorAction SilentlyContinue | Where-Object { $_.Id -eq $proc.Id }
Check ($null -eq $still) '真实点击自绘关闭按钮后应用退出'

[PtrWin32]::SetCursorPos($originalCursor.X, $originalCursor.Y) | Out-Null
Write-Output ("RESULT failures={0}" -f $script:failures)
if ($script:failures -gt 0) { exit 1 }
