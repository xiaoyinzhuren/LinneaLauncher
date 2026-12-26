$ErrorActionPreference = 'Stop'

# Snapshot the plugin INIs so a test run leaves them byte-identical (never leak test edits into configs).
$script:debugOut = Join-Path $PSScriptRoot '..\src\LinneaLauncher\bin\x64\Debug\net8.0-windows10.0.26100.0'
$script:cfgSnapshots = @()
foreach ($rel in @('Plugins\FuFuPlugin\config.ini', 'Plugins\FPS\config.ini')) {
    $p = Join-Path $script:debugOut $rel
    if (Test-Path -LiteralPath $p) { $script:cfgSnapshots += @{ Path = $p; Bytes = [IO.File]::ReadAllBytes($p) } }
}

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
$navPlugin = Find-Element '插件' ([System.Windows.Automation.ControlType]::ListItem)
Check ($null -ne $navLaunch -and $null -ne $navPlugin) '导航项通过 ListItem 自动化节点暴露'

$browseButton = Find-Element '浏览...' ([System.Windows.Automation.ControlType]::Button)
$launchButton = Find-Element '原神启动!' ([System.Windows.Automation.ControlType]::Button)
$endGameButton = Find-Element '结束游戏' ([System.Windows.Automation.ControlType]::Button)
$openDirButton = Find-Element '打开目录' ([System.Windows.Automation.ControlType]::Button)
Check ($null -ne $browseButton -and $null -ne $launchButton -and $null -ne $endGameButton -and $null -ne $openDirButton) '四个普通按钮均可被 UI Automation 找到'
Check ((Has-Text '原粹树脂') -and (Has-Text '每日委托')) '侧栏显示树脂与委托组件（含图标位）'

# 2. Pill toggles
foreach ($pair in @(@('解锁帧率限制', $unlockToggle), @('禁用垂直同步', $vsyncToggle), @('移除大招动画镜头', $cameraToggle), @('解帧防弹窗', $popupToggle))) {
    $name = $pair[0]; $el = $pair[1]
    $before = Toggle-State $el
    Toggle-Element $el
    $after = Toggle-State $el
    Check ($before -ne $after) "$name 可切换（$before -> $after）"
    Toggle-Element $el
    Check ((Toggle-State $el) -eq $before) "$name 可恢复为原状态"
}

# 3. Preset chips + argument fill
$chipFull = Find-ById 'ChipFullscreen'
$chipBorderless = Find-ById 'ChipBorderless'
$chip1920 = Find-ById 'Chip1920'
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
Toggle-Element $chip1920
Check ((Get-EditValue $argsEdit) -eq '-screen-fullscreen 0 -screen-width 1920 -screen-height 1080') '1920×1080 回填对应分辨率参数'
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
Invoke-Element $navPlugin
Start-Sleep -Milliseconds 900
Check (Has-Text '全部插件功能都在这一页，改动即时写回 config.ini。') '切换到“插件”后显示插件统一页'
$pluginDeadline = (Get-Date).AddSeconds(6)
$pluginLoaded = $false
while ((Get-Date) -lt $pluginDeadline) {
    if ((Get-TextValues) | Where-Object { $_ -like '共 66 项*' }) { $pluginLoaded = $true; break }
    Start-Sleep -Milliseconds 250
}
Check $pluginLoaded '插件页载入全部 66 个选项'
Check ($null -ne (Find-Element '帧率与画面' ([System.Windows.Automation.ControlType]::Button))) '插件页提供分类筛选胶囊'
$navCheckin = Find-Element '签到' ([System.Windows.Automation.ControlType]::ListItem)
Invoke-Element $navCheckin
Start-Sleep -Milliseconds 700
Check (Has-Text '米游社账号') '切换到“签到”后显示签到页'
$navData = Find-Element '数据' ([System.Windows.Automation.ControlType]::ListItem)
Invoke-Element $navData
Start-Sleep -Milliseconds 800
Check (Has-Text '实时便笺') '切换到“数据”后显示实时便笺页'
$navSettings = Find-Element '设置' ([System.Windows.Automation.ControlType]::ListItem)
Invoke-Element $navSettings
Start-Sleep -Milliseconds 700
Check (Has-Text '数据与配置') '切换到“设置”后显示设置页'
Check ((Has-Text 'BetterGI 联动') -and (Has-Text '启动游戏时同时打开 BetterGI')) '设置页显示 BetterGI 联动卡片'
Invoke-Element $navLaunch
Check (Has-Text '开始游戏') '切回“启动”后恢复启动页'

# 6. Real launch / end game / open directory status flow (uses the TestGame fixture)
$gameDir = 'D:\GameStudy\yuans\artifacts\test-game'
$pathBox = Find-Element '游戏路径' ([System.Windows.Automation.ControlType]::Edit)
Check ($null -ne $pathBox) '可定位游戏路径输入框'
if ($pathBox) {
    $pathValue = [System.Windows.Automation.ValuePattern]$pathBox.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    $pathValue.SetValue($gameDir)
    $browseButton.SetFocus()
    Start-Sleep -Milliseconds 300
}
Invoke-Element $launchButton
$deadline = (Get-Date).AddSeconds(25)
$running = $false
while ((Get-Date) -lt $deadline) {
    if ((Get-TextValues) | Where-Object { $_ -like '运行中 · PID *' }) { $running = $true; break }
    Start-Sleep -Milliseconds 400
}
Check $running '点击“原神启动!”后真实启动测试游戏并显示运行中 PID'
$detailDeadline = (Get-Date).AddSeconds(8)
$detailShown = $false
while ((Get-Date) -lt $detailDeadline) {
    if ((Get-TextValues) | Where-Object { $_ -like '已启动游戏 · PID *' -or $_ -like '已通过插件注入启动 · PID *' }) { $detailShown = $true; break }
    Start-Sleep -Milliseconds 250
}
Check $detailShown '启动后状态说明显示真实启动结果'
Invoke-Element $endGameButton
Start-Sleep -Milliseconds 1200
Check (Has-Text '未运行') '点击“结束游戏”后状态回到未运行'
Check (Has-Text '游戏已退出。') '结束游戏后状态说明更新'
Invoke-Element $endGameButton
Start-Sleep -Milliseconds 500
Check (Has-Text '当前没有运行中的游戏。') '未运行时再次点击“结束游戏”给出说明'
Invoke-Element $openDirButton
Start-Sleep -Milliseconds 600
if (Test-Path -LiteralPath $gameDir) {
    Check (Has-Text '已在资源管理器中打开游戏目录。') '点击“打开目录”打开已存在的游戏目录'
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

foreach ($s in $script:cfgSnapshots) { [IO.File]::WriteAllBytes($s.Path, $s.Bytes) }

Write-Output ("RESULT failures={0}" -f $script:failures)
if ($script:failures -gt 0) { exit 1 }
