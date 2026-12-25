$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class UiTestWin32 {
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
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
Start-Sleep -Milliseconds 600

function Get-All {
    $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
}

function Get-TextValues {
    $values = New-Object System.Collections.Generic.List[string]
    foreach ($el in (Get-All)) {
        try {
            if ($el.Current.ControlType -eq [System.Windows.Automation.ControlType]::Text) {
                $values.Add([string]$el.Current.Name)
            }
        } catch {}
    }
    return $values
}

function Has-Text([string]$text) {
    (Get-TextValues) -contains $text
}

function Find-Element([string]$name, $controlType = $null, [string]$automationId = $null) {
    $conditions = New-Object System.Collections.Generic.List[System.Windows.Automation.Condition]
    $conditions.Add((New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)))
    if ($controlType) {
        $conditions.Add((New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, $controlType)))
    }
    if ($automationId) {
        $conditions.Add((New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $automationId)))
    }
    $cond = if ($conditions.Count -eq 1) { $conditions[0] } else { New-Object System.Windows.Automation.AndCondition($conditions.ToArray()) }
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}

function Find-ById([string]$id) {
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}

function Toggle-Element($el) {
    $pattern = [System.Windows.Automation.TogglePattern]$el.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
    $pattern.Toggle()
    Start-Sleep -Milliseconds 180
}

function Toggle-State($el) {
    $pattern = [System.Windows.Automation.TogglePattern]$el.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
    return [string]$pattern.Current.ToggleState
}

function Invoke-Element($el) {
    $pattern = [System.Windows.Automation.InvokePattern]$el.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
    $pattern.Invoke()
    Start-Sleep -Milliseconds 300
}

function Get-EditValue($el) {
    $pattern = [System.Windows.Automation.ValuePattern]$el.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    return [string]$pattern.Current.Value
}

# 1. Custom controls exposed correctly
$unlockToggle = Find-Element '解锁帧率限制' ([System.Windows.Automation.ControlType]::CheckBox)
$vsyncToggle = Find-Element '禁用垂直同步' ([System.Windows.Automation.ControlType]::CheckBox)
$cameraToggle = Find-Element '移除大招动画镜头' ([System.Windows.Automation.ControlType]::CheckBox)
$popupToggle = Find-Element '解帧防弹窗' ([System.Windows.Automation.ControlType]::CheckBox)
Check ($null -ne $unlockToggle) '自定义拨动开关通过 CheckBox 自动化节点暴露'
Check ($null -ne $vsyncToggle -and $null -ne $cameraToggle -and $null -ne $popupToggle) '四个拨动开关全部可被 UI Automation 找到'
$navLaunch = Find-Element '启动' ([System.Windows.Automation.ControlType]::ListItem)
$navFrame = Find-Element '帧率与画面' ([System.Windows.Automation.ControlType]::ListItem)
Check ($null -ne $navLaunch -and $null -ne $navFrame) '导航项通过 ListItem 自动化节点暴露'

$browseButton = Find-Element '浏览...' ([System.Windows.Automation.ControlType]::Button)
$launchButton = Find-Element '原神启动!' ([System.Windows.Automation.ControlType]::Button)
$endGameButton = Find-Element '结束游戏' ([System.Windows.Automation.ControlType]::Button)
$openDirButton = Find-Element '打开目录' ([System.Windows.Automation.ControlType]::Button)
Check ($null -ne $browseButton -and $null -ne $launchButton -and $null -ne $endGameButton -and $null -ne $openDirButton) '四个普通按钮均可被 UI Automation 找到'

# 2. Pill toggles
foreach ($pair in @(@('解锁帧率限制', $unlockToggle), @('禁用垂直同步', $vsyncToggle), @('移除大招动画镜头', $cameraToggle), @('解帧防弹窗', $popupToggle))) {
    $name = $pair[0]; $el = $pair[1]
    $before = Toggle-State $el
    Toggle-Element $el
    $after = Toggle-State $el
    Check ($before -eq 'On' -and $after -eq 'Off') "$name 可切换为关"
    Toggle-Element $el
    Check ((Toggle-State $el) -eq 'On') "$name 可恢复为开"
}

# 3. Preset chips + argument fill
$chipFull = Find-ById 'ChipFullscreen'
$chipBorderless = Find-ById 'ChipBorderless'
$chip1600 = Find-ById 'Chip1600'
$chip1280 = Find-ById 'Chip1280'
$chipDefault = Find-ById 'ChipDefault'
$edits = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Edit)))
$argsEdit = $null
$fpsEdit = Find-ById 'FpsBox'
foreach ($edit in $edits) {
    if ($edit.Current.AutomationId -ne 'FpsBox' -and (Get-EditValue $edit) -like '-*') { $argsEdit = $edit; break }
}
Check ($null -ne $argsEdit) '可定位额外启动参数输入框'
Check ($null -ne $fpsEdit) '可定位目标帧率输入框（FpsBox）'

Toggle-Element $chipBorderless
Check ((Toggle-State $chipBorderless) -eq 'On' -and (Toggle-State $chipFull) -eq 'Off') '点击“无边框”后单选状态正确'
Check ((Get-EditValue $argsEdit) -eq '-popupwindow') '“无边框”回填 -popupwindow'
Toggle-Element $chipBorderless
Check ((Toggle-State $chipBorderless) -eq 'On' -and (Get-EditValue $argsEdit) -eq '-popupwindow') '再次点击已选胶囊保持选中且参数不变'
Toggle-Element $chip1600
Check ((Get-EditValue $argsEdit) -eq '-screen-fullscreen 0 -screen-width 1600 -screen-height 900') '1600×900 回填对应分辨率参数'
Toggle-Element $chip1280
Check ((Get-EditValue $argsEdit) -eq '-screen-fullscreen 0 -screen-width 1280 -screen-height 720') '1280×720 回填对应分辨率参数'
Toggle-Element $chipDefault
Check ((Get-EditValue $argsEdit) -eq '') '“默认”清空额外启动参数'
Toggle-Element $chipFull
Check ((Toggle-State $chipFull) -eq 'On' -and (Get-EditValue $argsEdit) -eq '-screen-fullscreen 1') '“全屏”恢复 -screen-fullscreen 1'

# 4. FPS numeric box (value set + blur commits/validates)
$valuePattern = [System.Windows.Automation.ValuePattern]$fpsEdit.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
$valuePattern.SetValue('9a9')
$browseButton.SetFocus()
Start-Sleep -Milliseconds 250
$afterInvalid = Get-EditValue $fpsEdit
Check ($afterInvalid -match '^\d{1,3}$') "目标帧率非法输入被归一化为数字（$afterInvalid）"
$valuePattern.SetValue('60')
$browseButton.SetFocus()
Start-Sleep -Milliseconds 250
Check ((Get-EditValue $fpsEdit) -eq '60') '目标帧率可改为 60 并保留'
$valuePattern.SetValue('120')
$browseButton.SetFocus()
Start-Sleep -Milliseconds 250
Check ((Get-EditValue $fpsEdit) -eq '120') '目标帧率恢复为 120'

# 5. Navigation
Invoke-Element $navFrame
Check (Has-Text '该分区界面待补充') '切换到“帧率与画面”后显示占位分区页'
Invoke-Element $navLaunch
Check (Has-Text '开始游戏') '切回“启动”后恢复启动页'

# 6. Launch / end game / open directory status flow
Invoke-Element $launchButton
Check (Has-Text '运行中 · PID 26260') '点击“原神启动!”后状态行为运行中'
Check (Has-Text '已发送启动请求（演示模式）。') '启动后状态说明更新为演示模式提示'
Invoke-Element $endGameButton
Check (Has-Text '未运行' -and (Has-Text '游戏已结束。')) '点击“结束游戏”后状态与说明更新'
Invoke-Element $endGameButton
Check (Has-Text '当前没有运行中的游戏。') '未运行时再次点击“结束游戏”给出说明'
Invoke-Element $openDirButton
$gameDir = 'D:\Yuanshen\Genshin Impact\Genshin Impact Game'
if (Test-Path -LiteralPath $gameDir) {
    Check ((Has-Text '已在资源管理器中打开游戏目录。')) '点击“打开目录”打开已存在的游戏目录'
} else {
    Check (Has-Text '游戏目录不存在。') '点击“打开目录”在目录缺失时给出说明'
}

# 7. Custom caption buttons
$customMin = Find-Element '最小化' ([System.Windows.Automation.ControlType]::Button)
$customClose = Find-Element '关闭' ([System.Windows.Automation.ControlType]::Button)
Check ($null -ne $customMin -and $null -ne $customClose) '自定义最小化/关闭按钮可被 UI Automation 找到'
if ($customMin) {
    Invoke-Element $customMin
    Start-Sleep -Milliseconds 400
    Check ([UiTestWin32]::IsIconic($hwnd)) '自定义最小化按钮使窗口最小化'
    [UiTestWin32]::ShowWindow($hwnd, 9) | Out-Null
    Start-Sleep -Milliseconds 500
}
if ($customClose) {
    try { Invoke-Element $customClose } catch {}
    Start-Sleep -Milliseconds 800
    $still = Get-Process -Name 'LinneaLauncher' -ErrorAction SilentlyContinue | Where-Object { $_.Id -eq $proc.Id }
    Check ($null -eq $still) '自定义关闭按钮关闭应用进程'
}

Write-Output ("RESULT failures={0}" -f $script:failures)
if ($script:failures -gt 0) { exit 1 }
